using System.Text.Json;

namespace QualityDesk.Api.Data;

/// <summary>
/// The demo's storage. It behaves like the database as far as the services can tell: rows are copies, companies
/// are kept apart, versions are checked and unique keys are enforced. Everything is gone after a restart.
/// </summary>
public sealed class MemorySessions : ISessions
{
    private sealed record Saved(string Json, Guid? Company, int Version);
    private readonly Dictionary<Type, Dictionary<Guid, Saved>> _tables = [];
    private readonly Lock _gate = new();

    public IDataSession Open(Guid companyId) => new Session(this, companyId);
    public IDataSession OpenPlatform() => new Session(this, null);

    private static Guid? CompanyOf(Row row) => row switch { CompanyRow c => c.CompanyId, User u => u.CompanyId, Company c => c.Id, _ => null };

    private sealed class Session(MemorySessions store, Guid? company) : IDataSession
    {
        private readonly Dictionary<(Type, Guid), (Row Row, string Json)> _read = [];
        private readonly List<Row> _added = [], _removed = [];

        public IQueryable<T> Query<T>() where T : Row
        {
            var rows = new List<T>();
            lock (store._gate)
            {
                foreach (var (id, saved) in store._tables.GetValueOrDefault(typeof(T)) ?? [])
                {
                    if (company is not null && saved.Company != company) continue;
                    // A row read twice in one session is the same object, as it is with a database context.
                    if (!_read.TryGetValue((typeof(T), id), out var known)) _read[(typeof(T), id)] = known = (JsonSerializer.Deserialize<T>(saved.Json)!, saved.Json);
                    rows.Add((T)known.Row);
                }
            }
            return rows.AsQueryable();
        }

        public Task<List<T>> List<T>(IQueryable<T> query) => Task.FromResult(query.ToList());
        public Task<T?> First<T>(IQueryable<T> query) => Task.FromResult(query.FirstOrDefault());
        public Task<int> Count<T>(IQueryable<T> query) => Task.FromResult(query.Count());

        public T Add<T>(T row) where T : Row
        {
            if (row is CompanyRow owned && owned.CompanyId == Guid.Empty) owned.CompanyId = company ?? throw new InvalidOperationException("Say which company this belongs to.");
            _added.Add(row);
            return row;
        }

        public void Remove(Row row) => _removed.Add(row);

        public Task Save()
        {
            lock (store._gate)
            {
                var changed = _read.Values.Where(r => !_removed.Contains(r.Row) && Write(r.Row) != r.Json).Select(r => r.Row).ToList();
                foreach (var row in changed.Concat(_removed))
                    if (Table(row).GetValueOrDefault(row.Id)?.Version != row.Version) throw new ConflictException();
                foreach (var row in _added)
                {
                    if (company is not null && CompanyOf(row) is { } owner && owner != company) throw new InvalidOperationException("This row belongs to another company.");
                    if (Table(row).ContainsKey(row.Id)) throw new ConflictException("id");
                }
                foreach (var rule in Unique.Rules)
                {
                    var mine = changed.Concat(_added).Where(r => r.GetType() == rule.Row).ToList();
                    if (mine.Count == 0) continue;
                    var gone = changed.Concat(_removed).Select(r => r.Id).ToHashSet();
                    var keys = Table(mine[0]).Where(t => !gone.Contains(t.Key)).Select(t => rule.Read((Row)JsonSerializer.Deserialize(t.Value.Json, rule.Row)!)).ToHashSet();
                    foreach (var row in mine) if (!keys.Add(rule.Read(row))) throw new ConflictException(rule.Error);
                }
                foreach (var row in _removed) Table(row).Remove(row.Id);
                foreach (var row in changed.Concat(_added))
                {
                    row.Version++;
                    var json = Write(row);
                    Table(row)[row.Id] = new(json, CompanyOf(row), row.Version);
                    _read[(row.GetType(), row.Id)] = (row, json);
                }
                foreach (var row in _removed) _read.Remove((row.GetType(), row.Id));
                _added.Clear();
                _removed.Clear();
            }
            return Task.CompletedTask;
        }

        private Dictionary<Guid, Saved> Table(Row row)
        {
            if (!store._tables.TryGetValue(row.GetType(), out var table)) store._tables[row.GetType()] = table = [];
            return table;
        }

        private static string Write(Row row) => JsonSerializer.Serialize(row, row.GetType());
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
