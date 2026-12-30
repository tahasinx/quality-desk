namespace QualityDesk.Domain;

public enum PlanName { Free, Team, Business }

/// <summary>What a company may use. Null means no limit.</summary>
public sealed record PlanLimits(PlanName Name, int? Documents, int? Users, long FileBytes, bool Api);

public static class Plans
{
    public const int TrialDays = 14;
    private const long Megabyte = 1024 * 1024;

    public static readonly IReadOnlyList<PlanLimits> All =
    [
        new(PlanName.Free, 20, 5, 50 * Megabyte, false),
        new(PlanName.Team, 300, 30, 1024 * Megabyte, false),
        new(PlanName.Business, null, null, 10 * 1024 * Megabyte, true),
    ];

    /// <summary>
    /// During the trial everything is open. When it ends the company keeps all of its data and can go on working;
    /// it only cannot add more than its plan allows.
    /// </summary>
    public static PlanLimits For(PlanName plan, DateOnly? trialEndsOn, DateOnly today) =>
        All.First(p => p.Name == (trialEndsOn is { } end && today <= end ? PlanName.Business : plan));

    public static void CheckRoom(int? limit, int used, string what)
    {
        if (limit is { } most && used >= most) throw new RuleException($"plan.{what}Limit", most);
    }
}
