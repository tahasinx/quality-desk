using System.Security.Claims;
using QualityDesk.Api.Data;
using QualityDesk.Api.Services;
using QualityDesk.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace QualityDesk.Api.Web;

public sealed record LoginInput(string Email, string Password);
public sealed record Me(Guid Id, string Name, string Email, Role Role, CompanySettings? Company, bool Trial);
public sealed record Status(bool Demo, IReadOnlyList<string> Currencies);
public sealed record PlanInput(PlanName Plan);

// What the public API gives out. Its own types, so that a change to a page never breaks somebody's integration.
public sealed record ApiDocument(string Code, string Title, string Category, string Version, DateOnly? EffectiveOn);
public sealed record ApiIssue(int Number, string Title, string Source, string Severity, string Status, string Product, DateOnly DueOn, DateTimeOffset ReportedAt, DateTimeOffset? ClosedAt);
public sealed record ApiReport(string Title, string? Description, string? Product, decimal Quantity, Severity Severity = Severity.Minor, FileInput? Photo = null);

public static class Endpoints
{
    public static void MapDesk(this WebApplication app)
    {
        var open = app.MapGroup("/api");
        open.MapGet("/status", (DemoMode demo) => new Status(demo.On, Companies.Currencies));
        open.MapPost("/signup", async (SignUpInput input, Companies s, Runner run, HttpContext http) => { var user = await s.SignUp(input); await SignedIn.In(http, user); return await Self(run, user); }).RequireRateLimiting("strict");
        open.MapPost("/auth/login", async (LoginInput input, Runner run, HttpContext http) =>
        {
            var email = (input.Email ?? "").Trim().ToLowerInvariant();
            var user = await run.Platform(async (db, _) => await db.First(db.Query<User>().Where(u => u.Email == email && u.Active)));
            if (!Passwords.Verify(user, input.Password ?? "")) throw new RuleException("login.wrong");
            var self = await Self(run, user!);
            await SignedIn.In(http, user!);
            return self;
        }).RequireRateLimiting("strict");
        open.MapPost("/auth/logout", async (HttpContext http) => { await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme); return Results.NoContent(); });
        // Asked on every page load, so "nobody" is an answer here and not an error.
        open.MapGet("/auth/me", async (ClaimsPrincipal who, Runner run) => Guid.TryParse(who.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && await run.Platform(async (db, _) => await db.First(db.Query<User>().Where(u => u.Id == id))) is { } user ? await Self(run, user) : null);
        open.MapGet("/invites/{secret}", (string secret, Companies s) => s.InviteFor(secret)).RequireRateLimiting("open");
        open.MapPost("/invites/{secret}", async (string secret, AcceptInvite input, Companies s, Runner run, HttpContext http) => { var user = await s.Accept(secret, input); await SignedIn.In(http, user); return await Self(run, user); }).RequireRateLimiting("strict");

        var look = app.MapGroup("/api").RequireAuthorization(Can.Look);
        look.MapPost("/auth/password", async (PasswordInput input, ClaimsPrincipal who, Companies s, Runner run, HttpContext http) => { await SignedIn.In(http, await run.For(who, c => s.ChangePassword(c, input))); return Results.NoContent(); }).RequireRateLimiting("strict");
        look.MapGet("/files/{id:guid}", async (Guid id, ClaimsPrincipal who, Runner run) => { var (file, bytes) = await run.For(who, c => Files.Read(c, id)); return Results.File(bytes, file.Type, file.Type == "application/pdf" ? file.Name : null); });
        look.MapGet("/overview", (ClaimsPrincipal who, Runner run) => run.For(who, Overview.Get));
        look.MapGet("/people", (ClaimsPrincipal who, Runner run) => run.For(who, Companies.People));
        look.MapGet("/documents", (ClaimsPrincipal who, Runner run) => run.For(who, Documents.List));
        look.MapGet("/documents/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Get(c, id)));
        look.MapGet("/issues", (ClaimsPrincipal who, Runner run, bool closed = false) => run.For(who, c => Issues.List(c, closed)));
        look.MapGet("/issues/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.Get(c, id)));
        look.MapGet("/audits", (ClaimsPrincipal who, Runner run) => run.For(who, Audits.List));
        look.MapGet("/audits/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.Get(c, id)));
        look.MapGet("/instruments", (ClaimsPrincipal who, Runner run) => run.For(who, Instruments.List));
        look.MapGet("/instruments/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.Get(c, id)));
        look.MapGet("/certificates", (ClaimsPrincipal who, Runner run) => run.For(who, Instruments.Certificates));

        var work = app.MapGroup("/api").RequireAuthorization(Can.Work);
        work.MapPut("/documents/{id:guid}", (Guid id, DocumentInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Save(c, id, input))).RequireAuthorization(Can.Manage);
        work.MapPost("/documents", (DocumentInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Save(c, null, input)));
        work.MapPost("/documents/{id:guid}/versions", (Guid id, NewVersion input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Start(c, id, input)));
        work.MapPost("/documents/{id:guid}/confirm", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Confirm(c, id)));
        work.MapPut("/versions/{id:guid}", (Guid id, DraftInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Write(c, id, input)));
        work.MapPost("/versions/{id:guid}/files", (Guid id, FileInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.AddFile(c, id, input)));
        work.MapPost("/versions/{id:guid}/submit", (Guid id, ReviewInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Submit(c, id, input)));
        work.MapPost("/versions/{id:guid}/decide", (Guid id, DecisionInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Decide(c, id, input))).RequireRateLimiting("strict");
        work.MapPost("/versions/{id:guid}/read", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Read(c, id)));
        work.MapDelete("/files/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Files.Delete(c, id)));
        work.MapPost("/issues", (IssueInput input, ClaimsPrincipal who, Runner run) => run.For(who, async c => (await Issues.Report(c, input)).Id));
        work.MapPut("/issues/{id:guid}", (Guid id, IssueWork input, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.Save(c, id, input)));
        work.MapPost("/issues/{id:guid}/forward", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.Forward(c, id)));
        work.MapPost("/issues/{id:guid}/actions", (Guid id, ActionInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.AddAction(c, id, input)));
        work.MapPost("/issues/{id:guid}/files", (Guid id, FileInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.AddFile(c, id, input)));
        work.MapPost("/actions/{id:guid}/done", (Guid id, DoneInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.FinishAction(c, id, input)));
        work.MapPost("/audits/{id:guid}/answers", (Guid id, AnswerInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.Answer(c, id, input)));
        work.MapPost("/audits/{id:guid}/finish", (Guid id, FinishInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.Finish(c, id, input)));

        var manage = app.MapGroup("/api").RequireAuthorization(Can.Manage);
        manage.MapPost("/documents/{id:guid}/withdraw", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Documents.Withdraw(c, id)));
        manage.MapPost("/issues/{id:guid}/check", (Guid id, CheckInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Issues.Check(c, id, input)));
        manage.MapPost("/audits", (AuditInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.Save(c, null, input)));
        manage.MapPut("/audits/{id:guid}", (Guid id, AuditInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.Save(c, id, input)));
        manage.MapGet("/templates", (ClaimsPrincipal who, Runner run) => run.For(who, Audits.Templates));
        manage.MapPost("/templates", (TemplateInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.SaveTemplate(c, null, input)));
        manage.MapPut("/templates/{id:guid}", (Guid id, TemplateInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Audits.SaveTemplate(c, id, input)));
        manage.MapPost("/instruments", (InstrumentInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.Save(c, null, input)));
        manage.MapPut("/instruments/{id:guid}", (Guid id, InstrumentInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.Save(c, id, input)));
        manage.MapPost("/instruments/{id:guid}/calibrations", (Guid id, CalibrationInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.Calibrate(c, id, input)));
        manage.MapPost("/certificates", (CertificateInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.SaveCertificate(c, null, input)));
        manage.MapPut("/certificates/{id:guid}", (Guid id, CertificateInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Instruments.SaveCertificate(c, id, input)));

        var inspect = app.MapGroup("/api").RequireAuthorization(Can.Inspect);
        inspect.MapGet("/record", (string? area, long? before, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.Activity(c, area, before)));
        inspect.MapGet("/record/check", (ClaimsPrincipal who, Runner run) => run.For(who, Companies.CheckRecord));

        var own = app.MapGroup("/api").RequireAuthorization(Can.Own);
        own.MapGet("/users", (ClaimsPrincipal who, Companies s, Runner run) => run.For(who, s.Users));
        own.MapPut("/users/{id:guid}", (Guid id, UserChange input, ClaimsPrincipal who, Companies s, Runner run) => run.For(who, c => s.ChangeUser(c, id, input)));
        own.MapGet("/invites", (ClaimsPrincipal who, Runner run) => run.For(who, Companies.Invites));
        own.MapPost("/invites", (InviteInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.Invite(c, input)));
        own.MapDelete("/invites/{id:guid}", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.Uninvite(c, id)));
        own.MapPut("/company", (CompanySettings input, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.SaveSettings(c, input)));
        own.MapGet("/plan", (ClaimsPrincipal who, Runner run) => run.For(who, Companies.Plan));
        own.MapPost("/plan", (PlanInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.AskFor(c, input.Plan)));
        own.MapGet("/keys", (ClaimsPrincipal who, Runner run) => run.For(who, Companies.Keys));
        own.MapPost("/keys", (KeyInput input, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.AddKey(c, input)));
        own.MapPost("/keys/{id:guid}/revoke", (Guid id, ClaimsPrincipal who, Runner run) => run.For(who, c => Companies.RevokeKey(c, id)));

        var platform = app.MapGroup("/api/platform").RequireAuthorization(Can.Platform);
        platform.MapGet("/companies", (Companies s) => s.All());
        platform.MapPut("/companies/{id:guid}", (Guid id, CompanyChange input, ClaimsPrincipal who, Companies s) => s.Change(who.Identity!.Name!, id, input));

        MapPublicApi(app.MapGroup("/api/v1").RequireAuthorization(Can.Key).RequireRateLimiting("key"));
    }

