using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

public partial class SimplifyUserContactFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS(SELECT 1 FROM dbo.Users WITH (TABLOCKX,HOLDLOCK)
             WHERE Email IS NOT NULL OR NormalizedEmail IS NOT NULL OR PhoneNumber IS NOT NULL
             OR EmailConfirmed=1 OR PhoneNumberConfirmed=1 OR TwoFactorEnabled=1)
             THROW 52003,N'User contact or two-factor data exists. Review before removing unused fields.',1;
            """);
        migrationBuilder.DropIndex(name: "EmailIndex", table: "Users");
        migrationBuilder.DropColumn(name: "Email", table: "Users");
        migrationBuilder.DropColumn(name: "NormalizedEmail", table: "Users");
        migrationBuilder.DropColumn(name: "EmailConfirmed", table: "Users");
        migrationBuilder.DropColumn(name: "PhoneNumber", table: "Users");
        migrationBuilder.DropColumn(name: "PhoneNumberConfirmed", table: "Users");
        migrationBuilder.DropColumn(name: "TwoFactorEnabled", table: "Users");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "Email", table: "Users", type: "nvarchar(256)", maxLength: 256, nullable: true);
        migrationBuilder.AddColumn<string>(name: "NormalizedEmail", table: "Users", type: "nvarchar(256)", maxLength: 256, nullable: true);
        migrationBuilder.AddColumn<bool>(name: "EmailConfirmed", table: "Users", type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(name: "PhoneNumber", table: "Users", type: "nvarchar(max)", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "PhoneNumberConfirmed", table: "Users", type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<bool>(name: "TwoFactorEnabled", table: "Users", type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.CreateIndex(name: "EmailIndex", table: "Users", column: "NormalizedEmail");
    }
}
