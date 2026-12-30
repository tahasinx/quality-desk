using System.Text.Json.Nodes;
using QualityDesk.Api.Data;
using Xunit;

namespace QualityDesk.Api.Tests;

public class DeskTests
{
    private static async Task<string> Me(HttpClient web) => (await web.Get("/api/auth/me")).Text("id");
    private static async Task<Dictionary<string, string>> People(HttpClient web) => (await web.Get("/api/people")).AsArray().ToDictionary(p => p!.Text("name"), p => p!.Text("id"));

    [Fact]
    public async Task A_document_goes_from_draft_to_read_and_understood()
    {
        await using var app = await Factory.Open();
        using var member = await app.As("member");
        using var quality = await app.As("quality");
        using var stores = await app.As("stores");
        var people = await People(quality);
        var (me, boss) = (await Me(member), await Me(quality));
        var id = (await member.Post("/api/documents", new { code = "sop-30", title = "Cleaning the die", ownerId = me, reviewMonths = 12, readers = new[] { people["Imran Kabir"] } })).Body!.GetValue<string>();
        async Task<JsonNode> Detail(HttpClient web) => await web.Get($"/api/documents/{id}");
        var version = (await Detail(member))["versions"]![0]!.Text("id");
        // Nobody else sees an unfinished document.
        Assert.Equal(404, await stores.Status($"/api/documents/{id}"));
        Assert.Equal("document.empty", (await member.Post($"/api/versions/{version}/submit", new { approvers = new[] { boss } })).Body.Code());
        Assert.Equal(200, (await member.Put($"/api/versions/{version}", new { body = "Use the brass brush only." })).Status);
        Assert.Equal("document.ownApproval", (await member.Post($"/api/versions/{version}/submit", new { approvers = new[] { me } })).Body.Code());
        Assert.Equal(200, (await member.Post($"/api/versions/{version}/submit", new { approvers = new[] { boss } })).Status);
        Assert.Equal("document.locked", (await member.Put($"/api/versions/{version}", new { body = "Changed behind your back" })).Body.Code());
        Assert.Equal("forbidden", (await member.Post($"/api/versions/{version}/decide", new { approve = true, password = DemoData.Password })).Body.Code());
        Assert.True((await quality.Get("/api/overview"))["tasks"]!.AsArray().Any(t => t!.Text("kind") == "approve" && t!.Text("subject") == "Cleaning the die"));

        // A signature takes the password, and a refusal takes a reason.
        Assert.Equal("user.currentPassword", (await quality.Post($"/api/versions/{version}/decide", new { approve = true, password = "wrong" })).Body.Code());
        Assert.Equal("document.why", (await quality.Post($"/api/versions/{version}/decide", new { approve = false, password = DemoData.Password })).Body.Code());
        Assert.Equal(200, (await quality.Post($"/api/versions/{version}/decide", new { approve = false, comment = "Which brush?", password = DemoData.Password })).Status);
        await member.Put($"/api/versions/{version}", new { body = "Use the brass brush from the blue box only." });
        await member.Post($"/api/versions/{version}/submit", new { approvers = new[] { boss } });
        Assert.Equal("effective", (await quality.Post($"/api/versions/{version}/decide", new { approve = true, password = DemoData.Password })).Body!.GetValue<string>());

        var seen = await Detail(stores);
        Assert.True(seen["document"]!["toRead"]!.GetValue<bool>());
        Assert.Equal(64, seen["versions"]![0]!["approvals"]![0]!.Text("seal").Length);
        Assert.Equal("document.notReader", (await quality.Post($"/api/versions/{version}/read")).Body.Code());
        Assert.Equal(200, (await stores.Post($"/api/versions/{version}/read")).Status);
        Assert.Equal(false, (await Detail(stores))["document"]!["toRead"]!.GetValue<bool>());
        Assert.Equal(1, (await Detail(quality))["versions"]![0]!.Int("read"));

        // The next version waits for its day, then takes over.
        var next = (await member.Post($"/api/documents/{id}/versions", new { correction = false })).Body!.GetValue<string>();
        Assert.Equal("document.oneAtATime", (await member.Post($"/api/documents/{id}/versions", new { correction = true })).Body.Code());
        Assert.Equal("document.changes", (await member.Post($"/api/versions/{next}/submit", new { approvers = new[] { boss } })).Body.Code());
        await member.Put($"/api/versions/{next}", new { body = "Use the copper brush.", changes = "Brass scratches the new die.", effectiveOn = "2027-03-15" });
        await member.Post($"/api/versions/{next}/submit", new { approvers = new[] { boss } });
        Assert.Equal("approved", (await quality.Post($"/api/versions/{next}/decide", new { approve = true, password = DemoData.Password })).Body!.GetValue<string>());
        await app.Watch();
        Assert.Equal("1.0", (await Detail(stores))["document"]!.Text("version"));
        app.Clock.Now = app.Clock.Now.AddDays(5);
        await app.Watch();
        Assert.Equal("2.0", (await Detail(stores))["document"]!.Text("version"));
        // People see the version in force. The one before stays for those who have to answer for it.
        Assert.Equal(1, (await Detail(stores))["versions"]!.AsArray().Count);
        Assert.Equal(["effective", "replaced"], (await Detail(quality))["versions"]!.AsArray().Select(v => v!.Text("status")));
        Assert.True((await Detail(stores))["document"]!["toRead"]!.GetValue<bool>());
    }