    private static void MapPublicApi(RouteGroupBuilder v1)
    {
        v1.MapGet("/documents", (ClaimsPrincipal who, Runner run) => run.For(who, async c => (await Documents.List(c)).Where(d => d.Status == VersionStatus.Effective).Select(d => new ApiDocument(d.Code, d.Title, d.Category, d.Version!, d.EffectiveOn)).ToList()));
        v1.MapGet("/issues", (ClaimsPrincipal who, Runner run, bool closed = false) => run.For(who, async c => (await Issues.List(c, closed)).Select(i => new ApiIssue(i.Number, i.Title, Say(i.Source), Say(i.Severity), Say(i.Status), i.Product, i.DueOn, i.At, i.ClosedAt)).ToList()));
        v1.MapPost("/issues", (ApiReport input, ClaimsPrincipal who, Runner run) => run.For(who, async c => (await Issues.Report(c, new(input.Title, input.Description, IssueSource.Internal, input.Severity, input.Product, input.Quantity, null, input.Photo))).Number));
    }

    private static async Task<Me> Self(Runner run, User user) => user.CompanyId is not { } company ? new(user.Id, user.Name, user.Email, user.Role, null, false)
        : await run.For(company, user.Name, user.Id, user.Role, c => Task.FromResult(new Me(user.Id, user.Name, user.Email, user.Role, new(c.Company.Name, c.Company.Currency, c.Company.TimeZone), c.Company.TrialEndsOn >= c.Today)));

    internal static string Say(object value) => value is Enum e ? System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(e.ToString()) : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
}
