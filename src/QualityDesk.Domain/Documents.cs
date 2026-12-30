namespace QualityDesk.Domain;

public enum VersionStatus { Draft, InReview, Rejected, Approved, Effective, Replaced, Withdrawn }

/// <summary>
/// The life of one version of a controlled document. A version that people work by can never be edited: a change
/// is always a new version, and the old one stays readable for as long as anybody may ask what was valid then.
/// </summary>
public static class DocumentRules
{
    private static readonly Dictionary<VersionStatus, VersionStatus[]> Steps = new()
    {
        [VersionStatus.Draft] = [VersionStatus.InReview],
        [VersionStatus.InReview] = [VersionStatus.Rejected, VersionStatus.Approved],
        [VersionStatus.Rejected] = [VersionStatus.InReview],
        [VersionStatus.Approved] = [VersionStatus.Effective],
        [VersionStatus.Effective] = [VersionStatus.Replaced, VersionStatus.Withdrawn],
        [VersionStatus.Replaced] = [],
        [VersionStatus.Withdrawn] = [],
    };

    public static void CheckStep(VersionStatus from, VersionStatus to)
    {
        if (!Steps[from].Contains(to)) throw new RuleException("document.step", from, to);
    }

    public static bool CanEdit(this VersionStatus s) => s is VersionStatus.Draft or VersionStatus.Rejected;

    /// <summary>Whoever wrote a version cannot be the only one who finds it good.</summary>
    public static void CheckApprovers(Guid author, IReadOnlyCollection<Guid> approvers)
    {
        if (approvers.Count is 0 or > 10 || approvers.Distinct().Count() != approvers.Count) throw new RuleException("document.approvers", 10);
        if (approvers.All(a => a == author)) throw new RuleException("document.ownApproval");
    }

    /// <summary>1.0, then 2.0 for a change in content and 1.1 for a correction that changes nothing people do.</summary>
    public static (int Major, int Minor) Next(int major, int minor, bool correction) => correction ? (major, minor + 1) : (major + 1, 0);
}
