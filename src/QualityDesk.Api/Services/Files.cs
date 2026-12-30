using QualityDesk.Api.Data;
using QualityDesk.Domain;

namespace QualityDesk.Api.Services;

public sealed record FileInput(string Name, string Data);
public sealed record FileView(Guid Id, string Name, string Type, int Size, DateTimeOffset At, string By);

public static class Files
{
    public const int Largest = 5 * 1024 * 1024;

    /// <summary>The kind of file is read from its first bytes. What the browser says about it is not trusted.</summary>
    private static string? TypeOf(byte[] b) => b switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        [0x25, 0x50, 0x44, 0x46, 0x2D, ..] => "application/pdf",
        _ => null,
    };

    public static StoredFile Store(Ctx c, FileInput input, Guid? version = null, Guid? issue = null, Guid? calibration = null, Guid? certificate = null)
    {
        // Base64 is a third longer than what it holds. Refused before any memory is spent on it.
        if (string.IsNullOrEmpty(input.Data) || input.Data.Length > Largest * 4L / 3 + 4) throw new RuleException("file.size", Largest / 1024 / 1024);
        byte[] bytes;
        try { bytes = Convert.FromBase64String(input.Data); }
        catch (FormatException) { throw new RuleException("file.type"); }
        var type = TypeOf(bytes) ?? throw new RuleException("file.type");
        if (c.Company.FileBytes + bytes.Length > c.Limits.FileBytes) throw new RuleException("plan.filesLimit", c.Limits.FileBytes / 1024 / 1024);
        c.Company.FileBytes += bytes.Length;
        var name = Guard.Text(Path.GetFileName(input.Name ?? ""), 120, "file.name");
        var file = c.Db.Add(new StoredFile { VersionId = version, IssueId = issue, CalibrationId = calibration, CertificateId = certificate, Name = name, Type = type, Size = bytes.Length, At = c.Now, By = c.By });
        c.Db.Add(new FileContent { Id = file.Id, Bytes = bytes });
        return file;
    }

    public static async Task<(StoredFile File, byte[] Bytes)> Read(Ctx c, Guid id)
    {
        var file = await c.Find<StoredFile>(id, "file");
        if (file.VersionId is { } version) await Documents.Visible(c, await c.Find<DocumentVersion>(version, "file"), "file");
        return (file, (await c.Find<FileContent>(id, "file")).Bytes);
    }

    /// <summary>Only what nobody has signed or relied on yet may go.</summary>
    public static async Task<bool> Delete(Ctx c, Guid id)
    {
        var file = await c.Find<StoredFile>(id, "file");
        if (file.VersionId is not { } known) throw new RuleException("file.kept");
        var version = await c.Find<DocumentVersion>(known, "version");
        if (!version.Status.CanEdit() || version.AuthorId != c.UserId && !c.Manages) throw new RuleException("file.kept");
        c.Db.Remove(await c.Find<FileContent>(id, "file"));
        c.Db.Remove(file);
        c.Company.FileBytes = Math.Max(0, c.Company.FileBytes - file.Size);
        c.Note("file.delete", file.Name);
        return true;
    }

    public static async Task<IReadOnlyList<FileView>> Of(Ctx c, IQueryable<StoredFile> files) => [.. (await c.Db.List(files.OrderByDescending(f => f.At))).Select(f => new FileView(f.Id, f.Name, f.Type, f.Size, f.At, f.By))];
}
