using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record IssueRow(Guid Id, int Number, string Title, IssueSource Source, Severity Severity, IssueStatus Status, string Product, string Partner, string? Owner, Guid? OwnerId, DateOnly DueOn, bool Overdue, DateTimeOffset At, DateTimeOffset? ClosedAt, long Cost, int Reopened);
public sealed record ActionView(Guid Id, string Text, Guid OwnerId, string Owner, DateOnly DueOn, bool Overdue, DateTimeOffset? DoneAt, string Done);
public sealed record IssueDetail(IssueRow Issue, string Description, decimal Quantity, string ReportedBy, string Containment, Disposition Disposition, IReadOnlyList<string> Whys, string Cause, DateOnly? CheckOn, string Result, IReadOnlyList<ActionView> Actions, IReadOnlyList<FileView> Files, bool CanWork);
public sealed record IssueInput(string Title, string? Description, IssueSource Source, Severity Severity, string? Product, decimal Quantity, string? Partner, FileInput? Photo);
public sealed record IssueWork(string Title, string? Description, Severity Severity, string? Product, decimal Quantity, string? Partner, Guid? OwnerId, DateOnly DueOn, string? Containment, Disposition Disposition, IReadOnlyList<string>? Whys, string? Cause, DateOnly? CheckOn, long Cost);
public sealed record ActionInput(string Text, Guid OwnerId, DateOnly DueOn);
public sealed record DoneInput(string Text);
public sealed record CheckInput(bool Helped, string Result);

public static class Issues
{
    private static IssueRow Row(Ctx c, Issue i, Dictionary<Guid, User> people) => new(i.Id, i.Number, i.Title, i.Source, i.Severity, i.Status, i.Product, i.Partner, i.OwnerId is { } o ? people.GetValueOrDefault(o)?.Name : null, i.OwnerId, i.DueOn, i.Status != IssueStatus.Closed && i.DueOn < c.Today, i.At, i.ClosedAt, i.Cost, i.Reopened);

    public static async Task<IReadOnlyList<IssueRow>> List(Ctx c, bool closed)
    {
        var rows = c.Db.Query<Issue>();
        var people = await Documents.People(c);
        var list = await c.Db.List(closed ? rows.Where(i => i.Status == IssueStatus.Closed).OrderByDescending(i => i.ClosedAt).Take(300) : rows.Where(i => i.Status != IssueStatus.Closed));
        return [.. (closed ? list : [.. list.OrderByDescending(i => i.Severity).ThenBy(i => i.DueOn)]).Select(i => Row(c, i, people))];
    }

    public static async Task<IssueDetail> Get(Ctx c, Guid id)
    {
        var i = await c.Find<Issue>(id, "issue");
        var people = await Documents.People(c);
        var actions = await c.Db.List(c.Db.Query<IssueAction>().Where(a => a.IssueId == id).OrderBy(a => a.DueOn));
        return new(Row(c, i, people), i.Description, i.Quantity, i.ReportedBy, i.Containment, i.Disposition, i.Whys, i.Cause, i.CheckOn, i.Result,
            [.. actions.Select(a => new ActionView(a.Id, a.Text, a.OwnerId, people[a.OwnerId].Name, a.DueOn, a.DoneAt is null && a.DueOn < c.Today, a.DoneAt, a.Done))], await Files.Of(c, c.Db.Query<StoredFile>().Where(f => f.IssueId == id)), c.Role != Role.Auditor && (c.Manages || i.OwnerId == c.UserId));
    }

    public static async Task<Issue> Report(Ctx c, IssueInput input)
    {
        var last = await c.Db.First(c.Db.Query<Issue>().OrderByDescending(i => i.Number));
        var issue = c.Db.Add(new Issue
        {
            Number = (last?.Number ?? 0) + 1, Title = Guard.Text(input.Title, 160, "issue.title"), Description = Guard.Optional(input.Description, 4000, "text.long"), Source = input.Source, Severity = input.Severity,
            Product = Guard.Optional(input.Product, 120, "text.long"), Quantity = Amount(input.Quantity), Partner = Guard.Optional(input.Partner, 120, "text.long"), ReportedBy = c.By, At = c.Now, DueOn = IssueRules.Due(input.Severity, c.Today),
        });
        if (input.Photo is not null) Files.Store(c, input.Photo, issue: issue.Id);
        c.Note("issue.report", $"#{issue.Number}", issue.Title);
        return issue;
    }

    private static decimal Amount(decimal value) => value is < 0 or > 1_000_000_000 ? throw new RuleException("issue.quantity") : value;

    private static async Task<Issue> Mine(Ctx c, Guid id)
    {
        var i = await c.Find<Issue>(id, "issue");
        if (!c.Manages && i.OwnerId != c.UserId) throw new RuleException("forbidden");
        return i.Status == IssueStatus.Closed ? throw new RuleException("issue.closed") : i;
    }

