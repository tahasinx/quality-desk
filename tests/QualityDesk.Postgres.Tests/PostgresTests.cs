using QualityDesk.Api.Data;
using QualityDesk.Postgres;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace QualityDesk.Api.Tests
{
    internal sealed partial class Factory
    {
        static partial void Prepare() => Database ??= async (_, demo) => await PostgresSessions.Open(TestDatabase.Owner, TestDatabase.App, fresh: demo);
    }

    internal static class TestDatabase
    {
        /// <summary>A server that tests may create and delete databases on, for example the one in docker-compose.</summary>
        private static readonly string Server = Environment.GetEnvironmentVariable("DESK_TEST_DB") ?? "Host=localhost;Username=postgres;Password=local-only";
        public static string Owner => new NpgsqlConnectionStringBuilder(Server) { Database = "desk_test" }.ConnectionString;
        public static string App => new NpgsqlConnectionStringBuilder(Server) { Database = "desk_test", Username = "desk_test_app", Password = "it's \"quoted\"" }.ConnectionString;
    }
}

namespace QualityDesk.Postgres.Tests
{
    using QualityDesk.Api.Tests;

    public class PostgresTests
    {
        private static async Task<object?> Ask(string connection, string sql, Guid? company = null)
        {
            await using var db = new NpgsqlConnection(connection);
            await db.OpenAsync();
            if (company is { } id) { await using var say = new NpgsqlCommand($"SET app.company = '{id}'", db); await say.ExecuteNonQueryAsync(); }
            await using var command = new NpgsqlCommand(sql, db);
            return await command.ExecuteScalarAsync();
        }

        private static async Task Refused(string state, string connection, string sql, Guid? company = null) =>
            Assert.Equal(state, (await Assert.ThrowsAsync<PostgresException>(() => Ask(connection, sql, company))).SqlState);

        [Fact]
        public void The_migrations_match_the_model()
        {
            using var context = new DeskContext(new DbContextOptionsBuilder<DeskContext>().UseNpgsql(TestDatabase.Owner).Options);
            Assert.False(context.Database.HasPendingModelChanges());
        }

        [Fact]
        public async Task The_database_itself_keeps_companies_apart()
        {
            await using var factory = await Factory.Open();
            var maker = (Guid)(await Ask(TestDatabase.Owner, "SELECT \"Id\" FROM \"Companies\" WHERE \"Name\" = 'Meghna Packaging'"))!;
            var joinery = (Guid)(await Ask(TestDatabase.Owner, "SELECT \"Id\" FROM \"Companies\" WHERE \"Name\" = 'Lahti Joinery'"))!;
            // No filter of the app takes part here: this is plain SQL with the app's account.
            Assert.Equal(0L, await Ask(TestDatabase.App, "SELECT count(*) FROM \"Documents\""));
            Assert.Equal(6L, await Ask(TestDatabase.App, "SELECT count(*) FROM \"Documents\"", maker));
            Assert.Equal(1L, await Ask(TestDatabase.App, "SELECT count(*) FROM \"Documents\"", joinery));
            Assert.Equal(1L, await Ask(TestDatabase.App, "SELECT count(*) FROM \"Companies\"", joinery));
            Assert.Equal(1L, await Ask(TestDatabase.App, "SELECT count(*) FROM \"Users\"", joinery));
            await Refused("42501", TestDatabase.App, $"INSERT INTO \"Certificates\" (\"Id\", \"Version\", \"CompanyId\", \"Name\", \"Holder\", \"Number\", \"Issuer\", \"ValidUntil\") VALUES (gen_random_uuid(), 1, '{maker}', 'x', 'x', '', '', now())", joinery);
            await Refused("42501", TestDatabase.App, $"UPDATE \"Documents\" SET \"CompanyId\" = '{maker}'", joinery);
            // Even the owner cannot make a version of one company point at a document of another.
            await Refused("23503", TestDatabase.Owner, $"UPDATE \"DocumentVersions\" SET \"Major\" = 99, \"Status\" = 'Replaced', \"DocumentId\" = (SELECT \"Id\" FROM \"Documents\" WHERE \"CompanyId\" = '{maker}' LIMIT 1) WHERE \"CompanyId\" = '{joinery}'");
        }

        [Fact]
        public async Task Every_table_is_behind_the_wall_and_the_app_cannot_step_over_it()
        {
            await using var factory = await Factory.Open();
            Assert.Equal("__EFMigrationsHistory", await Ask(TestDatabase.Owner, "SELECT string_agg(relname, ', ') FROM pg_class WHERE relnamespace = 'public'::regnamespace AND relkind = 'r' AND NOT (relrowsecurity AND relforcerowsecurity)"));
            Assert.Equal(false, await Ask(TestDatabase.App, "SELECT rolsuper OR rolbypassrls OR rolcreaterole FROM pg_roles WHERE rolname = current_user"));
            await Refused("42501", TestDatabase.App, "UPDATE \"Activities\" SET \"By\" = 'nobody'");
            await Refused("42501", TestDatabase.App, "DELETE FROM \"Activities\"");
            await Refused("42501", TestDatabase.App, "ALTER TABLE \"Documents\" DISABLE ROW LEVEL SECURITY");
        }

        [Fact]
        public async Task Even_the_owner_of_the_database_cannot_rewrite_the_record_unnoticed()
        {
            await using var factory = await Factory.Open();
            using var owner = await factory.As("owner");
            Assert.True((await owner.Get("/api/record/check"))["whole"]!.GetValue<bool>());
            await Ask(TestDatabase.Owner, "UPDATE \"Activities\" SET \"By\" = 'Somebody else' WHERE \"Number\" = 7");
            var check = await owner.Get("/api/record/check");
            Assert.False(check["whole"]!.GetValue<bool>());
            Assert.Equal(7, check["brokenAt"]!.GetValue<long>());
        }

        [Fact]
        public async Task Two_versions_of_a_document_can_never_be_in_force()
        {
            await using var factory = await Factory.Open();
            await Refused("23505", TestDatabase.Owner, "UPDATE \"DocumentVersions\" SET \"Status\" = 'Effective' WHERE \"Status\" = 'Replaced'");
        }

        [Fact]
        public async Task A_company_is_still_there_after_a_restart()
        {
            await using (var first = await Factory.Open())
            {
                using var web = first.Visitor();
                await web.Post("/api/signup", new { company = "Lasting", name = "Nora", email = "n@lasting.test", password = "long enough 1", currency = "EUR", timeZone = "UTC" });
            }
            var sessions = await PostgresSessions.Open(TestDatabase.Owner, TestDatabase.App, fresh: false);
            await using var db = sessions.OpenPlatform();
            Assert.Equal(1, await db.Count(db.Query<Company>().Where(c => c.Name == "Lasting")));
        }

        [Fact]
        public async Task The_owners_account_is_not_accepted_for_the_app() =>
            await Assert.ThrowsAsync<InvalidOperationException>(() => PostgresSessions.Open(TestDatabase.Owner, TestDatabase.Owner, fresh: true));
    }
}
