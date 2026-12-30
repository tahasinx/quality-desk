using QualityDesk.Domain;
using Xunit;

namespace QualityDesk.Domain.Tests;

public class RuleTests
{
    private static readonly DateOnly Today = new(2027, 3, 10);
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private static string Broken(Action act) => Assert.Throws<RuleException>(act).Code;

    [Fact]
    public void A_version_in_force_is_never_edited()
    {
        DocumentRules.CheckStep(VersionStatus.Draft, VersionStatus.InReview);
        DocumentRules.CheckStep(VersionStatus.Rejected, VersionStatus.InReview);
        Assert.Equal("document.step", Broken(() => DocumentRules.CheckStep(VersionStatus.Draft, VersionStatus.Effective)));
        Assert.Equal("document.step", Broken(() => DocumentRules.CheckStep(VersionStatus.Replaced, VersionStatus.Effective)));
        Assert.Equal([true, false, true, false, false, false, false], Enum.GetValues<VersionStatus>().Select(s => s.CanEdit()));
    }

    [Fact]
    public void Somebody_else_has_to_approve()
    {
        DocumentRules.CheckApprovers(A, [A, B]);
        Assert.Equal("document.ownApproval", Broken(() => DocumentRules.CheckApprovers(A, [A])));
        Assert.Equal("document.approvers", Broken(() => DocumentRules.CheckApprovers(A, [])));
        Assert.Equal("document.approvers", Broken(() => DocumentRules.CheckApprovers(A, [B, B])));
        Assert.Equal((2, 0), DocumentRules.Next(1, 3, false));
        Assert.Equal((1, 4), DocumentRules.Next(1, 3, true));
    }

    [Fact]
    public void An_issue_cannot_skip_a_step()
    {
        var facts = new IssueFacts("", [], "", 0, 0, null);
        Assert.Equal("issue.containment", Broken(() => IssueRules.Next(IssueStatus.Open, facts, Today)));
        facts = facts with { Containment = "Lot blocked" };
        Assert.Equal(IssueStatus.Contained, IssueRules.Next(IssueStatus.Open, facts, Today));
        Assert.Equal("issue.cause", Broken(() => IssueRules.Next(IssueStatus.Contained, facts with { Whys = ["Only one"], Cause = "x" }, Today)));
        facts = facts with { Whys = ["Blade worn", "Nobody checks it"], Cause = "No check of the blade" };
        Assert.Equal(IssueStatus.Analysed, IssueRules.Next(IssueStatus.Contained, facts, Today));
        Assert.Equal("issue.noActions", Broken(() => IssueRules.Next(IssueStatus.Analysed, facts, Today)));
        Assert.Equal("issue.actionsOpen", Broken(() => IssueRules.Next(IssueStatus.Acting, facts with { Actions = 2, ActionsDone = 1 }, Today)));
        Assert.Equal("issue.checkDate", Broken(() => IssueRules.Next(IssueStatus.Acting, facts with { Actions = 1, ActionsDone = 1, CheckOn = Today }, Today)));
        Assert.Equal("issue.tooEarly", Broken(() => IssueRules.Next(IssueStatus.Checking, facts with { CheckOn = Today.AddDays(1) }, Today)));
        Assert.Equal(IssueStatus.Closed, IssueRules.Next(IssueStatus.Checking, facts with { CheckOn = Today }, Today));
        Assert.Equal("issue.closed", Broken(() => IssueRules.Next(IssueStatus.Closed, facts, Today)));
    }

    [Fact]
    public void Serious_issues_get_less_time() => Assert.True(IssueRules.Due(Severity.Critical, Today) < IssueRules.Due(Severity.Major, Today) && IssueRules.Due(Severity.Major, Today) < IssueRules.Due(Severity.Minor, Today));

    [Fact]
    public void An_audit_needs_answers_with_evidence()
    {
        Assert.Equal("audit.evidence", Broken(() => AuditRules.CheckAnswer(Verdict.Fine, " ")));
        AuditRules.CheckAnswer(Verdict.NotApplicable, "");
        Question[] asked = [new("a", "1", Verdict.Fine), new("a", "2", Verdict.Observation), new("a", "3", Verdict.Minor), new("a", "4", Verdict.Major), new("a", "5", Verdict.NotApplicable)];
        Assert.Equal(0.625, AuditRules.Score(asked)!.Value);
        AuditRules.CheckDone(asked);
        Assert.Equal("audit.open", Broken(() => AuditRules.CheckDone([.. asked, new("b", "6")])));
        Assert.Null(AuditRules.Score([new("b", "6")]));
    }

    [Theory]
    [InlineData(10.02, true)]
    [InlineData(9.98, true)]
    [InlineData(10.021, false)]
    public void The_tolerance_itself_still_passes(double reading, bool passes) => Assert.Equal(passes, InstrumentRules.Passes([new(10, (decimal)reading), new(25, 25)], 0.02m));

    [Fact]
    public void Due_dates()
    {
        Assert.Equal(DueState.Overdue, InstrumentRules.Due(Today.AddDays(-1), Today));
        Assert.Equal(DueState.Soon, InstrumentRules.Due(Today, Today));
        Assert.Equal(DueState.Fine, InstrumentRules.Due(Today.AddDays(31), Today));
        Assert.Equal(DueState.Fine, InstrumentRules.Due(null, Today));
    }

    [Fact]
    public void Every_change_breaks_the_chain()
    {
        var at = new DateTimeOffset(2027, 3, 10, 8, 0, 0, TimeSpan.Zero);
        var first = Chain.Next(Chain.Start, 1, at, "Mira", "document.add", "SOP-1", ["x"]);
        Assert.Equal(first, Chain.Next(Chain.Start, 1, at, "Mira", "document.add", "SOP-1", ["x"]));
        string[] others = [Chain.Next(first, 1, at, "Mira", "document.add", "SOP-1", ["x"]), Chain.Next(Chain.Start, 2, at, "Mira", "document.add", "SOP-1", ["x"]), Chain.Next(Chain.Start, 1, at.AddSeconds(1), "Mira", "document.add", "SOP-1", ["x"]), Chain.Next(Chain.Start, 1, at, "Mir", "adocument.add", "SOP-1", ["x"]), Chain.Next(Chain.Start, 1, at, "Mira", "document.add", "SOP-1", ["x", ""])];
        Assert.True(others.All(o => o != first) && others.Distinct().Count() == others.Length);
    }

    [Fact]
    public void A_trial_opens_everything_and_afterwards_the_plan_counts()
    {
        Assert.Equal(PlanName.Business, Plans.For(PlanName.Free, Today, Today).Name);
        Assert.Equal(PlanName.Free, Plans.For(PlanName.Free, Today.AddDays(-1), Today).Name);
        Assert.Equal("plan.documentsLimit", Broken(() => Plans.CheckRoom(20, 20, "documents")));
    }
}
