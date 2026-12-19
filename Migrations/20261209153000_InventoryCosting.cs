using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209153000_InventoryCosting")]
public sealed class InventoryCosting : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.StockBalances ADD CostValue decimal(18,3) NULL;
ALTER TABLE dbo.StockMovements ADD CostAmount decimal(18,3) NULL;
EXEC(N'UPDATE dbo.StockBalances SET CostValue=0 WHERE Quantity=0;
ALTER TABLE dbo.StockBalances ADD CONSTRAINT CK_StockBalances_Cost CHECK(CostValue IS NULL OR (Quantity>=0 AND CostValue>=0 AND (Quantity<>0 OR CostValue=0)));
ALTER TABLE dbo.StockMovements ADD CONSTRAINT CK_StockMovements_Cost CHECK(CostAmount IS NULL OR (Quantity>0 AND CostAmount>=0) OR (Quantity<0 AND CostAmount<=0));');
""");
        var stock = """
ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,'Stock core requires a caller transaction.',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
    OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 51001,'Invalid stock voucher.',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
 IF @lock<0 THROW 51002,'Stock is busy. Retry.',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,'Inventory is disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,'User is not active.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF @SalesReturnId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
       WHERE r.Id=@SalesReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND i.InventoryEnabled=1 AND i.StockVoucherId IS NOT NULL)
       THROW 51001,'Invalid sales return source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,'Sales is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Post'),(N'Sales.Reverse')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))
       THROW 51004,'Sales return permission denied.',1;
    IF EXISTS(SELECT 1 FROM dbo.SalesReturnLines rl JOIN dbo.SalesLines l ON l.InvoiceId=rl.InvoiceId AND l.ProductId=rl.ProductId
       JOIN dbo.Products p ON p.Id=l.ProductId WHERE rl.ReturnId=@SalesReturnId AND l.UnitId<>p.UnitId)
       THROW 51009,'Return unit differs from original stock unit.',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesReturnLines WHERE ReturnId=@SalesReturnId FOR JSON PATH);
 END
 ELSE IF @SaleId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
       AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
       THROW 51001,'Invalid sales source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,'Sales is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Add'),(N'Sales.Post')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))
       THROW 51004,'Sales permission denied.',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
 END
 ELSE IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR @OriginalId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId IS NOT NULL)
       THROW 51001,'Invalid purchase return source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,'Purchase is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Post'),(N'Purchase.Reverse')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
       THROW 51004,'Purchase return permission denied.',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseReturnLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId JOIN dbo.Products p ON p.Id=l.ProductId WHERE rl.ReturnId=@ReturnId AND l.UnitId<>p.UnitId) THROW 51009,'Return unit differs from original receipt.',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReturnLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReturnId=@ReturnId FOR JSON PATH);
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,'Invalid receipt source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,'Purchase is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Receive')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
       THROW 51004,'Purchase receipt permission denied.',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Inventory.View'),(N'Inventory.Post'),(CASE WHEN @Kind=8 THEN N'Inventory.Reverse' ELSE N'Inventory.Add' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
    THROW 51004,'Stock permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,'This request was already posted. Check history.',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL,CostAmount decimal(18,3) NULL,NextValue decimal(18,3) NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,'Voucher cannot be reversed.',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,'Invalid stock voucher.',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,'Invalid stock voucher.',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL, CostAmount decimal(28,9) NULL);
   INSERT @items SELECT ProductId,Quantity,CostAmount FROM OPENJSON(@Lines) WITH(ProductId int '$.ProductId', Quantity decimal(38,10) '$.Quantity', CostAmount decimal(28,9) '$.CostAmount');
   IF EXISTS(SELECT 1 FROM @items WHERE CostAmount IS NOT NULL AND (CostAmount<0 OR CostAmount>999999999999999.999 OR CostAmount<>ROUND(CostAmount,3) OR @Kind NOT IN(1,2,4))) THROW 51007,'Invalid manual inbound cost.',1;
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL OR @ReturnId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,'Opening stock is allowed before the first stock movement only.',1;
   INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,'Invalid stock voucher.',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,'Branch access denied.',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,'Product unit does not match existing stock.',1;
 IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,'Insufficient available stock.',1;
 -- Value at carrying cost; do not infer historical values from the mutable product price.
 IF @Kind=8
    UPDATE d SET CostAmount=-m.CostAmount FROM @delta d JOIN dbo.StockMovements m ON m.VoucherId=@OriginalId AND m.BranchId=d.BranchId AND m.ProductId=d.ProductId;
 ELSE
 BEGIN
    UPDATE d SET CostAmount=-dbo.SalesReturnAllocation(b.CostValue,b.Quantity,-d.Quantity)
    FROM @delta d JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId
    WHERE d.Quantity<0 AND b.Quantity>=-d.Quantity AND b.CostValue IS NOT NULL;
    IF @Kind=7
       UPDATE d SET CostAmount=-s.CostAmount FROM @delta d JOIN @delta s ON s.ProductId=d.ProductId AND s.BranchId=@BranchId WHERE d.BranchId=@DestinationId;
    ELSE IF @ReceiptId IS NOT NULL
       UPDATE d SET CostAmount=a.NetAmount FROM @delta d JOIN dbo.PurchaseLines l ON l.ProductId=d.ProductId JOIN dbo.PurchaseInvoiceAmounts(@ReceiptId) a ON a.OrderLineId=l.Id;
    ELSE IF @SalesReturnId IS NOT NULL
       UPDATE d SET CostAmount=dbo.SalesReturnAllocation(-m.CostAmount,-m.Quantity,CONVERT(decimal(18,3),q.ReturnedQty))
            -dbo.SalesReturnAllocation(-m.CostAmount,-m.Quantity,CONVERT(decimal(18,3),q.ReturnedQty-d.Quantity))
       FROM @delta d JOIN dbo.SalesReturns r ON r.Id=@SalesReturnId
       JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId JOIN dbo.StockMovements m ON m.VoucherId=i.StockVoucherId AND m.ProductId=d.ProductId AND m.BranchId=d.BranchId
       CROSS APPLY(SELECT SUM(l.Quantity) ReturnedQty FROM dbo.SalesReturnLines l WHERE l.InvoiceId=i.Id AND l.ProductId=d.ProductId) q
       WHERE m.CostAmount IS NOT NULL AND m.Quantity<0;
    ELSE IF @Kind IN(1,2,4)
       UPDATE d SET CostAmount=x.CostAmount FROM @delta d JOIN @items x ON x.ProductId=d.ProductId;
 END;
 UPDATE d SET NextValue=CASE
   WHEN COALESCE(b.Quantity,0)+d.Quantity<0 THEN NULL
   WHEN d.CostAmount IS NULL OR (b.ProductId IS NOT NULL AND b.CostValue IS NULL) THEN CASE WHEN COALESCE(b.Quantity,0)+d.Quantity=0 THEN 0 ELSE NULL END
   WHEN COALESCE(b.CostValue,0)+d.CostAmount<0 THEN NULL
   WHEN COALESCE(b.Quantity,0)+d.Quantity=0 AND COALESCE(b.CostValue,0)+d.CostAmount<>0 THEN NULL
   ELSE COALESCE(b.CostValue,0)+d.CostAmount END
 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,'Configure available stock document numbering.',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity,CostValue=d.NextValue FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity,CostValue)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity,d.NextValue FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity,CostAmount) SELECT @id,BranchId,ProductId,UnitId,Quantity,CostAmount FROM @delta;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'StockVoucher',N'Stock movement posted',@Note,SYSUTCDATETIME());
 SET @VoucherId=@id;
