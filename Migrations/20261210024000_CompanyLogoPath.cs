using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210024000_CompanyLogoPath")]
public sealed class CompanyLogoPath : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH(N'dbo.Companies',N'LogoPath') IS NULL
                ALTER TABLE dbo.Companies ADD LogoPath nvarchar(120) NULL;
            """);
        migrationBuilder.Sql("""
            IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Companies',N'U')
                AND name=N'LogoPath' AND system_type_id=231 AND max_length=240 AND is_nullable=1 AND is_computed=0)
                THROW 52204,'Incompatible company logo path column.',1;
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve existing company logo paths.");
}
