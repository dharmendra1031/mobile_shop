using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209173000_AdvanceAllocations")]
public sealed class AdvanceAllocations : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.Sql("""
CREATE TABLE dbo.AdvanceAllocations(
 Id int IDENTITY PRIMARY KEY, AdvanceId int NOT NULL REFERENCES dbo.PartyAccountEntries(Id),
 SalesInvoiceId int NULL REFERENCES dbo.SalesInvoices(Id), PurchaseInvoiceId int NULL REFERENCES dbo.PurchaseInvoices(Id),
 Amount decimal(18,3) NOT NULL, OriginalId int NULL REFERENCES dbo.AdvanceAllocations(Id),
 UserId int NOT NULL REFERENCES dbo.Users(UserId), RequestToken uniqueidentifier NOT NULL, Note nvarchar(250) NOT NULL, PostedUtc datetime2 NOT NULL,
 CHECK((SalesInvoiceId IS NULL AND PurchaseInvoiceId IS NOT NULL) OR (SalesInvoiceId IS NOT NULL AND PurchaseInvoiceId IS NULL)),
 CHECK((OriginalId IS NULL AND Amount>0) OR (OriginalId IS NOT NULL AND Amount<0))
);
CREATE UNIQUE INDEX UX_AdvanceAllocations_Token ON dbo.AdvanceAllocations(RequestToken);
CREATE UNIQUE INDEX UX_AdvanceAllocations_Original ON dbo.AdvanceAllocations(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE INDEX IX_AdvanceAllocations_Advance ON dbo.AdvanceAllocations(AdvanceId);
CREATE INDEX IX_AdvanceAllocations_Sales ON dbo.AdvanceAllocations(SalesInvoiceId);
CREATE INDEX IX_AdvanceAllocations_Purchase ON dbo.AdvanceAllocations(PurchaseInvoiceId);
""");
 foreach(var statement in new[]{"""
CREATE VIEW dbo.AdvanceInvoiceBalances AS
SELECT CONVERT(bit,0) Supplier,i.Id,i.BranchId,i.CustomerId PartyId,i.Number,
CONVERT(decimal(28,3),COALESCE(t.Amount,0)-COALESCE(r.Amount,0)-COALESCE(p.Amount,0)-COALESCE(a.Amount,0)) Balance
FROM dbo.SalesInvoices i
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.SalesLines WHERE InvoiceId=i.Id)t
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.SalesReturnLines WHERE InvoiceId=i.Id)r
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)) Amount FROM dbo.SalesPayments WHERE InvoiceId=i.Id)p
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=i.Id)a
WHERE i.CustomerId IS NOT NULL
UNION ALL
SELECT CONVERT(bit,1),i.Id,i.BranchId,i.SupplierId,i.Number,
CONVERT(decimal(28,3),COALESCE(t.Amount,0)-COALESCE(r.Amount,0)-COALESCE(p.Amount,0)+COALESCE(f.Amount,0)-COALESCE(a.Amount,0))
FROM dbo.PurchaseInvoices i
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=i.Id)t
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseReturnLines WHERE InvoiceId=i.Id)r
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)) Amount FROM dbo.SupplierPayments WHERE InvoiceId=i.Id)p
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),RefundAmount)) Amount FROM dbo.PurchaseReturns WHERE InvoiceId=i.Id)f
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=i.Id)a
""",
"""
CREATE PROCEDURE dbo.PostAdvanceAllocation
 @BranchId int,@UserId int,@Supplier bit,@PartyId int,@AdvanceId int,@InvoiceId int,@Amount decimal(28,9),@Note nvarchar(250),@Token uniqueidentifier,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Supplier IS NULL OR @PartyId IS NULL OR @PartyId<=0 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52810,'Invalid allocation.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@resource nvarchar(255)=CASE WHEN @Supplier=1 THEN N'GarageERP:PurchaseDocuments' ELSE N'GarageERP:SalesDocuments' END;
 EXEC @lock=sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52811,'Account busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND SpareParts=1 AND ((@Supplier=1 AND Purchase=1) OR (@Supplier=0 AND Customer=1 AND Sales=1))) THROW 52812,'Account disabled.',1;
 DECLARE @role int,@admin bit=0,@module nvarchar(30)=CASE WHEN @Supplier=1 THEN N'SupplierAccounts' ELSE N'CustomerAccounts' END;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(@module+N'.View'),(@module+N'.Post'),(@module+CASE WHEN @OriginalId IS NULL THEN N'.Post' ELSE N'.Reverse' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))) THROW 52813,'Permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE RequestToken=@Token) THROW 52814,'Duplicate request.',1;
 IF @OriginalId IS NOT NULL
 BEGIN
  SET @AdvanceId=NULL;
  SELECT @AdvanceId=AdvanceId,@InvoiceId=CASE WHEN @Supplier=1 THEN PurchaseInvoiceId ELSE SalesInvoiceId END,@Amount=-Amount FROM dbo.AdvanceAllocations WHERE Id=@OriginalId AND OriginalId IS NULL;
  IF @AdvanceId IS NULL OR @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE OriginalId=@OriginalId) THROW 52814,'Invalid or reversed allocation.',1;
 END
 ELSE IF @AdvanceId IS NULL OR @AdvanceId<=0 OR @InvoiceId IS NULL OR @InvoiceId<=0 OR @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3) THROW 52810,'Invalid amount.',1;
 DECLARE @advance decimal(28,3),@due decimal(28,3);
 SELECT @advance=-CONVERT(decimal(28,3),e.Amount) FROM dbo.PartyAccountEntries e WHERE e.Id=@AdvanceId AND e.BranchId=@BranchId AND e.Kind=3 AND e.OriginalId IS NULL AND ((@Supplier=1 AND e.SupplierId=@PartyId) OR (@Supplier=0 AND e.CustomerId=@PartyId))
 AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id);
 IF @advance IS NULL THROW 52814,'Advance unavailable.',1;
 SELECT @due=Balance FROM dbo.AdvanceInvoiceBalances WHERE Supplier=@Supplier AND Id=@InvoiceId AND BranchId=@BranchId AND PartyId=@PartyId;
 SET @advance=@advance-COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE AdvanceId=@AdvanceId),0);
 IF @due IS NULL OR (@OriginalId IS NULL AND (@Amount>@advance OR @Amount>@due)) THROW 52815,'Allocation exceeds available advance or invoice due.',1;
 INSERT dbo.AdvanceAllocations(AdvanceId,SalesInvoiceId,PurchaseInvoiceId,Amount,OriginalId,UserId,RequestToken,Note,PostedUtc)
 VALUES(@AdvanceId,CASE WHEN @Supplier=0 THEN @InvoiceId END,CASE WHEN @Supplier=1 THEN @InvoiceId END,@Amount,@OriginalId,@UserId,@Token,LTRIM(RTRIM(@Note)),SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@id,N'AdvanceAllocation',CASE WHEN @OriginalId IS NULL THEN N'Advance allocated' ELSE N'Allocation reversed' END,
 (SELECT @BranchId BranchId,@PartyId PartyId,@Supplier Supplier,@AdvanceId AdvanceId,@InvoiceId InvoiceId,@Amount Amount,@OriginalId OriginalId,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""",
"""
ALTER PROCEDURE dbo.PostCustomerReceipt
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@PaymentTypeId int,
 @Amount decimal(28,9),@Reference nvarchar(100)=NULL,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51800,'Receipt requires its own transaction.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
 OR (@OriginalId IS NULL AND (@Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)))
 OR (@OriginalId IS NOT NULL AND (@OriginalId<=0 OR NULLIF(LTRIM(RTRIM(@Reference)),N'') IS NULL))
 THROW 51801,'Check receipt amount or correction reason.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51802,'Sales accounts are busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1 AND Customer=1 AND Accounting=1)
 THROW 51803,'Customer accounts are disabled.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'CustomerAccounts.View'),(N'CustomerAccounts.Post'),(CASE WHEN @OriginalId IS NULL THEN N'CustomerAccounts.Post' ELSE N'CustomerAccounts.Reverse' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 51804,'Customer account permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE RequestToken=@Token) THROW 51805,'Receipt already posted.',1;
 DECLARE @paymentCode nvarchar(30);
 IF @OriginalId IS NOT NULL
 BEGIN
    SET @InvoiceId=NULL;
    SELECT @InvoiceId=p.InvoiceId,@PaymentTypeId=p.PaymentTypeId,@paymentCode=p.PaymentCode,@Amount=p.Amount
    FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
    WHERE p.Id=@OriginalId AND i.BranchId=@BranchId AND p.OriginalId IS NULL AND p.ReturnId IS NULL;
    IF @InvoiceId IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesPayments WHERE OriginalId=@OriginalId)
    THROW 51806,'Receipt cannot be reversed.',1;
 END
 ELSE
 BEGIN
    SELECT @paymentCode=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT';
    IF @paymentCode IS NULL THROW 51801,'Select an active payment type.',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId AND CustomerId IS NOT NULL)
 OR (@OriginalId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE InvoiceId=@InvoiceId))
 THROW 51806,'Invoice unavailable or receipt reversal after return is restricted.',1;
 DECLARE @total decimal(18,3),@paid decimal(18,3);
 SELECT @total=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
 SELECT @total=@total-COALESCE(SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)),0) FROM dbo.SalesReturnLines WHERE InvoiceId=@InvoiceId;
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @paid<0 OR (@OriginalId IS NULL AND @Amount>@total-@paid-COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=@InvoiceId),0)) OR (@OriginalId IS NOT NULL AND @Amount>@paid)
 THROW 51807,'Receipt exceeds available balance.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=10;
 IF @next IS NULL OR @next>=999999999 THROW 51808,'Configure payment document numbering.',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 IF EXISTS(SELECT 1 FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId WHERE i.BranchId=@BranchId AND p.ReceiptNumber=@number)
 OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE BranchId=@BranchId AND Number=@number)
 THROW 51808,'Payment number already used.',1;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=10;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReceiptNumber,RequestToken,Reference,OriginalId)
 VALUES(@InvoiceId,@PaymentTypeId,@paymentCode,@Amount,@UserId,SYSUTCDATETIME(),@number,@Token,NULLIF(LTRIM(RTRIM(@Reference)),N''),@OriginalId);
 DECLARE @receiptId int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@receiptId,N'CustomerReceipt',CASE WHEN @OriginalId IS NULL THEN N'Customer receipt posted' ELSE N'Customer receipt reversed' END,
 (SELECT @BranchId BranchId,@InvoiceId InvoiceId,@Amount Amount,@paymentCode PaymentCode,@OriginalId OriginalId,@Reference Reference FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT;
 SELECT @InvoiceId;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""",
"""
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
             IF @total IS NULL OR (@OriginalId IS NULL AND @Amount>@total-@paid-COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=@InvoiceId),0)) OR (@OriginalId IS NOT NULL AND @Amount>@paid) THROW 51408,'Payment exceeds outstanding invoice amount.',1;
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
""",
"""
ALTER PROCEDURE dbo.PostSalesReturn
 @BranchId int,@UserId int,@InvoiceId int,@Token uniqueidentifier,@Note nvarchar(250),
 @ConfirmedRefund decimal(28,9),@Confirmed bit,@Lines nvarchar(max)=NULL,@Refunds nvarchar(max)=NULL,@ConfirmedReturnAmount decimal(28,9)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51900,'Return requires its own transaction.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 OR @ConfirmedRefund IS NULL OR @ConfirmedRefund<0 OR @ConfirmedRefund<>ROUND(@ConfirmedRefund,3)
 OR (@Lines IS NOT NULL AND (COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Refunds),0)<>1 OR @ConfirmedReturnAmount IS NULL))
 OR (@ConfirmedReturnAmount IS NOT NULL AND (@ConfirmedReturnAmount<0 OR @ConfirmedReturnAmount<>ROUND(@ConfirmedReturnAmount,3)))
 THROW 51901,'Enter return reason and confirmed refund.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51902,'Stock is busy.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51902,'Sales accounts are busy.',1;
 DECLARE @inventory bit;
 SELECT @inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
 IF @inventory IS NULL THROW 51903,'Sales disabled.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Post'),(N'Sales.Reverse')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 51904,'Sales return permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE RequestToken=@Token)
 THROW 51905,'Return already posted.',1;
 DECLARE @originalStock bit,@originalVoucher int;
 SELECT @originalStock=InventoryEnabled,@originalVoucher=StockVoucherId FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId;
 IF @originalStock IS NULL OR (@originalStock=1 AND (@inventory=0 OR @originalVoucher IS NULL))
 THROW 51906,'Invoice unavailable or original inventory posting requires enabled inventory.',1;
 -- Both full and partial returns use remaining original quantities and cumulative allocated amounts.
 DECLARE @remaining TABLE(ProductId int PRIMARY KEY,Quantity decimal(18,3),PriorQuantity decimal(18,3),
   Discount decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),
   PriorDiscount decimal(18,3),PriorNet decimal(18,3),PriorTax decimal(18,3));
 INSERT @remaining
 SELECT l.ProductId,l.Quantity,COALESCE(r.Quantity,0),l.Discount,l.NetAmount,l.TaxAmount,
   COALESCE(r.Discount,0),COALESCE(r.NetAmount,0),COALESCE(r.TaxAmount,0)
 FROM dbo.SalesLines l OUTER APPLY(
   SELECT SUM(rl.Quantity) Quantity,SUM(rl.Discount) Discount,SUM(rl.NetAmount) NetAmount,SUM(rl.TaxAmount) TaxAmount
   FROM dbo.SalesReturnLines rl WHERE rl.InvoiceId=l.InvoiceId AND rl.ProductId=l.ProductId
 ) r WHERE l.InvoiceId=@InvoiceId;
 IF NOT EXISTS(SELECT 1 FROM @remaining WHERE Quantity>PriorQuantity)
 OR EXISTS(SELECT 1 FROM @remaining WHERE PriorQuantity>Quantity OR PriorDiscount>Discount OR PriorNet>NetAmount OR PriorTax>TaxAmount)
 THROW 51906,'No valid remaining returnable items.',1;
 DECLARE @items TABLE(ProductId int NULL,Quantity decimal(28,9) NULL);
 IF @Lines IS NULL
   INSERT @items SELECT ProductId,Quantity-PriorQuantity FROM @remaining WHERE Quantity>PriorQuantity;
 ELSE
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int '$.ProductId',Quantity decimal(28,9) '$.Quantity');
 IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100
 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
 OR EXISTS(SELECT 1 FROM @items i LEFT JOIN @remaining r ON r.ProductId=i.ProductId
    WHERE r.ProductId IS NULL OR i.Quantity IS NULL OR i.Quantity<=0 OR i.Quantity<>ROUND(i.Quantity,3) OR i.Quantity>r.Quantity-r.PriorQuantity)
 THROW 51909,'Return quantities exceed the remaining original quantities.',1;
 DECLARE @calculated TABLE(ProductId int PRIMARY KEY,Quantity decimal(18,3),Discount decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @calculated
 SELECT r.ProductId,CONVERT(decimal(18,3),i.Quantity),
   dbo.SalesReturnAllocation(r.Discount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorDiscount,
   dbo.SalesReturnAllocation(r.NetAmount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorNet,
   dbo.SalesReturnAllocation(r.TaxAmount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorTax
 FROM @items i JOIN @remaining r ON r.ProductId=i.ProductId;
 IF EXISTS(SELECT 1 FROM @calculated WHERE Discount<0 OR NetAmount<0 OR TaxAmount<0)
 THROW 51909,'Original return allocation is inconsistent.',1;
 IF EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=@InvoiceId GROUP BY SalesInvoiceId HAVING SUM(Amount)>0) THROW 51907,'Reverse advance allocations before returning.',1;
 DECLARE @returnAmount decimal(18,3),@netBefore decimal(18,3),@paid decimal(18,3),@refund decimal(18,3);
 SELECT @returnAmount=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM @calculated;
 SELECT @netBefore=SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount-PriorNet-PriorTax)) FROM @remaining;
 DECLARE @available TABLE(PaymentTypeId int,PaymentCode nvarchar(30),Amount decimal(18,3),PRIMARY KEY(PaymentTypeId,PaymentCode));
 INSERT @available SELECT PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)))
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId GROUP BY PaymentTypeId,PaymentCode;
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM @available;
 SET @refund=CASE WHEN @paid>@netBefore-@returnAmount THEN @paid-(@netBefore-@returnAmount) ELSE 0 END;
 IF @netBefore IS NULL OR @returnAmount>@netBefore OR @paid<0 OR @paid>@netBefore OR EXISTS(SELECT 1 FROM @available WHERE Amount<0)
 OR @refund<>@ConfirmedRefund OR (@ConfirmedReturnAmount IS NOT NULL AND @returnAmount<>@ConfirmedReturnAmount) OR ISNULL(@Confirmed,0)<>1
 THROW 51907,'Return value or actual refund changed. Reload and confirm.',1;
 -- Full remaining return keeps the existing original-tender policy. Partial returns require explicit allocation by original tender.
 DECLARE @actual TABLE(PaymentTypeId int NULL,PaymentCode nvarchar(100) NULL,Amount decimal(28,9) NULL);
 IF @Lines IS NULL
   INSERT @actual SELECT PaymentTypeId,PaymentCode,Amount FROM @available WHERE Amount>0;
 ELSE
   INSERT @actual SELECT PaymentTypeId,PaymentCode,Amount FROM OPENJSON(@Refunds) WITH(PaymentTypeId int '$.PaymentTypeId',PaymentCode nvarchar(100) '$.PaymentCode',Amount decimal(28,9) '$.Amount');
 IF (SELECT COUNT(*) FROM @actual)>100
 OR EXISTS(SELECT PaymentTypeId,PaymentCode FROM @actual GROUP BY PaymentTypeId,PaymentCode HAVING COUNT(*)>1)
 OR EXISTS(SELECT 1 FROM @actual a LEFT JOIN @available v ON v.PaymentTypeId=a.PaymentTypeId AND v.PaymentCode=a.PaymentCode
    WHERE v.PaymentTypeId IS NULL OR a.Amount IS NULL OR a.Amount<=0 OR a.Amount<>ROUND(a.Amount,3) OR a.Amount>v.Amount)
 OR COALESCE((SELECT SUM(Amount) FROM @actual),0)<>@refund
 THROW 51907,'Refund must match required amount and original available payment methods.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=8;
 IF @next IS NULL OR @next>=999999999 THROW 51908,'Configure sales return numbering.',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=8;
 INSERT dbo.SalesReturns(InvoiceId,BranchId,Number,RequestToken,Note,UserId,PostedUtc)
 VALUES(@InvoiceId,@BranchId,@number,@Token,LTRIM(RTRIM(@Note)),@UserId,@posted);
 DECLARE @returnId int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesReturnLines(ReturnId,InvoiceId,ProductId,Quantity,Discount,NetAmount,TaxAmount)
 SELECT @returnId,@InvoiceId,ProductId,Quantity,Discount,NetAmount,TaxAmount FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReturnId)
 SELECT @InvoiceId,PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),Amount),@UserId,@posted,@returnId FROM @actual;
 IF @originalStock=1
 BEGIN
   DECLARE @stockNote nvarchar(250)=N'Sales return '+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,
    @Note=@stockNote,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SalesReturnId=@returnId;
   UPDATE dbo.SalesReturns SET StockVoucherId=@voucher WHERE Id=@returnId;
 END;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""",
"""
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
 IF EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=@InvoiceId GROUP BY PurchaseInvoiceId HAVING SUM(Amount)>0) THROW 51507,'Reverse advance allocations before returning.',1;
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
""",
"""
ALTER PROCEDURE dbo.PostPartyAccountEntry
 @BranchId int,@UserId int,@Supplier bit,@PartyId int,@Kind int,@Amount decimal(28,9),@PaymentTypeId int=NULL,
 @Note nvarchar(250),@Token uniqueidentifier,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Supplier IS NULL OR @PartyId IS NULL OR @PartyId<=0 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52800,'Invalid account entry.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@resource nvarchar(255)=CASE WHEN @Supplier=1 THEN N'GarageERP:PurchaseDocuments' ELSE N'GarageERP:SalesDocuments' END;
 EXEC @lock=sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52801,'Account busy. Retry.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Accounting=1 AND SpareParts=1 AND ((@Supplier=1 AND Purchase=1) OR (@Supplier=0 AND Customer=1 AND Sales=1)))
 THROW 52802,'Account module disabled.',1;
 DECLARE @role int,@admin bit=0,@module nvarchar(30)=CASE WHEN @Supplier=1 THEN N'SupplierAccounts' ELSE N'CustomerAccounts' END;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(@module+N'.View'),(@module+N'.Post')) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 52803,'Account permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.PartyAccountEntries WHERE RequestToken=@Token) THROW 52804,'Request already posted.',1;
 DECLARE @code nvarchar(30);
 IF @OriginalId IS NOT NULL
 BEGIN
  SET @Kind=NULL;
  SELECT @Kind=Kind,@Amount=-Amount,@PaymentTypeId=PaymentTypeId,@code=PaymentCode
  FROM dbo.PartyAccountEntries WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL
  AND ((@Supplier=1 AND SupplierId=@PartyId) OR (@Supplier=0 AND CustomerId=@PartyId));
  IF @Kind=3 AND EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE AdvanceId=@OriginalId GROUP BY AdvanceId HAVING SUM(Amount)>0) THROW 52804,'Reverse allocations before reversing advance.',1;
  IF @Kind IS NULL OR EXISTS(SELECT 1 FROM dbo.PartyAccountEntries WHERE OriginalId=@OriginalId) THROW 52804,'Invalid or already reversed entry.',1;
  IF @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=@module+N'.Reverse') THROW 52803,'Reverse permission required.',1;
 END
 ELSE
 BEGIN
  IF @Kind IS NULL OR @Kind NOT IN(1,2,3) OR @Amount IS NULL OR @Amount=0 OR ABS(@Amount)>999999999999999.999 OR @Amount<>ROUND(@Amount,3) THROW 52800,'Invalid entry amount or kind.',1;
  IF (@Supplier=1 AND NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@PartyId AND Active=1)) OR (@Supplier=0 AND NOT EXISTS(SELECT 1 FROM dbo.Customers WHERE Id=@PartyId AND Active=1)) THROW 52800,'Select active party.',1;
  IF @Kind=1 AND EXISTS(SELECT 1 FROM dbo.PartyAccountEntries e WHERE e.BranchId=@BranchId AND e.Kind=1 AND e.OriginalId IS NULL
   AND ((@Supplier=1 AND e.SupplierId=@PartyId) OR (@Supplier=0 AND e.CustomerId=@PartyId))
   AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)) THROW 52804,'Opening already posted. Reverse it before correction.',1;
  IF @Kind=3
  BEGIN
   IF @Amount>=0 THROW 52800,'Advance must reduce the balance.',1;
   SELECT @code=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT';
   IF @code IS NULL THROW 52800,'Select an actual payment method.',1;
  END
  ELSE IF @PaymentTypeId IS NOT NULL THROW 52800,'Opening and adjustments do not move cash.',1;
 END;
 IF @Kind IN(1,2) AND @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=@module+N'.Approve') THROW 52803,'Opening and adjustment require approval.',1;
 INSERT dbo.PartyAccountEntries(BranchId,CustomerId,SupplierId,Kind,Amount,PaymentTypeId,PaymentCode,Note,RequestToken,OriginalId,UserId,PostedUtc)
 VALUES(@BranchId,CASE WHEN @Supplier=0 THEN @PartyId END,CASE WHEN @Supplier=1 THEN @PartyId END,@Kind,@Amount,@PaymentTypeId,@code,@Note,@Token,@OriginalId,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'PartyAccountEntry',CASE WHEN @OriginalId IS NULL THEN N'Account entry posted' ELSE N'Account entry reversed' END,(SELECT @BranchId BranchId,@PartyId PartyId,@Supplier Supplier,@Kind Kind,@Amount Amount,@code PaymentCode,@OriginalId OriginalId,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""",
"""
ALTER FUNCTION dbo.SupplierCreditExposure(@SupplierId int)
RETURNS TABLE AS RETURN
(
 SELECT i.Id,i.BranchId,i.DueDate,CONVERT(decimal(28,3),COALESCE(a.Amount,0)-COALESCE(r.Amount,0)-COALESCE(p.Amount,0)+COALESCE(f.Amount,0)-COALESCE(aa.Amount,0)) Outstanding
 FROM dbo.PurchaseInvoices i
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=i.Id) a
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseReturnLines WHERE InvoiceId=i.Id) r
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)) Amount FROM dbo.SupplierPayments WHERE InvoiceId=i.Id) p
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),RefundAmount)) Amount FROM dbo.PurchaseReturns WHERE InvoiceId=i.Id) f
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),Amount)) Amount FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=i.Id) aa
 WHERE i.SupplierId=@SupplierId
)
"""}) migrationBuilder.Sql("EXEC(N'"+statement.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve advance allocation history.");
}
