using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record AuditRow(Guid Id, int Number, string Title, string Scope, Guid LeadId, string Lead, DateOnly PlannedOn, bool Overdue, DateTimeOffset? DoneAt, int Answered, int Questions, double? Score, int Findings);
public sealed record AuditDetail(AuditRow Audit, IReadOnlyList<Question> Questions, IReadOnlyDictionary<Guid, int> Issues, string Summary, bool CanAnswer);
public sealed record AuditInput(string Title, string? Scope, Guid LeadId, DateOnly PlannedOn, Guid? TemplateId);
public sealed record AnswerInput(int Index, Verdict Verdict, string? Evidence);
public sealed record FinishInput(string Summary);
public sealed record TemplateView(Guid Id, string Name, IReadOnlyList<Question> Questions);
public sealed record TemplateInput(string Name, IReadOnlyList<Question> Questions);

public static class Audits
{
    private static AuditRow Row(Ctx c, Audit a, Dictionary<Guid, User> people) => new(a.Id, a.Number, a.Title, a.Scope, a.LeadId, people[a.LeadId].Name, a.PlannedOn, a.DoneAt is null && a.PlannedOn < c.Today, a.DoneAt, a.Questions.Count(q => q.Verdict != Verdict.Open), a.Questions.Count, AuditRules.Score(a.Questions), a.Questions.Count(q => q.Verdict is Verdict.Minor or Verdict.Major));

    public static async Task<IReadOnlyList<AuditRow>> List(Ctx c)
    {
        var people = await Documents.People(c);
        return [.. (await c.Db.List(c.Db.Query<Audit>())).OrderBy(a => a.DoneAt is not null).ThenBy(a => a.DoneAt is null ? a.PlannedOn.DayNumber : -a.PlannedOn.DayNumber).Select(a => Row(c, a, people))];
    }

    public static async Task<AuditDetail> Get(Ctx c, Guid id)
    {
        var a = await c.Find<Audit>(id, "audit");
        var ids = a.Questions.Where(q => q.IssueId is not null).Select(q => q.IssueId!.Value).ToList();
        return new(Row(c, a, await Documents.People(c)), a.Questions, (await c.Db.List(c.Db.Query<Issue>().Where(i => ids.Contains(i.Id)))).ToDictionary(i => i.Id, i => i.Number), a.Summary, a.DoneAt is null && c.Role != Role.Auditor && (c.Manages || a.LeadId == c.UserId));
    }

    public static async Task<Guid> Save(Ctx c, Guid? id, AuditInput input)
    {
        await Issues.CheckPerson(c, input.LeadId);
        Audit a;
        if (id is { } known)
        {
            a = await c.Find<Audit>(known, "audit");
            if (a.DoneAt is not null) throw new RuleException("audit.closed");
        }
        else
        {
            var template = await c.Find<AuditTemplate>(input.TemplateId ?? Guid.Empty, "template");
            var last = await c.Db.First(c.Db.Query<Audit>().OrderByDescending(x => x.Number));
            a = c.Db.Add(new Audit { Number = (last?.Number ?? 0) + 1, Title = "", LeadId = input.LeadId, PlannedOn = input.PlannedOn, Questions = template.Questions });
        }
        (a.Title, a.Scope, a.LeadId, a.PlannedOn) = (Guard.Text(input.Title, 160, "audit.title"), Guard.Optional(input.Scope, 500, "text.long"), input.LeadId, input.PlannedOn);
        c.Note(id is null ? "audit.plan" : "audit.change", $"#{a.Number}", a.Title);
        return a.Id;
    }

    public static async Task<bool> Answer(Ctx c, Guid id, AnswerInput input)
    {
        var a = await Open(c, id);
        if (input.Index < 0 || input.Index >= a.Questions.Count) throw new RuleException("audit.question");
        var evidence = Guard.Optional(input.Evidence, 2000, "text.long");
        AuditRules.CheckAnswer(input.Verdict, evidence);
        a.Questions = [.. a.Questions.Select((q, i) => i == input.Index ? q with { Verdict = input.Verdict, Evidence = evidence } : q)];
        return true;
    }

    /// <summary>Closes the audit. Each finding becomes an issue of its own, so that it cannot be forgotten in a report.</summary>
    public static async Task<int> Finish(Ctx c, Guid id, FinishInput input)
    {
        var a = await Open(c, id);
        AuditRules.CheckDone(a.Questions);
        a.Summary = Guard.Text(input.Summary, 4000, "audit.summary");
        a.DoneAt = c.Now;
        var number = (await c.Db.First(c.Db.Query<Issue>().OrderByDescending(i => i.Number)))?.Number ?? 0;
        var done = new List<Question>();
        foreach (var q in a.Questions)
        {
            if (q.Verdict is not (Verdict.Minor or Verdict.Major)) { done.Add(q); continue; }
            var severity = q.Verdict == Verdict.Major ? Severity.Major : Severity.Minor;
            var issue = c.Db.Add(new Issue { Number = ++number, Title = q.Text.Length > 160 ? q.Text[..160] : q.Text, Description = q.Evidence, Source = IssueSource.Audit, Severity = severity, ReportedBy = c.By, At = c.Now, DueOn = IssueRules.Due(severity, c.Today) });
            c.Note("issue.report", $"#{issue.Number}", issue.Title);
            done.Add(q with { IssueId = issue.Id });
        }
        a.Questions = done;
        c.Note("audit.done", $"#{a.Number}", a.Title);
        return done.Count(q => q.IssueId is not null);
    }

    private static async Task<Audit> Open(Ctx c, Guid id)
    {
        var a = await c.Find<Audit>(id, "audit");
        if (!c.Manages && a.LeadId != c.UserId) throw new RuleException("forbidden");
        return a.DoneAt is null ? a : throw new RuleException("audit.closed");
    }

    public static async Task<IReadOnlyList<TemplateView>> Templates(Ctx c) => [.. (await c.Db.List(c.Db.Query<AuditTemplate>().OrderBy(t => t.Name))).Select(t => new TemplateView(t.Id, t.Name, t.Questions))];

    public static async Task<Guid> SaveTemplate(Ctx c, Guid? id, TemplateInput input)
    {
        List<Question> questions = [.. (input.Questions ?? []).Select(q => new Question(Guard.Text(q.Topic, 100, "audit.topic"), Guard.Text(q.Text, 300, "audit.text")))];
        if (questions.Count is 0 or > 200) throw new RuleException("audit.questions", 200);
        var t = id is { } known ? await c.Find<AuditTemplate>(known, "template") : c.Db.Add(new AuditTemplate { Name = "" });
        (t.Name, t.Questions) = (Guard.Text(input.Name, 100, "audit.name"), questions);
        c.Note(id is null ? "audit.templateAdd" : "audit.templateChange", t.Name);
        return t.Id;
    }
}
