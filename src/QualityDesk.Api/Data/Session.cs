namespace QualityDesk.Api.Data;

/// <summary>
/// One unit of work inside one company. A query can only ever see that company's rows. Changes to rows that
/// were read, and rows that were added, are saved together or not at all.
/// </summary>
public interface IDataSession : IAsyncDisposable
{
    IQueryable<T> Query<T>() where T : Row;
    Task<List<T>> List<T>(IQueryable<T> query);
    Task<T?> First<T>(IQueryable<T> query);
    Task<int> Count<T>(IQueryable<T> query);
    T Add<T>(T row) where T : Row;
    void Remove(Row row);
    /// <exception cref="ConflictException">Somebody else changed one of the rows first.</exception>
    Task Save();
}

public interface ISessions
{
    /// <summary>Work inside one company.</summary>
    IDataSession Open(Guid companyId);
    /// <summary>Work across companies: signing in, finding a label, and running the service itself. Used sparingly.</summary>
    IDataSession OpenPlatform();
}

/// <summary>Worth trying again: the next attempt reads the new state.</summary>
public sealed class ConflictException(string? rule = null, Exception? inner = null) : Exception(rule ?? "conflict", inner)
{
    /// <summary>The rule on uniqueness that was broken, or null when a row was simply changed by somebody else.</summary>
    public string? Rule { get; } = rule;
}

public sealed class NotFoundException(string what) : Exception(what)
{
    public string What { get; } = what;
}
