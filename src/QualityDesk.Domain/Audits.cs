namespace QualityDesk.Domain;

public enum Verdict { Open, Fine, Observation, Minor, Major, NotApplicable }

/// <summary>One question of an audit, and what was found.</summary>
public sealed record Question(string Topic, string Text, Verdict Verdict = Verdict.Open, string Evidence = "", Guid? IssueId = null);

public static class AuditRules
{
    public static void CheckAnswer(Verdict verdict, string evidence)
    {
        // "Fine" without evidence is an opinion. The next auditor needs to know what was looked at.
        if (verdict is not (Verdict.Open or Verdict.NotApplicable) && string.IsNullOrWhiteSpace(evidence)) throw new RuleException("audit.evidence");
    }

    public static void CheckDone(IReadOnlyList<Question> questions)
    {
        var open = questions.Count(q => q.Verdict == Verdict.Open);
        if (open > 0) throw new RuleException("audit.open", open);
    }

    /// <summary>Share of what was asked and applied. A major finding weighs as if nothing had been right, a minor one as half.</summary>
    public static double? Score(IReadOnlyList<Question> questions)
    {
        var asked = questions.Where(q => q.Verdict is not (Verdict.Open or Verdict.NotApplicable)).ToList();
        return asked.Count == 0 ? null : asked.Sum(q => q.Verdict switch { Verdict.Major => 0, Verdict.Minor => 0.5, _ => 1.0 }) / asked.Count;
    }
}
