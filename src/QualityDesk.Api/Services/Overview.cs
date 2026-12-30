using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public enum TaskKind { Approve, Read, Act, Solve, Check, Audit, Review, Write, Calibrate, Certificate }
public sealed record TaskView(TaskKind Kind, string Path, string Subject, string Detail, DateOnly? DueOn, bool Overdue);
public sealed record MonthCount(DateOnly Month, int Opened, int Closed);
public sealed record CauseCount(string Cause, int Issues, long Cost);
public sealed record OverviewView(DateOnly Today, IReadOnlyList<TaskView> Tasks, int Documents, int DocumentsOverdue, int OpenIssues, int OverdueIssues, double? DaysToClose, int InstrumentsOverdue, double? ReadShare, double? AuditScore, IReadOnlyList<MonthCount> Months, IReadOnlyList<CauseCount> Causes, long CostThisYear);

public static class Overview
{
    public static async Task<IReadOnlyList<TaskView>> Tasks(Ctx c)
    {
        var tasks = new List<TaskView>();
        if (c.UserId is not { } me || c.Role == Role.Auditor) return tasks;
        var documents = (await c.Db.List(c.Db.Query<Document>())).ToDictionary(d => d.Id);
        var versions = (await c.Db.List(c.Db.Query<DocumentVersion>().Where(v => v.Status != VersionStatus.Replaced && v.Status != VersionStatus.Withdrawn))).ToDictionary(v => v.Id);
        void Add(TaskKind kind, string path, string subject, string detail, DateOnly? due) => tasks.Add(new(kind, path, subject, detail, due, due < c.Today));

        foreach (var a in await c.Db.List(c.Db.Query<Approval>().Where(a => a.UserId == me && a.Approved == null)))
            if (versions.TryGetValue(a.VersionId, out var v) && v.Status == VersionStatus.InReview) Add(TaskKind.Approve, $"/documents/{v.DocumentId}", documents[v.DocumentId].Title, $"{documents[v.DocumentId].Code} {v.Name()}", null);
        foreach (var r in await c.Db.List(c.Db.Query<Reading>().Where(r => r.UserId == me && r.ReadAt == null)))
            if (versions.TryGetValue(r.VersionId, out var v) && v.Status == VersionStatus.Effective) Add(TaskKind.Read, $"/documents/{v.DocumentId}", documents[v.DocumentId].Title, $"{documents[v.DocumentId].Code} {v.Name()}", r.AskedOn.AddDays(14));
        foreach (var v in versions.Values.Where(v => v.Status.CanEdit() && v.AuthorId == me)) Add(TaskKind.Write, $"/documents/{v.DocumentId}", documents[v.DocumentId].Title, $"{documents[v.DocumentId].Code} {v.Name()}", null);
        foreach (var d in documents.Values.Where(d => d.OwnerId == me && InstrumentRules.Due(d.ReviewOn, c.Today) != DueState.Fine)) Add(TaskKind.Review, $"/documents/{d.Id}", d.Title, d.Code, d.ReviewOn);

        var issues = (await c.Db.List(c.Db.Query<Issue>().Where(i => i.Status != IssueStatus.Closed))).ToDictionary(i => i.Id);
        foreach (var i in issues.Values.Where(i => i.OwnerId == me && i.Status != IssueStatus.Checking)) Add(TaskKind.Solve, $"/issues/{i.Id}", i.Title, $"#{i.Number}", i.DueOn);
        if (c.Manages) foreach (var i in issues.Values.Where(i => i.Status == IssueStatus.Checking && i.OwnerId != me && i.CheckOn <= c.Today || i.OwnerId is null)) Add(i.OwnerId is null ? TaskKind.Solve : TaskKind.Check, $"/issues/{i.Id}", i.Title, $"#{i.Number}", i.OwnerId is null ? i.DueOn : i.CheckOn);
        foreach (var a in await c.Db.List(c.Db.Query<IssueAction>().Where(a => a.OwnerId == me && a.DoneAt == null))) if (issues.TryGetValue(a.IssueId, out var i)) Add(TaskKind.Act, $"/issues/{i.Id}", a.Text, $"#{i.Number}", a.DueOn);
        foreach (var a in await c.Db.List(c.Db.Query<Audit>().Where(a => a.LeadId == me && a.DoneAt == null))) if (a.PlannedOn <= c.Today.AddDays(30)) Add(TaskKind.Audit, $"/audits/{a.Id}", a.Title, $"#{a.Number}", a.PlannedOn);
        if (c.Manages)
        {
            foreach (var i in (await Instruments.List(c)).Where(i => i.Due != DueState.Fine)) Add(TaskKind.Calibrate, $"/instruments/{i.Id}", i.Name, i.Code, i.DueOn);
            foreach (var x in (await Instruments.Certificates(c)).Where(x => x.Due != DueState.Fine)) Add(TaskKind.Certificate, "/certificates", x.Name, x.Holder, x.ValidUntil);
        }
        return [.. tasks.OrderByDescending(t => t.Overdue).ThenBy(t => t.DueOn ?? c.Today).ThenBy(t => t.Kind)];
    }