END
""";
        var baseline = """
CREATE PROCEDURE dbo.SetStockCostBaseline
 @BranchId int,@UserId int,@ProductId int,@ExpectedQuantity decimal(18,3),@LastMovementId bigint,
 @CostValue decimal(28,9),@Note nvarchar(250)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @CostValue IS NULL OR @CostValue<0 OR @CostValue>999999999999999.999 OR @CostValue<>ROUND(@CostValue,3)
 OR @ExpectedQuantity IS NULL OR @ExpectedQuantity<0 OR (@ExpectedQuantity=0 AND @CostValue<>0) OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52700,'Invalid verified stock valuation.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52701,'Stock busy. Retry.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Inventory=1) THROW 52702,'Inventory disabled.',1;
 DECLARE @role int,@admin bit=0;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Inventory.View'),(N'Inventory.Approve')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 52703,'Valuation approval denied.',1;
 IF @LastMovementId IS NULL OR @LastMovementId<>COALESCE((SELECT MAX(Id) FROM dbo.StockMovements WHERE BranchId=@BranchId AND ProductId=@ProductId),0)
 THROW 52704,'Stock moved. Reload current valuation.',1;
 UPDATE dbo.StockBalances SET CostValue=@CostValue WHERE BranchId=@BranchId AND ProductId=@ProductId AND Quantity=@ExpectedQuantity AND CostValue IS NULL;
 IF @@ROWCOUNT<>1 THROW 52704,'Only a current unknown valuation may be initialized.',1;
 DECLARE @details nvarchar(max)=(SELECT @BranchId BranchId,@ExpectedQuantity Quantity,@LastMovementId LastMovementId,@CostValue VerifiedValue,@Note Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER);
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@ProductId,N'StockCost',N'Verified cost baseline',@details,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""";
        foreach(var sql in new[]{stock,baseline}) migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve historical cost snapshots and verified valuations.");
}
