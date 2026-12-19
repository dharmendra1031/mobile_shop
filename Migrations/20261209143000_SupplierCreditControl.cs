using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209143000_SupplierCreditControl")]
public sealed class SupplierCreditControl : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.Suppliers ADD CreditDays int NULL;
EXEC(N'ALTER TABLE dbo.Suppliers ADD CONSTRAINT CK_Suppliers_CreditDays CHECK(CreditDays IS NULL OR CreditDays BETWEEN 0 AND 365);');
""");
        var exposure = """
CREATE FUNCTION dbo.SupplierCreditExposure(@SupplierId int)
RETURNS TABLE AS RETURN
(
 SELECT i.Id,i.BranchId,i.DueDate,CONVERT(decimal(28,3),COALESCE(a.Amount,0)-COALESCE(r.Amount,0)-COALESCE(p.Amount,0)+COALESCE(f.Amount,0)) Outstanding
 FROM dbo.PurchaseInvoices i
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=i.Id) a
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.PurchaseReturnLines WHERE InvoiceId=i.Id) r
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END)) Amount FROM dbo.SupplierPayments WHERE InvoiceId=i.Id) p
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),RefundAmount)) Amount FROM dbo.PurchaseReturns WHERE InvoiceId=i.Id) f
 WHERE i.SupplierId=@SupplierId
)
""";
        var invoice = """
ALTER PROCEDURE dbo.PostPurchaseInvoice
             @BranchId int,@UserId int,@ReceiptId int,@Token uniqueidentifier,@SupplierReference nvarchar(100),
             @InvoiceDate date,@DueDate date=NULL,@ConfirmedTotal decimal(28,9),@CreditOverrideReason nvarchar(250)=NULL
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51400,'Invoice requires its own transaction.',1;
             SET @SupplierReference=LTRIM(RTRIM(@SupplierReference));
             IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(@SupplierReference,N'') IS NULL OR @InvoiceDate IS NULL
             OR @InvoiceDate<'19000101' OR @InvoiceDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR (@DueDate IS NOT NULL AND @DueDate<@InvoiceDate)
             OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<0 OR @ConfirmedTotal>999999999999999.999 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
             THROW 51401,'Check supplier invoice reference, date and total.',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:PurchaseDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
             IF @lock<0 THROW 51402,'Purchase is busy. Retry.',1;
             DECLARE @vat bit;
             SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
             IF @vat IS NULL THROW 51403,'Purchase is disabled.',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Post')) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
             THROW 51404,'User, branch or invoice permission denied.',1;
             DECLARE @supplier int,@creditLimit decimal(18,3),@creditDays int;
             SET @CreditOverrideReason=NULLIF(LTRIM(RTRIM(@CreditOverrideReason)),N'');
             SELECT @supplier=d.SupplierId,@creditLimit=s.CreditLimit,@creditDays=s.CreditDays FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
             JOIN dbo.Suppliers s ON s.Id=d.SupplierId AND s.Active=1 WHERE r.Id=@ReceiptId AND r.BranchId=@BranchId AND d.BranchId=@BranchId AND d.Kind=2 AND d.Status=1;
             IF @supplier IS NULL THROW 51405,'Select a posted receipt for an active supplier in this branch.',1;
             IF @DueDate IS NULL AND @creditDays IS NOT NULL SET @DueDate=DATEADD(day,@creditDays,@InvoiceDate);
             IF EXISTS(SELECT 1 FROM dbo.PurchaseInvoices WHERE ReceiptId=@ReceiptId OR RequestToken=@Token OR (SupplierId=@supplier AND SupplierReference=@SupplierReference))
             THROW 51406,'Receipt or supplier invoice already posted.',1;
             IF @vat=0 AND EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines r JOIN dbo.PurchaseLines l ON l.Id=r.OrderLineId WHERE r.ReceiptId=@ReceiptId AND l.TaxId IS NOT NULL)
             THROW 51407,'VAT is disabled. Review the approved purchase.',1;
             DECLARE @amounts TABLE(OrderLineId int PRIMARY KEY,NetAmount decimal(18,3),TaxAmount decimal(18,3));
             INSERT @amounts SELECT OrderLineId,NetAmount,TaxAmount FROM dbo.PurchaseInvoiceAmounts(@ReceiptId);
             DECLARE @total decimal(18,3)=(SELECT SUM(NetAmount+TaxAmount) FROM @amounts);
             IF @total IS NULL OR @total<>@ConfirmedTotal THROW 51408,'Supplier invoice total does not match approved receipt allocation.',1;
             DECLARE @creditOverride bit=0;
             IF EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1)
             BEGIN
                 DECLARE @exposure decimal(28,3)=0,@overdue decimal(28,3)=0;
                 SELECT @exposure=COALESCE(SUM(CASE WHEN x.Outstanding>0 THEN x.Outstanding ELSE 0 END),0),
                        @overdue=COALESCE(SUM(CASE WHEN x.Outstanding>0 AND x.DueDate<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) THEN x.Outstanding ELSE 0 END),0)
                 FROM dbo.SupplierCreditExposure(@supplier) x;
                 IF (@creditLimit>0 AND @exposure+@total>@creditLimit) OR @overdue>0
                 BEGIN
                     SET @creditOverride=1;
                     IF @CreditOverrideReason IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=N'Purchase.Approve'))
                         THROW 51413,'Supplier credit limit or overdue balance requires authorized override and reason.',1;
                 END;
             END;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=4;
             IF @next IS NULL OR @next>=999999999 THROW 51409,'Configure invoice numbering.',1;
             SET @text=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=4;
             INSERT dbo.PurchaseInvoices(ReceiptId,BranchId,SupplierId,Number,SupplierReference,InvoiceDate,DueDate,RequestToken,UserId,PostedUtc)
             VALUES(@ReceiptId,@BranchId,@supplier,@number,@SupplierReference,@InvoiceDate,@DueDate,@Token,@UserId,SYSUTCDATETIME());
             DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
             INSERT dbo.PurchaseInvoiceLines(InvoiceId,OrderLineId,NetAmount,TaxAmount) SELECT @id,OrderLineId,NetAmount,TaxAmount FROM @amounts;
             INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'PurchaseInvoice',CASE WHEN @creditOverride=1 THEN N'Purchase invoice credit override' ELSE N'Purchase invoice posted' END,CASE WHEN @creditOverride=1 THEN @CreditOverrideReason ELSE @SupplierReference END,SYSUTCDATETIME());
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END
""";
        foreach(var sql in new[]{exposure,invoice}) migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve supplier credit terms and approval history.");
}
