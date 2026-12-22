using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261222110000_MobileShopMode")]
public sealed class MobileShopModeMigration:Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)=>migrationBuilder.Sql("""
        UPDATE dbo.ModuleSettings SET SpareParts=1, Garage=0, Vehicle=0, JobCard=0,
            GeneralService=0, Mechanical=0, Electrical=0, ComputerDiagnosis=0,
            AirConditioning=0, TyreWheel=0, Battery=0, BodyPaint=0, WashDetailing=0, MobileGarage=0,
            VehicleInspection=0, CustomerApproval=0, TechnicianAssignment=0, ServiceHistory=0,
            PhotoUpload=0, AutoDeductParts=0, CompletionTimeEnabled=0
        WHERE Id=1;
        """);
    protected override void Down(MigrationBuilder migrationBuilder)=>
        throw new NotSupportedException("Restore the prior verified backup to revert Mobile Shop settings.");
}