    [Fact]
    public async Task An_issue_is_closed_only_when_somebody_else_saw_that_it_helped()
    {
        await using var app = await Factory.Open();
        using var member = await app.As("member");
        using var quality = await app.As("quality");
        using var owner = await app.As("owner");
        var me = await Me(member);
        var id = (await member.Post("/api/issues", new { title = "Bags stick together", source = "internal", severity = "major", quantity = 200, product = "Bread bags" })).Body!.GetValue<string>();
        async Task<JsonNode> Detail() => await member.Get($"/api/issues/{id}");
        Assert.Equal("2027-04-09", (await Detail())["issue"]!.Text("dueOn"));
        object Work(object? more = null, string? person = null) { var n = System.Text.Json.JsonSerializer.SerializeToNode(new { title = "Bags stick together", severity = "major", quantity = 200, ownerId = person ?? me, dueOn = "2027-04-09", disposition = "scrap", cost = 5000 })!.AsObject(); if (more is not null) foreach (var (k, v) in System.Text.Json.JsonSerializer.SerializeToNode(more)!.AsObject()) n[k] = v?.DeepClone(); return n; }
        Assert.Equal("forbidden", (await member.Put($"/api/issues/{id}", Work())).Body.Code());
        Assert.Equal("issue.owner", (await quality.Post($"/api/issues/{id}/forward")).Body.Code());
        Assert.Equal(200, (await quality.Put($"/api/issues/{id}", Work())).Status);
        Assert.Equal("issue.containment", (await member.Post($"/api/issues/{id}/forward")).Body.Code());
        await member.Put($"/api/issues/{id}", Work(new { containment = "Blocked" }));
        Assert.Equal("contained", (await member.Post($"/api/issues/{id}/forward")).Body!.GetValue<string>());
        Assert.Equal("issue.cause", (await member.Post($"/api/issues/{id}/forward")).Body.Code());
        var found = new { containment = "Blocked", whys = new[] { "Too warm", "Cooling off" }, cause = "Cooling is switched by hand", checkOn = "2027-03-20" };
        await member.Put($"/api/issues/{id}", Work(found));
        Assert.Equal("analysed", (await member.Post($"/api/issues/{id}/forward")).Body!.GetValue<string>());
        Assert.Equal("issue.noActions", (await member.Post($"/api/issues/{id}/forward")).Body.Code());
        var action = (await member.Post($"/api/issues/{id}/actions", new { text = "Cooling starts with the machine", ownerId = me, dueOn = "2027-03-12" })).Body!.GetValue<string>();
        Assert.Equal("acting", (await member.Post($"/api/issues/{id}/forward")).Body!.GetValue<string>());
        Assert.Equal("issue.actionsOpen", (await member.Post($"/api/issues/{id}/forward")).Body.Code());
        Assert.Equal(200, (await member.Post($"/api/actions/{action}/done", new { text = "Relay added" })).Status);
        Assert.Equal("checking", (await member.Post($"/api/issues/{id}/forward")).Body!.GetValue<string>());

        Assert.Equal(403, (await member.Post($"/api/issues/{id}/check", new { helped = true, result = "Fine" })).Status);
        Assert.Equal("issue.tooEarly", (await quality.Post($"/api/issues/{id}/check", new { helped = true, result = "Fine" })).Body.Code());
        app.Clock.Now = app.Clock.Now.AddDays(12);
        // It did not help: back to the search for the cause, and it counts.
        Assert.Equal("contained", (await quality.Post($"/api/issues/{id}/check", new { helped = false, result = "Twice more this week" })).Body!.GetValue<string>());
        Assert.Equal(1, (await Detail())["issue"]!.Int("reopened"));
        await quality.Put($"/api/issues/{id}", Work(new { containment = "Blocked", whys = new[] { "a", "b" }, cause = "c", checkOn = "2027-04-01" }, await Me(quality)));
        for (var i = 0; i < 3; i++) Assert.Equal(200, (await quality.Post($"/api/issues/{id}/forward")).Status);
        app.Clock.Now = app.Clock.Now.AddDays(12);
        Assert.Equal("issue.ownCheck", (await quality.Post($"/api/issues/{id}/check", new { helped = true, result = "Fine" })).Body.Code());
        Assert.Equal("closed", (await owner.Post($"/api/issues/{id}/check", new { helped = true, result = "None in three weeks" })).Body!.GetValue<string>());
        Assert.Equal("issue.closed", (await quality.Post($"/api/issues/{id}/forward")).Body.Code());
    }

