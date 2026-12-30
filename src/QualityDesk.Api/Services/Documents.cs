using System.Security.Cryptography;
using System.Text;
using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record DocumentRow(Guid Id, string Code, string Title, string Category, string Owner, Guid OwnerId, string? Version, VersionStatus? Status, DateOnly? EffectiveOn, DateOnly? ReviewOn, DueState Review, VersionStatus? Coming, bool ToRead);
public sealed record ApprovalView(Guid UserId, string Name, string JobTitle, bool? Approved, string Comment, DateTimeOffset? At, string Seal);
public sealed record VersionView(Guid Id, string Name, VersionStatus Status, Guid AuthorId, string Author, DateTimeOffset StartedAt, string Changes, string Body, DateOnly? EffectiveOn, DateOnly? EndedOn, IReadOnlyList<ApprovalView> Approvals, IReadOnlyList<FileView> Files, int Read, int Readers);
public sealed record ReaderView(Guid UserId, string Name, DateTimeOffset? ReadAt, DateOnly AskedOn);
public sealed record DocumentDetail(DocumentRow Document, int ReviewMonths, IReadOnlyList<Guid> Readers, IReadOnlyList<VersionView> Versions, IReadOnlyList<ReaderView> Reading, bool CanEdit);
public sealed record DocumentInput(string Code, string Title, string? Category, Guid OwnerId, int ReviewMonths, IReadOnlyList<Guid>? Readers);
public sealed record DraftInput(string? Changes, string? Body, DateOnly? EffectiveOn);
public sealed record NewVersion(bool Correction);
public sealed record ReviewInput(IReadOnlyList<Guid> Approvers);
public sealed record DecisionInput(bool Approve, string? Comment, string Password);

public static class Documents
{
    public static string Name(this DocumentVersion v) => $"{v.Major}.{v.Minor}";

