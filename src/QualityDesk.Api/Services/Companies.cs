using System.Text.RegularExpressions;
using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record SignUpInput(string Company, string Name, string Email, string Password, string Currency, string TimeZone);
public sealed record UserView(Guid Id, string Email, string Name, Role Role, string JobTitle, bool Active);
public sealed record UserChange(string Name, Role Role, string? JobTitle, bool Active);
public sealed record PersonView(Guid Id, string Name, Role Role, string JobTitle);
public sealed record InviteInput(string Email, Role Role);
public sealed record InviteView(Guid Id, string Email, Role Role, DateTimeOffset EndsAt);
public sealed record InviteMade(string Secret, InviteView Invite);
public sealed record InvitePage(string Company, string Email, Role Role);
public sealed record AcceptInvite(string Name, string Password);
public sealed record PasswordInput(string Current, string Next);
public sealed record CompanySettings(string Name, string Currency, string TimeZone);
public sealed record PlanView(PlanName Plan, PlanName Now, DateOnly? TrialEndsOn, int? TrialDaysLeft, PlanName? AskedFor, int Documents, int Users, long FileBytes, IReadOnlyList<PlanLimits> Plans);
public sealed record KeyInput(string Name);
public sealed record KeyView(Guid Id, string Name, string Prefix, DateTimeOffset Since, DateTimeOffset? LastUsedAt, bool Revoked);
public sealed record KeyMade(string Secret, KeyView Key);
public sealed record ActivityView(Guid Id, DateTimeOffset At, string By, string Action, string Subject, IReadOnlyList<string> Values, long Number);
public sealed record ActivityPage(IReadOnlyList<ActivityView> Rows, long? Older);
public sealed record RecordCheck(bool Whole, long Lines, string Hash, long? BrokenAt);

public sealed record CompanyRowView(Guid Id, string Name, PlanName Plan, DateOnly? TrialEndsOn, PlanName? AskedFor, bool Suspended, DateTimeOffset Since, int Users, int Documents, long FileBytes);
public sealed record CompanyChange(PlanName Plan, DateOnly? TrialEndsOn, bool Suspended);

/// <summary>True in the demo, where the shared accounts must keep working for the next visitor.</summary>
public sealed record DemoMode(bool On);

public sealed partial class Companies(Runner run, DemoMode demo)
{
    public static readonly string[] Currencies = ["BDT", "EUR", "USD", "GBP", "SEK", "NOK", "DKK", "PLN", "INR"];
    private const int ShortestPassword = 10;

    public Task<User> SignUp(SignUpInput input) => run.Platform((db, now) =>
    {
        var name = Guard.Text(input.Company, 100, "company.name");
        CheckPlace(input.Currency, input.TimeZone);
        var company = db.Add(new Company { Name = name, Currency = input.Currency, TimeZone = input.TimeZone, Since = now, TrialEndsOn = DateOnly.FromDateTime(now.UtcDateTime).AddDays(Plans.TrialDays) });
        var user = db.Add(NewUser(company.Id, input.Email, input.Name, Role.Owner, input.Password));
        Record.Add(db, company, now, user.Name, "company.start", name);
        return Task.FromResult(user);
    });

    internal static User NewUser(Guid? company, string? email, string? name, Role role, string password)
    {
        var user = new User { CompanyId = company, Email = Mail(email), Name = Guard.Text(name, 80, "user.name"), Role = role };
        CheckPassword(password);
        user.PasswordHash = Passwords.Hash(user, password);
        return user;
    }

    public Task<IReadOnlyList<UserView>> Users(Ctx c) => List(c);
    private static async Task<IReadOnlyList<UserView>> List(Ctx c) => [.. (await c.Db.List(c.Db.Query<User>().OrderBy(u => u.Name))).Select(u => new UserView(u.Id, u.Email, u.Name, u.Role, u.JobTitle, u.Active))];

    /// <summary>Who a task can be given to.</summary>
    public static async Task<IReadOnlyList<PersonView>> People(Ctx c) => [.. (await c.Db.List(c.Db.Query<User>().Where(u => u.Active && u.Role != Role.Auditor).OrderBy(u => u.Name))).Select(u => new PersonView(u.Id, u.Name, u.Role, u.JobTitle))];

    public async Task<IReadOnlyList<UserView>> ChangeUser(Ctx c, Guid id, UserChange input)
    {
        if (demo.On && DemoData.IsShared((await c.Find<User>(id, "user")).Email)) throw new RuleException("user.demo");
        if (input.Role == Role.Platform) throw new RuleException("user.role");
        var user = await c.Find<User>(id, "user");
        var losesOwner = user is { Role: Role.Owner, Active: true } && (input.Role != Role.Owner || !input.Active);
        if (losesOwner && await c.Db.Count(c.Db.Query<User>().Where(u => u.Role == Role.Owner && u.Active)) == 1) throw new RuleException("user.lastOwner");
        if (input.Active && !user.Active) Plans.CheckRoom(c.Limits.Users, await c.Db.Count(c.Db.Query<User>().Where(u => u.Active)), "users");
        if (user.Role != input.Role || user.Active != input.Active) user.Stamp = Guid.NewGuid();
        (user.Name, user.Role, user.JobTitle, user.Active) = (Guard.Text(input.Name, 80, "user.name"), input.Role, Guard.Optional(input.JobTitle, 80, "text.long"), input.Active);
        c.Note("user.change", user.Email, user.Role, user.Active);
        return await List(c);
    }