    [Fact]
    public async Task Findings_of_an_audit_become_issues()
    {
        await using var app = await Factory.Open();
        using var quality = await app.As("quality");
        using var member = await app.As("member");
        var template = (await quality.Get("/api/templates")).With("name", "Supplier visit").Text("id");
        var lead = await Me(member);
        var id = (await quality.Post("/api/audits", new { title = "Stores", leadId = lead, plannedOn = "2027-03-12", templateId = template })).Body!.GetValue<string>();
        Assert.Equal("audit.evidence", (await member.Post($"/api/audits/{id}/answers", new { index = 0, verdict = "fine" })).Body.Code());
        string[] verdicts = ["fine", "major", "minor", "notApplicable", "fine"];
        for (var i = 0; i < 5; i++) Assert.Equal(200, (await member.Post($"/api/audits/{id}/answers", new { index = i, verdict = verdicts[i], evidence = verdicts[i] == "notApplicable" ? "" : $"Seen {i}" })).Status);
        await member.Post($"/api/audits/{id}/answers", new { index = 0, verdict = "open" });
        Assert.Equal("audit.open", (await member.Post($"/api/audits/{id}/finish", new { summary = "Good" })).Body.Code());
        await member.Post($"/api/audits/{id}/answers", new { index = 0, verdict = "fine", evidence = "Seen" });
        Assert.Equal(2, (await member.Post($"/api/audits/{id}/finish", new { summary = "Good people, wet pallets" })).Body!.GetValue<int>());
        var detail = await quality.Get($"/api/audits/{id}");
        Assert.Equal(0.625, detail["audit"]!["score"]!.GetValue<double>());
        Assert.Equal([14, 15], detail["issues"]!.AsObject().Select(x => x.Value!.GetValue<int>()).Order());
        Assert.Equal("audit.closed", (await quality.Post($"/api/audits/{id}/answers", new { index = 0, verdict = "open" })).Body.Code());
        // Changing the template later leaves finished audits as they were.
        await quality.Put($"/api/templates/{template}", new { name = "Supplier visit", questions = new[] { new { topic = "New", text = "Only one?" } } });
        Assert.Equal(5, (await quality.Get($"/api/audits/{id}"))["questions"]!.AsArray().Count);
    }

