using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210010000_PartWarrantyCommission")]
public sealed class PartWarrantyCommission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.Products ADD WarrantyDays int NULL CONSTRAINT CK_Products_WarrantyDays CHECK(WarrantyDays BETWEEN 0 AND 36500);
ALTER TABLE dbo.Technicians ADD CommissionBasis int NULL CONSTRAINT CK_Technicians_CommissionBasis CHECK(CommissionBasis IN(1,2));
CREATE TABLE dbo.PartWarrantyTerms(
 LineId int PRIMARY KEY REFERENCES dbo.SalesLines(Id),
 WarrantyDays int NOT NULL CHECK(WarrantyDays BETWEEN 1 AND 36500),
 CapturedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE TABLE dbo.JobCommissionTerms(
 InvoiceId int PRIMARY KEY REFERENCES dbo.SalesInvoices(Id),
 TechnicianId int NOT NULL REFERENCES dbo.Technicians(Id),
 Basis int NOT NULL CHECK(Basis IN(1,2)),
 Rate decimal(7,3) NOT NULL CHECK(Rate BETWEEN 0 AND 100)
);
""");
        foreach(var sql in new[]{"""
CREATE TRIGGER dbo.CapturePartWarranty ON dbo.SalesLines AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Sales=1 AND Warranty=1) RETURN;
 INSERT dbo.PartWarrantyTerms(LineId,WarrantyDays)
 SELECT l.Id,p.WarrantyDays FROM inserted l JOIN dbo.Products p ON p.Id=l.ProductId
 WHERE p.WarrantyDays>0;
END
""","""
CREATE TRIGGER dbo.CaptureJobCommission ON dbo.SalesInvoices AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND TechnicianAssignment=1) RETURN;
 INSERT dbo.JobCommissionTerms(InvoiceId,TechnicianId,Basis,Rate)
 SELECT i.Id,t.Id,t.CommissionBasis,t.CommissionRate
 FROM inserted i JOIN dbo.JobCards j ON j.Id=i.JobCardId JOIN dbo.Technicians t ON t.Id=j.TechnicianId
 WHERE t.CommissionBasis IN(1,2) AND t.CommissionRate BETWEEN 0 AND 100
 AND NOT EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions w WHERE w.JobCardId=j.Id AND w.TechnicianId<>t.Id);
END
"""})
            migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve warranty and commission history.");
}
