using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

public partial class RemoveUnusedLegacyAuditIds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Never discard historical audit data. This migration is transactional.
        migrationBuilder.Sql("""
            IF EXISTS(SELECT 1 FROM dbo.AccessLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyActorId IS NOT NULL OR LegacyTargetId IS NOT NULL)
             OR EXISTS(SELECT 1 FROM dbo.LoginLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyUserId IS NOT NULL)
             OR EXISTS(SELECT 1 FROM dbo.SettingsLog WITH (TABLOCKX,HOLDLOCK) WHERE LegacyUserId IS NOT NULL)
             THROW 52001, N'Legacy audit IDs contain historical values. Review and preserve history before simplification.', 1;
            """);
        migrationBuilder.DropColumn(name: "LegacyActorId", table: "AccessLog");
        migrationBuilder.DropColumn(name: "LegacyTargetId", table: "AccessLog");
        migrationBuilder.DropColumn(name: "LegacyUserId", table: "LoginLog");
        migrationBuilder.DropColumn(name: "LegacyUserId", table: "SettingsLog");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "LegacyActorId", table: "AccessLog", type: "nvarchar(450)", maxLength: 450, nullable: true);
        migrationBuilder.AddColumn<string>(name: "LegacyTargetId", table: "AccessLog", type: "nvarchar(450)", maxLength: 450, nullable: true);
        migrationBuilder.AddColumn<string>(name: "LegacyUserId", table: "LoginLog", type: "nvarchar(450)", maxLength: 450, nullable: true);
        migrationBuilder.AddColumn<string>(name: "LegacyUserId", table: "SettingsLog", type: "nvarchar(450)", maxLength: 450, nullable: true);
    }
}
