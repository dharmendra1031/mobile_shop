using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213080000_ReopenReversedOpeningStock")]
public sealed class ReopenReversedOpeningStock : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Retain all intervening SQL changes, especially RolePermissionClaims.
        migrationBuilder.Sql("""
-- Patch the installed definition rather than replay a pre-permission-matrix procedure.
DECLARE @definition nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucherCore',N'P'));
DECLARE @oldRule nvarchar(max)=N'   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;';
DECLARE @newRule nvarchar(max)=N'   -- The transaction-owned StockPosting application lock above serializes this check with all stock movements.
   -- A previous opening may be corrected only if its entire movement was immediately reversed
   -- for this product/branch, with no intervening or other stock activity.
   IF @Kind=1 AND (
      EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId
             WHERE b.Quantity<>0 OR COALESCE(b.CostValue,0)<>0)
      OR EXISTS(
         SELECT 1 FROM (
            SELECT m.VoucherId,m.Quantity,m.CostAmount,v.Kind,v.OriginalId,
               LEAD(v.Kind) OVER(PARTITION BY m.ProductId ORDER BY m.Id) NextKind,
               LEAD(v.OriginalId) OVER(PARTITION BY m.ProductId ORDER BY m.Id) NextOriginalId,
               LEAD(m.Quantity) OVER(PARTITION BY m.ProductId ORDER BY m.Id) NextQuantity,
               LEAD(m.CostAmount) OVER(PARTITION BY m.ProductId ORDER BY m.Id) NextCost,
               LAG(v.Kind) OVER(PARTITION BY m.ProductId ORDER BY m.Id) PreviousKind,
               LAG(m.VoucherId) OVER(PARTITION BY m.ProductId ORDER BY m.Id) PreviousVoucherId
            FROM @items i JOIN dbo.StockMovements m ON m.ProductId=i.ProductId AND m.BranchId=@BranchId
            JOIN dbo.StockVouchers v ON v.Id=m.VoucherId
         ) history
         WHERE CASE
           WHEN Kind=1 AND Quantity>0 AND NextKind=8 AND NextOriginalId=VoucherId AND NextQuantity=-Quantity
                AND (NextCost=-CostAmount OR (NextCost IS NULL AND CostAmount IS NULL)) THEN 0
           WHEN Kind=8 AND Quantity<0 AND PreviousKind=1 AND OriginalId=PreviousVoucherId THEN 0
           ELSE 1 END=1
      ))
      THROW 51008,''Opening stock requires no prior movements except fully reversed opening entries, and zero remaining stock and value. Use stock in or adjustment.'',1;';
DECLARE @oldCost nvarchar(max)=N' UPDATE d SET NextValue=CASE
   WHEN COALESCE(b.Quantity,0)+d.Quantity<0 THEN NULL';
DECLARE @newCost nvarchar(max)=N' UPDATE d SET NextValue=CASE
   -- An eligible opening starts a new carrying value, even if a zero-quantity legacy balance had unknown cost.
   WHEN @Kind=1 THEN d.CostAmount
   WHEN COALESCE(b.Quantity,0)+d.Quantity<0 THEN NULL';
IF @definition IS NULL OR OBJECT_ID(N'dbo.RolePermissionClaims',N'V') IS NULL
 THROW 51008,'Current stock procedure or permission view is missing; stop upgrade.',1;
-- Raw C# SQL literals can carry CRLF on Windows even when the stored definition uses LF.
-- Normalize both sides of the exact match; keep all permission and uniqueness guards.
SET @definition=REPLACE(@definition,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @oldRule=REPLACE(@oldRule,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @newRule=REPLACE(@newRule,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @oldCost=REPLACE(@oldCost,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @newCost=REPLACE(@newCost,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@definition,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @definition=STUFF(@definition,1,1,N'');
IF UPPER(LEFT(@definition,15))=N'CREATE OR ALTER' SET @definition=STUFF(@definition,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@definition,7))=N'CREATE ' SET @definition=STUFF(@definition,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostStockVoucherCore',@definition)<>1
 OR CHARINDEX(N'GarageERP:StockPosting',@definition)=0
 OR CHARINDEX(N'dbo.RolePermissionClaims',@definition)=0
 OR CHARINDEX(N'dbo.RolePermissions',@definition)>0
 THROW 51008,'Unexpected stock procedure or permission definition; stop upgrade.',1;
IF CHARINDEX(@oldRule,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@oldRule,N'')))<>DATALENGTH(@oldRule)
 THROW 51008,'Opening migration: expected previous opening rule not found exactly once; stop upgrade.',1;
IF CHARINDEX(@oldCost,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@oldCost,N'')))<>DATALENGTH(@oldCost)
 THROW 51008,'Opening migration: expected previous valuation rule not found exactly once; stop upgrade.',1;
SET @definition=REPLACE(REPLACE(@definition,@oldRule,@newRule),@oldCost,@newCost);
EXEC sys.sp_executesql @definition;
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("Preserve posted stock and opening corrections.");
}
