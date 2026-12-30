using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using QualityDesk.Api.Data;
using QualityDesk.Domain;
using Xunit;

namespace QualityDesk.Api.Tests;

public class CompanyTests
{
    private static object SignUp(string email) => new { company = "Test Works", name = "Nora", email, password = "long enough 1", currency = "EUR", timeZone = "Europe/Tallinn" };
    private static object Doc(string code, string owner, params string[] readers) => new { code, title = "A document", ownerId = owner, reviewMonths = 12, readers };

    [Fact]
    public async Task One_company_never_sees_or_touches_another()
    {
        await using var app = await Factory.Open();
        using var here = await app.As("owner");
        using var other = await app.As("owner", "lahti");
        async Task<string> First(string url) => (await here.Get(url)).AsArray()[0]!.Text("id");
        var (document, issue, audit, instrument, certificate, user) = (await First("/api/documents"), await First("/api/issues"), await First("/api/audits"), await First("/api/instruments"), await First("/api/certificates"), await First("/api/people"));
        var version = (await here.Get($"/api/documents/{document}"))["versions"]![0]!.Text("id");

        Assert.Equal(1, (await other.Get("/api/documents")).AsArray().Count);
        Assert.Equal(1, (await other.Get("/api/issues")).AsArray().Count);
        foreach (var url in new[] { "/api/audits", "/api/instruments", "/api/certificates", "/api/templates" }) Assert.Equal(0, (await other.Get(url)).AsArray().Count);
        foreach (var url in new[] { $"/api/documents/{document}", $"/api/issues/{issue}", $"/api/audits/{audit}", $"/api/instruments/{instrument}" }) Assert.Equal(404, await other.Status(url));
        Assert.Equal(404, (await other.Put($"/api/versions/{version}", new { body = "x" })).Status);
        Assert.Equal(404, (await other.Post($"/api/issues/{issue}/actions", new { text = "x", ownerId = user, dueOn = "2027-04-01" })).Status);
        Assert.Equal(404, (await other.Post($"/api/instruments/{instrument}/calibrations", new { on = "2027-03-01", by = "x", points = Array.Empty<object>() })).Status);
        Assert.Equal(404, (await other.Put($"/api/certificates/{certificate}", new { name = "x", holder = "x", validUntil = "2028-01-01" })).Status);
        // An id from another company is worth nothing as an owner, a reader or an approver either.
        var me = (await other.Get("/api/auth/me")).Text("id");
        Assert.Equal("document.owner", (await other.Post("/api/documents", Doc("a", user))).Body.Code());
        Assert.Equal(404, (await other.Post("/api/documents", Doc("a", me, user))).Status);
        var own = (await other.Get("/api/documents"))[0]!.Text("id");
        var draft = (await other.Get($"/api/documents/{own}"))["versions"]![0]!.Text("id");
        Assert.Equal("document.approver", (await other.Post($"/api/versions/{draft}/submit", new { approvers = new[] { user } })).Body.Code());
        Assert.Equal(200, (await other.Post("/api/documents", Doc("qp-01", me))).Status);
    }

    [Fact]
    public async Task A_trial_ends_and_the_plan_limits_growth()
    {
        await using var app = await Factory.Open();
        using var web = app.Visitor();
        var me = (await web.Post("/api/signup", SignUp("n@works.test"))).Body!.Text("id");
        Assert.Equal("user.emailTaken", (await web.Post("/api/signup", SignUp("N@works.test"))).Body.Code());
        for (var i = 0; i < 21; i++) Assert.Equal(200, (await web.Post("/api/documents", Doc($"D-{i}", me))).Status);
        app.Clock.Now = app.Clock.Now.AddDays(15);
        Assert.Equal("plan.documentsLimit", (await web.Post("/api/documents", Doc("D-99", me))).Body.Code());
        Assert.Equal(21, (await web.Get("/api/documents")).AsArray().Count);
        Assert.Equal("plan.api", (await web.Post("/api/keys", new { name = "x" })).Body.Code());
        await web.Post("/api/plan", new { plan = "team" });
        using var staff = await app.As("service", "qualitydesk");
        var row = (await staff.Get("/api/platform/companies"))[0]!;
        Assert.Equal("team", row.Text("askedFor"));
        await staff.Put($"/api/platform/companies/{row.Text("id")}", new { plan = "team", trialEndsOn = (string?)null, suspended = false });
        Assert.Equal(200, (await web.Post("/api/documents", Doc("D-99", me))).Status);
        foreach (var url in new[] { "/api/documents", "/api/record", "/api/users" }) Assert.Equal(403, await staff.Status(url));
        await staff.Put($"/api/platform/companies/{row.Text("id")}", new { plan = "team", trialEndsOn = (string?)null, suspended = true });
        Assert.Equal(401, await web.Status("/api/documents"));
    }

