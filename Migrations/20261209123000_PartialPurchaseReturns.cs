using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209123000_PartialPurchaseReturns")]
public sealed class PartialPurchaseReturns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.PurchaseReturns ADD RefundAmount decimal(18,3) NOT NULL CONSTRAINT DF_PurchaseReturns_Refund DEFAULT(0), RefundPaymentTypeId int NULL REFERENCES dbo.Lookups(Id), RefundReference nvarchar(100) NULL;
CREATE UNIQUE INDEX UX_PurchaseReturns_IdInvoice ON dbo.PurchaseReturns(Id,InvoiceId);
CREATE TABLE dbo.PurchaseReturnLines(
 ReturnId int NOT NULL,InvoiceId int NOT NULL,OrderLineId int NOT NULL,
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0),NetAmount decimal(18,3) NOT NULL CHECK(NetAmount>=0),TaxAmount decimal(18,3) NOT NULL CHECK(TaxAmount>=0),
 CONSTRAINT PK_PurchaseReturnLines PRIMARY KEY(ReturnId,OrderLineId),
 CONSTRAINT FK_PurchaseReturnLines_Return FOREIGN KEY(ReturnId,InvoiceId) REFERENCES dbo.PurchaseReturns(Id,InvoiceId),
 CONSTRAINT FK_PurchaseReturnLines_Invoice FOREIGN KEY(InvoiceId,OrderLineId) REFERENCES dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId)
);
CREATE INDEX IX_PurchaseReturnLines_Invoice ON dbo.PurchaseReturnLines(InvoiceId,OrderLineId) INCLUDE(Quantity,NetAmount,TaxAmount);
EXEC(N'ALTER TABLE dbo.PurchaseReturns ADD CONSTRAINT CK_PurchaseReturns_Refund CHECK((RefundAmount=0 AND RefundPaymentTypeId IS NULL AND RefundReference IS NULL) OR (RefundAmount>0 AND RefundPaymentTypeId IS NOT NULL AND RefundReference IS NOT NULL));');
EXEC(N'INSERT dbo.PurchaseReturnLines(ReturnId,InvoiceId,OrderLineId,Quantity,NetAmount,TaxAmount)
 SELECT r.Id,r.InvoiceId,l.OrderLineId,rl.Quantity,l.NetAmount,l.TaxAmount
 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId JOIN dbo.PurchaseInvoiceLines l ON l.InvoiceId=i.Id
 JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=i.ReceiptId AND rl.OrderLineId=l.OrderLineId;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns r WHERE NOT EXISTS(SELECT 1 FROM dbo.PurchaseReturnLines l WHERE l.ReturnId=r.Id)) THROW 51511,''Existing return lacks original receipt lines.'',1;');
DROP INDEX UX_PurchaseReturns_Invoice ON dbo.PurchaseReturns;
CREATE INDEX IX_PurchaseReturns_Invoice ON dbo.PurchaseReturns(InvoiceId,Id);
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
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE StockVoucherId=@OriginalId)
      THROW 51006,'Voucher cannot be reversed.',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,'Invalid stock voucher.',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,'Invalid stock voucher.',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int '$.ProductId', Quantity decimal(38,10) '$.Quantity');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL OR @ReturnId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,'Opening stock is allowed before the first stock movement only.',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,'Invalid stock voucher.',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,'Branch access denied.',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,'Product unit does not match existing stock.',1;
 IF (@negative=0 OR @ReturnId IS NOT NULL) AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,'Insufficient available stock.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,'Configure available stock document numbering.',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END
""";
        var payment = """