    public static async Task<IReadOnlyList<InviteView>> Invites(Ctx c) => [.. (await c.Db.List(c.Db.Query<Invite>().Where(i => i.UsedAt == null && i.EndsAt > c.Now))).Select(i => new InviteView(i.Id, i.Email, i.Role, i.EndsAt))];

    /// <summary>Gives a link to pass on. It works once, for a week, and only its hash is kept.</summary>
    public static async Task<InviteMade> Invite(Ctx c, InviteInput input)
    {
        if (input.Role == Role.Platform) throw new RuleException("user.role");
        await CheckSeats(c);
        var secret = Secrets.New();
        var invite = c.Db.Add(new Invite { SecretHash = Secrets.Hash(secret), Email = Mail(input.Email), Role = input.Role, EndsAt = c.Now.AddDays(7) });
        c.Note("user.invite", invite.Email, invite.Role);
        return new(secret, new(invite.Id, invite.Email, invite.Role, invite.EndsAt));
    }

    public static async Task<bool> Uninvite(Ctx c, Guid id) { c.Db.Remove(await c.Find<Invite>(id, "invite")); return true; }

    /// <summary>Invites still open count as people, or a company could invite its way past the limit.</summary>
    private static async Task CheckSeats(Ctx c, int joining = 0) =>
        Plans.CheckRoom(c.Limits.Users, await c.Db.Count(c.Db.Query<User>().Where(u => u.Active)) + await c.Db.Count(c.Db.Query<Invite>().Where(i => i.UsedAt == null && i.EndsAt > c.Now)) - joining, "users");

    public async Task<InvitePage> InviteFor(string secret)
    {
        var company = await CompanyOfInvite(secret);
        return await run.For(company, "", null, null, async c => { var i = await OpenInvite(c, secret); return new InvitePage(c.Company.Name, i.Email, i.Role); });
    }

    public async Task<User> Accept(string secret, AcceptInvite input)
    {
        var company = await CompanyOfInvite(secret);
        return await run.For(company, input.Name ?? "", null, null, async c =>
        {
            var invite = await OpenInvite(c, secret);
            await CheckSeats(c, joining: 1);
            var user = c.Db.Add(NewUser(company, invite.Email, input.Name, invite.Role, input.Password));
            invite.UsedAt = c.Now;
            c.Note("user.join", user.Email, user.Role);
            return user;
        });
    }

    private Task<Guid> CompanyOfInvite(string secret) { var hash = Secrets.Hash(secret); return run.Platform(async (db, _) => (await db.First(db.Query<Invite>().Where(i => i.SecretHash == hash)))?.CompanyId ?? throw new NotFoundException("invite")); }
    private static async Task<Invite> OpenInvite(Ctx c, string secret) { var hash = Secrets.Hash(secret); return await c.Db.First(c.Db.Query<Invite>().Where(i => i.SecretHash == hash && i.UsedAt == null && i.EndsAt > c.Now)) ?? throw new NotFoundException("invite"); }

    public async Task<User> ChangePassword(Ctx c, PasswordInput input)
    {
        var user = await c.Find<User>(c.UserId!.Value, "user");
        if (demo.On && DemoData.IsShared(user.Email)) throw new RuleException("user.demo");
        if (!Passwords.Verify(user, input.Current ?? "")) throw new RuleException("user.currentPassword");
        CheckPassword(input.Next);
        (user.PasswordHash, user.Stamp) = (Passwords.Hash(user, input.Next), Guid.NewGuid());
        c.Note("user.password", user.Email);
        return user;
    }

    public static Task<CompanySettings> SaveSettings(Ctx c, CompanySettings input)
    {
        CheckPlace(input.Currency, input.TimeZone);
        (c.Company.Name, c.Company.Currency, c.Company.TimeZone) = (Guard.Text(input.Name, 100, "company.name"), input.Currency, input.TimeZone);
        c.Note("company.settings", c.Company.Name);
        return Task.FromResult(new CompanySettings(c.Company.Name, c.Company.Currency, c.Company.TimeZone));
    }

    public static async Task<PlanView> Plan(Ctx c) => new(c.Company.Plan, c.Limits.Name, c.Company.TrialEndsOn, c.Company.TrialEndsOn is { } end && end >= c.Today ? end.DayNumber - c.Today.DayNumber : null, c.Company.AskedFor,
        await c.Db.Count(c.Db.Query<Document>()), await c.Db.Count(c.Db.Query<User>().Where(u => u.Active)), c.Company.FileBytes, Plans.All);

    /// <summary>Asks for another plan. The service's own staff sends the invoice and switches it on.</summary>
    public static async Task<PlanView> AskFor(Ctx c, PlanName plan)
    {
        c.Company.AskedFor = plan == c.Company.Plan ? null : plan;
        c.Note("company.plan", c.Company.Name, plan);
        return await Plan(c);
    }

