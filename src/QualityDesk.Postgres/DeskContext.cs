using System.Linq.Expressions;
using System.Text.Json;
using QualityDesk.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace QualityDesk.Postgres;

/// <summary>
/// One table for each kind of row. Every query is narrowed to one company here, and a second time by the
/// database's own row security (see the Separation migration), so a mistake in one place does not open the other.
/// </summary>
public sealed class DeskContext(DbContextOptions<DeskContext> options, Guid? company = null) : DbContext(options)
{
    private readonly Guid? _company = company;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 4);
        configurationBuilder.Properties<string>().HaveMaxLength(200);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        Table<Company>(modelBuilder, "Companies", e => e.HasQueryFilter(x => _company == null || x.Id == _company));
        Table<User>(modelBuilder, "Users", e =>
        {
            e.HasQueryFilter(x => _company == null || x.CompanyId == _company);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        Owned<Invite>(modelBuilder, "Invites");
        Owned<ApiKey>(modelBuilder, "ApiKeys");
        Owned<Document>(modelBuilder, "Documents", e =>
        {
            Json(e.Property(x => x.Readers));
            Person(e, x => x.OwnerId);
        });
        Owned<DocumentVersion>(modelBuilder, "DocumentVersions", e =>
        {
            e.Property(x => x.Changes).HasMaxLength(2000);
            Long(e.Property(x => x.Body));
            Parent<DocumentVersion, Document>(e, x => new { x.CompanyId, x.DocumentId });
            Person(e, x => x.AuthorId);
            // The last word on there being one version in force and no more.
            e.HasIndex(x => x.DocumentId, "OneInForce").IsUnique().HasFilter("\"Status\" = 'Effective'");
        });
        Owned<Approval>(modelBuilder, "Approvals", e =>
        {
            e.Property(x => x.Comment).HasMaxLength(1000);
            Parent<Approval, DocumentVersion>(e, x => new { x.CompanyId, x.VersionId });
            Person(e, x => x.UserId);
        });
        Owned<Reading>(modelBuilder, "Readings", e =>
        {
            Parent<Reading, DocumentVersion>(e, x => new { x.CompanyId, x.VersionId });
            Person(e, x => x.UserId);
        });
        Owned<Issue>(modelBuilder, "Issues", e =>
        {
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Containment).HasMaxLength(2000);
            e.Property(x => x.Cause).HasMaxLength(500);
            e.Property(x => x.Result).HasMaxLength(2000);
            Json(e.Property(x => x.Whys));
            Person(e, x => x.OwnerId);
            e.HasIndex(x => new { x.CompanyId, x.Status });
        });
        Owned<IssueAction>(modelBuilder, "IssueActions", e =>
        {
            e.Property(x => x.Text).HasMaxLength(500);
            e.Property(x => x.Done).HasMaxLength(1000);
            Parent<IssueAction, Issue>(e, x => new { x.CompanyId, x.IssueId });
            Person(e, x => x.OwnerId);
        });
        Owned<AuditTemplate>(modelBuilder, "AuditTemplates", e => Json(e.Property(x => x.Questions)));
        Owned<Audit>(modelBuilder, "Audits", e =>
        {
            e.Property(x => x.Scope).HasMaxLength(500);
            e.Property(x => x.Summary).HasMaxLength(4000);
            Json(e.Property(x => x.Questions));
            Person(e, x => x.LeadId);
        });
        Owned<Instrument>(modelBuilder, "Instruments", e => e.ToTable(t => t.HasCheckConstraint("CK_Instruments_Tolerance", "\"Tolerance\" > 0")));
        Owned<Calibration>(modelBuilder, "Calibrations", e =>
        {
            Json(e.Property(x => x.Points));
            Parent<Calibration, Instrument>(e, x => new { x.CompanyId, x.InstrumentId });
            Parent<Calibration, Issue>(e, x => new { x.CompanyId, x.IssueId });
        });
        Owned<Certificate>(modelBuilder, "Certificates");
        Owned<StoredFile>(modelBuilder, "Files", e =>
        {
            Parent<StoredFile, DocumentVersion>(e, x => new { x.CompanyId, x.VersionId });
            Parent<StoredFile, Issue>(e, x => new { x.CompanyId, x.IssueId });
            Parent<StoredFile, Calibration>(e, x => new { x.CompanyId, x.CalibrationId });
            Parent<StoredFile, Certificate>(e, x => new { x.CompanyId, x.CertificateId });
        });
        Owned<FileContent>(modelBuilder, "FileContents", e => Parent<FileContent, StoredFile>(e, x => new { x.CompanyId, x.Id }));
        Owned<Activity>(modelBuilder, "Activities", e => Json(e.Property(x => x.Values)));
        // The index carries the name of the rule it guards, which is also the code of the message people get.
        foreach (var rule in Unique.Rules) modelBuilder.Entity(rule.Row).HasIndex([.. Columns(rule.Key)], rule.Error).IsUnique();
    }

    private static EntityTypeBuilder<T> Table<T>(ModelBuilder model, string name, Action<EntityTypeBuilder<T>>? more = null) where T : Row
    {
        var entity = model.Entity<T>();
        entity.ToTable(name).HasKey(x => x.Id);
        entity.Property(x => x.Id).ValueGeneratedNever();
        entity.Property(x => x.Version).IsConcurrencyToken();
        more?.Invoke(entity);
        return entity;
    }

    private void Owned<T>(ModelBuilder model, string name, Action<EntityTypeBuilder<T>>? more = null) where T : CompanyRow
    {
        var entity = Table<T>(model, name);
        entity.HasQueryFilter(x => _company == null || x.CompanyId == _company);
        entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        more?.Invoke(entity);
    }

    /// <summary>The company is part of the key, so the database itself refuses a row that points into another company.</summary>
    private static void Parent<T, TParent>(EntityTypeBuilder<T> entity, Expression<Func<T, object?>> key) where T : CompanyRow where TParent : CompanyRow =>
        entity.HasOne<TParent>().WithMany().HasForeignKey(key).HasPrincipalKey(p => new { p.CompanyId, p.Id }).OnDelete(DeleteBehavior.Restrict);

    private static void Person<T>(EntityTypeBuilder<T> entity, Expression<Func<T, object?>> key) where T : class => entity.HasOne<User>().WithMany().HasForeignKey(key).OnDelete(DeleteBehavior.Restrict);

    private static IEnumerable<string> Columns(LambdaExpression key) => key.Body is NewExpression many ? many.Members!.Select(m => m.Name) : [((MemberExpression)key.Body).Member.Name];

    private static void Long(PropertyBuilder<string> property)
    {
        property.HasColumnType("text");
        property.Metadata.SetMaxLength(null);
    }

    /// <summary>Lists that are only ever read and written whole stay in one column.</summary>
    private static void Json<T>(PropertyBuilder<IReadOnlyList<T>> property)
    {
        property.HasColumnType("jsonb").HasConversion(
            list => JsonSerializer.Serialize(list, JsonSerializerOptions.Default),
            text => JsonSerializer.Deserialize<List<T>>(text, JsonSerializerOptions.Default)!,
            new ValueComparer<IReadOnlyList<T>>((a, b) => a!.SequenceEqual(b!), list => list.Count, list => list));
        property.Metadata.SetMaxLength(null);
    }
}

/// <summary>Lets "dotnet ef migrations add" run without a server.</summary>
public sealed class DeskContextFactory : IDesignTimeDbContextFactory<DeskContext>
{
    public DeskContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<DeskContext>().UseNpgsql("Host=design-time-only").Options);
}