    public static async Task<OverviewView> Get(Ctx c)
    {
        var issues = await c.Db.List(c.Db.Query<Issue>());
        var instruments = await Instruments.List(c);
        var documents = await c.Db.List(c.Db.Query<Document>().Where(d => d.ReviewOn != null));
        var effective = (await c.Db.List(c.Db.Query<DocumentVersion>().Where(v => v.Status == VersionStatus.Effective).Select(v => v.Id))).ToHashSet();
        var readings = (await c.Db.List(c.Db.Query<Reading>())).Where(r => effective.Contains(r.VersionId)).ToList();
        var audit = (await c.Db.List(c.Db.Query<Audit>().Where(a => a.DoneAt != null).OrderByDescending(a => a.DoneAt).Take(4))).Select(a => AuditRules.Score(a.Questions)).OfType<double>().ToList();
        var first = new DateOnly(c.Today.Year, c.Today.Month, 1).AddMonths(-11);
        var year = c.Now.AddDays(-365);
        var closed = issues.Where(i => i.ClosedAt > year).ToList();
        DateOnly Month(DateTimeOffset at) { var d = c.DayOf(at); return new(d.Year, d.Month, 1); }
        return new(c.Today, await Tasks(c), effective.Count, documents.Count(d => d.ReviewOn < c.Today), issues.Count(i => i.Status != IssueStatus.Closed), issues.Count(i => i.Status != IssueStatus.Closed && i.DueOn < c.Today),
            closed.Count == 0 ? null : closed.Average(i => (i.ClosedAt!.Value - i.At).TotalDays), instruments.Count(i => i.Due == DueState.Overdue && i.State == InstrumentState.InUse), readings.Count == 0 ? null : readings.Count(r => r.ReadAt is not null) / (double)readings.Count, audit.Count == 0 ? null : audit.Average(),
            [.. Enumerable.Range(0, 12).Select(i => first.AddMonths(i)).Select(m => new MonthCount(m, issues.Count(i => Month(i.At) == m), issues.Count(i => i.ClosedAt is { } at && Month(at) == m)))],
            [.. issues.Where(i => i.At > year && i.Cause.Length > 0).GroupBy(i => i.Cause.Trim(), StringComparer.OrdinalIgnoreCase).Select(g => new CauseCount(g.Key, g.Count(), g.Sum(i => i.Cost))).OrderByDescending(x => x.Issues).ThenByDescending(x => x.Cost).Take(6)],
            issues.Where(i => i.At > year).Sum(i => i.Cost));
    }
}

/// <summary>Puts approved documents into force on their day, for every company in turn.</summary>
public sealed partial class DayWatch(Runner run, IConfiguration config, ILogger<DayWatch> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, config.GetValue("Watch:EverySeconds", 300))));
        do await Round(stoppingToken); while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task Round(CancellationToken stop = default)
    {
        try
        {
            foreach (var company in await run.Platform(async (db, _) => await db.List(db.Query<Company>().Where(x => !x.Suspended).Select(x => x.Id))))
            {
                // One company's trouble must not keep the others waiting.
                try { while (!stop.IsCancellationRequested && await run.For(company, "Quality Desk", null, null, Documents.ReleaseNext)) { } }
                catch (Exception e) when (e is not OperationCanceledException) { Failed(log, company, e); }
            }
        }
        catch (Exception e) when (e is not OperationCanceledException) { Failed(log, Guid.Empty, e); }
    }

    [LoggerMessage(LogLevel.Error, "Releasing documents for company {Company} failed. Trying again.")]
    private static partial void Failed(ILogger log, Guid company, Exception error);
}