    public static async Task<IReadOnlyList<KeyView>> Keys(Ctx c) => [.. (await c.Db.List(c.Db.Query<ApiKey>().OrderByDescending(k => k.Since))).Select(View)];
    private static KeyView View(ApiKey k) => new(k.Id, k.Name, k.Prefix, k.Since, k.LastUsedAt, k.RevokedAt is not null);

    public static Task<KeyMade> AddKey(Ctx c, KeyInput input)
    {
        if (!c.Limits.Api) throw new RuleException("plan.api");
        var secret = $"qd_{Secrets.New(32)}";
        var key = c.Db.Add(new ApiKey { Name = Guard.Text(input.Name, 80, "key.name"), Prefix = secret[..9], SecretHash = Secrets.Hash(secret), Since = c.Now });
        c.Note("key.add", key.Name);
        return Task.FromResult(new KeyMade(secret, View(key)));
    }

    public static async Task<IReadOnlyList<KeyView>> RevokeKey(Ctx c, Guid id)
    {
        var key = await c.Find<ApiKey>(id, "key");
        key.RevokedAt ??= c.Now;
        c.Note("key.revoke", key.Name);
        return await Keys(c);
    }

    public static async Task<ActivityPage> Activity(Ctx c, string? area, long? before)
    {
        const int size = 50;
        var rows = c.Db.Query<Activity>();
        if (!string.IsNullOrEmpty(area)) rows = rows.Where(a => a.Action.StartsWith(area + "."));
        if (before is { } last) rows = rows.Where(a => a.Number < last);
        var page = await c.Db.List(rows.OrderByDescending(a => a.Number).Take(size + 1));
        return new([.. page.Take(size).Select(a => new ActivityView(a.Id, a.At, a.By, a.Action, a.Subject, a.Values, a.Number))], page.Count > size ? page[size - 1].Number : null);
    }

    /// <summary>Calculates every hash again, from the first line to the last.</summary>
    public static async Task<RecordCheck> CheckRecord(Ctx c)
    {
        var (number, hash) = (0L, Chain.Start);
        while (true)
        {
            var from = number;
            var lines = await c.Db.List(c.Db.Query<Activity>().Where(a => a.Number > from).OrderBy(a => a.Number).Take(1000));
            foreach (var a in lines)
            {
                hash = Chain.Next(hash, ++number, a.At, a.By, a.Action, a.Subject, a.Values);
                if (a.Number != number || a.Hash != hash) return new(false, number, a.Hash, number);
            }
            if (lines.Count == 0) break;
        }
        // Lines cut off at the end leave a chain that is whole but too short.
        var whole = number == c.Company.RecordNumber && hash == c.Company.RecordHash;
        return new(whole, number, hash, whole ? null : number + 1);
    }

    public Task<IReadOnlyList<CompanyRowView>> All() => run.Platform<IReadOnlyList<CompanyRowView>>(async (db, _) =>
    {
        var users = (await db.List(db.Query<User>().Where(u => u.Active && u.CompanyId != null).Select(u => u.CompanyId))).CountBy(u => u!.Value).ToDictionary(x => x.Key, x => x.Value);
        var documents = (await db.List(db.Query<Document>().Select(d => d.CompanyId))).CountBy(a => a).ToDictionary(x => x.Key, x => x.Value);
        return [.. (await db.List(db.Query<Company>())).OrderByDescending(x => x.AskedFor is not null).ThenByDescending(x => x.Since).Select(x => new CompanyRowView(x.Id, x.Name, x.Plan, x.TrialEndsOn, x.AskedFor, x.Suspended, x.Since, users.GetValueOrDefault(x.Id), documents.GetValueOrDefault(x.Id), x.FileBytes))];
    });

    public async Task<IReadOnlyList<CompanyRowView>> Change(string by, Guid id, CompanyChange input)
    {
        await run.Platform(async (db, now) =>
        {
            var x = await db.First(db.Query<Company>().Where(c => c.Id == id)) ?? throw new NotFoundException("company");
            if (x.AskedFor == input.Plan) x.AskedFor = null;
            (x.Plan, x.TrialEndsOn, x.Suspended) = (input.Plan, input.TrialEndsOn, input.Suspended);
            Record.Add(db, x, now, by, "company.changed", x.Name, input.Plan);
            return true;
        });
        return await All();
    }

    private static void CheckPlace(string? currency, string? zone)
    {
        if (!Currencies.Contains(currency)) throw new RuleException("company.currency");
        if (string.IsNullOrEmpty(zone) || !TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _)) throw new RuleException("company.zone");
    }

    private static string Mail(string? email)
    {
        var address = (email ?? "").Trim().ToLowerInvariant();
        return Address().IsMatch(address) && address.Length <= 200 ? address : throw new RuleException("user.email");
    }

    private static void CheckPassword(string? password)
    {
        if (password is null || password.Length is < ShortestPassword or > 200) throw new RuleException("user.passwordShort", ShortestPassword);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Address();
}