ALTER PROCEDURE dbo.PostSupplierPayment
             @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51400,'Payment requires its own transaction.',1;
             IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
             OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'') IS NULL))
             THROW 51401,'Enter a positive three-decimal payment.',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:PurchaseDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
             IF @lock<0 THROW 51402,'Purchase is busy. Retry.',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
             THROW 51403,'Supplier accounting is disabled.',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'SupplierAccounts.View'),(N'SupplierAccounts.Post'),(CASE WHEN @OriginalId IS NULL THEN N'SupplierAccounts.Post' ELSE N'SupplierAccounts.Reverse' END)) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
             THROW 51404,'User, branch or payment permission denied.',1;
             IF @OriginalId IS NOT NULL
             BEGIN
                SET @InvoiceId=NULL;
                SELECT @InvoiceId=InvoiceId,@PaymentTypeId=PaymentTypeId,@Amount=Amount
                FROM dbo.SupplierPayments WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
                IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE OriginalId=@OriginalId)
                   THROW 51411,'Payment cannot be reversed.',1;
             END;
             IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
             THROW 51405,'Invoice not found in this branch.',1;
             
             IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,'Payment already posted.',1;
             IF @OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT')
             THROW 51407,'Select an active non-credit payment type.',1;
             DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
             @paid decimal(18,3)=(SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
             SET @total=@total-COALESCE((SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseReturnLines WHERE InvoiceId=@InvoiceId),0);
             SET @paid=@paid-COALESCE((SELECT SUM(RefundAmount) FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId),0);
             IF @OriginalId IS NULL AND @total=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId) THROW 51412,'Fully returned invoice cannot be paid.',1;
             IF @total IS NULL OR (@OriginalId IS NULL AND @Amount>@total-@paid) OR (@OriginalId IS NOT NULL AND @Amount>@paid) THROW 51408,'Payment exceeds outstanding invoice amount.',1;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
             IF @next IS NULL OR @next>=999999999 THROW 51409,'Configure payment numbering.',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
             INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc,OriginalId)
             VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''),@Token,@UserId,SYSUTCDATETIME(),@OriginalId);
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
             INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'SupplierPayment',CASE WHEN @OriginalId IS NULL THEN N'Supplier payment posted' ELSE N'Supplier payment reversed' END,@Reference,SYSUTCDATETIME());
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END
""";
        var returned = """