    public static async Task<bool> Save(Ctx c, Guid id, IssueWork input)
    {
        var i = await Mine(c, id);
        if (input.OwnerId is { } owner) await CheckPerson(c, owner);
        // Giving an issue away is up to whoever runs quality.
        if (input.OwnerId != i.OwnerId && !c.Manages) throw new RuleException("forbidden");
        List<string> whys = [.. (input.Whys ?? []).Select(w => Guard.Optional(w, 500, "text.long")).Where(w => w.Length > 0)];
        if (whys.Count > 7) throw new RuleException("issue.whys", 7);
        (i.Title, i.Description, i.Severity, i.Product, i.Quantity) = (Guard.Text(input.Title, 160, "issue.title"), Guard.Optional(input.Description, 4000, "text.long"), input.Severity, Guard.Optional(input.Product, 120, "text.long"), Amount(input.Quantity));
        (i.Partner, i.OwnerId, i.DueOn, i.Containment, i.Disposition) = (Guard.Optional(input.Partner, 120, "text.long"), input.OwnerId, input.DueOn, Guard.Optional(input.Containment, 2000, "text.long"), input.Disposition);
        (i.Whys, i.Cause, i.CheckOn, i.Cost) = (whys, Guard.Optional(input.Cause, 500, "text.long"), input.CheckOn, Guard.Money(input.Cost));
        c.Note("issue.change", $"#{i.Number}");
        return true;
    }

    private static async Task<IssueFacts> Facts(Ctx c, Issue i)
    {
        var actions = await c.Db.List(c.Db.Query<IssueAction>().Where(a => a.IssueId == i.Id));
        return new(i.Containment, i.Whys, i.Cause, actions.Count, actions.Count(a => a.DoneAt is not null), i.CheckOn);
    }

    public static async Task<IssueStatus> Forward(Ctx c, Guid id)
    {
        var i = await Mine(c, id);
        if (i.OwnerId is null) throw new RuleException("issue.owner");
        if (i.Status == IssueStatus.Checking) throw new RuleException("issue.needsCheck");
        i.Status = IssueRules.Next(i.Status, await Facts(c, i), c.Today);
        c.Note("issue.forward", $"#{i.Number}", i.Status);
        return i.Status;
    }

    /// <summary>Closes it, or sends it back to the search for the cause. Never judged by whoever solved it.</summary>
    public static async Task<IssueStatus> Check(Ctx c, Guid id, CheckInput input)
    {
        var i = await Mine(c, id);
        if (i.Status != IssueStatus.Checking) throw new RuleException("issue.notChecking");
        if (i.OwnerId == c.UserId) throw new RuleException("issue.ownCheck");
        i.Result = Guard.Text(input.Result, 2000, "issue.result");
        if (input.Helped)
        {
            i.Status = IssueRules.Next(i.Status, await Facts(c, i), c.Today);
            i.ClosedAt = c.Now;
        }
        else (i.Status, i.CheckOn, i.Reopened, i.DueOn) = (IssueStatus.Contained, null, i.Reopened + 1, IssueRules.Due(i.Severity, c.Today));
        c.Note(input.Helped ? "issue.close" : "issue.back", $"#{i.Number}", i.Result.Length > 80 ? i.Result[..80] : i.Result);
        return i.Status;
    }

    public static async Task<Guid> AddAction(Ctx c, Guid id, ActionInput input)
    {
        var i = await Mine(c, id);
        if (i.Status == IssueStatus.Checking) throw new RuleException("issue.notNow");
        await CheckPerson(c, input.OwnerId);
        var a = c.Db.Add(new IssueAction { IssueId = i.Id, Text = Guard.Text(input.Text, 500, "issue.action"), OwnerId = input.OwnerId, DueOn = input.DueOn });
        c.Note("issue.action", $"#{i.Number}", a.Text.Length > 80 ? a.Text[..80] : a.Text);
        return a.Id;
    }

    public static async Task<bool> FinishAction(Ctx c, Guid id, DoneInput input)
    {
        var a = await c.Find<IssueAction>(id, "action");
        var i = await c.Find<Issue>(a.IssueId, "issue");
        if (!c.Manages && a.OwnerId != c.UserId && i.OwnerId != c.UserId) throw new RuleException("forbidden");
        if (a.DoneAt is not null || i.Status == IssueStatus.Closed) throw new RuleException("issue.closed");
        (a.DoneAt, a.Done) = (c.Now, Guard.Text(input.Text, 1000, "issue.done"));
        c.Note("issue.actionDone", $"#{i.Number}", a.Text.Length > 80 ? a.Text[..80] : a.Text);
        return true;
    }

    public static async Task<FileView> AddFile(Ctx c, Guid id, FileInput input)
    {
        var i = await Mine(c, id);
        var f = Files.Store(c, input, issue: i.Id);
        c.Note("file.add", $"#{i.Number}", f.Name);
        return new(f.Id, f.Name, f.Type, f.Size, f.At, f.By);
    }

    internal static async Task CheckPerson(Ctx c, Guid id)
    {
        if (await c.Db.First(c.Db.Query<User>().Where(u => u.Id == id)) is not { Active: true } p || p.Role == Role.Auditor) throw new RuleException("person.cannot");
    }
}
