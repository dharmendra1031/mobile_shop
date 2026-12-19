using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class PurchaseBilling : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.PurchaseInvoices(
 Id int IDENTITY CONSTRAINT PK_PurchaseInvoices PRIMARY KEY,
 ReceiptId int NOT NULL REFERENCES dbo.PurchaseReceipts(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
 Number nvarchar(32) NOT NULL, SupplierReference nvarchar(100) NOT NULL,
 InvoiceDate date NOT NULL, DueDate date NULL, RequestToken uniqueidentifier NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_PurchaseInvoices_DueDate CHECK(DueDate IS NULL OR DueDate>=InvoiceDate)
);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Receipt ON dbo.PurchaseInvoices(ReceiptId);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Number ON dbo.PurchaseInvoices(BranchId,Number);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Reference ON dbo.PurchaseInvoices(SupplierId,SupplierReference);
CREATE UNIQUE INDEX UX_PurchaseInvoices_Token ON dbo.PurchaseInvoices(RequestToken);
CREATE INDEX IX_PurchaseInvoices_BranchSupplier ON dbo.PurchaseInvoices(BranchId,SupplierId,Id);
CREATE TABLE dbo.PurchaseInvoiceLines(
 InvoiceId int NOT NULL REFERENCES dbo.PurchaseInvoices(Id),
 OrderLineId int NOT NULL REFERENCES dbo.PurchaseLines(Id),
 NetAmount decimal(18,3) NOT NULL, TaxAmount decimal(18,3) NOT NULL,
 CONSTRAINT PK_PurchaseInvoiceLines PRIMARY KEY(InvoiceId,OrderLineId),
 CONSTRAINT CK_PurchaseInvoiceLines_Amounts CHECK(NetAmount>=0 AND TaxAmount>=0)
);
CREATE TABLE dbo.SupplierPayments(
 Id int IDENTITY CONSTRAINT PK_SupplierPayments PRIMARY KEY,
 InvoiceId int NOT NULL REFERENCES dbo.PurchaseInvoices(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL, PaymentTypeId int NOT NULL REFERENCES dbo.Lookups(Id),
 Amount decimal(18,3) NOT NULL, Reference nvarchar(100) NULL,
 RequestToken uniqueidentifier NOT NULL, UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_SupplierPayments_Amount CHECK(Amount>0)
);
CREATE UNIQUE INDEX UX_SupplierPayments_Number ON dbo.SupplierPayments(BranchId,Number);
CREATE UNIQUE INDEX UX_SupplierPayments_Token ON dbo.SupplierPayments(RequestToken);
CREATE INDEX IX_SupplierPayments_Invoice ON dbo.SupplierPayments(InvoiceId,Id) INCLUDE(Amount);
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE FUNCTION dbo.PurchaseInvoiceAmounts(@ReceiptId int)
RETURNS TABLE AS RETURN
(
 SELECT rl.OrderLineId,rl.Quantity,
 CONVERT(decimal(18,3),ROUND(l.NetAmount*qty.AfterQty/CONVERT(decimal(12,3),l.Quantity),3)-ROUND(l.NetAmount*qty.BeforeQty/CONVERT(decimal(12,3),l.Quantity),3)) NetAmount,
 CONVERT(decimal(18,3),ROUND(l.TaxAmount*qty.AfterQty/CONVERT(decimal(12,3),l.Quantity),3)-ROUND(l.TaxAmount*qty.BeforeQty/CONVERT(decimal(12,3),l.Quantity),3)) TaxAmount
 FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId
 OUTER APPLY(SELECT CONVERT(decimal(12,3),COALESCE(SUM(r.Quantity),0)) BeforeQty FROM dbo.PurchaseReceiptLines r
             WHERE r.OrderLineId=rl.OrderLineId AND r.ReceiptId<rl.ReceiptId) prev
 CROSS APPLY(SELECT prev.BeforeQty,CONVERT(decimal(12,3),prev.BeforeQty+rl.Quantity) AfterQty) qty
 WHERE rl.ReceiptId=@ReceiptId
);');
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE PROCEDURE dbo.PostPurchaseInvoice
 @BranchId int,@UserId int,@ReceiptId int,@Token uniqueidentifier,@SupplierReference nvarchar(100),
 @InvoiceDate date,@DueDate date=NULL,@ConfirmedTotal decimal(28,9)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''Invoice requires its own transaction.'',1;
 SET @SupplierReference=LTRIM(RTRIM(@SupplierReference));
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR NULLIF(@SupplierReference,N'''') IS NULL OR @InvoiceDate IS NULL
 OR @InvoiceDate<''19000101'' OR @InvoiceDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR (@DueDate IS NOT NULL AND @DueDate<@InvoiceDate)
 OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<0 OR @ConfirmedTotal>999999999999999.999 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
 THROW 51401,''Check supplier invoice reference, date and total.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51403,''Purchase is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(N''Purchase.Post'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''User, branch or invoice permission denied.'',1;
 DECLARE @supplier int;
 SELECT @supplier=d.SupplierId FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
 JOIN dbo.Suppliers s ON s.Id=d.SupplierId AND s.Active=1 WHERE r.Id=@ReceiptId AND r.BranchId=@BranchId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1;
 IF @supplier IS NULL THROW 51405,''Select a posted receipt for an active supplier in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE ReceiptId=@ReceiptId OR RequestToken=@Token OR (SupplierId=@supplier AND SupplierReference=@SupplierReference))
 THROW 51406,''Receipt or supplier invoice already posted.'',1;
 IF @vat=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId WHERE r.ReceiptId=@ReceiptId AND l.TaxId IS NOT NULL)
 THROW 51407,''VAT is disabled. Review the approved purchase.'',1;
 DECLARE @amounts TABLE(OrderLineId int PRIMARY KEY,NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @amounts SELECT OrderLineId,NetAmount,TaxAmount FROM dbo.PurchaseInvoiceAmounts(@ReceiptId);
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @amounts);
 IF @total IS NULL OR @total<>@ConfirmedTotal THROW 51408,''Supplier invoice total does not match approved receipt allocation.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=4;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure invoice numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=4;
 INSERT dbo.PurchaseInvoices(ReceiptId,BranchId,SupplierId,Number,SupplierReference,InvoiceDate,DueDate,RequestToken,UserId,PostedUtc)
 VALUES(@ReceiptId,@BranchId,@supplier,@number,@SupplierReference,@InvoiceDate,@DueDate,@Token,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId,NetAmount,TaxAmount) SELECT @id,OrderLineId,NetAmount,TaxAmount FROM @amounts;
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE PROCEDURE dbo.PostSupplierPayment
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,@Amount decimal(28,9),@Reference nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51400,''Payment requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
 THROW 51401,''Enter a positive three-decimal payment.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51402,''Purchase is busy. Retry.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1 AND Accounting=1)
 THROW 51403,''Supplier accounting is disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''SupplierAccounts.View''),(N''SupplierAccounts.Post'')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51404,''User, branch or payment permission denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId)
 THROW 51405,''Invoice not found in this branch.'',1;
 IF EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE RequestToken=@Token) THROW 51406,''Payment already posted.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
 THROW 51407,''Select an active non-credit payment type.'',1;
 DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=@InvoiceId),
 @paid decimal(18,3)=(SELECT COALESCE(SUM(Amount),0) FROM dbo.SupplierPayments WHERE InvoiceId=@InvoiceId);
 IF @total IS NULL OR @Amount>@total-@paid THROW 51408,''Payment exceeds outstanding invoice amount.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51409,''Configure payment numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SupplierPayments(InvoiceId,BranchId,Number,PaymentTypeId,Amount,Reference,RequestToken,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@PaymentTypeId,@Amount,NULLIF(LTRIM(RTRIM(@Reference)),N''''),@Token,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices) OR EXISTS(SELECT 1 FROM dbo.SupplierPayments)
 THROW 51410,'Purchase financial history exists. Restore a verified backup instead.',1;
DROP PROCEDURE dbo.PostSupplierPayment;
DROP PROCEDURE dbo.PostPurchaseInvoice;
DROP FUNCTION dbo.PurchaseInvoiceAmounts;
DROP TABLE dbo.SupplierPayments;
DROP TABLE dbo.PurchaseInvoiceLines;
DROP TABLE dbo.PurchaseInvoices;
""");
}
