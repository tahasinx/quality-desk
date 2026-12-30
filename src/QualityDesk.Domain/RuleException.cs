namespace QualityDesk.Domain;

/// <summary>Something the rules do not allow. The code is put into words by the page, in the reader's language.</summary>
public sealed class RuleException(string code, params object[] values) : Exception($"{code}({string.Join(", ", values)})")
{
    public string Code { get; } = code;
    public IReadOnlyList<object> Values { get; } = values;
}
