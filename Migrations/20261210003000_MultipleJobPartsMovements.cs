using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210003000_MultipleJobPartsMovements")]
public sealed class MultipleJobPartsMovements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.JobPartsIssues DROP CONSTRAINT PK_JobPartsIssues;
ALTER TABLE dbo.JobPartsIssues ADD CONSTRAINT PK_JobPartsIssues PRIMARY KEY(JobCardId,StockVoucherId);
CREATE TABLE dbo.JobPartReturns(
 StockVoucherId int CONSTRAINT PK_JobPartReturns PRIMARY KEY REFERENCES dbo.StockVouchers(Id),
 IssueVoucherId int NOT NULL REFERENCES dbo.JobPartsIssues(StockVoucherId),
 Action int NOT NULL CHECK(Action IN(2,3)),
 CONSTRAINT CK_JobPartReturns_Different CHECK(StockVoucherId<>IssueVoucherId)
);
CREATE INDEX IX_JobPartReturns_Issue ON dbo.JobPartReturns(IssueVoucherId);
""");
        foreach(var sql in new[]{"""
CREATE VIEW dbo.JobPartMovements AS
 SELECT ji.JobCardId,v.Id VoucherId,v.Id IssueVoucherId,v.BranchId,m.ProductId,m.UnitId,m.Quantity,m.CostAmount,1 MovementType
 FROM dbo.JobPartsIssues ji JOIN dbo.StockVouchers v ON v.Id=ji.StockVoucherId JOIN dbo.StockMovements m ON m.VoucherId=v.Id
 UNION ALL
 SELECT ji.JobCardId,v.Id,r.IssueVoucherId,v.BranchId,m.ProductId,m.UnitId,m.Quantity,m.CostAmount,r.Action
 FROM dbo.JobPartReturns r JOIN dbo.JobPartsIssues ji ON ji.StockVoucherId=r.IssueVoucherId
 JOIN dbo.StockVouchers v ON v.Id=r.StockVoucherId JOIN dbo.StockMovements m ON m.VoucherId=v.Id;
