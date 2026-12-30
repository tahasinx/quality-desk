using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record InstrumentRow(Guid Id, string Code, string Name, string Place, string Unit, decimal Tolerance, int EveryMonths, DateOnly? DueOn, DueState Due, InstrumentState State);
public sealed record CalibrationView(Guid Id, DateOnly On, string By, string Certificate, IReadOnlyList<CalibrationPoint> Points, bool Passed, Guid? IssueId, IReadOnlyList<FileView> Files);
public sealed record InstrumentDetail(InstrumentRow Instrument, IReadOnlyList<CalibrationView> Calibrations);
public sealed record InstrumentInput(string Code, string Name, string? Place, string? Unit, decimal Tolerance, int EveryMonths, InstrumentState State = InstrumentState.InUse);
public sealed record CalibrationInput(DateOnly On, string By, string? Certificate, IReadOnlyList<CalibrationPoint> Points, FileInput? File);
public sealed record CertificateView(Guid Id, string Name, string Holder, string Number, string Issuer, DateOnly ValidUntil, DueState Due, IReadOnlyList<FileView> Files);
public sealed record CertificateInput(string Name, string Holder, string? Number, string? Issuer, DateOnly ValidUntil, FileInput? File);

public static class Instruments
{
    private static InstrumentRow Row(Ctx c, Instrument i) => new(i.Id, i.Code, i.Name, i.Place, i.Unit, i.Tolerance, i.EveryMonths, i.DueOn, i.State == InstrumentState.Retired ? DueState.Fine : i.DueOn is null ? DueState.Overdue : InstrumentRules.Due(i.DueOn, c.Today), i.State);

    public static async Task<IReadOnlyList<InstrumentRow>> List(Ctx c) => [.. (await c.Db.List(c.Db.Query<Instrument>())).Select(i => Row(c, i)).OrderBy(i => i.State == InstrumentState.Retired).ThenBy(i => i.DueOn ?? DateOnly.MinValue).ThenBy(i => i.Code, StringComparer.Ordinal)];

    public static async Task<InstrumentDetail> Get(Ctx c, Guid id)
    {
        var i = await c.Find<Instrument>(id, "instrument");
        var done = await c.Db.List(c.Db.Query<Calibration>().Where(x => x.InstrumentId == id).OrderByDescending(x => x.On));
        var ids = done.Select(x => x.Id).ToList();
        var files = (await c.Db.List(c.Db.Query<StoredFile>().Where(f => f.CalibrationId != null && ids.Contains(f.CalibrationId.Value)))).ToLookup(f => f.CalibrationId!.Value, f => new FileView(f.Id, f.Name, f.Type, f.Size, f.At, f.By));
        return new(Row(c, i), [.. done.Select(x => new CalibrationView(x.Id, x.On, x.By, x.Certificate, x.Points, x.Passed, x.IssueId, [.. files[x.Id]]))]);
    }

    public static async Task<Guid> Save(Ctx c, Guid? id, InstrumentInput input)
    {
        if (input.Tolerance <= 0) throw new RuleException("instrument.tolerance");
        if (input.EveryMonths is < 1 or > 120) throw new RuleException("instrument.every");
        var i = id is { } known ? await c.Find<Instrument>(known, "instrument") : c.Db.Add(new Instrument { Code = Guard.Code(input.Code, "instrument.code"), Name = "", Tolerance = input.Tolerance, EveryMonths = input.EveryMonths });
        if (i.DueOn is not null && i.EveryMonths != input.EveryMonths) i.DueOn = i.DueOn.Value.AddMonths(input.EveryMonths - i.EveryMonths);
        (i.Name, i.Place, i.Unit, i.Tolerance, i.EveryMonths, i.State) = (Guard.Text(input.Name, 120, "instrument.name"), Guard.Optional(input.Place, 80, "text.long"), Guard.Optional(input.Unit, 10, "text.long"), input.Tolerance, input.EveryMonths, input.State);
        c.Note(id is null ? "instrument.add" : "instrument.change", i.Code, i.Name);
        return i.Id;
    }

    /// <summary>
    /// An instrument that fails is blocked at once, and an issue asks the question that is easily forgotten: what was
    /// measured with it since it was last right?
    /// </summary>
    public static async Task<bool> Calibrate(Ctx c, Guid id, CalibrationInput input)
    {
        var i = await c.Find<Instrument>(id, "instrument");
        if (i.State == InstrumentState.Retired) throw new RuleException("instrument.retired");
        if (input.On > c.Today) throw new RuleException("instrument.future");
        var last = await c.Db.First(c.Db.Query<Calibration>().Where(x => x.InstrumentId == id).OrderByDescending(x => x.On));
        if (last is not null && input.On < last.On) throw new RuleException("instrument.older");
        var passed = InstrumentRules.Passes(input.Points ?? [], i.Tolerance);
        var x = c.Db.Add(new Calibration { InstrumentId = id, On = input.On, By = Guard.Text(input.By, 120, "instrument.by"), Certificate = Guard.Optional(input.Certificate, 80, "text.long"), Points = input.Points!, Passed = passed });
        if (input.File is not null) Files.Store(c, input.File, calibration: x.Id);
        c.Note(passed ? "instrument.passed" : "instrument.failed", i.Code, input.On.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        if (passed) (i.State, i.DueOn) = (InstrumentState.InUse, input.On.AddMonths(i.EveryMonths));
        else
        {
            i.State = InstrumentState.Blocked;
            var since = last?.On.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "?";
            var issue = await Issues.Report(c, new($"{i.Code} {i.Name}", $"{since} – {input.On:yyyy-MM-dd}", IssueSource.Calibration, Severity.Major, i.Code, 0, null, null));
            x.IssueId = issue.Id;
        }
        return passed;
    }

    public static async Task<IReadOnlyList<CertificateView>> Certificates(Ctx c)
    {
        var files = (await c.Db.List(c.Db.Query<StoredFile>().Where(f => f.CertificateId != null))).ToLookup(f => f.CertificateId!.Value, f => new FileView(f.Id, f.Name, f.Type, f.Size, f.At, f.By));
        return [.. (await c.Db.List(c.Db.Query<Certificate>().OrderBy(x => x.ValidUntil))).Select(x => new CertificateView(x.Id, x.Name, x.Holder, x.Number, x.Issuer, x.ValidUntil, InstrumentRules.Due(x.ValidUntil, c.Today, 60), [.. files[x.Id].OrderByDescending(f => f.At)]))];
    }

    public static async Task<Guid> SaveCertificate(Ctx c, Guid? id, CertificateInput input)
    {
        var x = id is { } known ? await c.Find<Certificate>(known, "certificate") : c.Db.Add(new Certificate { Name = "", Holder = "", ValidUntil = input.ValidUntil });
        (x.Name, x.Holder, x.Number, x.Issuer, x.ValidUntil) = (Guard.Text(input.Name, 120, "certificate.name"), Guard.Text(input.Holder, 120, "certificate.holder"), Guard.Optional(input.Number, 80, "text.long"), Guard.Optional(input.Issuer, 120, "text.long"), input.ValidUntil);
        if (input.File is not null) Files.Store(c, input.File, certificate: x.Id);
        c.Note(id is null ? "certificate.add" : "certificate.change", x.Name, x.Holder);
        return x.Id;
    }
}
