using System.Net.Http.Json;
using System.Text.Json.Nodes;
using QualityDesk.Api.Data;
using QualityDesk.Api.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace QualityDesk.Api.Tests;

/// <summary>A clock that only moves when a test moves it.</summary>
internal sealed class TestClock : IClock
{
    public DateTimeOffset Now { get; set; } = new(2027, 3, 10, 8, 0, 0, TimeSpan.Zero);
}

/// <summary>The real app on a free port, with the demo companies in it and no timers.</summary>
internal sealed partial class Factory : IAsyncDisposable
{
    /// <summary>Set by the PostgreSQL tests, which run every test in this project against a real database.</summary>
    private static Func<IConfiguration, bool, Task<ISessions>>? Database { get; set; }

    public required WebApplication App { get; init; }
    public required string Url { get; init; }
    public required TestClock Clock { get; init; }
    public Runner Run => App.Services.GetRequiredService<Runner>();
    public Task Watch() => App.Services.GetRequiredService<DayWatch>().Round();

    static partial void Prepare();

    public static async Task<Factory> Open(params string[] settings)
    {
        Prepare();
        var clock = new TestClock();
        var app = await DeskApp.Build(["--urls", "http://127.0.0.1:0", "--Watch:On=false", "--Demo:On=true", "--Limits:Strict=1000", .. settings], Database, b =>
        {
            if (Environment.GetEnvironmentVariable("SHOW_LOG") is null) b.Logging.ClearProviders();
            b.Services.AddSingleton<IClock>(clock);
        });
        await app.StartAsync();
        return new() { App = app, Clock = clock, Url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() };
    }

    public HttpClient Visitor() => new() { BaseAddress = new(Url) };

    public async Task<HttpClient> As(string who, string company = "meghna", string password = DemoData.Password)
    {
        var client = Visitor();
        var (status, _) = await client.Post("/api/auth/login", new { email = who.Contains('@', StringComparison.Ordinal) ? who : $"{who}@{company}.demo", password });
        return status == 200 ? client : throw new InvalidOperationException($"Login of {who} gave {status}.");
    }

    public ValueTask DisposeAsync() => App.DisposeAsync();
}

internal static class Http
{
    public static async Task<JsonNode> Get(this HttpClient client, string url) => (await client.GetFromJsonAsync<JsonNode>(url))!;
    public static Task<(int Status, JsonNode? Body)> Post(this HttpClient client, string url, object? body = null) => client.Send(HttpMethod.Post, url, body);
    public static Task<(int Status, JsonNode? Body)> Put(this HttpClient client, string url, object? body = null) => client.Send(HttpMethod.Put, url, body);
    public static Task<(int Status, JsonNode? Body)> Delete(this HttpClient client, string url) => client.Send(HttpMethod.Delete, url, null);

    private static async Task<(int Status, JsonNode? Body)> Send(this HttpClient client, HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body ?? new { }) };
        var reply = await client.SendAsync(request);
        var text = await reply.Content.ReadAsStringAsync();
        return ((int)reply.StatusCode, text.Length > 0 ? JsonNode.Parse(text) : null);
    }

    public static async Task<int> Status(this HttpClient client, string url) => (int)(await client.GetAsync(url)).StatusCode;
    public static string Code(this JsonNode? body) => body!["code"]!.GetValue<string>();
    public static string Text(this JsonNode? node, string name) => node![name]!.GetValue<string>();
    public static int Int(this JsonNode node, string name) => node[name]!.GetValue<int>();
    public static decimal Number(this JsonNode node, string name) => node[name]!.GetValue<decimal>();
    public static JsonNode With(this JsonNode list, string name, string value) => list.AsArray().First(x => x![name]!.ToString() == value)!;
    public static bool Has(this JsonNode list, string name, string value) => list.AsArray().Any(x => x![name]!.ToString() == value);
}
