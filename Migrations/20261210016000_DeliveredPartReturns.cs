using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210016000_DeliveredPartReturns")]
public sealed class DeliveredPartReturns : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
CREATE TABLE dbo.DeliveredPartReturns(
 StockVoucherId int NOT NULL PRIMARY KEY REFERENCES dbo.JobPartReturns(StockVoucherId),
 ReturnId int NOT NULL,
 LineId int NOT NULL,
 CONSTRAINT FK_DeliveredPartReturns_Line FOREIGN KEY(ReturnId,LineId) REFERENCES dbo.SalesReturnLines(ReturnId,LineId)
);
CREATE INDEX IX_DeliveredPartReturns_ReturnLine ON dbo.DeliveredPartReturns(ReturnId,LineId);

""");
  foreach(var sql in new[]{"""
ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL, @JobReturnIssueId int=NULL,@DeliveredReturnId int=NULL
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
 IF @DeliveredReturnId IS NOT NULL AND @JobReturnIssueId IS NULL THROW 51004,'A delivered part return requires the original issue.',1;
 IF @JobReturnIssueId IS NOT NULL AND (@Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @SalesReturnId IS NOT NULL
      OR NOT EXISTS(SELECT 1 FROM dbo.JobPartsIssues ji JOIN dbo.StockVouchers v ON v.Id=ji.StockVoucherId JOIN dbo.JobCards j ON j.Id=ji.JobCardId
         WHERE ji.StockVoucherId=@JobReturnIssueId AND v.BranchId=@BranchId AND v.Kind=3 AND j.BranchId=@BranchId AND ((@DeliveredReturnId IS NULL AND j.Status IN(6,7)) OR (@DeliveredReturnId IS NOT NULL AND j.Status=11 AND EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL WHERE r.Id=@DeliveredReturnId AND i.JobCardId=j.Id AND i.BranchId=@BranchId AND r.BranchId=@BranchId AND r.StockVoucherId IS NULL))))
      OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions p ON p.RoleId=u.RoleId WHERE u.UserId=@UserId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Inventory.Reverse')))
    THROW 51004,'Invalid linked job return or reversal permission.',1;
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
    IF EXISTS(SELECT 1 FROM dbo.SalesReturnLines rl JOIN dbo.SalesLines l ON l.InvoiceId=rl.InvoiceId AND l.Id=rl.LineId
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
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE StockVoucherId=@OriginalId)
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
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL OR @ReturnId IS NOT NULL OR @JobReturnIssueId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,'Opening stock is allowed before the first stock movement only.',1;
   INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta(BranchId,ProductId,UnitId,Quantity) SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,'Invalid stock voucher.',1;
 IF @JobReturnIssueId IS NOT NULL AND (EXISTS(SELECT 1 FROM @items WHERE CostAmount IS NOT NULL) OR EXISTS(
    SELECT 1 FROM @delta d
    LEFT JOIN dbo.StockMovements m ON m.VoucherId=@JobReturnIssueId AND m.BranchId=d.BranchId AND m.ProductId=d.ProductId AND m.UnitId=d.UnitId
    OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),x.Quantity)) Returned FROM dbo.JobPartReturns r JOIN dbo.StockMovements x ON x.VoucherId=r.StockVoucherId
       WHERE r.IssueVoucherId=@JobReturnIssueId AND x.ProductId=d.ProductId AND x.BranchId=d.BranchId) q
    WHERE m.Id IS NULL OR m.Quantity>=0 OR d.Quantity+COALESCE(q.Returned,0)>-m.Quantity))
    THROW 51007,'Return exceeds original issue quantity or unit.',1;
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
    ELSE IF @JobReturnIssueId IS NOT NULL
       UPDATE d SET CostAmount=dbo.SalesReturnAllocation(-m.CostAmount,-m.Quantity,CONVERT(decimal(18,3),COALESCE(q.Returned,0)+d.Quantity))
          -dbo.SalesReturnAllocation(-m.CostAmount,-m.Quantity,CONVERT(decimal(18,3),COALESCE(q.Returned,0)))
       FROM @delta d JOIN dbo.StockMovements m ON m.VoucherId=@JobReturnIssueId AND m.ProductId=d.ProductId AND m.BranchId=d.BranchId
       OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),x.Quantity)) Returned FROM dbo.JobPartReturns r JOIN dbo.StockMovements x ON x.VoucherId=r.StockVoucherId
           WHERE r.IssueVoucherId=@JobReturnIssueId AND x.ProductId=d.ProductId AND x.BranchId=d.BranchId) q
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