    [Fact]
    public async Task A_failed_calibration_blocks_the_instrument_and_asks_what_it_measured()
    {
        await using var app = await Factory.Open();
        using var quality = await app.As("quality");
        var id = (await quality.Get("/api/instruments")).With("code", "MIC-01").Text("id");
        object Points(double second) => new { on = "2027-03-09", by = "Lab", points = new[] { new { reference = 5.0, reading = 5.001 }, new { reference = 25.0, reading = second } } };
        Assert.Equal(false, (await quality.Post($"/api/instruments/{id}/calibrations", Points(25.005))).Body!.GetValue<bool>());
        var detail = await quality.Get($"/api/instruments/{id}");
        Assert.Equal("blocked", detail["instrument"]!.Text("state"));
        var issue = await quality.Get($"/api/issues/{detail["calibrations"]![0]!.Text("issueId")}");
        Assert.Equal("calibration", issue["issue"]!.Text("source"));
        Assert.True(issue.Text("description").EndsWith("2027-03-09", StringComparison.Ordinal));
        Assert.Equal(true, (await quality.Post($"/api/instruments/{id}/calibrations", Points(25.003))).Body!.GetValue<bool>());
        detail = await quality.Get($"/api/instruments/{id}");
        Assert.Equal("inUse", detail["instrument"]!.Text("state"));
        Assert.Equal("2028-03-09", detail["instrument"]!.Text("dueOn"));
        Assert.Equal("instrument.older", (await quality.Post($"/api/instruments/{id}/calibrations", new { on = "2026-01-01", by = "Lab", points = new[] { new { reference = 1, reading = 1 } } })).Body.Code());
    }

    [Fact]
    public async Task Files_of_a_signed_version_cannot_be_touched()
    {
        await using var app = await Factory.Open();
        using var member = await app.As("member");
        using var quality = await app.As("quality");
        using var stores = await app.As("stores");
        var film = (await member.Get("/api/documents")).With("code", "SOP-07").Text("id");
        var draft = (await member.Get($"/api/documents/{film}"))["versions"]!.With("status", "draft").Text("id");
        object Pdf(string name) => new { name, data = Convert.ToBase64String([.. "%PDF-1.7"u8, .. new byte[50]]) };
        var one = (await member.Post($"/api/versions/{draft}/files", Pdf("a.pdf"))).Body!.Text("id");
        var two = (await member.Post($"/api/versions/{draft}/files", Pdf("b.pdf"))).Body!.Text("id");
        Assert.Equal(404, await stores.Status($"/api/files/{one}"));
        Assert.Equal(200, (await member.Delete($"/api/files/{one}")).Status);
        await member.Post($"/api/versions/{draft}/submit", new { approvers = new[] { await Me(quality) } });
        Assert.Equal("file.kept", (await member.Delete($"/api/files/{two}")).Body.Code());
        Assert.Equal("file.type", (await member.Post("/api/issues", new { title = "x", source = "internal", severity = "minor", quantity = 0, photo = new { name = "x.png", data = Convert.ToBase64String("<svg onload=alert(1)>"u8.ToArray()) } })).Body.Code());
    }

    [Fact]
    public async Task The_overview_adds_up()
    {
        await using var app = await Factory.Open();
        using var quality = await app.As("quality");
        var o = await quality.Get("/api/overview");
        var open = (await quality.Get("/api/issues")).AsArray();
        Assert.Equal(open.Count, o.Int("openIssues"));
        Assert.Equal(open.Count(i => i!["overdue"]!.GetValue<bool>()), o.Int("overdueIssues"));
        Assert.Equal(13, o["months"]!.AsArray().Sum(m => m!.Int("opened")));
        Assert.Equal("No check between orders", o["causes"]![0]!.Text("cause"));
        var kinds = o["tasks"]!.AsArray().Select(t => t!.Text("kind")).ToHashSet();
        foreach (var kind in new[] { "approve", "solve", "check", "audit", "review", "calibrate", "certificate" }) Assert.True(kinds.Contains(kind));
        Assert.Equal(1, o.Int("instrumentsOverdue"));
        Assert.Equal(1, o.Int("documentsOverdue"));
    }
}
