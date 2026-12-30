using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QualityDesk.Postgres.Migrations;

/// <summary>
/// The second wall between companies. Each connection says which company it works for, and the database hides
/// every other company's rows and refuses to write them. A connection that says nothing sees nothing.
/// </summary>
[DbContext(typeof(DeskContext))]
[Migration("20261231120000_Separation")]
public sealed class Separation : Migration
{
    private static readonly (string Table, string Column)[] Tables =
    [
        ("Companies", "Id"), .. new[] { "Users", "Invites", "ApiKeys", "Documents", "DocumentVersions", "Approvals", "Readings", "Issues", "IssueActions", "AuditTemplates", "Audits", "Instruments", "Calibrations", "Certificates", "Files", "FileContents", "Activities" }.Select(t => (t, "CompanyId")),
    ];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, column) in Tables)
        {
            migrationBuilder.Sql($"""
                ALTER TABLE "{table}" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "{table}" FORCE ROW LEVEL SECURITY;
                CREATE POLICY one_company ON "{table}"
                    USING ("{column}" = (SELECT NULLIF(current_setting('app.company', true), '')::uuid) OR (SELECT current_setting('app.platform', true)) = 'on');
                """);
        }
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var (table, _) in Tables) migrationBuilder.Sql($"""DROP POLICY one_company ON "{table}"; ALTER TABLE "{table}" NO FORCE ROW LEVEL SECURITY; ALTER TABLE "{table}" DISABLE ROW LEVEL SECURITY;""");
    }
}