ALTER PROCEDURE dbo.PostPurchaseReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250),@Lines nvarchar(max)=NULL,@ConfirmedTotal decimal(28,9)=NULL,@RefundAmount decimal(28,9)=0,@RefundPaymentTypeId int=NULL,@RefundReference nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51500,'Return requires its own transaction.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 51501,'Return reason required.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51502,'Stock is busy. Retry.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:PurchaseDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51502,'Purchase is busy. Retry.',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @inventory IS NULL THROW 51503,'Purchase is disabled.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Post'),(N'Purchase.Reverse')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 51504,'User, branch or return permission denied.',1;
 DECLARE @originalStock int,@hadInventory bit;
 SELECT @originalStock=r.StockVoucherId,@hadInventory=r.InventoryEnabled
 FROM dbo.PurchaseInvoices i JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId
 WHERE i.Id=@InvoiceId AND i.BranchId=@BranchId AND r.BranchId=@BranchId;
 IF @hadInventory IS NULL THROW 51505,'Invoice not found in this branch.',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE RequestToken=@Token) THROW 51506,'Purchase return already posted.',1;
 IF @hadInventory=1 AND (@inventory=0 OR @originalStock IS NULL) THROW 51508,'Enable inventory and review original receipt.',1;
 DECLARE @source TABLE(OrderLineId int PRIMARY KEY,Quantity decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),PriorQty decimal(18,3),PriorNet decimal(18,3),PriorTax decimal(18,3));
 INSERT @source
 SELECT l.OrderLineId,rl.Quantity,l.NetAmount,l.TaxAmount,COALESCE(p.Qty,0),COALESCE(p.Net,0),COALESCE(p.Tax,0)
 FROM dbo.PurchaseInvoiceLines l JOIN dbo.PurchaseInvoices i ON i.Id=l.InvoiceId
 JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=i.ReceiptId AND rl.OrderLineId=l.OrderLineId
 OUTER APPLY(SELECT SUM(x.Quantity) Qty,SUM(x.NetAmount) Net,SUM(x.TaxAmount) Tax FROM dbo.PurchaseReturnLines x WHERE x.InvoiceId=l.InvoiceId AND x.OrderLineId=l.OrderLineId) p
 WHERE l.InvoiceId=@InvoiceId;
 IF NOT EXISTS(SELECT 1 FROM @source WHERE Quantity>PriorQty) THROW 51506,'All items already returned.',1;
 DECLARE @items TABLE(OrderLineId int,Quantity decimal(28,9));
 IF @Lines IS NULL INSERT @items SELECT OrderLineId,Quantity-PriorQty FROM @source WHERE Quantity>PriorQty;
 ELSE
 BEGIN
  IF ISJSON(@Lines)<>1 THROW 51501,'Invalid return lines.',1;
  INSERT @items SELECT OrderLineId,Quantity FROM OPENJSON(@Lines) WITH(OrderLineId int '$.OrderLineId',Quantity decimal(28,9) '$.Quantity');
 END;
 IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT OrderLineId FROM @items GROUP BY OrderLineId HAVING COUNT(*)>1)
 OR EXISTS(SELECT 1 FROM @items a LEFT JOIN @source s ON s.OrderLineId=a.OrderLineId WHERE s.OrderLineId IS NULL OR a.Quantity IS NULL OR a.Quantity<=0 OR a.Quantity<>ROUND(a.Quantity,3) OR a.Quantity>s.Quantity-s.PriorQty)
 THROW 51501,'Return quantities exceed the remaining original receipt quantities.',1;
 DECLARE @calculated TABLE(OrderLineId int PRIMARY KEY,Quantity decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @calculated SELECT s.OrderLineId,a.Quantity,
 dbo.SalesReturnAllocation(s.NetAmount,s.Quantity,CONVERT(decimal(18,3),s.PriorQty+a.Quantity))-s.PriorNet,
 dbo.SalesReturnAllocation(s.TaxAmount,s.Quantity,CONVERT(decimal(18,3),s.PriorQty+a.Quantity))-s.PriorTax
 FROM @items a JOIN @source s ON s.OrderLineId=a.OrderLineId;
 IF EXISTS(SELECT 1 FROM @calculated WHERE NetAmount<0 OR TaxAmount<0) THROW 51501,'Invalid historical allocation.',1;
 DECLARE @returned decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @calculated);
 IF @Lines IS NOT NULL AND (@ConfirmedTotal IS NULL OR @ConfirmedTotal<>@returned) THROW 51501,'Return total changed. Review quantities and amounts.',1;
 DECLARE @remaining decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount-PriorNet-PriorTax) FROM @source)-@returned;
 DECLARE @paid decimal(18,3)=(SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId)
 -COALESCE((SELECT SUM(RefundAmount) FROM dbo.PurchaseReturns WHERE InvoiceId=@InvoiceId),0);
 DECLARE @requiredRefund decimal(18,3)=CASE WHEN @paid>@remaining THEN @paid-@remaining ELSE 0 END;
 IF @RefundAmount IS NULL OR @RefundAmount<>@requiredRefund THROW 51507,'Record the exact actual supplier refund required by the return.',1;
 SET @RefundReference=NULLIF(LTRIM(RTRIM(@RefundReference)),N'');
 IF @requiredRefund>0
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1) OR (@admin=0 AND EXISTS(
  SELECT p.Permission FROM (VALUES(N'SupplierAccounts.View'),(N'SupplierAccounts.Post')) p(Permission)
  WHERE NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
  THROW 51504,'Supplier settlement permission required.',1;
  IF NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@RefundPaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT') OR @RefundReference IS NULL THROW 51507,'Select actual refund method and reference.',1;
 END
 ELSE IF @RefundPaymentTypeId IS NOT NULL OR @RefundReference IS NOT NULL THROW 51507,'No refund is due.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=5;
 IF @next IS NULL OR @next>=999999999 THROW 51509,'Configure purchase return numbering.',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=5;
 INSERT dbo.PurchaseReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc,RefundAmount,RefundPaymentTypeId,RefundReference)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@requiredRefund,@RefundPaymentTypeId,@RefundReference);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@stock int,@stockNote nvarchar(250)=N'Purchase return '+@number;
 INSERT dbo.PurchaseReturnLines(ReturnId,InvoiceId,OrderLineId,Quantity,NetAmount,TaxAmount) SELECT @id,@InvoiceId,OrderLineId,Quantity,NetAmount,TaxAmount FROM @calculated;
 IF @hadInventory=1
 BEGIN
    EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=NULL,@ReturnId=@id,@VoucherId=@stock OUTPUT;
    IF @stock IS NULL THROW 51510,'Return stock did not post.',1;
    UPDATE dbo.PurchaseReturns SET StockVoucherId=@stock WHERE Id=@id;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'PurchaseReturn',N'Purchase return posted',@Note,SYSUTCDATETIME());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""";
        foreach(var procedure in new[]{stock,payment,returned})
            migrationBuilder.Sql("EXEC(N'"+procedure.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve posted purchase return and refund history; restore a verified backup.");
}
