using QualityDesk.Api;

// The demo, kept in memory. QualityDesk.Host runs the same app on PostgreSQL.
await (await DeskApp.Build(args)).RunAsync();
