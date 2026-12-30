using System.Security.Claims;
using System.Text.Encodings.Web;
using QualityDesk.Api.Data;
using QualityDesk.Api.Services;
using QualityDesk.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace QualityDesk.Api.Web;

/// <summary>Who may do what. The service's own staff gets no key to a company's data.</summary>
public static class Can
{
    public const string Look = nameof(Look), Work = nameof(Work), Manage = nameof(Manage), Inspect = nameof(Inspect), Own = nameof(Own), Platform = nameof(Platform), Key = nameof(Key);

    public static readonly IReadOnlyDictionary<string, Role[]> Roles = new Dictionary<string, Role[]>
    {
        [Look] = [Role.Owner, Role.Quality, Role.Member, Role.Auditor],
        [Work] = [Role.Owner, Role.Quality, Role.Member],
        [Manage] = [Role.Owner, Role.Quality],
        [Inspect] = [Role.Owner, Role.Quality, Role.Auditor],
        [Own] = [Role.Owner],
        [Platform] = [Role.Platform],
    };
}

public static class SignedIn
{
    private const string Stamp = "stamp";

    public static Task In(HttpContext http, User user)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Name, user.Name), new(ClaimTypes.Role, user.Role.ToString()), new(Stamp, user.Stamp.ToString())];
        if (user.CompanyId is { } company) claims.Add(new("company", company.ToString()));
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
    }

    /// <summary>Asked on every request, so a blocked account, a new role or a suspended company takes effect at once.</summary>
    public static async Task Validate(CookieValidatePrincipalContext context)
    {
        var who = context.Principal!;
        await using var db = context.HttpContext.RequestServices.GetRequiredService<ISessions>().OpenPlatform();
        var id = Guid.Parse(who.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await db.First(db.Query<User>().Where(u => u.Id == id));
        var suspended = user?.CompanyId is { } company && await db.Count(db.Query<Company>().Where(c => c.Id == company && c.Suspended)) > 0;
        if (user is { Active: true } && !suspended && who.FindFirstValue(Stamp) == user.Stamp.ToString()) return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}

/// <summary>Lets other systems in with "Authorization: Bearer qd_…". A key opens the public API of one company and nothing else.</summary>
public sealed class KeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, Runner run) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme1 = "Key";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer qd_", StringComparison.Ordinal)) return AuthenticateResult.NoResult();
        var hash = Secrets.Hash(header["Bearer ".Length..].Trim());
        var key = await run.Platform(async (db, now) =>
        {
            var found = await db.First(db.Query<ApiKey>().Where(k => k.SecretHash == hash && k.RevokedAt == null));
            if (found is null) return null;
            var company = await db.First(db.Query<Company>().Where(c => c.Id == found.CompanyId));
            if (company is null or { Suspended: true } || !Plans.For(company.Plan, company.TrialEndsOn, DateOnly.FromDateTime(now.UtcDateTime)).Api) return null;
            // Noted once a minute at most: a key in heavy use should not write to the database on every call.
            if (found.LastUsedAt is null || now - found.LastUsedAt > TimeSpan.FromMinutes(1)) found.LastUsedAt = now;
            return found;
        });
        if (key is null) return AuthenticateResult.Fail("This key does not work.");
        var identity = new ClaimsIdentity([new(ClaimTypes.Name, key.Name), new("company", key.CompanyId.ToString()), new("key", "yes")], Scheme1);
        return AuthenticateResult.Success(new(new ClaimsPrincipal(identity), Scheme1));
    }
}
