using System.Linq.Expressions;
using QualityDesk.Domain;

namespace QualityDesk.Api.Data;

/// <summary>Version goes up with every change. Two people changing the same row at once cannot overwrite each other.</summary>
public abstract class Row
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public int Version { get; set; }
}

/// <summary>Belongs to one company. The session fills in which, so no service can get it wrong.</summary>
public abstract class CompanyRow : Row
{
    public Guid CompanyId { get; set; }
}

/// <summary>Quality runs the system. A member works with it. An auditor, often from outside, reads everything and changes nothing.</summary>
public enum Role { Owner, Quality, Member, Auditor, Platform }

public sealed class Company : Row
{
    public required string Name { get; set; }
    public required string Currency { get; set; }
    public required string TimeZone { get; set; }
    public PlanName Plan { get; set; } = PlanName.Free;
    public PlanName? AskedFor { get; set; }
    public DateOnly? TrialEndsOn { get; set; }
    public bool Suspended { get; set; }
    public required DateTimeOffset Since { get; init; }
    public long FileBytes { get; set; }
    /// <summary>The number and the hash of the newest line of the record. See <see cref="Chain"/>.</summary>
    public long RecordNumber { get; set; }
    public string RecordHash { get; set; } = Chain.Start;
}

/// <summary>An account. Staff of the service itself have no company.</summary>
public sealed class User : Row
{
    public Guid? CompanyId { get; init; }
    public required string Email { get; init; }
    public required string Name { get; set; }
    public required Role Role { get; set; }
    public string JobTitle { get; set; } = "";
    public bool Active { get; set; } = true;
    public string PasswordHash { get; set; } = "";
    /// <summary>Changes with the password and the role, which signs out every session opened before.</summary>
    public Guid Stamp { get; set; } = Guid.NewGuid();
}

/// <summary>Only a hash of the link's secret is kept, so the database does not hold anything that opens a door.</summary>
public sealed class Invite : CompanyRow
{
    public required string SecretHash { get; init; }
    public required string Email { get; init; }
    public required Role Role { get; init; }
    public required DateTimeOffset EndsAt { get; init; }
    public DateTimeOffset? UsedAt { get; set; }
}