""","""
ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL, @JobReturnIssueId int=NULL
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
 IF @JobReturnIssueId IS NOT NULL AND (@Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @SalesReturnId IS NOT NULL
      OR NOT EXISTS(SELECT 1 FROM dbo.JobPartsIssues ji JOIN dbo.StockVouchers v ON v.Id=ji.StockVoucherId JOIN dbo.JobCards j ON j.Id=ji.JobCardId
         WHERE ji.StockVoucherId=@JobReturnIssueId AND v.BranchId=@BranchId AND v.Kind=3 AND j.BranchId=@BranchId AND j.Status IN(6,7))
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
ALTER PROCEDURE dbo.PostSalesInvoice
 @BranchId int,@UserId int,@TerminalId int,@CustomerId int=NULL,@Token uniqueidentifier,
 @Lines nvarchar(max),@Payments nvarchar(max),@ConfirmedTotal decimal(28,9),@QuotationId int=NULL,@JobId int=NULL,@JobVersion binary(8)=NULL,@AdvanceId int=NULL,@AdvanceAmount decimal(28,9)=0
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51700,'Sales requires its own transaction.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
    OR COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Payments),0)<>1
    OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<=0 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
    THROW 51701,'Check invoice lines, payments and total.',1;
 IF (@JobId IS NOT NULL AND (@JobId<=0 OR @JobVersion IS NULL OR @QuotationId IS NOT NULL OR @CustomerId IS NOT NULL))
 OR (@JobId IS NULL AND (@AdvanceId IS NOT NULL OR @AdvanceAmount<>0))
 OR @AdvanceAmount IS NULL OR @AdvanceAmount<0 OR @AdvanceAmount<>ROUND(@AdvanceAmount,3)
 OR (@AdvanceId IS NULL AND @AdvanceAmount<>0) OR (@AdvanceId IS NOT NULL AND (@AdvanceId<=0 OR @AdvanceAmount<=0))
 THROW 51701,'Invalid job or advance selection.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51702,'Stock is busy. Retry.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51702,'Sales accounts are busy. Retry.',1;
 DECLARE @inventory bit,@vat bit,@credit bit,@split bit,@customer bit,@partEnabled bit;
 SELECT @inventory=CASE WHEN @JobId IS NULL THEN Inventory ELSE 0 END,@vat=Vat,@credit=CreditSales,@split=SplitPayment,@customer=Customer,
 @partEnabled=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Sales=1
 AND ((@JobId IS NULL AND SpareParts=1) OR (@JobId IS NOT NULL AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1));
 IF @inventory IS NULL THROW 51703,'Sales is disabled.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Add'),(N'Sales.Post')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 51704,'User, branch or sales permission denied.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PosTerminals WHERE Id=@TerminalId AND BranchId=@BranchId AND Active=1)
 THROW 51704,'Select an active terminal for this branch.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,'Invoice already posted. Check history.',1;
 DECLARE @name nvarchar(150),@mobile nvarchar(30);
 DECLARE @calculated TABLE(ProductId int NULL,UnitId int NULL,ProductCode nvarchar(30),ProductName nvarchar(150),
 ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),
 TaxId int,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),
 ServiceId int NULL,JobEstimateLineId int NULL,LabourRate decimal(18,3) NOT NULL DEFAULT(0));
 IF @JobId IS NOT NULL
 BEGIN
   IF @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId
      WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=N'JobCards.View')
       THROW 51704,'Job card permission denied.',1;
   SELECT @CustomerId=j.CustomerId,@name=c.Name,@mobile=c.Mobile
   FROM dbo.JobCards j WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Customers c ON c.Id=j.CustomerId AND c.Active=1
   WHERE j.Id=@JobId AND j.BranchId=@BranchId AND j.Status=10 AND j.RowVersion=@JobVersion;
   IF @CustomerId IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE JobCardId=@JobId)
       THROW 51705,'Job changed, not ready, or already invoiced. Reload job.',1;
   IF NOT EXISTS(SELECT 1 FROM (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=@JobId ORDER BY Id DESC) q
      WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1)
       THROW 51701,'A passed job quality check is required.',1;
   IF (SELECT COUNT(*) FROM dbo.JobEstimateLines WHERE JobCardId=@JobId) NOT BETWEEN 1 AND 100
       OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ServiceId IS NOT NULL)
       THROW 51701,'Approved estimate is missing or too large.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId CROSS JOIN dbo.ModuleSettings m
      WHERE l.JobCardId=@JobId AND m.Id=1 AND (s.Active=0 OR
      CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END<>1))
      OR (@vat=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND TaxId IS NOT NULL))
       THROW 51708,'Approved service or tax is disabled. Review job.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL)
      AND @partEnabled<>1 THROW 51701,'Enable parts and inventory before invoicing job parts.',1;
   IF EXISTS(
     SELECT 1 FROM (SELECT ProductId,SUM(Quantity) Quantity FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL GROUP BY ProductId) l
     FULL OUTER JOIN (SELECT ProductId,UnitId,-SUM(CONVERT(decimal(28,3),Quantity)) Quantity FROM dbo.JobPartMovements
       WHERE JobCardId=@JobId AND BranchId=@BranchId GROUP BY ProductId,UnitId HAVING SUM(CONVERT(decimal(28,3),Quantity))<>0) m
       ON m.ProductId=l.ProductId
     LEFT JOIN dbo.Products p ON p.Id=l.ProductId
     WHERE l.ProductId IS NULL OR m.ProductId IS NULL OR l.Quantity<>m.Quantity OR p.UnitId<>m.UnitId)
     THROW 51701,'Net issued part quantities or units differ from the approved estimate.',1;
   INSERT @calculated(ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,ServiceId,JobEstimateLineId,LabourRate)
   SELECT l.ProductId,p.UnitId,COALESCE(p.Code,s.Code),l.Description,COALESCE(p.ArabicName,s.ArabicName),
   CASE WHEN l.ProductId IS NOT NULL THEN u.Code ELSE N'SVC' END,l.Quantity,l.ServiceRate+l.LabourRate,l.Discount,l.TaxId,l.TaxRate,l.NetAmount,l.TaxAmount,l.ServiceId,l.Id,l.LabourRate
   FROM dbo.JobEstimateLines l LEFT JOIN dbo.Products p ON p.Id=l.ProductId
   LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId
   WHERE l.JobCardId=@JobId;
 END
 ELSE IF @QuotationId IS NULL
 BEGIN
 IF @CustomerId IS NOT NULL
 BEGIN
   SELECT @name=Name,@mobile=Mobile FROM dbo.Customers WHERE Id=@CustomerId AND Active=1 AND @customer=1;
   IF @name IS NULL THROW 51706,'Select an active customer.',1;
 END;
 DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 INSERT @input SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
 WITH(ProductId int '$.ProductId',Quantity decimal(28,9) '$.Quantity',Rate decimal(28,9) '$.Rate',Discount decimal(28,9) '$.Discount',TaxId int '$.TaxId');
 IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100
 OR EXISTS(SELECT 1 FROM @input WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL
 OR Quantity<=0 OR Quantity>999999999 OR Rate<0 OR Rate>999999999 OR Discount<0 OR Discount>999999999999
 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
 OR EXISTS(SELECT ProductId FROM @input GROUP BY ProductId HAVING COUNT(*)>1)
 THROW 51701,'Enter unique products and valid three-decimal amounts.',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1
 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Active=1 AND u.Kind=5
 WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate)
 THROW 51707,'Product or selling price changed. Refresh the line.',1;
 IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(
 SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
 WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=N'Sales.Approve')
 THROW 51704,'Discount approval permission required.',1;
 IF EXISTS(SELECT 1 FROM @input i LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
 WHERE i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)) THROW 51708,'Select a valid enabled tax.',1;
 INSERT @calculated(ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
 SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,CONVERT(decimal(18,3),i.Quantity),p.SellingPrice,
 CONVERT(decimal(18,3),i.Discount),i.TaxId,COALESCE(t.Rate,0),n.Net,
 CONVERT(decimal(18,3),ROUND(n.Net*COALESCE(t.Rate,0)/100,3))
 FROM @input i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId
 LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
 CROSS APPLY(SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*p.SellingPrice,3))-CONVERT(decimal(18,3),i.Discount) AS Net) n;
 END
 ELSE
 BEGIN
    -- Only the locked, approved quotation can provide historical prices; no client item data is accepted.
    IF @QuotationId<=0 OR @CustomerId IS NOT NULL OR @customer<>1
       OR NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND EstimateQuotation=1)
       OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId
          WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=N'SalesQuotations.View'))
       THROW 52410,'Quotation conversion permission or setting denied.',1;
    SELECT @CustomerId=q.CustomerId,@name=q.CustomerName,@mobile=q.Mobile
    FROM dbo.SalesQuotations q WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Customers c ON c.Id=q.CustomerId AND c.Active=1
    WHERE q.Id=@QuotationId AND q.BranchId=@BranchId AND q.Status=2 AND q.InvoiceId IS NULL
       AND q.ValidUntil>=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
       AND (q.CustomerApproved=1 OR EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND CustomerApproval=0));
    IF @CustomerId IS NULL THROW 52411,'Quotation is unavailable, expired, unapproved or already converted.',1;
    IF EXISTS(SELECT 1 FROM dbo.SalesQuotationLines l
       LEFT JOIN dbo.Products p ON p.Id=l.ProductId AND p.Active=1 AND p.UnitId=l.UnitId
       LEFT JOIN dbo.Lookups u ON u.Id=l.UnitId AND u.Active=1 AND u.Kind=5
       LEFT JOIN dbo.Lookups t ON t.Id=l.TaxId AND t.Active=1 AND t.Kind=2 AND t.Rate=l.TaxRate
       WHERE l.QuotationId=@QuotationId AND (p.Id IS NULL OR u.Id IS NULL OR (l.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL))))
       THROW 52412,'Product unit, tax or active status changed. Review the approved quotation.',1;
    INSERT @calculated(ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
    SELECT ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount+QuoteDiscount,TaxId,TaxRate,NetAmount,TaxAmount
    FROM dbo.SalesQuotationLines WHERE QuotationId=@QuotationId;
    IF NOT EXISTS(SELECT 1 FROM @calculated) THROW 52411,'Quotation contains no lines.',1;
 END;
 -- Branch rules are checked inside the posting transaction after resolving the actual customer snapshot.
 DECLARE @requireCustomer bit=0,@requireMobile bit=0;
 SELECT @requireCustomer=RequireCustomer,@requireMobile=RequireCustomerMobile FROM dbo.GeneralPreferences WITH(HOLDLOCK) WHERE BranchId=@BranchId;
 IF @customer=1 AND (@requireCustomer=1 OR @requireMobile=1) AND (@CustomerId IS NULL OR NULLIF(LTRIM(RTRIM(@name)),N'') IS NULL)
 THROW 51706,'Customer name is required for this branch.',1;
 IF @customer=1 AND @requireMobile=1 AND (@mobile IS NULL OR DATALENGTH(@mobile)<>16 OR @mobile COLLATE Latin1_General_100_BIN2 LIKE N'%[^0-9]%')
 THROW 51706,'Customer mobile must contain exactly eight ASCII digits.',1;
 IF EXISTS(SELECT 1 FROM @calculated WHERE NetAmount<0) THROW 51701,'Discount exceeds line amount.',1;
 DECLARE @total decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM @calculated;
 IF @total<=0 OR @ConfirmedTotal<>@total THROW 51709,'Confirmed total differs from current calculated total.',1;
 DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);
 INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int '$.PaymentTypeId',Amount decimal(28,9) '$.Amount');
 IF (SELECT COUNT(*) FROM @tenders)>10 OR EXISTS(SELECT 1 FROM @tenders a LEFT JOIN dbo.Lookups p
 ON p.Id=a.PaymentTypeId AND p.Kind=1 AND p.Active=1 AND p.Code<>N'CREDIT'
 WHERE p.Id IS NULL OR a.Amount IS NULL OR a.Amount<=0 OR a.Amount>999999999999999.999 OR a.Amount<>ROUND(a.Amount,3))
 OR EXISTS(SELECT PaymentTypeId FROM @tenders GROUP BY PaymentTypeId HAVING COUNT(*)>1)
 OR (@split=0 AND (SELECT COUNT(*) FROM @tenders)>1)
 THROW 51710,'Invalid or disabled payment combination.',1;
 DECLARE @paid decimal(18,3);
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @tenders;
 IF @AdvanceId IS NOT NULL
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND Customer=1)
   OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'CustomerAccounts.View'),(N'CustomerAccounts.Post')) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
   THROW 51704,'Advance allocation permission denied.',1;
   DECLARE @available decimal(28,3);
   SELECT @available=-CONVERT(decimal(28,3),e.Amount) FROM dbo.PartyAccountEntries e WHERE e.Id=@AdvanceId AND e.BranchId=@BranchId AND e.CustomerId=@CustomerId AND e.Kind=3 AND e.OriginalId IS NULL
   AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id);
   SET @available=@available-CONVERT(decimal(28,3),COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE AdvanceId=@AdvanceId),0));
   IF @available IS NULL OR @AdvanceAmount>@available OR @AdvanceAmount>@total
       THROW 51710,'Advance no longer available. Reload and confirm.',1;
 END;
 DECLARE @settled decimal(28,3)=CONVERT(decimal(28,3),@paid)+CONVERT(decimal(28,3),@AdvanceAmount);
 IF @settled>@total OR (@settled<@total AND (@credit=0 OR @CustomerId IS NULL))
 THROW 51710,'Payment must equal total unless credit sales and a customer are available.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=7;
 IF @next IS NULL OR @next>=999999999 THROW 51711,'Configure invoice numbering.',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=7;
 INSERT dbo.SalesInvoices(BranchId,Number,CustomerId,CustomerName,CustomerMobile,TerminalId,InventoryEnabled,RequestToken,UserId,PostedUtc,JobCardId)
 VALUES(@BranchId,@number,@CustomerId,@name,@mobile,@TerminalId,@inventory,@Token,@UserId,@posted,@JobId);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesLines(InvoiceId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,ServiceId,JobEstimateLineId,LabourRate)
 SELECT @id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,ServiceId,JobEstimateLineId,LabourRate FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)
 SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;
 IF @AdvanceId IS NOT NULL
 BEGIN
   INSERT dbo.AdvanceAllocations(AdvanceId,SalesInvoiceId,Amount,UserId,RequestToken,Note,PostedUtc)
   VALUES(@AdvanceId,@id,CONVERT(decimal(18,3),@AdvanceAmount),@UserId,@Token,N'Applied at workshop invoice',@posted);
   DECLARE @allocationId int=CONVERT(int,SCOPE_IDENTITY());
   INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@allocationId,N'AdvanceAllocation',N'Advance allocated at workshop invoice',
   (SELECT @BranchId BranchId,@CustomerId PartyId,@AdvanceId AdvanceId,@id InvoiceId,@AdvanceAmount Amount FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
 END;
 IF @inventory=1
 BEGIN
   DECLARE @note nvarchar(250)=N'Sales invoice '+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,
    @Note=@note,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SaleId=@id;
   UPDATE dbo.SalesInvoices SET StockVoucherId=@voucher WHERE Id=@id;
 END;
 IF @QuotationId IS NOT NULL
 BEGIN
    UPDATE dbo.SalesQuotations SET InvoiceId=@id WHERE Id=@QuotationId AND BranchId=@BranchId AND Status=2 AND InvoiceId IS NULL;
    IF @@ROWCOUNT<>1 THROW 52411,'Quotation already converted.',1;
    INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
    VALUES(@UserId,@QuotationId,N'SalesQuotation',N'Quotation converted',@number,@posted);
 END;
 IF @JobId IS NOT NULL
 BEGIN
   UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
   INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@JobId,N'JobCard',N'Workshop invoice posted',@number,@posted);
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'SalesInvoice',N'Sales invoice posted',(SELECT @BranchId BranchId,@number Number,@CustomerId CustomerId,@TerminalId TerminalId,@QuotationId QuotationId,@JobId JobId,@total Total,@paid CashPaid,@AdvanceAmount AdvanceAllocated,@total-@settled Due FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""","""
ALTER PROCEDURE dbo.UpdateJobEstimate
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,
 @ServiceId int=NULL,@ProductId int=NULL,@Quantity decimal(28,9)=NULL,@Discount decimal(28,9)=NULL,@TaxId int=NULL,
 @LineId int=NULL,@TechnicianId int=NULL,@Note nvarchar(1000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF @Action IN(10,14)
 BEGIN
    DECLARE @stockLock int;
    EXEC @stockLock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
    IF @stockLock<0 THROW 51002,'Stock busy.',1;
 END;
 DECLARE @status int,@approval bit,@estimate bit,@assign bit,@inspect bit,@parts bit,@vat bit,@tech int,@newStatus int,@autoDeduct bit,@jobNumber nvarchar(32);
 SELECT @approval=CustomerApproval,@estimate=EstimateQuotation,@assign=TechnicianAssignment,@inspect=VehicleInspection,@parts=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END,@vat=Vat,@autoDeduct=AutoDeductParts
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1;
 IF @estimate IS NULL THROW 52200,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action IN(4,5,12) THEN N'JobCards.Approve' ELSE N'JobCards.Edit' END))))
 THROW 52201,'Job access denied.',1;
 SELECT @status=Status,@tech=TechnicianId,@jobNumber=Number FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 SET @newStatus=@status;
 IF @Action=1
 BEGIN
   IF @status NOT IN(1,2,3) OR (@inspect=1 AND @status=1) THROW 52203,'Complete required inspection first.',1;
   IF (@ServiceId IS NULL AND @ProductId IS NULL) OR (@ServiceId IS NOT NULL AND @ProductId IS NOT NULL)
   OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>999999 OR @Quantity<>ROUND(@Quantity,3)
   OR @Discount IS NULL OR @Discount<0 OR @Discount<>ROUND(@Discount,3) THROW 52204,'Invalid estimate line.',1;
   DECLARE @name nvarchar(150),@rate decimal(18,3),@labour decimal(18,3)=0,@tax decimal(7,3)=0,@net decimal(18,3),@taxAmount decimal(18,3);
   IF @ServiceId IS NOT NULL
     SELECT @name=s.Name,@rate=s.ServicePrice,@labour=s.LabourCharge FROM dbo.GarageServices s CROSS JOIN dbo.ModuleSettings m WHERE s.Id=@ServiceId AND s.Active=1 AND m.Id=1 AND CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1;
   ELSE IF @parts=1 SELECT @name=Name,@rate=SellingPrice FROM dbo.Products WHERE Id=@ProductId AND Active=1;
   IF @name IS NULL THROW 52204,'Select an active enabled service or part.',1;
   IF @TaxId IS NOT NULL
   BEGIN
     SET @tax=NULL;
     IF @vat=1 SELECT @tax=Rate FROM dbo.Lookups WHERE Id=@TaxId AND Active=1 AND Kind=2 AND Rate BETWEEN 0 AND 100;
     IF @tax IS NULL THROW 52204,'Invalid tax.',1;
   END;
   SET @net=CONVERT(decimal(18,3),ROUND(@Quantity*(@rate+@labour),3)-@Discount);
   IF @net<0 THROW 52204,'Discount exceeds amount.',1;
   SET @taxAmount=CONVERT(decimal(18,3),ROUND(@net*@tax/100,3));
   INSERT dbo.JobEstimateLines(JobCardId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
   VALUES(@JobId,@ServiceId,@ProductId,@name,@Quantity,@rate,@labour,@Discount,@TaxId,@tax,@net,@taxAmount);
   SET @newStatus=3;
 END
 ELSE IF @Action=2 AND @status=3
 BEGIN
   DELETE dbo.JobEstimateLines WHERE Id=@LineId AND JobCardId=@JobId;
   IF @@ROWCOUNT<>1 THROW 52204,'Line missing.',1;
 END
 ELSE IF @Action=3 AND @status=3
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ServiceId IS NOT NULL) THROW 52204,'Add a service first.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId CROSS JOIN dbo.ModuleSettings m
    WHERE l.JobCardId=@JobId AND m.Id=1 AND (s.Active=0 OR NOT(CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1)))
    OR (@parts=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL))
    OR (@vat=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND TaxId IS NOT NULL))
    THROW 52204,'Estimate contains disabled items or tax.',1;
   SET @newStatus=CASE WHEN @approval=1 THEN 4 ELSE 5 END;
 END
 ELSE IF @Action=4 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=5;
 ELSE IF @Action=5 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=3;
 ELSE IF @Action=6 AND @status=5 AND @assign=1
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@TechnicianId AND Active=1) THROW 52204,'Select active technician.',1;
   SET @tech=@TechnicianId;
 END
 ELSE IF @Action=7 AND @status=5
 BEGIN
   IF @assign=1 AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@tech AND Active=1) THROW 52204,'Assign technician.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=10)
     AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND MobileGarage=1)
       OR NOT EXISTS(SELECT 1 FROM dbo.MobileDispatches WHERE JobCardId=@JobId AND ArrivedUtc IS NOT NULL AND StartedUtc IS NULL))
      THROW 52203,'Record mobile dispatch and arrival before starting service.',1;
   SET @newStatus=6;
 END
 ELSE IF @Action=8 AND @status=6 SET @newStatus=7;
 ELSE IF @Action=9 AND @status=7 SET @newStatus=6;
 ELSE IF (@Action=10 AND @status=6) OR (@Action=14 AND @status IN(6,7))
 BEGIN
   DECLARE @required TABLE(ProductId int PRIMARY KEY,Quantity decimal(28,3),Outstanding decimal(28,3));
   INSERT @required
   SELECT l.ProductId,SUM(CONVERT(decimal(28,3),l.Quantity)),SUM(CONVERT(decimal(28,3),l.Quantity))+COALESCE(q.NetMovement,0)
   FROM dbo.JobEstimateLines l
   OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) NetMovement FROM dbo.JobPartMovements m WHERE m.JobCardId=@JobId AND m.ProductId=l.ProductId AND m.BranchId=@BranchId) q
   WHERE l.JobCardId=@JobId AND l.ProductId IS NOT NULL GROUP BY l.ProductId,q.NetMovement;
   IF EXISTS(SELECT 1 FROM @required WHERE Outstanding<0 OR Outstanding>Quantity)
      OR EXISTS(SELECT 1 FROM dbo.JobPartMovements m WHERE m.JobCardId=@JobId AND m.BranchId=@BranchId
          AND NOT EXISTS(SELECT 1 FROM @required r WHERE r.ProductId=m.ProductId)
          GROUP BY m.ProductId HAVING SUM(CONVERT(decimal(28,3),m.Quantity))<>0)
      THROW 52205,'Reconcile job part issues before completion.',1;
   IF @Action=14 AND NOT EXISTS(SELECT 1 FROM @required WHERE Outstanding>0) THROW 52205,'No outstanding parts to issue.',1;
   IF EXISTS(SELECT 1 FROM @required WHERE Outstanding>0)
   BEGIN
     IF @parts=0 OR (@Action=10 AND @autoDeduct=0) THROW 52205,'Issue the outstanding approved parts before completion.',1;
     DECLARE @stockLines nvarchar(max)=(SELECT ProductId,Outstanding Quantity FROM @required WHERE Outstanding>0 FOR JSON PATH);
     DECLARE @stockToken uniqueidentifier=NEWID(),@stockId int,@stockNote nvarchar(250)=N'Job outstanding parts issue '+@jobNumber;
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@stockToken,
          @Note=@stockNote,@Lines=@stockLines,@VoucherId=@stockId OUTPUT;
     INSERT dbo.JobPartsIssues(JobCardId,StockVoucherId) VALUES(@JobId,@stockId);
     INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
       VALUES(@UserId,@JobId,N'JobCard',N'Job parts issued',CONVERT(nvarchar(20),@stockId),SYSUTCDATETIME());
   END
   IF @Action=10 SET @newStatus=8;
 END
 -- Quality results must be recorded by dbo.RecordJobQuality; action 11 is retired.
 ELSE IF @Action=12 AND @status IN(1,2,3,4,5,6,7) AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL
 BEGIN
   IF EXISTS(SELECT 1 FROM dbo.JobPartMovements WHERE JobCardId=@JobId AND BranchId=@BranchId GROUP BY ProductId HAVING SUM(CONVERT(decimal(28,3),Quantity))<>0)
      THROW 52205,'Return all net issued parts before cancelling the job.',1;
   SET @newStatus=12;
 END
 ELSE IF @Action=13 AND @status=9
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=@JobId ORDER BY Id DESC) q WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1)
      THROW 52203,'A passed quality checklist is required.',1;
   SET @newStatus=10;
 END
 ELSE THROW 52203,'Invalid status transition.',1;
 IF @Action=7
    UPDATE dbo.MobileDispatches SET StartedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId AND ArrivedUtc IS NOT NULL AND StartedUtc IS NULL;
 IF @Action=10
    UPDATE dbo.MobileDispatches SET CompletedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId AND StartedUtc IS NOT NULL;
 UPDATE dbo.JobCards SET Status=@newStatus,TechnicianId=@tech,Notes=COALESCE(NULLIF(LTRIM(RTRIM(@Note)),N''),Notes) WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Job workflow '+CONVERT(nvarchar(10),@Action),@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
