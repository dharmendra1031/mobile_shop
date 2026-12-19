using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class FeatureSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
ALTER TABLE dbo.ModuleSettings ADD
    [JobCard] bit NOT NULL CONSTRAINT DF_ModuleSettings_JobCard DEFAULT(0),
    [VehicleInspection] bit NOT NULL CONSTRAINT DF_ModuleSettings_VehicleInspection DEFAULT(0),
    [EstimateQuotation] bit NOT NULL CONSTRAINT DF_ModuleSettings_EstimateQuotation DEFAULT(0),
    [CustomerApproval] bit NOT NULL CONSTRAINT DF_ModuleSettings_CustomerApproval DEFAULT(0),
    [TechnicianAssignment] bit NOT NULL CONSTRAINT DF_ModuleSettings_TechnicianAssignment DEFAULT(0),
    [ServiceHistory] bit NOT NULL CONSTRAINT DF_ModuleSettings_ServiceHistory DEFAULT(0),
    [PhotoUpload] bit NOT NULL CONSTRAINT DF_ModuleSettings_PhotoUpload DEFAULT(0),
    [Warranty] bit NOT NULL CONSTRAINT DF_ModuleSettings_Warranty DEFAULT(0),
    [BarcodeScanning] bit NOT NULL CONSTRAINT DF_ModuleSettings_BarcodeScanning DEFAULT(0),
    [AutoDeductParts] bit NOT NULL CONSTRAINT DF_ModuleSettings_AutoDeductParts DEFAULT(0),
    [CreditSales] bit NOT NULL CONSTRAINT DF_ModuleSettings_CreditSales DEFAULT(0),
    [SplitPayment] bit NOT NULL CONSTRAINT DF_ModuleSettings_SplitPayment DEFAULT(0),
    [Vat] bit NOT NULL CONSTRAINT DF_ModuleSettings_Vat DEFAULT(0);
""");
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_JobCard;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_VehicleInspection;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_EstimateQuotation;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_CustomerApproval;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_TechnicianAssignment;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_ServiceHistory;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_PhotoUpload;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_Warranty;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_BarcodeScanning;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_AutoDeductParts;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_CreditSales;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_SplitPayment;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_Vat;
ALTER TABLE dbo.ModuleSettings DROP COLUMN [JobCard], [VehicleInspection], [EstimateQuotation], [CustomerApproval], [TechnicianAssignment], [ServiceHistory], [PhotoUpload], [Warranty], [BarcodeScanning], [AutoDeductParts], [CreditSales], [SplitPayment], [Vat];
""");
}