public sealed class ApiKey : CompanyRow
{
    public required string Name { get; init; }
    public required string Prefix { get; init; }
    public required string SecretHash { get; init; }
    public required DateTimeOffset Since { get; init; }
    public DateTimeOffset? LastUsedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class Document : CompanyRow
{
    public required string Code { get; init; }
    public required string Title { get; set; }
    public string Category { get; set; } = "";
    public required Guid OwnerId { get; set; }
    /// <summary>How often somebody has to look whether it is still right.</summary>
    public int ReviewMonths { get; set; } = 24;
    public DateOnly? ReviewOn { get; set; }
    /// <summary>Who has to confirm having read each new version. Empty for nobody.</summary>
    public IReadOnlyList<Guid> Readers { get; set; } = [];
}

public sealed class DocumentVersion : CompanyRow
{
    public required Guid DocumentId { get; init; }
    public required int Major { get; init; }
    public required int Minor { get; init; }
    public VersionStatus Status { get; set; } = VersionStatus.Draft;
    public required Guid AuthorId { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public string Changes { get; set; } = "";
    public string Body { get; set; } = "";
    public DateOnly? EffectiveOn { get; set; }
    public DateOnly? EndedOn { get; set; }
}

/// <summary>A signature: who, when, and a hash of exactly what was signed.</summary>
public sealed class Approval : CompanyRow
{
    public required Guid VersionId { get; init; }
    public required Guid UserId { get; init; }
    public bool? Approved { get; set; }
    public string Comment { get; set; } = "";
    public DateTimeOffset? At { get; set; }
    public string ContentHash { get; set; } = "";
}

public sealed class Reading : CompanyRow
{
    public required Guid VersionId { get; init; }
    public required Guid UserId { get; init; }
    public required DateOnly AskedOn { get; init; }
    public DateTimeOffset? ReadAt { get; set; }
}

public enum IssueSource { Internal, Customer, Supplier, Audit, Calibration }
public enum Disposition { Undecided, UseAsIs, Rework, Scrap, Return }

public sealed class Issue : CompanyRow
{
    public required int Number { get; init; }
    public required string Title { get; set; }
    public string Description { get; set; } = "";
    public required IssueSource Source { get; init; }
    public Severity Severity { get; set; } = Severity.Minor;
    public string Product { get; set; } = "";
    public decimal Quantity { get; set; }
    /// <summary>The customer or supplier it is about.</summary>
    public string Partner { get; set; } = "";
    public required string ReportedBy { get; init; }
    public required DateTimeOffset At { get; init; }
    public Guid? OwnerId { get; set; }
    public IssueStatus Status { get; set; } = IssueStatus.Open;
    public DateOnly DueOn { get; set; }
    public string Containment { get; set; } = "";
    public Disposition Disposition { get; set; }
    public IReadOnlyList<string> Whys { get; set; } = [];
    public string Cause { get; set; } = "";
    public DateOnly? CheckOn { get; set; }
    public string Result { get; set; } = "";
    public long Cost { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    /// <summary>How often the check found that the actions had not helped.</summary>
    public int Reopened { get; set; }
}

public sealed class IssueAction : CompanyRow
{
    public required Guid IssueId { get; init; }
    public required string Text { get; set; }
    public required Guid OwnerId { get; set; }
    public required DateOnly DueOn { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
    public string Done { get; set; } = "";
}

public sealed class AuditTemplate : CompanyRow
{
    public required string Name { get; set; }
    public IReadOnlyList<Question> Questions { get; set; } = [];
}

public sealed class Audit : CompanyRow
{
    public required int Number { get; init; }
    public required string Title { get; set; }
    public string Scope { get; set; } = "";
    public required Guid LeadId { get; set; }
    public required DateOnly PlannedOn { get; set; }
    public IReadOnlyList<Question> Questions { get; set; } = [];
    public string Summary { get; set; } = "";
    public DateTimeOffset? DoneAt { get; set; }
}

public enum InstrumentState { InUse, Blocked, Retired }

public sealed class Instrument : CompanyRow
{
    public required string Code { get; init; }
    public required string Name { get; set; }
    public string Place { get; set; } = "";
    public string Unit { get; set; } = "";
    public required decimal Tolerance { get; set; }
    public required int EveryMonths { get; set; }
    public DateOnly? DueOn { get; set; }
    public InstrumentState State { get; set; } = InstrumentState.InUse;
}

public sealed class Calibration : CompanyRow
{
    public required Guid InstrumentId { get; init; }
    public required DateOnly On { get; init; }
    public required string By { get; init; }
    public string Certificate { get; init; } = "";
    public required IReadOnlyList<CalibrationPoint> Points { get; init; }
    public required bool Passed { get; init; }
    public Guid? IssueId { get; set; }
}

/// <summary>A certificate or licence of the company itself, or of a supplier.</summary>
public sealed class Certificate : CompanyRow
{
    public required string Name { get; set; }
    public required string Holder { get; set; }
    public string Number { get; set; } = "";
    public string Issuer { get; set; } = "";
    public required DateOnly ValidUntil { get; set; }
}

public sealed class StoredFile : CompanyRow
{
    public Guid? VersionId { get; init; }
    public Guid? IssueId { get; init; }
    public Guid? CalibrationId { get; init; }
    public Guid? CertificateId { get; init; }
    public required string Name { get; init; }
    public required string Type { get; init; }
    public required int Size { get; init; }
    public required DateTimeOffset At { get; init; }
    public required string By { get; init; }
}

/// <summary>Kept apart from the file's details, so that a list of files never drags their contents along.</summary>
public sealed class FileContent : CompanyRow
{
    public required byte[] Bytes { get; init; }
}

/// <summary>Who did what, and when. Lines are added and never changed, and each one is tied to the one before.</summary>
public sealed class Activity : CompanyRow
{
    public required long Number { get; init; }
    public required string Hash { get; init; }
    public required DateTimeOffset At { get; init; }
    public required string By { get; init; }
    public required string Action { get; init; }
    public required string Subject { get; init; }
    public IReadOnlyList<string> Values { get; init; } = [];
}

/// <summary>What must be unique, stated once for the database and for the copy in memory.</summary>
public static class Unique
{
    public sealed record Rule(Type Row, string Error, LambdaExpression Key, Func<Row, object?> Read);

    public static readonly IReadOnlyList<Rule> Rules =
    [
        On<User>("user.emailTaken", u => u.Email),
        On<Document>("document.codeTaken", d => new { d.CompanyId, d.Code }),
        On<DocumentVersion>("document.versionTaken", v => new { v.DocumentId, v.Major, v.Minor }),
        On<Approval>("document.approvalTwice", a => new { a.VersionId, a.UserId }),
        On<Reading>("document.readingTwice", r => new { r.VersionId, r.UserId }),
        On<Issue>("issue.number", i => new { i.CompanyId, i.Number }),
        On<Audit>("audit.number", a => new { a.CompanyId, a.Number }),
        On<Instrument>("instrument.codeTaken", i => new { i.CompanyId, i.Code }),
        On<Activity>("record.number", a => new { a.CompanyId, a.Number }),
        On<Invite>("invite.secret", i => i.SecretHash),
        On<ApiKey>("key.secret", k => k.SecretHash),
    ];

    private static Rule On<T>(string error, Expression<Func<T, object>> key) where T : Row
    {
        var read = key.Compile();
        return new(typeof(T), error, key, row => read((T)row));
    }
}
