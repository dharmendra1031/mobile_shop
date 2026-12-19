using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Garage_spare_parts.Migrations;

public partial class CompanyLogo : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<byte[]>(name: "LogoPng", table: "Companies", type: "varbinary(max)", maxLength: 262144, nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "LogoPng", table: "Companies");
}
