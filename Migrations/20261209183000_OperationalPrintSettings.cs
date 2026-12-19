using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209183000_OperationalPrintSettings")]
public sealed class OperationalPrintSettings : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.Sql("""
ALTER TABLE dbo.GeneralPreferences ADD
 CurrencyLabel nvarchar(3) NOT NULL CONSTRAINT DF_GeneralPreferences_CurrencyLabel DEFAULT N'KD',
 GroupDigits bit NOT NULL CONSTRAINT DF_GeneralPreferences_GroupDigits DEFAULT 1,
 ShowCustomerMobile bit NOT NULL CONSTRAINT DF_GeneralPreferences_ShowCustomerMobile DEFAULT 1,
 ShowArabicName bit NOT NULL CONSTRAINT DF_GeneralPreferences_ShowArabicName DEFAULT 1,
 ShowVatDetails bit NOT NULL CONSTRAINT DF_GeneralPreferences_ShowVatDetails DEFAULT 1,
 InvoiceMessageEn nvarchar(250) NULL,InvoiceMessageAr nvarchar(250) NULL;
EXEC(N'ALTER TABLE dbo.GeneralPreferences ADD CONSTRAINT CK_GeneralPreferences_CurrencyLabel CHECK(CurrencyLabel IN (N''KD'',N''KWD''));');
ALTER TABLE dbo.PrintProfiles ADD DeviceName nvarchar(100) NULL;
ALTER TABLE dbo.PosTerminals ADD
 A4ProfileId int NULL,ReceiptProfileId int NULL,BarcodeProfileId int NULL,
 PreferReceipt bit NOT NULL CONSTRAINT DF_PosTerminals_PreferReceipt DEFAULT 0,
 A4Landscape bit NOT NULL CONSTRAINT DF_PosTerminals_A4Landscape DEFAULT 0,
 AutoPrint bit NOT NULL CONSTRAINT DF_PosTerminals_AutoPrint DEFAULT 0,
 AskBeforePrint bit NOT NULL CONSTRAINT DF_PosTerminals_AskBeforePrint DEFAULT 1;
""");
 migrationBuilder.Sql("""
ALTER TABLE dbo.PrintProfiles ADD CONSTRAINT UQ_PrintProfiles_BranchId_Id UNIQUE(BranchId,Id);
ALTER TABLE dbo.PosTerminals ADD CONSTRAINT FK_PosTerminals_A4Profile FOREIGN KEY(BranchId,A4ProfileId) REFERENCES dbo.PrintProfiles(BranchId,Id),
 CONSTRAINT FK_PosTerminals_ReceiptProfile FOREIGN KEY(BranchId,ReceiptProfileId) REFERENCES dbo.PrintProfiles(BranchId,Id),
 CONSTRAINT FK_PosTerminals_BarcodeProfile FOREIGN KEY(BranchId,BarcodeProfileId) REFERENCES dbo.PrintProfiles(BranchId,Id),
 CONSTRAINT CK_PosTerminals_AutoPrint CHECK(AutoPrint=0 OR (PreferReceipt=0 AND A4ProfileId IS NOT NULL) OR (PreferReceipt=1 AND ReceiptProfileId IS NOT NULL));
""");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve document configuration.");
}
