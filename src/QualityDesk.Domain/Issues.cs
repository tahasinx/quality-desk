namespace QualityDesk.Domain;

public enum IssueStatus { Open, Contained, Analysed, Acting, Checking, Closed }
public enum Severity { Minor, Major, Critical }

/// <summary>Everything that has to be there before an issue may move on.</summary>
public sealed record IssueFacts(string Containment, IReadOnlyList<string> Whys, string Cause, int Actions, int ActionsDone, DateOnly? CheckOn);

public static class IssueRules
{
    private static readonly IssueStatus[] Order = [IssueStatus.Open, IssueStatus.Contained, IssueStatus.Analysed, IssueStatus.Acting, IssueStatus.Checking, IssueStatus.Closed];

    /// <summary>
    /// First stop the damage, then find the cause, then act, then see whether it helped. Skipping a step is how the
    /// same fault comes back, so each step asks for what the one before should have brought.
    /// </summary>
    public static IssueStatus Next(IssueStatus from, IssueFacts facts, DateOnly today)
    {
        switch (from)
        {
            case IssueStatus.Open when string.IsNullOrWhiteSpace(facts.Containment): throw new RuleException("issue.containment");
            case IssueStatus.Contained when facts.Whys.Count(w => !string.IsNullOrWhiteSpace(w)) < 2 || string.IsNullOrWhiteSpace(facts.Cause): throw new RuleException("issue.cause", 2);
            case IssueStatus.Analysed when facts.Actions == 0: throw new RuleException("issue.noActions");
            case IssueStatus.Acting when facts.ActionsDone < facts.Actions: throw new RuleException("issue.actionsOpen", facts.Actions - facts.ActionsDone);
            case IssueStatus.Acting when facts.CheckOn is null || facts.CheckOn <= today: throw new RuleException("issue.checkDate");
            case IssueStatus.Checking when facts.CheckOn > today: throw new RuleException("issue.tooEarly", facts.CheckOn!.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            case IssueStatus.Closed: throw new RuleException("issue.closed");
            default: return Order[Array.IndexOf(Order, from) + 1];
        }
    }

    /// <summary>How long each kind may stay open. Serious ones get less time, not more.</summary>
    public static DateOnly Due(Severity severity, DateOnly from) => from.AddDays(severity switch { Severity.Critical => 14, Severity.Major => 30, _ => 60 });
}
