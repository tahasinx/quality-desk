using QualityDesk.Api.Services;
using QualityDesk.Domain;

namespace QualityDesk.Api.Data;

/// <summary>An invented maker of food packaging with a year of history, and a second company that must never see it.</summary>
public sealed class DemoData
{
    public const string Password = "quality-desk-demo";
    private static readonly string[] Shared = ["owner@meghna.demo", "quality@meghna.demo", "member@meghna.demo", "auditor@meghna.demo", "owner@lahti.demo", "service@qualitydesk.demo"];
    public static bool IsShared(string email) => Shared.Contains(email);

    private readonly DateTimeOffset _now;
    private readonly DateOnly _today;
    private readonly List<Row> _rows = [];
    private readonly List<(DateTimeOffset At, string By, string Action, string Subject, object[] Values)> _record = [];
    private Company _company = null!;

    private DemoData(DateTimeOffset now) => (_now, _today) = (now, DateOnly.FromDateTime(now.UtcDateTime.AddHours(6)));

    public static async Task Fill(ISessions sessions, DateTimeOffset now)
    {
        await using var db = sessions.OpenPlatform();
        foreach (var part in new Action<DemoData>[] { d => d.Packaging(), d => d.Joinery() })
        {
            var demo = new DemoData(now);
            part(demo);
            // The record is written in the order things happened, as it would have been.
            foreach (var row in demo._rows) db.Add(row);
            foreach (var (at, by, action, subject, values) in demo._record.OrderBy(r => r.At)) Record.Add(db, demo._company, at, by, action, subject, values);
        }
        db.Add(Companies.NewUser(null, "service@qualitydesk.demo", "Quality Desk Service", Role.Platform, Password));
        await db.Save();
    }

    private T Add<T>(T row) where T : Row
    {
        if (row is CompanyRow owned && owned.CompanyId == Guid.Empty) owned.CompanyId = _company.Id;
        _rows.Add(row);
        return row;
    }
    private DateTimeOffset Ago(double days) => DateTimeOffset.FromUnixTimeSeconds(_now.AddDays(-days).ToUnixTimeSeconds());
    private DateOnly Day(int days) => _today.AddDays(days);
    private void Say(double daysAgo, User by, string action, string subject, params object[] values) => _record.Add((Ago(daysAgo), by.Name, action, subject, values));

    private User Person(string email, string name, Role role, string job)
    {
        var user = Companies.NewUser(_company.Id, email, name, role, Password);
        user.JobTitle = job;
        return Add(user);
    }

