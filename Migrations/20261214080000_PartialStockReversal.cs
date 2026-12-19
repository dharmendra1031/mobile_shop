using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214080000_PartialStockReversal")]
public sealed class PartialStockReversal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Patch installed definition to retain all existing role and linked-document guards.
        migrationBuilder.Sql("""
EXEC(N'CREATE FUNCTION dbo.CanReopenStock(@BranchId int,@ProductId int)
RETURNS bit
AS
BEGIN
 IF EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@BranchId AND ProductId=@ProductId AND (Quantity<>0 OR COALESCE(CostValue,0)<>0)) RETURN 0;
 DECLARE @history TABLE(Id bigint PRIMARY KEY,VoucherId int,Kind int,OriginalId int NULL,Quantity decimal(18,3),CostAmount decimal(18,3) NULL,OpeningId bigint NULL);
 INSERT @history
 SELECT m.Id,m.VoucherId,v.Kind,v.OriginalId,m.Quantity,m.CostAmount,
        MAX(CASE WHEN v.Kind=1 THEN m.Id END) OVER(ORDER BY m.Id ROWS UNBOUNDED PRECEDING)
 FROM dbo.StockMovements m JOIN dbo.StockVouchers v ON v.Id=m.VoucherId
 WHERE m.BranchId=@BranchId AND m.ProductId=@ProductId;
 IF EXISTS(SELECT 1 FROM @history h LEFT JOIN @history o ON o.Id=h.OpeningId
   WHERE o.Id IS NULL OR NOT ((h.Kind=1 AND h.Quantity>0) OR
         (h.Kind=8 AND h.Quantity<0 AND h.OriginalId=o.VoucherId
          AND ((h.CostAmount IS NULL AND o.CostAmount IS NULL) OR (h.CostAmount IS NOT NULL AND o.CostAmount IS NOT NULL)))))
   RETURN 0;
 IF EXISTS(SELECT OpeningId FROM @history GROUP BY OpeningId HAVING SUM(Quantity)<>0 OR COALESCE(SUM(CostAmount),0)<>0) RETURN 0;
 RETURN 1;
END');
""");
        migrationBuilder.Sql("""
DECLARE @definition nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostStockVoucherCore',N'P'));
IF @definition IS NULL OR OBJECT_ID(N'dbo.RolePermissionClaims',N'V') IS NULL
 THROW 51008,'Stock core or permissions missing; stop upgrade.',1;
SET @definition=REPLACE(@definition,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@definition,1) IN(N' ',NCHAR(9),NCHAR(10)) SET @definition=STUFF(@definition,1,1,N'');
IF UPPER(LEFT(@definition,15))=N'CREATE OR ALTER' SET @definition=STUFF(@definition,1,15,N'ALTER');
-- Preserve the separator before PROCEDURE, just as the preceding opening-stock migration does.
ELSE IF UPPER(LEFT(@definition,7))=N'CREATE ' SET @definition=STUFF(@definition,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostStockVoucherCore',@definition)<>1 OR CHARINDEX(N'GarageERP:StockPosting',@definition)=0 OR CHARINDEX(N'dbo.RolePermissionClaims',@definition)=0 OR CHARINDEX(N'dbo.RolePermissions',@definition)>0
 THROW 51008,'Unexpected stock procedure definition; stop upgrade.',1;
DECLARE @old0 nvarchar(max)=N' IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END',@new0 nvarchar(max)=N' DECLARE @manualReverse bit=0;
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind BETWEEN 1 AND 7)
      OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId))
      OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId)
      OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId)
      OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId)
      OR EXISTS(SELECT 1 FROM dbo.JobPartReturns WHERE StockVoucherId=@OriginalId)
      OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed through inventory.'',1;
   IF @ReceiptId IS NULL AND @ReturnId IS NULL AND @SaleId IS NULL AND @SalesReturnId IS NULL
      AND @JobReturnIssueId IS NULL AND @DeliveredReturnId IS NULL
      AND NOT EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)
      AND NOT EXISTS(SELECT 1 FROM dbo.PartWarrantyClaims WHERE StockVoucherId=@OriginalId OR ReverseVoucherId=@OriginalId)
      SET @manualReverse=1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   IF @manualReverse=0
   BEGIN
      -- Retain linked workflow full-only semantics and existing token/trigger guards.
      IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId)
         OR (@Lines IS NOT NULL AND LTRIM(RTRIM(@Lines))<>N''[]'')
         THROW 51006,''Linked voucher must use its own full reversal workflow.'',1;
      INSERT @delta(BranchId,ProductId,UnitId,Quantity)
      SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
   END
   ELSE
   BEGIN
      -- Existing transaction-owned stock lock covers remaining quantity and posting.
      DECLARE @remaining TABLE(BranchId int,ProductId int,UnitId int,OriginalQuantity decimal(18,3),Remaining decimal(18,3),PRIMARY KEY(BranchId,ProductId));
      INSERT @remaining
      SELECT m.BranchId,m.ProductId,m.UnitId,m.Quantity,CONVERT(decimal(18,3),ABS(m.Quantity)-COALESCE(r.Qty,0))
      FROM dbo.StockMovements m
      OUTER APPLY(SELECT SUM(ABS(x.Quantity)) Qty FROM dbo.StockVouchers rv JOIN dbo.StockMovements x ON x.VoucherId=rv.Id
                  WHERE rv.OriginalId=@OriginalId AND rv.Kind=8 AND x.BranchId=m.BranchId AND x.ProductId=m.ProductId) r
      WHERE m.VoucherId=@OriginalId;
      IF EXISTS(SELECT 1 FROM @remaining WHERE Remaining<0) THROW 51006,''Invalid historical reversal quantities.'',1;
      DECLARE @requested TABLE(ProductId int NULL,Quantity decimal(38,10) NULL,CostAmount decimal(28,9) NULL);
      IF @Lines IS NULL OR LTRIM(RTRIM(@Lines))=N''[]''
         INSERT @requested(ProductId,Quantity) SELECT ProductId,Remaining FROM @remaining WHERE BranchId=@BranchId AND Remaining>0;
      ELSE
      BEGIN
         IF ISJSON(@Lines)<>1 OR LEFT(LTRIM(@Lines),1)<>N''['' THROW 51007,''Invalid reversal lines.'',1;
         INSERT @requested SELECT ProductId,Quantity,CostAmount FROM OPENJSON(@Lines)
           WITH(ProductId int ''$.ProductId'',Quantity decimal(38,10) ''$.Quantity'',CostAmount decimal(28,9) ''$.CostAmount'');
      END;
      IF (SELECT COUNT(*) FROM @requested) NOT BETWEEN 1 AND 100
         OR EXISTS(SELECT 1 FROM @requested WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3) OR CostAmount IS NOT NULL)
         OR EXISTS(SELECT ProductId FROM @requested GROUP BY ProductId HAVING COUNT(*)>1)
         OR EXISTS(SELECT 1 FROM @requested q WHERE NOT EXISTS(SELECT 1 FROM @remaining r WHERE r.ProductId=q.ProductId AND r.BranchId=@BranchId))
         OR EXISTS(SELECT 1 FROM @requested q JOIN @remaining r ON r.ProductId=q.ProductId WHERE q.Quantity>r.Remaining)
         THROW 51007,''Reversal quantity exceeds remaining quantity or selection is invalid.'',1;
      -- Transfer creates equal inverse movements for both original branches.
      INSERT @delta(BranchId,ProductId,UnitId,Quantity)
      SELECT r.BranchId,r.ProductId,r.UnitId,CONVERT(decimal(18,3),-SIGN(r.OriginalQuantity)*q.Quantity)
      FROM @remaining r JOIN @requested q ON q.ProductId=r.ProductId;
   END;
 END';
SET @old0=REPLACE(@old0,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @new0=REPLACE(@new0,NCHAR(13)+NCHAR(10),NCHAR(10));
IF CHARINDEX(@old0,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@old0,N'')))<>DATALENGTH(@old0)
 THROW 51008,'Partial reversal migration: stock core anchor 0 not found exactly once.',1;
SET @definition=REPLACE(@definition,@old0,@new0);
DECLARE @old1 nvarchar(max)=N' IF @Kind=8
    UPDATE d SET CostAmount=-m.CostAmount FROM @delta d JOIN dbo.StockMovements m ON m.VoucherId=@OriginalId AND m.BranchId=d.BranchId AND m.ProductId=d.ProductId;',@new1 nvarchar(max)=N' IF @Kind=8
    UPDATE d SET CostAmount=CASE WHEN @manualReverse=0 THEN -m.CostAmount
        ELSE -SIGN(m.Quantity)*(dbo.SalesReturnAllocation(ABS(m.CostAmount),ABS(m.Quantity),CONVERT(decimal(18,3),COALESCE(r.Qty,0)+ABS(d.Quantity)))
                  -dbo.SalesReturnAllocation(ABS(m.CostAmount),ABS(m.Quantity),CONVERT(decimal(18,3),COALESCE(r.Qty,0)))) END
    FROM @delta d JOIN dbo.StockMovements m ON m.VoucherId=@OriginalId AND m.BranchId=d.BranchId AND m.ProductId=d.ProductId
    OUTER APPLY(SELECT SUM(ABS(x.Quantity)) Qty FROM dbo.StockVouchers rv JOIN dbo.StockMovements x ON x.VoucherId=rv.Id
                WHERE rv.OriginalId=@OriginalId AND rv.Kind=8 AND x.BranchId=m.BranchId AND x.ProductId=m.ProductId) r;';
SET @old1=REPLACE(@old1,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @new1=REPLACE(@new1,NCHAR(13)+NCHAR(10),NCHAR(10));
IF CHARINDEX(@old1,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@old1,N'')))<>DATALENGTH(@old1)
 THROW 51008,'Partial reversal migration: stock core anchor 1 not found exactly once.',1;
SET @definition=REPLACE(@definition,@old1,@new1);
DECLARE @old2 nvarchar(max)=N'   -- The transaction-owned StockPosting application lock above serializes this check with all stock movements.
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
      THROW 51008,''Opening stock requires no prior movements except fully reversed opening entries, and zero remaining stock and value. Use stock in or adjustment.'',1;',@new2 nvarchar(max)=N'   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i WHERE dbo.CanReopenStock(@BranchId,i.ProductId)=0)
      THROW 51008,''Opening stock requires no prior movements except fully reversed opening entries, and zero remaining stock and value. Use stock in or adjustment.'',1;';
SET @old2=REPLACE(@old2,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @new2=REPLACE(@new2,NCHAR(13)+NCHAR(10),NCHAR(10));
IF CHARINDEX(@old2,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@old2,N'')))<>DATALENGTH(@old2)
 THROW 51008,'Partial reversal migration: stock core anchor 2 not found exactly once.',1;
SET @definition=REPLACE(@definition,@old2,@new2);
DECLARE @old3 nvarchar(max)=N' IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS',@new3 nvarchar(max)=N' IF @manualReverse=1 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE d.Quantity<0 AND COALESCE(b.Quantity,0)<-d.Quantity)
    THROW 51010,''Insufficient available stock to reverse.'',1;
 IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS';
SET @old3=REPLACE(@old3,NCHAR(13)+NCHAR(10),NCHAR(10));
SET @new3=REPLACE(@new3,NCHAR(13)+NCHAR(10),NCHAR(10));
IF CHARINDEX(@old3,@definition)=0 OR (DATALENGTH(@definition)-DATALENGTH(REPLACE(@definition,@old3,N'')))<>DATALENGTH(@old3)
 THROW 51008,'Partial reversal migration: stock core anchor 3 not found exactly once.',1;
SET @definition=REPLACE(@definition,@old3,@new3);
EXEC sys.sp_executesql @definition;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.StockVouchers') AND name=N'IX_StockVouchers_Original' AND is_unique=1)
 THROW 51008,'Original reversal index missing or unexpected.',1;
DROP INDEX IX_StockVouchers_Original ON dbo.StockVouchers;
CREATE INDEX IX_StockVouchers_Original ON dbo.StockVouchers(OriginalId) WHERE OriginalId IS NOT NULL;
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("Preserve posted partial stock reversals.");
}