    [Fact]
    public async Task An_invited_auditor_reads_everything_and_changes_nothing()
    {
        await using var app = await Factory.Open();
        using var owner = await app.As("owner");
        var secret = (await owner.Post("/api/invites", new { email = "new@audit.test", role = "auditor" })).Body!.Text("secret");
        using var web = app.Visitor();
        Assert.Equal(200, (await web.Post($"/api/invites/{secret}", new { name = "Ann", password = "long enough 1" })).Status);
        Assert.Equal(404, (await web.Post($"/api/invites/{secret}", new { name = "Ann", password = "long enough 1" })).Status);
        // Drafts, old versions and the whole record are open to an auditor.
        Assert.Equal(6, (await web.Get("/api/documents")).AsArray().Count);
        Assert.True((await web.Get("/api/record"))["rows"]!.AsArray().Count == 50);
        var issue = (await web.Get("/api/issues"))[0]!.Text("id");
        (string, object)[] tries = [("/api/issues", new { title = "x" }), ($"/api/issues/{issue}/forward", new { }), ("/api/documents", Doc("x", issue)), ("/api/instruments", new { }), ("/api/audits", new { })];
        foreach (var (url, body) in tries) Assert.Equal(403, (await web.Post(url, body)).Status);
        Assert.Equal(403, await web.Status("/api/users"));
        Assert.Equal(0, (await web.Get("/api/overview"))["tasks"]!.AsArray().Count);
    }

    [Fact]
    public async Task A_key_reports_issues_into_one_company()
    {
        await using var app = await Factory.Open();
        using var owner = await app.As("owner");
        using var camera = app.Visitor();
        camera.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await owner.Post("/api/keys", new { name = "Camera line 3" })).Body!.Text("secret"));
        Assert.Equal(5, (await camera.Get("/api/v1/documents")).AsArray().Count);
        var number = (await camera.Post("/api/v1/issues", new { title = "12 scratched plates in an hour", product = "Plate", quantity = 12, severity = "major" })).Body!.GetValue<int>();
        Assert.Equal(14, number);
        var issue = (await owner.Get("/api/issues")).With("number", "14");
        Assert.Equal("Camera line 3", (await owner.Get($"/api/issues/{issue.Text("id")}")).Text("reportedBy"));
        Assert.Equal(401, await camera.Status("/api/issues"));
    }

    [Fact]
    public async Task The_record_notices_when_somebody_tampers_with_it()
    {
        await using var app = await Factory.Open();
        using var owner = await app.As("owner");
        async Task<JsonNode> Check() => await owner.Get("/api/record/check");
        var before = await Check();
        Assert.True(before["whole"]!.GetValue<bool>());
        await owner.Post("/api/issues", new { title = "New", source = "internal", severity = "minor", quantity = 0 });
        var after = await Check();
        Assert.True(after["whole"]!.GetValue<bool>() && after["lines"]!.GetValue<long>() == before["lines"]!.GetValue<long>() + 1 && after.Text("hash") != before.Text("hash"));

        // Many people at once still leave one unbroken chain.
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => owner.Post("/api/issues", new { title = $"At once {i}", source = "internal", severity = "minor", quantity = 0 })));
        Assert.True((await Check())["whole"]!.GetValue<bool>());

        // Straight at the storage, past every rule of the app.
        var company = await app.Run.Platform(async (db, _) => (await db.First(db.Query<Company>().Where(c => c.Name == "Meghna Packaging")))!);
        Assert.Equal(false, Chain.Start == company.RecordHash);
        await app.Run.Platform(async (db, _) => { (await db.First(db.Query<Company>().Where(c => c.Id == company.Id)))!.RecordNumber--; return 0; });
        var broken = await Check();
        Assert.Equal(false, broken["whole"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Requests_from_other_websites_and_endless_guessing_are_refused()
    {
        await using var app = await Factory.Open("--Limits:Strict=5");
        using var web = app.Visitor();
        using var form = new FormUrlEncodedContent([new("a", "b")]);
        Assert.Equal(415, (int)(await web.PostAsync("/api/auth/logout", form)).StatusCode);
        for (var i = 0; i < 5; i++) Assert.Equal("login.wrong", (await web.Post("/api/auth/login", new { email = "owner@meghna.demo", password = "guess" })).Body.Code());
        Assert.Equal(429, (await web.Post("/api/auth/login", new { email = "owner@meghna.demo", password = DemoData.Password })).Status);
    }
}