CREATE PROCEDURE dbo.PostJobPartMovement
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,@Token uniqueidentifier,@Note nvarchar(250),
 @Lines nvarchar(max),@IssueVoucherId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action IS NULL OR @Action NOT BETWEEN 1 AND 3 OR @Version IS NULL OR @Token IS NULL
 OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL OR COALESCE(ISJSON(@Lines),0)<>1
 OR (@Action=1 AND @IssueVoucherId IS NOT NULL) OR (@Action<>1 AND @IssueVoucherId IS NULL) THROW 52204,'Invalid parts request.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51002,'Stock busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND SpareParts=1 AND Inventory=1)
 THROW 52200,'Job inventory is disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action=1 THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END)
 AND (@Action=1 OR EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Inventory.Reverse')))))
 THROW 52201,'Job parts permission denied.',1;
 DECLARE @status int;
 SELECT @status=Status FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF @status NOT IN(6,7) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE JobCardId=@JobId)
 THROW 52203,'Job parts can only be changed before service completion and billing.',1;
 DECLARE @input TABLE(ProductId int NULL,Quantity decimal(28,9) NULL);
 INSERT @input SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int '$.ProductId',Quantity decimal(28,9) '$.Quantity');
 IF (SELECT COUNT(*) FROM @input) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @input WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999 OR Quantity<>ROUND(Quantity,3))
 OR EXISTS(SELECT ProductId FROM @input GROUP BY ProductId HAVING COUNT(*)>1) THROW 52204,'Enter valid unique quantities.',1;
 DECLARE @id int,@kind int=CASE WHEN @Action=1 THEN 3 ELSE 2 END;
 IF @Action=1
 BEGIN
    IF EXISTS(SELECT 1 FROM @input x
      LEFT JOIN dbo.JobEstimateLines e ON e.JobCardId=@JobId AND e.ProductId=x.ProductId
      OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) Movement FROM dbo.JobPartMovements m WHERE m.JobCardId=@JobId AND m.BranchId=@BranchId AND m.ProductId=x.ProductId) q
      WHERE e.Id IS NULL OR COALESCE(q.Movement,0)>0 OR x.Quantity>e.Quantity+COALESCE(q.Movement,0))
      THROW 52205,'Issue quantity exceeds approved outstanding parts.',1;
 END
 ELSE
 BEGIN
    IF NOT EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@JobId AND StockVoucherId=@IssueVoucherId)
      THROW 52204,'Original issue does not belong to this job.',1;
    IF @Action=2 AND EXISTS(SELECT 1 FROM @input x LEFT JOIN dbo.JobEstimateLines e ON e.JobCardId=@JobId AND e.ProductId=x.ProductId
       WHERE e.Id IS NULL OR x.Quantity>e.Quantity) THROW 52205,'Unused return exceeds approved required quantity.',1;
 END;
 EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=@kind,@UserId=@UserId,@Token=@Token,@Note=@Note,@Lines=@Lines,
    @VoucherId=@id OUTPUT,@JobReturnIssueId=@IssueVoucherId;
 IF @Action=1 INSERT dbo.JobPartsIssues(JobCardId,StockVoucherId) VALUES(@JobId,@id);
 ELSE INSERT dbo.JobPartReturns(StockVoucherId,IssueVoucherId,Action) VALUES(@id,@IssueVoucherId,@Action);
 IF @Action=2
 BEGIN
    DECLARE @amended TABLE(LineId int PRIMARY KEY,ProductId int,OldQty decimal(18,3),NewQty decimal(18,3),OldDiscount decimal(18,3),
      NewDiscount decimal(18,3),OldNet decimal(18,3),NewNet decimal(18,3),OldTax decimal(18,3),NewTax decimal(18,3));
    INSERT @amended
    SELECT e.Id,e.ProductId,e.Quantity,n.Qty,e.Discount,d.Amount,e.NetAmount,g.Gross-d.Amount,e.TaxAmount,
       CONVERT(decimal(18,3),ROUND((g.Gross-d.Amount)*e.TaxRate/100,3))
    FROM @input x JOIN dbo.JobEstimateLines e ON e.JobCardId=@JobId AND e.ProductId=x.ProductId
    CROSS APPLY(SELECT CONVERT(decimal(18,3),e.Quantity-x.Quantity) Qty) n
    CROSS APPLY(SELECT CONVERT(decimal(18,3),ROUND(n.Qty*e.ServiceRate,3)) Gross) g
    CROSS APPLY(SELECT dbo.SalesReturnAllocation(e.Discount,e.Quantity,n.Qty) Amount) a
    CROSS APPLY(SELECT CASE WHEN a.Amount>g.Gross THEN g.Gross ELSE a.Amount END Amount) d;
    INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
    VALUES(@UserId,@JobId,N'JobCard',N'Approved unused parts amendment',(SELECT @id VoucherId,@Note Reason,JSON_QUERY((SELECT * FROM @amended FOR JSON PATH)) Changes FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
    UPDATE e SET Quantity=a.NewQty,Discount=a.NewDiscount,NetAmount=a.NewNet,TaxAmount=a.NewTax
    FROM dbo.JobEstimateLines e JOIN @amended a ON a.LineId=e.Id WHERE a.NewQty>0;
    DELETE e FROM dbo.JobEstimateLines e JOIN @amended a ON a.LineId=e.Id WHERE a.NewQty=0;
 END;
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',CASE @Action WHEN 1 THEN N'Partial job parts issue' WHEN 2 THEN N'Unused job parts returned' ELSE N'Job parts issue correction' END,
   (SELECT @id VoucherId,@IssueVoucherId OriginalIssue,@Note Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
"""})
            migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve linked job issue and return history.");
}
