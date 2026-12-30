using System.Data.Common;
using QualityDesk.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace QualityDesk.Postgres;

public sealed class PostgresSessions : ISessions
{
    private readonly string _connection;
    private PostgresSessions(string connection) => _connection = connection;

    /// <summary>
    /// Brings the tables up to date with the owner's account, then works with the limited one. It is created here
    /// if needed, with the name and password from its connection string.
    /// </summary>
    /// <param name="fresh">Starts with an empty database each time, for the demo.</param>
    public static async Task<PostgresSessions> Open(string owner, string app, bool fresh)
    {
        if (fresh) NpgsqlConnection.ClearAllPools();
        await using (var context = new DeskContext(new DbContextOptionsBuilder<DeskContext>().UseNpgsql(owner, o => o.EnableRetryOnFailure()).Options))
        {
            if (fresh) await context.Database.EnsureDeletedAsync();
            await context.Database.MigrateAsync();
        }
        await Limit(owner, new NpgsqlConnectionStringBuilder(app));
        return new(app);
    }

    private static async Task Limit(string owner, NpgsqlConnectionStringBuilder app)
    {
        var (name, password) = (app.Username ?? "", app.Password ?? "");
        if (name.Length == 0 || password.Length == 0) throw new InvalidOperationException("ConnectionStrings__Desk needs a user name and a password.");
        await using var connection = new NpgsqlConnection(owner);
        await connection.OpenAsync();
        // Checked before the account is touched: limiting the owner would lock everybody out.
        await using (var check = new NpgsqlCommand("SELECT current_user = $1 OR EXISTS (SELECT FROM pg_tables WHERE schemaname = 'public' AND tableowner = $1)", connection))
        {
            check.Parameters.AddWithValue(name);
            if ((bool)(await check.ExecuteScalarAsync())!) throw new InvalidOperationException("ConnectionStrings__Desk must not use the account that owns the tables.");
        }
        // Names and passwords cannot be parameters of CREATE ROLE, so the server itself quotes them.
        await using (var make = new NpgsqlCommand("SELECT format(CASE WHEN EXISTS (SELECT FROM pg_roles WHERE rolname = $1) THEN 'ALTER' ELSE 'CREATE' END || ' ROLE %I LOGIN PASSWORD %L NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS', $1, $2), quote_ident($1)", connection))
        {
            make.Parameters.AddWithValue(name);
            make.Parameters.AddWithValue(password);
            string sql, role;
            await using (var reader = await make.ExecuteReaderAsync()) { await reader.ReadAsync(); (sql, role) = (reader.GetString(0), reader.GetString(1)); }
#pragma warning disable CA2100 // Both strings were quoted by the server above.
            await using var grant = new NpgsqlCommand($"""
                {sql};
                GRANT USAGE ON SCHEMA public TO {role};
                GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {role};
                REVOKE ALL ON "__EFMigrationsHistory" FROM {role};
                -- What happened is written down once. The app can add to it, and neither change nor remove it.
                REVOKE UPDATE, DELETE ON "Activities" FROM {role};
                """, connection);
#pragma warning restore CA2100
            await grant.ExecuteNonQueryAsync();
        }
    }

    public IDataSession Open(Guid companyId) => new Session(_connection, companyId);
    public IDataSession OpenPlatform() => new Session(_connection, null);

    /// <summary>Tells the database which company this connection works for, before anything is read. The pool forgets it when the connection goes back.</summary>
    private sealed class Introduce(Guid? company) : DbConnectionInterceptor
    {
        private DbCommand Command(DbConnection connection)
        {
            var command = connection.CreateCommand();
            command.CommandText = "SELECT set_config('app.company', $1, false), set_config('app.platform', $2, false)";
            command.Parameters.Add(new NpgsqlParameter { Value = company?.ToString() ?? "" });
            command.Parameters.Add(new NpgsqlParameter { Value = company is null ? "on" : "" });
            return command;
        }

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) { using var command = Command(connection); command.ExecuteNonQuery(); }
        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default) { await using var command = Command(connection); await command.ExecuteNonQueryAsync(cancellationToken); }
    }

    private sealed class Session(string connection, Guid? company) : IDataSession
    {
        private readonly DeskContext _context = new(new DbContextOptionsBuilder<DeskContext>().UseNpgsql(connection, o => o.EnableRetryOnFailure()).AddInterceptors(new Introduce(company)).Options, company);
        private bool _open;

        /// <summary>One connection for the whole session, so that it is introduced once and not for every query.</summary>
        private async Task Ready() { if (!_open) { await _context.Database.OpenConnectionAsync(); _open = true; } }

        public IQueryable<T> Query<T>() where T : Row => _context.Set<T>();
        public async Task<List<T>> List<T>(IQueryable<T> query) { await Ready(); return await query.ToListAsync(); }
        public async Task<T?> First<T>(IQueryable<T> query) { await Ready(); return await query.FirstOrDefaultAsync(); }
        public async Task<int> Count<T>(IQueryable<T> query) { await Ready(); return await query.CountAsync(); }

        public T Add<T>(T row) where T : Row
        {
            if (row is CompanyRow owned && owned.CompanyId == Guid.Empty) owned.CompanyId = company ?? throw new InvalidOperationException("Say which company this belongs to.");
            _context.Add((object)row);
            return row;
        }

        public void Remove(Row row) => _context.Remove((object)row);

        public async Task Save()
        {
            await Ready();
            _context.ChangeTracker.DetectChanges();
            foreach (var entry in _context.ChangeTracker.Entries<Row>()) if (entry.State is EntityState.Added or EntityState.Modified) entry.Entity.Version++;
            try { await _context.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException e) { throw new ConflictException(inner: e); }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } broken)
            {
                throw new ConflictException(Unique.Rules.Any(r => r.Error == broken.ConstraintName) ? broken.ConstraintName : "id", e);
            }
            // Something this points at has just been removed. The next attempt sees that and says so.
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }) { throw new ConflictException(inner: e); }
        }

        public ValueTask DisposeAsync() => _context.DisposeAsync();
    }
}