    /// <summary>What a signature stands for: the text, the note on what changed, and the files, down to the last byte.</summary>
    private static async Task<string> Seal(Ctx c, DocumentVersion v)
    {
        var files = await c.Db.List(c.Db.Query<StoredFile>().Where(f => f.VersionId == v.Id));
        var parts = new List<string> { v.DocumentId.ToString(), v.Name(), v.Changes, v.Body };
        foreach (var f in files.OrderBy(f => f.Id)) parts.Add($"{f.Name}:{Convert.ToHexString(SHA256.HashData((await c.Find<FileContent>(f.Id, "file")).Bytes))}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\0", parts))));
    }

    /// <summary>Everybody sees what is in force. Unfinished versions are for those who work on them.</summary>
    public static async Task Visible(Ctx c, DocumentVersion v, string what)
    {
        if (c.Manages || c.Role == Role.Auditor || v.Status == VersionStatus.Effective || v.AuthorId == c.UserId) return;
        if (await c.Db.Count(c.Db.Query<Approval>().Where(a => a.VersionId == v.Id && a.UserId == c.UserId)) == 0) throw new NotFoundException(what);
    }

    public static async Task<IReadOnlyList<DocumentRow>> List(Ctx c)
    {
        var documents = await c.Db.List(c.Db.Query<Document>().OrderBy(d => d.Code));
        return await Rows(c, documents, await c.Db.List(c.Db.Query<DocumentVersion>().Where(v => v.Status != VersionStatus.Replaced)));
    }

    private static async Task<IReadOnlyList<DocumentRow>> Rows(Ctx c, IReadOnlyList<Document> documents, IReadOnlyList<DocumentVersion> versions)
    {
        var people = await People(c);
        var mine = versions.ToLookup(v => v.DocumentId);
        var unread = (await c.Db.List(c.Db.Query<Reading>().Where(r => r.UserId == c.UserId && r.ReadAt == null).Select(r => r.VersionId))).ToHashSet();
        var approving = (await c.Db.List(c.Db.Query<Approval>().Where(a => a.UserId == c.UserId).Select(a => a.VersionId))).ToHashSet();
        var sees = c.Manages || c.Role == Role.Auditor;
        return [.. documents.Select(d =>
        {
            var now = mine[d.Id].FirstOrDefault(v => v.Status == VersionStatus.Effective) ?? mine[d.Id].FirstOrDefault(v => v.Status == VersionStatus.Withdrawn);
            var coming = mine[d.Id].FirstOrDefault(v => v.Status is not (VersionStatus.Effective or VersionStatus.Withdrawn) && (sees || v.AuthorId == c.UserId || approving.Contains(v.Id)));
            return (Row: new DocumentRow(d.Id, d.Code, d.Title, d.Category, people.GetValueOrDefault(d.OwnerId)?.Name ?? "", d.OwnerId, now?.Name(), now?.Status, now?.EffectiveOn, d.ReviewOn,
                now?.Status == VersionStatus.Effective ? InstrumentRules.Due(d.ReviewOn, c.Today) : DueState.Fine, coming?.Status, now is not null && unread.Contains(now.Id)), Sees: sees || now is not null || coming is not null);
        }).Where(x => x.Sees).Select(x => x.Row)];
    }

    internal static async Task<Dictionary<Guid, User>> People(Ctx c) => (await c.Db.List(c.Db.Query<User>())).ToDictionary(u => u.Id);

    public static async Task<DocumentDetail> Get(Ctx c, Guid id)
    {
        var d = await c.Find<Document>(id, "document");
        var versions = await c.Db.List(c.Db.Query<DocumentVersion>().Where(v => v.DocumentId == id).OrderByDescending(v => v.Major).ThenByDescending(v => v.Minor));
        var ids = versions.Select(v => v.Id).ToList();
        var approvals = (await c.Db.List(c.Db.Query<Approval>().Where(a => ids.Contains(a.VersionId)))).ToLookup(a => a.VersionId);
        var files = (await c.Db.List(c.Db.Query<StoredFile>().Where(f => f.VersionId != null && ids.Contains(f.VersionId.Value)))).ToLookup(f => f.VersionId!.Value, f => new FileView(f.Id, f.Name, f.Type, f.Size, f.At, f.By));
        var readings = (await c.Db.List(c.Db.Query<Reading>().Where(r => ids.Contains(r.VersionId)))).ToLookup(r => r.VersionId);
        var people = await People(c);
        var sees = c.Manages || c.Role == Role.Auditor;
        var shown = versions.Where(v => sees || v.Status == VersionStatus.Effective || v.AuthorId == c.UserId || approvals[v.Id].Any(a => a.UserId == c.UserId)).ToList();
        var row = await Rows(c, [d], versions) is [var only] ? only : throw new NotFoundException("document");
        var now = versions.Find(v => v.Status == VersionStatus.Effective);
        return new(row, d.ReviewMonths, d.Readers,
            [.. shown.Select(v => new VersionView(v.Id, v.Name(), v.Status, v.AuthorId, people[v.AuthorId].Name, v.StartedAt, v.Changes, v.Body, v.EffectiveOn, v.EndedOn,
                [.. approvals[v.Id].OrderBy(a => a.At ?? DateTimeOffset.MaxValue).Select(a => new ApprovalView(a.UserId, people[a.UserId].Name, people[a.UserId].JobTitle, a.Approved, a.Comment, a.At, a.ContentHash))], [.. files[v.Id]], readings[v.Id].Count(r => r.ReadAt is not null), readings[v.Id].Count()))],
            now is null || !sees && d.OwnerId != c.UserId ? [] : [.. readings[now.Id].Select(r => new ReaderView(r.UserId, people[r.UserId].Name, r.ReadAt, r.AskedOn)).OrderBy(r => r.ReadAt is not null).ThenBy(r => r.Name)],
            c.Manages || d.OwnerId == c.UserId);
    }

    public static async Task<Guid> Save(Ctx c, Guid? id, DocumentInput input)
    {
        if (input.ReviewMonths is < 1 or > 120) throw new RuleException("document.review");
        var people = await People(c);
        if (!people.TryGetValue(input.OwnerId, out var owner) || !owner.Active || owner.Role == Role.Auditor) throw new RuleException("document.owner");
        List<Guid> readers = [.. (input.Readers ?? []).Distinct()];
        if (readers.Any(r => !people.ContainsKey(r))) throw new NotFoundException("user");
        Document d;
        if (id is { } known)
        {
            d = await c.Find<Document>(known, "document");
            if (d.ReviewOn is not null && d.ReviewMonths != input.ReviewMonths) d.ReviewOn = d.ReviewOn.Value.AddMonths(input.ReviewMonths - d.ReviewMonths);
            // Whoever is added has to read the version that is in force, too.
            if (await c.Db.First(c.Db.Query<DocumentVersion>().Where(v => v.DocumentId == d.Id && v.Status == VersionStatus.Effective)) is { } now) await Ask(c, now, readers);
        }
        else
        {
            Plans.CheckRoom(c.Limits.Documents, await c.Db.Count(c.Db.Query<Document>()), "documents");
            d = c.Db.Add(new Document { Code = Guard.Code(input.Code, "document.code"), Title = "", OwnerId = input.OwnerId });
            c.Db.Add(new DocumentVersion { DocumentId = d.Id, Major = 1, Minor = 0, AuthorId = c.UserId!.Value, StartedAt = c.Now });
        }
        (d.Title, d.Category, d.OwnerId, d.ReviewMonths, d.Readers) = (Guard.Text(input.Title, 160, "document.title"), Guard.Optional(input.Category, 60, "text.long"), input.OwnerId, input.ReviewMonths, readers);
        c.Note(id is null ? "document.add" : "document.change", d.Code, d.Title);
        return d.Id;
    }

    private static async Task Ask(Ctx c, DocumentVersion v, IEnumerable<Guid> readers)
    {
        var asked = (await c.Db.List(c.Db.Query<Reading>().Where(r => r.VersionId == v.Id).Select(r => r.UserId))).ToHashSet();
        foreach (var reader in readers.Where(r => !asked.Contains(r))) c.Db.Add(new Reading { VersionId = v.Id, UserId = reader, AskedOn = c.Today });
    }

    private static async Task<(Document Document, DocumentVersion Version)> Mine(Ctx c, Guid version)
    {
        var v = await c.Find<DocumentVersion>(version, "version");
        var d = await c.Find<Document>(v.DocumentId, "document");
        if (!c.Manages && v.AuthorId != c.UserId && d.OwnerId != c.UserId) throw new RuleException("forbidden");
        return (d, v);
    }

    public static async Task<Guid> Start(Ctx c, Guid document, NewVersion input)
    {
        var d = await c.Find<Document>(document, "document");
        if (!c.Manages && d.OwnerId != c.UserId) throw new RuleException("forbidden");
        var versions = await c.Db.List(c.Db.Query<DocumentVersion>().Where(v => v.DocumentId == d.Id));
        if (versions.Any(v => v.Status is VersionStatus.Draft or VersionStatus.InReview or VersionStatus.Rejected or VersionStatus.Approved)) throw new RuleException("document.oneAtATime");
        var last = versions.MaxBy(v => (v.Major, v.Minor))!;
        var (major, minor) = DocumentRules.Next(last.Major, last.Minor, input.Correction);
        var v = c.Db.Add(new DocumentVersion { DocumentId = d.Id, Major = major, Minor = minor, AuthorId = c.UserId!.Value, StartedAt = c.Now, Body = last.Body });
        c.Note("document.draft", d.Code, v.Name());
        return v.Id;
    }

    public static async Task<bool> Write(Ctx c, Guid version, DraftInput input)
    {
        var (d, v) = await Mine(c, version);
        if (!v.Status.CanEdit()) throw new RuleException("document.locked");
        (v.Changes, v.Body, v.EffectiveOn) = (Guard.Optional(input.Changes, 2000, "text.long"), Guard.Optional(input.Body, 100_000, "text.long"), input.EffectiveOn);
        c.Note("document.write", d.Code, v.Name());
        return true;
    }

    public static async Task<FileView> AddFile(Ctx c, Guid version, FileInput input)
    {
        var (d, v) = await Mine(c, version);
        if (!v.Status.CanEdit()) throw new RuleException("document.locked");
        var f = Files.Store(c, input, version: v.Id);
        c.Note("file.add", d.Code, f.Name);
        return new(f.Id, f.Name, f.Type, f.Size, f.At, f.By);
    }

    public static async Task<bool> Submit(Ctx c, Guid version, ReviewInput input)
    {
        var (d, v) = await Mine(c, version);
        DocumentRules.CheckStep(v.Status, VersionStatus.InReview);
        if (v.Body.Length == 0 && await c.Db.Count(c.Db.Query<StoredFile>().Where(f => f.VersionId == v.Id)) == 0) throw new RuleException("document.empty");
        if ((v.Major, v.Minor) != (1, 0) && v.Changes.Length == 0) throw new RuleException("document.changes");
        DocumentRules.CheckApprovers(v.AuthorId, input.Approvers);
        var people = await People(c);
        if (input.Approvers.Any(a => !people.TryGetValue(a, out var p) || !p.Active || p.Role == Role.Auditor)) throw new RuleException("document.approver");
        // A second round starts with clean sheets. What was said in the first one stays in the record.
        foreach (var old in await c.Db.List(c.Db.Query<Approval>().Where(a => a.VersionId == v.Id))) c.Db.Remove(old);
        foreach (var a in input.Approvers) c.Db.Add(new Approval { VersionId = v.Id, UserId = a });
        v.Status = VersionStatus.InReview;
        c.Note("document.submit", d.Code, v.Name());
        return true;
    }

    /// <summary>Signs. The password is asked for again, so that an unlocked screen is not enough.</summary>
    public static async Task<VersionStatus> Decide(Ctx c, Guid version, DecisionInput input)
    {
        var v = await c.Find<DocumentVersion>(version, "version");
        var d = await c.Find<Document>(v.DocumentId, "document");
        var mine = await c.Db.First(c.Db.Query<Approval>().Where(a => a.VersionId == v.Id && a.UserId == c.UserId)) ?? throw new RuleException("forbidden");
        if (v.Status != VersionStatus.InReview || mine.Approved is not null) throw new RuleException("document.notAsked");
        if (!Passwords.Verify(await c.Find<User>(c.UserId!.Value, "user"), input.Password ?? "")) throw new RuleException("user.currentPassword");
        (mine.Approved, mine.At, mine.Comment, mine.ContentHash) = (input.Approve, c.Now, input.Approve ? Guard.Optional(input.Comment, 1000, "text.long") : Guard.Text(input.Comment, 1000, "document.why"), await Seal(c, v));
        c.Note(input.Approve ? "document.approve" : "document.reject", d.Code, v.Name(), mine.ContentHash[..12]);
        if (!input.Approve) v.Status = VersionStatus.Rejected;
        else if (await c.Db.Count(c.Db.Query<Approval>().Where(a => a.VersionId == v.Id && a.Id != mine.Id && a.Approved != true)) == 0)
        {
            v.Status = VersionStatus.Approved;
            v.EffectiveOn ??= c.Today;
            if (v.EffectiveOn <= c.Today) await Release(c, d, v);
        }
        return v.Status;
    }

    private static async Task Release(Ctx c, Document d, DocumentVersion v)
    {
        foreach (var old in await c.Db.List(c.Db.Query<DocumentVersion>().Where(o => o.DocumentId == d.Id && o.Status == VersionStatus.Effective))) (old.Status, old.EndedOn) = (VersionStatus.Replaced, c.Today);
        (v.Status, v.EffectiveOn, d.ReviewOn) = (VersionStatus.Effective, c.Today, c.Today.AddMonths(d.ReviewMonths));
        await Ask(c, v, d.Readers);
        c.Note("document.release", d.Code, v.Name());
    }

    /// <summary>Puts approved versions into force on their day.</summary>
    public static async Task<bool> ReleaseNext(Ctx c)
    {
        if (await c.Db.First(c.Db.Query<DocumentVersion>().Where(v => v.Status == VersionStatus.Approved && v.EffectiveOn <= c.Today).OrderBy(v => v.EffectiveOn)) is not { } v) return false;
        await Release(c, await c.Find<Document>(v.DocumentId, "document"), v);
        return true;
    }

    public static async Task<bool> Withdraw(Ctx c, Guid document)
    {
        var d = await c.Find<Document>(document, "document");
        var v = await c.Db.First(c.Db.Query<DocumentVersion>().Where(v => v.DocumentId == d.Id && v.Status == VersionStatus.Effective)) ?? throw new RuleException("document.notInForce");
        (v.Status, v.EndedOn, d.ReviewOn) = (VersionStatus.Withdrawn, c.Today, null);
        foreach (var r in await c.Db.List(c.Db.Query<Reading>().Where(r => r.VersionId == v.Id && r.ReadAt == null))) c.Db.Remove(r);
        c.Note("document.withdraw", d.Code, v.Name());
        return true;
    }

    /// <summary>Somebody looked, and it is still right as it is.</summary>
    public static async Task<bool> Confirm(Ctx c, Guid document)
    {
        var d = await c.Find<Document>(document, "document");
        if (!c.Manages && d.OwnerId != c.UserId) throw new RuleException("forbidden");
        if (d.ReviewOn is null) throw new RuleException("document.notInForce");
        d.ReviewOn = c.Today.AddMonths(d.ReviewMonths);
        c.Note("document.confirm", d.Code);
        return true;
    }

    public static async Task<bool> Read(Ctx c, Guid version)
    {
        var r = await c.Db.First(c.Db.Query<Reading>().Where(r => r.VersionId == version && r.UserId == c.UserId)) ?? throw new RuleException("document.notReader");
        if (r.ReadAt is not null) return true;
        r.ReadAt = c.Now;
        var v = await c.Find<DocumentVersion>(version, "version");
        c.Note("document.read", (await c.Find<Document>(v.DocumentId, "document")).Code, v.Name());
        return true;
    }
}
