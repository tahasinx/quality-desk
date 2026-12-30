using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using QualityDesk.Api.Data;
using QualityDesk.Api.Services;
using QualityDesk.Api.Web;
using QualityDesk.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace QualityDesk.Api;

/// <summary>Builds the web app. The host with PostgreSQL and the tests build the same one.</summary>
public static class DeskApp
{
    public static async Task<WebApplication> Build(string[] args, Func<IConfiguration, bool, Task<ISessions>>? open = null, Action<WebApplicationBuilder>? change = null, WebApplicationOptions? options = null)
    {
        var builder = WebApplication.CreateBuilder(options ?? new() { Args = args });
        var (services, config) = (builder.Services, builder.Configuration);
        var demo = config.GetValue("Demo:On", open is null);
        var sessions = open is null ? new MemorySessions() : await open(config, demo);

        services.AddSingleton(new DemoMode(demo)).AddSingleton(sessions).AddSingleton<IClock, Services.SystemClock>().AddSingleton<Runner>().AddSingleton<Companies>().AddSingleton<DayWatch>();
        if (config.GetValue("Watch:On", true)) services.AddHostedService(s => s.GetRequiredService<DayWatch>());

        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "desk";
            o.Cookie.HttpOnly = true;
            // Lax, so that a link in a message opens signed in. Changes are guarded below.
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            // This is an API: answer with a status code instead of sending the browser to a login page.
            o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
            o.Events.OnValidatePrincipal = SignedIn.Validate;
        }).AddScheme<AuthenticationSchemeOptions, KeyHandler>(KeyHandler.Scheme1, null);
        var policies = services.AddAuthorizationBuilder();
        foreach (var (name, roles) in Can.Roles) policies.AddPolicy(name, p => p.RequireRole(roles.Select(r => r.ToString())));
        policies.AddPolicy(Can.Key, p => p.AddAuthenticationSchemes(KeyHandler.Scheme1).RequireClaim("key"));
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            var strict = config.GetValue("Limits:Strict", 20);
            void Limit(string name, int perMinute, Func<HttpContext, string> by) => o.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(by(http), _ => new() { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));
            Limit("strict", strict, http => http.Connection.RemoteIpAddress?.ToString() ?? "");
            Limit("open", 120, http => http.Connection.RemoteIpAddress?.ToString() ?? "");
            Limit("key", 300, http => Secrets.Hash(http.Request.Headers.Authorization.ToString()));
        });
        change?.Invoke(builder);

        var app = builder.Build();
        await Start(app, sessions, demo);
        app.Use(Protect);
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapDesk();
        // Reads the database, so a server that lost it does not call itself healthy.
        app.MapGet("/health", async (Runner run) => { await run.Platform(async (db, _) => await db.Count(db.Query<User>().Where(u => u.Role == Role.Platform))); return "ok"; });
        app.Map("/api/{**rest}", () => Results.NotFound());
        app.MapFallbackToFile("index.html");
        return app;
    }

    private static async Task Start(WebApplication app, ISessions sessions, bool demo)
    {
        if (demo) { await DemoData.Fill(sessions, app.Services.GetRequiredService<IClock>().Now); return; }
        // The first account of the service's own staff comes from the server's settings.
        if (app.Configuration["Platform:Email"] is not { Length: > 0 } email || app.Configuration["Platform:Password"] is not { Length: > 0 } password) return;
        await app.Services.GetRequiredService<Runner>().Platform(async (db, _) =>
        {
            if (await db.Count(db.Query<User>().Where(u => u.Role == Role.Platform)) == 0) db.Add(Companies.NewUser(null, email, "Service", Role.Platform, password));
            return true;
        });
    }

    private static async Task Protect(HttpContext http, RequestDelegate next)
    {
        var headers = http.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        if (http.Request.Path.StartsWithSegments("/assets") && Path.HasExtension(http.Request.Path)) headers.CacheControl = "public, max-age=31536000, immutable";
        else if (!http.Request.Path.StartsWithSegments("/shots")) headers.CacheControl = "no-cache";
        // Another website can make a browser send a request here, but not with this content type.
        var changes = HttpMethods.IsPost(http.Request.Method) || HttpMethods.IsPut(http.Request.Method) || HttpMethods.IsDelete(http.Request.Method);
        if (changes && http.Request.Headers.Authorization.Count == 0 && !http.Request.HasJsonContentType()) { http.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType; return; }
        try { await next(http); }
        // Codes, not sentences: the browser turns them into English or Bangla.
        catch (RuleException e) when (!http.Response.HasStarted) { await Fail(http, StatusCodes.Status422UnprocessableEntity, e.Code, e.Values); }
        catch (NotFoundException e) when (!http.Response.HasStarted) { await Fail(http, StatusCodes.Status404NotFound, $"notFound.{e.What}", []); }
    }

    private static Task Fail(HttpContext http, int status, string code, IReadOnlyList<object> values)
    {
        http.Response.StatusCode = status;
        return http.Response.WriteAsJsonAsync(new { code, values = values.Select(Endpoints.Say) });
    }
}
