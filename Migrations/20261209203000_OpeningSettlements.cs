using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209203000_OpeningSettlements")]
public sealed class OpeningSettlements:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.Sql("""
DECLARE @kind sysname=(SELECT name FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.PartyAccountEntries') AND parent_column_id=COLUMNPROPERTY(OBJECT_ID(N'dbo.PartyAccountEntries'),N'Kind','ColumnId'));
IF @kind IS NULL THROW 52800,'Expected opening entry kind constraint not found.',1;
DECLARE @dropKindSql nvarchar(max)=N'ALTER TABLE dbo.PartyAccountEntries DROP CONSTRAINT '+QUOTENAME(@kind);
EXEC sys.sp_executesql @dropKindSql;
ALTER TABLE dbo.PartyAccountEntries DROP CONSTRAINT CK_PartyAccountEntries_Payment;
ALTER TABLE dbo.PartyAccountEntries ADD OpeningId int NULL REFERENCES dbo.PartyAccountEntries(Id);
""");
 migrationBuilder.Sql("""
ALTER TABLE dbo.PartyAccountEntries ADD CONSTRAINT CK_PartyAccountEntries_Kind CHECK(Kind IN(1,2,3,4)),
 CONSTRAINT CK_PartyAccountEntries_Payment CHECK(
 (Kind=3 AND OpeningId IS NULL AND PaymentTypeId IS NOT NULL AND PaymentCode IS NOT NULL AND ((OriginalId IS NULL AND Amount<0) OR (OriginalId IS NOT NULL AND Amount>0))) OR
 (Kind IN(1,2) AND OpeningId IS NULL AND PaymentTypeId IS NULL AND PaymentCode IS NULL) OR
 (Kind=4 AND OpeningId IS NOT NULL AND PaymentTypeId IS NOT NULL AND PaymentCode IS NOT NULL));
CREATE INDEX IX_PartyAccountEntries_OpeningId ON dbo.PartyAccountEntries(OpeningId);
""");
 foreach(var statement in new[]{"""
ALTER PROCEDURE dbo.PostPartyAccountEntry
 @BranchId int,@UserId int,@Supplier bit,@PartyId int,@Kind int,@Amount decimal(28,9),@PaymentTypeId int=NULL,
 @Note nvarchar(250),@Token uniqueidentifier,@OriginalId int=NULL,@OpeningId int=NULL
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
  SELECT @Kind=Kind,@Amount=-Amount,@PaymentTypeId=PaymentTypeId,@code=PaymentCode,@OpeningId=OpeningId
  FROM dbo.PartyAccountEntries WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL
  AND ((@Supplier=1 AND SupplierId=@PartyId) OR (@Supplier=0 AND CustomerId=@PartyId));
  IF @Kind=1 AND EXISTS(SELECT 1 FROM dbo.PartyAccountEntries WHERE OpeningId=@OriginalId AND OriginalId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=PartyAccountEntries.Id)) THROW 52804,'Reverse opening settlements before reversing the opening.',1;
  IF @Kind=3 AND EXISTS(SELECT 1 FROM dbo.AdvanceAllocations WHERE AdvanceId=@OriginalId GROUP BY AdvanceId HAVING SUM(Amount)>0) THROW 52804,'Reverse allocations before reversing advance.',1;
  IF @Kind IS NULL OR EXISTS(SELECT 1 FROM dbo.PartyAccountEntries WHERE OriginalId=@OriginalId) THROW 52804,'Invalid or already reversed entry.',1;
  IF @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=@module+N'.Reverse') THROW 52803,'Reverse permission required.',1;
 END
 ELSE
 BEGIN
  IF @Kind IS NULL OR @Kind NOT IN(1,2,3,4) OR @Amount IS NULL OR @Amount=0 OR ABS(@Amount)>999999999999999.999 OR @Amount<>ROUND(@Amount,3) THROW 52800,'Invalid entry amount or kind.',1;
  IF (@Supplier=1 AND NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@PartyId AND Active=1)) OR (@Supplier=0 AND NOT EXISTS(SELECT 1 FROM dbo.Customers WHERE Id=@PartyId AND Active=1)) THROW 52800,'Select active party.',1;
  IF @Kind=1 AND EXISTS(SELECT 1 FROM dbo.PartyAccountEntries e WHERE e.BranchId=@BranchId AND e.Kind=1 AND e.OriginalId IS NULL
   AND ((@Supplier=1 AND e.SupplierId=@PartyId) OR (@Supplier=0 AND e.CustomerId=@PartyId))
   AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)) THROW 52804,'Opening already posted. Reverse it before correction.',1;
  IF @Kind<>4 AND @OpeningId IS NOT NULL THROW 52800,'Opening link only allowed for settlement.',1;
  IF @Kind=4
  BEGIN
   DECLARE @remaining decimal(28,3);
   SELECT @remaining=CONVERT(decimal(28,3),e.Amount)+CONVERT(decimal(28,3),COALESCE((SELECT SUM(s.Amount) FROM dbo.PartyAccountEntries s WHERE s.OpeningId=e.Id),0)) FROM dbo.PartyAccountEntries e WHERE e.Id=@OpeningId AND e.Kind=1 AND e.OriginalId IS NULL AND e.BranchId=@BranchId AND ((@Supplier=1 AND e.SupplierId=@PartyId) OR (@Supplier=0 AND e.CustomerId=@PartyId)) AND NOT EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id);
   IF @remaining IS NULL OR @remaining=0 OR @Amount<=0 OR @Amount>ABS(@remaining) THROW 52804,'Settlement exceeds remaining opening balance.',1;
   SET @Amount=CASE WHEN @remaining>0 THEN -@Amount ELSE @Amount END;
   SELECT @code=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT';
   IF @code IS NULL THROW 52800,'Select an actual payment method.',1;
  END
  ELSE IF @Kind=3
  BEGIN
   IF @Amount>=0 THROW 52800,'Advance must reduce the balance.',1;
   SELECT @code=Code FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT';
   IF @code IS NULL THROW 52800,'Select an actual payment method.',1;
  END
  ELSE IF @PaymentTypeId IS NOT NULL THROW 52800,'Opening and adjustments do not move cash.',1;
 END;
 IF @Kind IN(1,2,4) AND @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=@module+N'.Approve') THROW 52803,'Opening and adjustment require approval.',1;
 INSERT dbo.PartyAccountEntries(BranchId,CustomerId,SupplierId,Kind,Amount,PaymentTypeId,PaymentCode,Note,RequestToken,OriginalId,UserId,PostedUtc,OpeningId)
 VALUES(@BranchId,CASE WHEN @Supplier=0 THEN @PartyId END,CASE WHEN @Supplier=1 THEN @PartyId END,@Kind,@Amount,@PaymentTypeId,@code,@Note,@Token,@OriginalId,@UserId,SYSUTCDATETIME(),@OpeningId);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'PartyAccountEntry',CASE WHEN @OriginalId IS NULL THEN N'Account entry posted' ELSE N'Account entry reversed' END,(SELECT @BranchId BranchId,@PartyId PartyId,@Supplier Supplier,@Kind Kind,@Amount Amount,@code PaymentCode,@OriginalId OriginalId,@OpeningId OpeningId,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""",
"""
ALTER FUNCTION dbo.CashDayTotals(@BranchId int,@BusinessDate date)
RETURNS TABLE AS RETURN
(
 SELECT CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN x.Amount>0 THEN x.Amount ELSE 0 END),0)) InAmount,
        CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN x.Amount<0 THEN -x.Amount ELSE 0 END),0)) OutAmount,COUNT_BIG(*) ActivityCount
 FROM (SELECT DATEADD(hour,-3,CONVERT(datetime2,@BusinessDate)) StartUtc,DATEADD(hour,21,CONVERT(datetime2,@BusinessDate)) EndUtc) d
 CROSS APPLY(
  SELECT CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END) Amount
  FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
  WHERE i.BranchId=@BranchId AND p.PaymentCode=N'CASH' AND p.PostedUtc>=d.StartUtc AND p.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL THEN -p.Amount ELSE p.Amount END)
  FROM dbo.SupplierPayments p JOIN dbo.Lookups t ON t.Id=p.PaymentTypeId
  WHERE p.BranchId=@BranchId AND t.Code=N'CASH' AND p.PostedUtc>=d.StartUtc AND p.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),r.RefundAmount)
  FROM dbo.PurchaseReturns r JOIN dbo.Lookups t ON t.Id=r.RefundPaymentTypeId
  WHERE r.BranchId=@BranchId AND r.RefundAmount>0 AND t.Code=N'CASH' AND r.PostedUtc>=d.StartUtc AND r.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),CASE WHEN e.OriginalId IS NULL THEN -e.Amount ELSE e.Amount END)
  FROM dbo.Expenses e JOIN dbo.Lookups t ON t.Id=e.PaymentTypeId
  WHERE e.BranchId=@BranchId AND t.Code=N'CASH' AND e.PostedUtc>=d.StartUtc AND e.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),CASE WHEN e.CustomerId IS NOT NULL THEN -e.Amount ELSE e.Amount END)
  FROM dbo.PartyAccountEntries e WHERE e.BranchId=@BranchId AND e.Kind IN(3,4) AND e.PaymentCode=N'CASH' AND e.PostedUtc>=d.StartUtc AND e.PostedUtc<d.EndUtc
 ) x
)
""",
"""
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
                 SELECT @exposure=CASE WHEN @exposure+CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0))>0 THEN @exposure+CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0)) ELSE 0 END FROM dbo.PartyAccountEntries WHERE SupplierId=@supplier AND Kind IN(1,2,4);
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
             INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'PurchaseInvoice',CASE WHEN @creditOverride=1 THEN N'Purchase invoice credit override' ELSE N'Purchase invoice posted' END,(SELECT @BranchId BranchId,@supplier SupplierId,@ReceiptId ReceiptId,@number Number,@total Total,@SupplierReference SupplierReference,@DueDate DueDate,@creditOverride CreditOverride,@CreditOverrideReason Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
             COMMIT; SELECT @id;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END
"""}) migrationBuilder.Sql("EXEC(N'"+statement.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve opening settlement history.");
}