    private static string SealOf(Document d, DocumentVersion v) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join("\0", d.Id, v.Name(), v.Changes, v.Body))));

    private void Packaging()
    {
        _company = Add(new Company { Name = "Meghna Packaging", Currency = "BDT", TimeZone = "Asia/Dhaka", Plan = PlanName.Business, Since = Ago(420) });
        var owner = Person("owner@meghna.demo", "Shirin Akter", Role.Owner, "Managing director");
        var quality = Person("quality@meghna.demo", "Rafiq Chowdhury", Role.Quality, "Quality manager");
        var member = Person("member@meghna.demo", "Nusrat Jahan", Role.Member, "Production supervisor");
        var stores = Person("stores@meghna.demo", "Imran Kabir", Role.Member, "Stores and purchasing");
        var lab = Person("lab@meghna.demo", "Dipa Roy", Role.Member, "Laboratory");
        Person("auditor@meghna.demo", "Elsa Holm", Role.Auditor, "External auditor");
        Guid[] all = [owner.Id, quality.Id, member.Id, stores.Id, lab.Id];
        Say(420, owner, "company.start", _company.Name);

        DocumentVersion Version(Document d, int major, int minor, User author, double started, double released, double? ended, string body, string changes, params User[] signed)
        {
            var v = Add(new DocumentVersion { DocumentId = d.Id, Major = major, Minor = minor, AuthorId = author.Id, StartedAt = Ago(started), Body = body, Changes = changes, Status = ended is null ? VersionStatus.Effective : VersionStatus.Replaced, EffectiveOn = Day(-(int)released), EndedOn = ended is { } e ? Day(-(int)e) : null });
            Say(started, author, major == 1 && minor == 0 ? "document.add" : "document.draft", d.Code, major == 1 && minor == 0 ? d.Title : v.Name());
            Say(released + 2, author, "document.submit", d.Code, v.Name());
            var seal = SealOf(d, v);
            for (var i = 0; i < signed.Length; i++)
            {
                Add(new Approval { VersionId = v.Id, UserId = signed[i].Id, Approved = true, At = Ago(released + 0.5 - i * 0.1), ContentHash = seal });
                Say(released + 0.5 - i * 0.1, signed[i], "document.approve", d.Code, v.Name(), seal[..12]);
            }
            Say(released + 0.05, signed[^1], "document.release", d.Code, v.Name());
            foreach (var reader in d.Readers)
            {
                var read = ended is not null || released > 20 && reader != member.Id;
                Add(new Reading { VersionId = v.Id, UserId = reader, AskedOn = Day(-(int)released), ReadAt = read ? Ago(released - 3) : null });
                if (read) Say(released - 3, ((User)_rows.First(r => r.Id == reader)), "document.read", d.Code, v.Name());
            }
            return v;
        }
        Document Doc(string code, string title, string category, User by, int months, int reviewIn, params Guid[] readers) => Add(new Document { Code = code, Title = title, Category = category, OwnerId = by.Id, ReviewMonths = months, ReviewOn = Day(reviewIn), Readers = readers });

        var policy = Doc("QP-01", "Quality policy", "Policy", owner, 12, 41, all);
        Version(policy, 1, 0, owner, 410, 400, 324, "We make packaging that keeps food safe.\n\nWe do what we have agreed with our customers, and we say so early when we cannot.", "", quality, owner);
        Version(policy, 2, 0, quality, 335, 324, null, "We make packaging that keeps food safe.\n\nWe do what we have agreed with our customers, and we say so early when we cannot.\n\nWhoever sees a fault stops it, whatever it costs. Nobody is blamed for reporting one.", "Added that anybody may stop a fault.", quality, owner);
        var film = Doc("SOP-07", "Setting up the film extruder", "Production", member, 12, -9, member.Id, quality.Id);
        Version(film, 1, 0, member, 390, 374, null, "1. Check that the last roll has left the winder.\n2. Heat zones 1 to 5 to the values on the order sheet. Wait 40 minutes.\n3. Start at 20 rpm. Take a sample after 15 metres.\n4. Measure the thickness at five points across the width. Each must be within 3 µm of the order.\n5. Write the values on the order sheet and sign.", "", quality, lab);
        var print = Doc("SOP-11", "Checking print before release", "Production", quality, 24, 510, member.Id, lab.Id, quality.Id);
        Version(print, 1, 0, quality, 260, 250, 12, "Compare the first ten prints with the signed sample under the light box.", "", member, owner);
        Version(print, 2, 0, quality, 25, 12, null, "1. Compare the first ten prints with the signed sample under the light box.\n2. Rub the print twenty times with a dry cloth. No ink may come off.\n3. Scan the barcode with the hand scanner. It must read at the first try.\n4. Keep one print with the order.", "Rub test and barcode check added after issue #9.", member, owner);
        var recall = Doc("SOP-02", "Recall of delivered goods", "Emergency", quality, 12, 22, all);
        Version(recall, 1, 0, quality, 350, 343, null, "Whoever learns of a possible danger calls the quality manager at once, at any hour.\n\nThe quality manager decides within two hours whether goods are called back. Stores blocks what is left of the lot. The managing director calls the customers.\n\nWe practise this once a year.", "", owner);
        var supplier = Doc("SOP-15", "Choosing and checking suppliers", "Purchasing", stores, 24, 300, stores.Id, quality.Id);
        Version(supplier, 1, 0, stores, 440, 430, null, "New suppliers of anything that touches food need a valid certificate and one accepted trial delivery.\n\nEvery January purchasing goes through all of them: late deliveries, faults, certificates.", "", quality);

        var knife = Doc("WI-23", "Changing the slitter knife", "Production", member, 12, 0, member.Id);
        knife.ReviewOn = null;
        var draft = Add(new DocumentVersion { DocumentId = knife.Id, Major = 1, Minor = 0, AuthorId = member.Id, StartedAt = Ago(6), Status = VersionStatus.InReview, EffectiveOn = Day(3), Body = "1. Switch off the main switch and lock it. Keep the key in your pocket.\n2. Wear the cut-resistant gloves from the red box.\n3. Loosen the two outer screws first, then the middle one.\n4. Put the old knife in the steel tube, never in the bin.\n5. Turn the new knife by hand through one full turn before you unlock." });
        Add(new Approval { VersionId = draft.Id, UserId = quality.Id });
        Add(new Approval { VersionId = draft.Id, UserId = lab.Id, Approved = true, At = Ago(1), Comment = "Tried it with the night shift.", ContentHash = SealOf(knife, draft) });
        Say(6, member, "document.add", knife.Code, knife.Title);
        Say(2, member, "document.submit", knife.Code, "1.0");
        Say(1, lab, "document.approve", knife.Code, "1.0", SealOf(knife, draft)[..12]);
        var filmNext = Add(new DocumentVersion { DocumentId = film.Id, Major = 2, Minor = 0, AuthorId = member.Id, StartedAt = Ago(3), Body = "1. Check that the last roll has left the winder.\n2. Heat zones 1 to 6 to the values on the order sheet. Wait 50 minutes.", Changes = "Zone 6 of the new die." });
        Say(3, member, "document.draft", film.Code, filmNext.Name());

        IssueStatus Past(string title, IssueSource source, Severity severity, string product, string partner, double opened, double? closed, string cause, long cost, User solver, string containment, string[] whys, string action, IssueStatus status = IssueStatus.Closed, int number = 0, Disposition disposition = Disposition.Scrap, string result = "No repeat in three months.", int due = 0, int check = 0)
        {
            var issue = Add(new Issue
            {
                Number = number, Title = title, Source = source, Severity = severity, Product = product, Partner = partner, Quantity = source == IssueSource.Audit ? 0 : 120 * number, ReportedBy = number % 3 == 0 ? member.Name : lab.Name, At = Ago(opened), OwnerId = status == IssueStatus.Open ? null : solver.Id, Status = status,
                DueOn = closed is null ? Day(due) : IssueRules.Due(severity, Day(-(int)opened)), Containment = containment, Disposition = disposition, Whys = whys, Cause = cause, Cost = cost * 100, CheckOn = closed is { } x ? Day(-(int)x) : status == IssueStatus.Checking ? Day(check) : null, Result = closed is null ? "" : result, ClosedAt = closed is { } y ? Ago(y) : null,
            });
            Say(opened, number % 3 == 0 ? member : lab, "issue.report", $"#{number}", title);
            if (action.Length > 0)
            {
                var done = closed is not null || status == IssueStatus.Checking;
                Add(new IssueAction { IssueId = issue.Id, Text = action, OwnerId = solver.Id, DueOn = closed is { } z ? Day(-(int)z - 20) : Day(status == IssueStatus.Acting ? due - 6 : -4), DoneAt = done ? Ago((closed ?? 3) + 5) : null, Done = done ? "Done and shown to both shifts." : "" });
                Say(opened - 4, solver, "issue.action", $"#{number}", action);
                if (done) Say((closed ?? 3) + 5, solver, "issue.actionDone", $"#{number}", action);
            }
            if (closed is { } end) Say(end, quality, "issue.close", $"#{number}", result);
            return issue.Status;
        }
        string[] two = ["The setting had drifted.", "Nobody checks it between orders."];
        Past("Film 6 µm too thin at the edge", IssueSource.Internal, Severity.Minor, "LDPE film 40 µm", "", 340, 312, "No check between orders", 18_500, member, "Roll 114 blocked.", two, "Thickness check added to the order change", number: 1);
        Past("Two pallets delivered to the wrong address", IssueSource.Customer, Severity.Minor, "Bread bags", "Purbani Foods", 311, 290, "Labels mixed up", 9_200, stores, "Pallets collected the same day.", ["Two labels were printed at once.", "The printer keeps old jobs."], "Printer clears its memory after each order", number: 2, disposition: Disposition.Rework);
        Past("Ink smell after printing", IssueSource.Customer, Severity.Major, "Biscuit wrap", "Delight Snacks", 286, 238, "Dryer too cold", 74_000, quality, "Lot 2207 blocked, customer informed.", ["Solvent was left in the print.", "The dryer ran at 48 °C.", "Its alarm was switched off."], "Dryer stops the press below 60 °C", number: 3);
        Past("Granulate delivered without a certificate", IssueSource.Supplier, Severity.Minor, "LDPE granulate", "Padma Polymers", 251, 236, "Certificate missing", 0, stores, "Bags kept in quarantine.", ["The supplier forgot it.", "We never asked in the order."], "Order text asks for the certificate", number: 4, disposition: Disposition.UseAsIs);
        Past("Thickness out of tolerance on night shift", IssueSource.Internal, Severity.Minor, "LDPE film 40 µm", "", 224, 199, "No check between orders", 12_400, member, "Four rolls scrapped.", two, "Night shift trained at the machine", number: 5);
        Past("Seal opens under light pressure", IssueSource.Customer, Severity.Critical, "Milk pouch", "Aarong Dairy", 190, 178, "Sealing bar worn", 162_000, quality, "Delivery stopped, 14 pallets collected.", ["The seal was too cold on the left.", "The bar was worn by 0.4 mm.", "Nobody measures it."], "Sealing bar measured every month", number: 6, disposition: Disposition.Return);
        Past("Records of cleaning incomplete", IssueSource.Audit, Severity.Minor, "", "", 163, 131, "Form hard to use", 0, member, "Missing days written down from the shift book.", ["Three days were empty.", "The form hangs in the office."], "Form moved to the machine", number: 7, disposition: Disposition.Undecided);
        Past("Wrong colour shade on 3,000 labels", IssueSource.Internal, Severity.Minor, "Label roll", "", 128, 109, "Sample too old", 21_300, member, "Rolls blocked.", ["The sample had faded.", "It was four years old."], "Samples get a date and are replaced yearly", number: 8);
        Past("Barcode not readable at the till", IssueSource.Customer, Severity.Major, "Biscuit wrap", "Delight Snacks", 47, 15, "Print not checked with a scanner", 58_000, quality, "Remaining stock scanned one by one.", ["The bars had run together.", "Too much ink.", "The check was by eye only."], "Barcode check added to SOP-11", number: 9, result: "Four orders since, all read at the first try.");
        Past("Film tears at the core", IssueSource.Internal, Severity.Minor, "LDPE film 25 µm", "", 38, null, "No check between orders", 8_800, member, "Rolls 301 to 306 blocked.", two, "Winding tension written on the order sheet", IssueStatus.Checking, 10, due: 20, check: 0);
        Past("Hair found in a bag", IssueSource.Customer, Severity.Critical, "Bread bags", "Purbani Foods", 9, null, "", 0, quality, "Lot 2391 blocked in the store and at the customer.", ["Somebody worked without a hair net.", "The box at the door was empty."], "", IssueStatus.Contained, 11, due: 5);
        Past("Granulate delivered damp", IssueSource.Supplier, Severity.Major, "LDPE granulate", "Padma Polymers", 21, null, "Pallets stood in the rain", 15_000, stores, "Delivery refused, 2 pallets in quarantine.", ["The bags were wet.", "The truck was open.", "We did not say that it must be closed."], "Agree on closed trucks in writing", IssueStatus.Acting, 12, Disposition.Return, due: -2);
        Past("Glue on the outside of the bag", IssueSource.Internal, Severity.Minor, "Paper bag 5 kg", "", 0.6, null, "", 0, quality, "", [], "", IssueStatus.Open, 13, Disposition.Undecided, due: 59);

        Question Q(string topic, string text, Verdict v = Verdict.Open, string evidence = "") => new(topic, text, v, evidence);
        Question[] plain = [Q("Documents", "Do people work by the version in force?"), Q("Documents", "Are old printouts removed?"), Q("People", "Can operators explain what they check, and why?"), Q("People", "Is new staff shown the work before doing it alone?"), Q("Machines", "Are checks before the start written down?"), Q("Machines", "Is worn equipment reported and followed up?"), Q("Material", "Is blocked material clearly kept apart?"), Q("Material", "Can a roll be traced back to its granulate?"), Q("Measuring", "Do instruments show a valid calibration?"), Q("Hygiene", "Are hair nets and gloves worn where they have to be?")];
        Add(new AuditTemplate { Name = "Production, internal", Questions = plain });
        Add(new AuditTemplate { Name = "Supplier visit", Questions = [Q("Company", "Is a certificate valid for what we buy?"), Q("Material", "Is our material kept dry and apart?"), Q("Process", "Can they show the checks of our last delivery?"), Q("Process", "What do they do with a complaint from us?"), Q("Delivery", "How is it packed and loaded?")] });
        Verdict[] found = [Verdict.Fine, Verdict.Observation, Verdict.Fine, Verdict.Fine, Verdict.Minor, Verdict.Fine, Verdict.Fine, Verdict.Fine, Verdict.Fine, Verdict.NotApplicable];
        Add(new Audit { Number = 1, Title = "Production hall 1", Scope = "Extrusion and printing", LeadId = lab.Id, PlannedOn = Day(-164), DoneAt = Ago(163), Summary = "People know their work and explain it well. Records of cleaning have gaps.", Questions = [.. plain.Select((q, i) => q with { Verdict = found[i], Evidence = found[i] switch { Verdict.Fine => "Seen at line 1 and line 3, two people asked.", Verdict.Observation => "One old printout in a drawer, not in use.", Verdict.Minor => "Three days without an entry in June.", _ => "" }, IssueId = found[i] == Verdict.Minor ? _rows.OfType<Issue>().First(x => x.Number == 7).Id : null })] });
        Say(170, quality, "audit.plan", "#1", "Production hall 1");
        Say(163, lab, "audit.done", "#1", "Production hall 1");
        Add(new Audit { Number = 2, Title = "Production hall 2", Scope = "Bag making, both shifts", LeadId = quality.Id, PlannedOn = Day(6), Questions = [.. plain.Select((q, i) => i < 3 ? q with { Verdict = Verdict.Fine, Evidence = "Checked at the bag machine." } : q)] });
        Say(20, quality, "audit.plan", "#2", "Production hall 2");
        Add(new Audit { Number = 3, Title = "Padma Polymers", Scope = "Visit after two complaints", LeadId = stores.Id, PlannedOn = Day(34), Questions = [Q("Company", "Is a certificate valid for what we buy?"), Q("Material", "Is our material kept dry and apart?"), Q("Delivery", "How is it packed and loaded?")] });
        Say(18, quality, "audit.plan", "#3", "Padma Polymers");

        void Tool(string code, string name, string place, string unit, decimal tolerance, int months, int dueIn, decimal[] at, bool failed = false)
        {
            var i = Add(new Instrument { Code = code, Name = name, Place = place, Unit = unit, Tolerance = tolerance, EveryMonths = months, DueOn = Day(dueIn), State = failed ? InstrumentState.Blocked : InstrumentState.InUse });
            for (var round = 2; round >= 1; round--)
            {
                var ago = months * 30 * round - dueIn;
                if (ago > 700) continue;
                var bad = failed && round == 1;
                Add(new Calibration { InstrumentId = i.Id, On = Day(-ago), By = "Dhaka Calibration Lab", Certificate = $"DCL-{4000 + ago}", Passed = !bad, Points = [.. at.Select((r, n) => new CalibrationPoint(r, r + tolerance * (bad && n == 1 ? 1.8m : 0.3m * (n % 2 == 0 ? 1 : -1))))] });
                Say(ago, lab, bad ? "instrument.failed" : "instrument.passed", code, $"{Day(-ago):yyyy-MM-dd}");
            }
        }
        Tool("MIC-01", "Micrometer 0–25 mm", "Laboratory", "mm", 0.004m, 12, 190, [5, 12.5m, 25]);
        Tool("MIC-02", "Micrometer 0–25 mm", "Line 3", "mm", 0.004m, 12, 17, [5, 12.5m, 25]);
        Tool("BAL-01", "Laboratory balance", "Laboratory", "g", 0.02m, 6, 84, [10, 100, 200]);
        Tool("BAL-02", "Floor scale", "Stores", "kg", 0.5m, 12, -13, [50, 250, 500]);
        Tool("THM-04", "Dryer thermometer", "Press 2", "°C", 1m, 6, 60, [40, 60, 80], failed: true);
        Tool("TEN-01", "Tensile tester", "Laboratory", "N", 0.5m, 12, 240, [10, 50, 100]);

        void Paper(string name, string holder, string number, string issuer, int left) { Add(new Certificate { Name = name, Holder = holder, Number = number, Issuer = issuer, ValidUntil = Day(left) }); Say(200 - left % 90, quality, "certificate.add", name, holder); }
        Paper("Food contact declaration", "Padma Polymers", "FC-2291", "Padma Polymers", 28);
        Paper("Quality management certificate", "Meghna Packaging", "QMS-88410", "Nordic Assurance", 410);
        Paper("Fire safety licence", "Meghna Packaging", "FS/1207", "Fire service", 96);
        Paper("Quality management certificate", "Teesta Inks", "QMS-51733", "Baltic Cert", -4);
        Paper("Food contact declaration", "Teesta Inks", "FC-2140", "Teesta Inks", 251);
    }

    private void Joinery()
    {
        _company = Add(new Company { Name = "Lahti Joinery", Currency = "EUR", TimeZone = "Europe/Helsinki", Since = Ago(8), TrialEndsOn = Day(6) });
        var owner = Person("owner@lahti.demo", "Aino Laine", Role.Owner, "Owner");
        Say(8, owner, "company.start", _company.Name);
        var d = Add(new Document { Code = "WI-1", Title = "Finishing table tops", OwnerId = owner.Id });
        Add(new DocumentVersion { DocumentId = d.Id, Major = 1, Minor = 0, AuthorId = owner.Id, StartedAt = Ago(5), Body = "Sand with 180, then 240." });
        Say(5, owner, "document.add", d.Code, d.Title);
        Add(new Issue { Number = 1, Title = "Scratch on a delivered table", Source = IssueSource.Customer, ReportedBy = owner.Name, At = Ago(2), OwnerId = owner.Id, DueOn = Day(58) });
        Say(2, owner, "issue.report", "#1", "Scratch on a delivered table");
    }
}