""","""
CREATE PROCEDURE dbo.RecordDeliveredPartReturn
 @BranchId int,@UserId int,@ReturnId int,@LineId int,@IssueVoucherId int,@Quantity decimal(28,9),@Token uniqueidentifier,@Note nvarchar(250),@Confirmed bit
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>999999 OR @Quantity<>ROUND(@Quantity,3)
 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR ISNULL(@Confirmed,0)<>1 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Confirm actual sellable part receipt and quantity.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@job int,@product int,@unit int,@creditQty decimal(18,3),@restored decimal(28,3),@voucher int,@lines nvarchar(max);
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51002,'Stock busy.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND SpareParts=1 AND Inventory=1 AND Sales=1)
 THROW 52200,'Delivered parts correction disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT 1 FROM (VALUES(N'JobCards.View'),(N'JobCards.Approve'),(N'Sales.View'),(N'Sales.Reverse'),(N'Inventory.View'),(N'Inventory.Post'),(N'Inventory.Add'),(N'Inventory.Reverse')) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 52201,'Delivered parts correction access denied.',1;
 SELECT @job=j.Id,@product=l.ProductId,@unit=l.UnitId,@creditQty=rl.Quantity
 FROM dbo.SalesReturnLines rl JOIN dbo.SalesReturns r ON r.Id=rl.ReturnId AND r.InvoiceId=rl.InvoiceId
 JOIN dbo.SalesLines l ON l.InvoiceId=rl.InvoiceId AND l.Id=rl.LineId JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
 JOIN dbo.JobCards j WITH(UPDLOCK,HOLDLOCK) ON j.Id=i.JobCardId AND j.BranchId=i.BranchId
 JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
 WHERE rl.ReturnId=@ReturnId AND rl.LineId=@LineId AND l.ProductId IS NOT NULL AND j.Status=11 AND r.StockVoucherId IS NULL
 AND i.BranchId=@BranchId AND r.BranchId=@BranchId;
 IF @job IS NULL THROW 52203,'Select a delivered workshop part on a posted financial return.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobPartsIssues ji JOIN dbo.StockMovements m ON m.VoucherId=ji.StockVoucherId
 WHERE ji.JobCardId=@job AND ji.StockVoucherId=@IssueVoucherId AND m.BranchId=@BranchId AND m.ProductId=@product AND m.UnitId=@unit AND m.Quantity<0)
 THROW 52204,'Select matching original issue.',1;
 SELECT @restored=COALESCE(SUM(CONVERT(decimal(28,3),m.Quantity)),0) FROM dbo.DeliveredPartReturns c
 JOIN dbo.StockMovements m ON m.VoucherId=c.StockVoucherId AND m.BranchId=@BranchId
 WHERE c.ReturnId=@ReturnId AND c.LineId=@LineId;
 IF @restored+@Quantity>@creditQty THROW 52204,'Physical quantity exceeds credited quantity.',1;
 SET @lines=(SELECT @product ProductId,CONVERT(decimal(18,3),@Quantity) Quantity FOR JSON PATH);
 EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,@Note=@Note,@Lines=@lines,
 @VoucherId=@voucher OUTPUT,@JobReturnIssueId=@IssueVoucherId,@DeliveredReturnId=@ReturnId;
 INSERT dbo.JobPartReturns(StockVoucherId,IssueVoucherId,Action) VALUES(@voucher,@IssueVoucherId,3);
 INSERT dbo.DeliveredPartReturns(StockVoucherId,ReturnId,LineId) VALUES(@voucher,@ReturnId,@LineId);
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@job,N'JobCard',N'Delivered credited part physically received',
 (SELECT @voucher VoucherId,@ReturnId ReturnId,@LineId LineId,@IssueVoucherId IssueVoucherId,@Quantity Quantity,@Note Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
CREATE TRIGGER dbo.ProtectDeliveredPartHandover ON dbo.SalesDeliveries AFTER UPDATE
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted d JOIN deleted old ON old.Id=d.Id JOIN dbo.SalesReturns r ON r.InvoiceId=d.InvoiceId
 JOIN dbo.DeliveredPartReturns c ON c.ReturnId=r.Id WHERE old.ReversedUtc IS NULL AND d.ReversedUtc IS NOT NULL)
 THROW 52824,'Delivery has a linked physical correction and cannot be reversed.',1;
END
"""})
   migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve delivered part correction records.");
}
