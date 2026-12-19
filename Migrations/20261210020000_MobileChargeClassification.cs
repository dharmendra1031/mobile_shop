using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210020000_MobileChargeClassification")]
public sealed class MobileChargeClassification:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
CREATE TABLE dbo.MobileServiceChargeTypes(
 ServiceId int PRIMARY KEY REFERENCES dbo.GarageServices(Id),
 ChargeType int NOT NULL CHECK(ChargeType BETWEEN 1 AND 3)
);
CREATE TABLE dbo.JobMobileChargeTypes(
 EstimateLineId int PRIMARY KEY REFERENCES dbo.JobEstimateLines(Id) ON DELETE CASCADE,
 ChargeType int NOT NULL CHECK(ChargeType BETWEEN 0 AND 3)
);
""");
  var sql="""
CREATE OR ALTER TRIGGER dbo.CaptureMobileChargeType ON dbo.JobEstimateLines AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 INSERT dbo.JobMobileChargeTypes(EstimateLineId,ChargeType)
 SELECT i.Id,COALESCE(t.ChargeType,0)
 FROM inserted i JOIN dbo.GarageServices s ON s.Id=i.ServiceId AND s.Module=10
 LEFT JOIN dbo.MobileServiceChargeTypes t ON t.ServiceId=s.Id;
END
""";
  migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve historical mobile charge classifications.");
}
