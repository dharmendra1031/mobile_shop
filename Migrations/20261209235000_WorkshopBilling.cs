using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261209235000_WorkshopBilling")]
public sealed class WorkshopBilling:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
    // Preserve all retail invoice and return rows; identify each original line by numeric ID.
    migrationBuilder.Sql("""
ALTER TABLE dbo.SalesInvoices ADD JobCardId int NULL CONSTRAINT FK_SalesInvoices_JobCard REFERENCES dbo.JobCards(Id);
ALTER TABLE dbo.SalesLines ADD Id int IDENTITY(1,1) NOT NULL,
 ServiceId int NULL CONSTRAINT FK_SalesLines_Service REFERENCES dbo.GarageServices(Id),
 JobEstimateLineId int NULL CONSTRAINT FK_SalesLines_JobEstimate REFERENCES dbo.JobEstimateLines(Id),
 LabourRate decimal(18,3) NOT NULL CONSTRAINT DF_SalesLines_LabourRate DEFAULT(0);
ALTER TABLE dbo.SalesReturnLines ADD LineId int NULL;
""");
    migrationBuilder.Sql("""
UPDATE r SET LineId=l.Id FROM dbo.SalesReturnLines r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId AND l.ProductId=r.ProductId;
IF EXISTS(SELECT 1 FROM dbo.SalesReturnLines WHERE LineId IS NULL) THROW 52840,'Historical return line missing. Upgrade aborted.',1;
ALTER TABLE dbo.SalesReturnLines DROP CONSTRAINT FK_SalesReturnLines_Original;
ALTER TABLE dbo.SalesReturnLines DROP CONSTRAINT PK_SalesReturnLines;
DROP INDEX IX_SalesReturnLines_InvoiceProduct ON dbo.SalesReturnLines;
ALTER TABLE dbo.SalesLines DROP CONSTRAINT PK_SalesLines;
ALTER TABLE dbo.SalesLines ALTER COLUMN ProductId int NULL;
ALTER TABLE dbo.SalesLines ALTER COLUMN UnitId int NULL;
ALTER TABLE dbo.SalesReturnLines ALTER COLUMN ProductId int NULL;
ALTER TABLE dbo.SalesReturnLines ALTER COLUMN LineId int NOT NULL;
ALTER TABLE dbo.SalesLines ADD CONSTRAINT PK_SalesLines PRIMARY KEY(Id);
CREATE UNIQUE INDEX UX_SalesLines_InvoiceLine ON dbo.SalesLines(InvoiceId,Id);
CREATE UNIQUE INDEX UX_SalesLines_RetailProduct ON dbo.SalesLines(InvoiceId,ProductId) WHERE ProductId IS NOT NULL AND JobEstimateLineId IS NULL;
CREATE UNIQUE INDEX UX_SalesLines_JobEstimate ON dbo.SalesLines(JobEstimateLineId) WHERE JobEstimateLineId IS NOT NULL;
CREATE UNIQUE INDEX UX_SalesInvoices_JobCard ON dbo.SalesInvoices(JobCardId) WHERE JobCardId IS NOT NULL;
ALTER TABLE dbo.SalesInvoices ADD CONSTRAINT CK_SalesInvoices_JobNoDoubleStock CHECK(JobCardId IS NULL OR (InventoryEnabled=0 AND StockVoucherId IS NULL AND CustomerId IS NOT NULL));
ALTER TABLE dbo.SalesLines ADD CONSTRAINT CK_SalesLines_Source CHECK(
 ((ProductId IS NOT NULL AND UnitId IS NOT NULL AND ServiceId IS NULL AND LabourRate=0)
 OR (ProductId IS NULL AND UnitId IS NULL AND ServiceId IS NOT NULL AND JobEstimateLineId IS NOT NULL))
 AND LabourRate>=0 AND LabourRate<=Rate);
ALTER TABLE dbo.SalesReturnLines ADD CONSTRAINT PK_SalesReturnLines PRIMARY KEY(ReturnId,LineId),
 CONSTRAINT FK_SalesReturnLines_OriginalLine FOREIGN KEY(InvoiceId,LineId) REFERENCES dbo.SalesLines(InvoiceId,Id);
CREATE INDEX IX_SalesReturnLines_InvoiceLine ON dbo.SalesReturnLines(InvoiceId,LineId) INCLUDE(ProductId,Quantity,Discount,NetAmount,TaxAmount);
""");
    foreach(var statement in new[]{"""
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
   BEGIN
     DECLARE @jobVoucher int;
     SELECT @jobVoucher=ji.StockVoucherId FROM dbo.JobPartsIssues ji JOIN dbo.StockVouchers v ON v.Id=ji.StockVoucherId
     WHERE ji.JobCardId=@JobId AND v.BranchId=@BranchId AND v.Kind=3 AND NOT EXISTS(SELECT 1 FROM dbo.StockVouchers rv WHERE rv.OriginalId=v.Id);
     IF @partEnabled<>1 OR @jobVoucher IS NULL THROW 51701,'Issue approved job parts before invoicing.',1;
     IF EXISTS(
       SELECT 1 FROM (SELECT ProductId,SUM(Quantity) Quantity FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL GROUP BY ProductId) l
       FULL OUTER JOIN (SELECT ProductId,SUM(Quantity) Quantity,MIN(UnitId) UnitId FROM dbo.StockMovements WHERE VoucherId=@jobVoucher AND BranchId=@BranchId GROUP BY ProductId) m ON m.ProductId=l.ProductId
       LEFT JOIN dbo.Products p ON p.Id=l.ProductId
       WHERE l.ProductId IS NULL OR m.ProductId IS NULL OR l.Quantity<>-m.Quantity OR p.UnitId<>m.UnitId)
       THROW 51701,'Issued part quantities or units differ from the approved estimate.',1;
   END;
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
 SELECT @inventory=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND (SpareParts=1 OR Garage=1);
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
 DECLARE @originalStock bit,@originalVoucher int,@jobId int;
 SELECT @originalStock=InventoryEnabled,@originalVoucher=StockVoucherId,@jobId=JobCardId FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId;
 IF @originalStock IS NULL OR (@originalStock=1 AND (@inventory=0 OR @originalVoucher IS NULL))
 THROW 51906,'Invoice unavailable or original inventory posting requires enabled inventory.',1;
 IF @jobId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1)
    THROW 51903,'Spare parts returns disabled.',1;
 IF @jobId IS NOT NULL AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1)
 OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.RolePermissions rp ON rp.RoleId=u.RoleId WHERE u.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=N'JobCards.View')))
    THROW 51904,'Workshop financial correction denied.',1;
 -- Both full and partial returns use remaining original quantities and cumulative allocated amounts.
 DECLARE @remaining TABLE(LineId int PRIMARY KEY,ProductId int NULL,Quantity decimal(18,3),PriorQuantity decimal(18,3),
   Discount decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),
   PriorDiscount decimal(18,3),PriorNet decimal(18,3),PriorTax decimal(18,3));
 INSERT @remaining
 SELECT l.Id,l.ProductId,l.Quantity,COALESCE(r.Quantity,0),l.Discount,l.NetAmount,l.TaxAmount,
   COALESCE(r.Discount,0),COALESCE(r.NetAmount,0),COALESCE(r.TaxAmount,0)
 FROM dbo.SalesLines l OUTER APPLY(
   SELECT SUM(rl.Quantity) Quantity,SUM(rl.Discount) Discount,SUM(rl.NetAmount) NetAmount,SUM(rl.TaxAmount) TaxAmount
   FROM dbo.SalesReturnLines rl WHERE rl.InvoiceId=l.InvoiceId AND rl.LineId=l.Id
 ) r WHERE l.InvoiceId=@InvoiceId;
 IF NOT EXISTS(SELECT 1 FROM @remaining WHERE Quantity>PriorQuantity)
 OR EXISTS(SELECT 1 FROM @remaining WHERE PriorQuantity>Quantity OR PriorDiscount>Discount OR PriorNet>NetAmount OR PriorTax>TaxAmount)
 THROW 51906,'No valid remaining returnable items.',1;
 DECLARE @items TABLE(LineId int NULL,Quantity decimal(28,9) NULL);
 IF @Lines IS NULL
   INSERT @items SELECT LineId,Quantity-PriorQuantity FROM @remaining WHERE Quantity>PriorQuantity;
 ELSE
   INSERT @items SELECT COALESCE(j.LineId,CASE WHEN @jobId IS NULL THEN r.LineId END),j.Quantity
   FROM OPENJSON(@Lines) WITH(LineId int '$.LineId',ProductId int '$.ProductId',Quantity decimal(28,9) '$.Quantity') j
   LEFT JOIN @remaining r ON j.LineId IS NULL AND @jobId IS NULL AND r.ProductId=j.ProductId;
 IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100
 OR EXISTS(SELECT LineId FROM @items GROUP BY LineId HAVING COUNT(*)>1)
 OR EXISTS(SELECT 1 FROM @items i LEFT JOIN @remaining r ON r.LineId=i.LineId
    WHERE r.LineId IS NULL OR i.Quantity IS NULL OR i.Quantity<=0 OR i.Quantity<>ROUND(i.Quantity,3) OR i.Quantity>r.Quantity-r.PriorQuantity)
 THROW 51909,'Return quantities exceed the remaining original quantities.',1;
 DECLARE @calculated TABLE(LineId int PRIMARY KEY,ProductId int NULL,Quantity decimal(18,3),Discount decimal(18,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 INSERT @calculated
 SELECT r.LineId,r.ProductId,CONVERT(decimal(18,3),i.Quantity),
   dbo.SalesReturnAllocation(r.Discount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorDiscount,
   dbo.SalesReturnAllocation(r.NetAmount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorNet,
   dbo.SalesReturnAllocation(r.TaxAmount,r.Quantity,CONVERT(decimal(18,3),r.PriorQuantity+i.Quantity))-r.PriorTax
 FROM @items i JOIN @remaining r ON r.LineId=i.LineId;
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
 INSERT dbo.SalesReturnLines(ReturnId,InvoiceId,ProductId,LineId,Quantity,Discount,NetAmount,TaxAmount)
 SELECT @returnId,@InvoiceId,ProductId,LineId,Quantity,Discount,NetAmount,TaxAmount FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,ReturnId)
 SELECT @InvoiceId,PaymentTypeId,PaymentCode,CONVERT(decimal(18,3),Amount),@UserId,@posted,@returnId FROM @actual;
 IF @originalStock=1
 BEGIN
   DECLARE @stockNote nvarchar(250)=N'Sales return '+@number;
   EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=2,@UserId=@UserId,@Token=@Token,
    @Note=@stockNote,@Lines=NULL,@VoucherId=@voucher OUTPUT,@SalesReturnId=@returnId;
   UPDATE dbo.SalesReturns SET StockVoucherId=@voucher WHERE Id=@returnId;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@returnId,N'SalesReturn',N'Sales return posted',(SELECT @BranchId BranchId,@InvoiceId InvoiceId,@number Number,@returnAmount Amount,@refund Refund,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""",
"""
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
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND (SpareParts=1 OR Garage=1) AND Customer=1 AND Accounting=1)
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
 SELECT @total=@total-CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)),0)) FROM dbo.SalesReturnLines WHERE InvoiceId=@InvoiceId;
 SELECT @paid=COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)
 FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
 IF @total IS NULL OR @paid<0 OR (@OriginalId IS NULL AND @Amount>@total-@paid-CONVERT(decimal(28,3),COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=@InvoiceId),0))) OR (@OriginalId IS NOT NULL AND @Amount>@paid)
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
ALTER PROCEDURE dbo.PostAdvanceAllocation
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
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND ((@Supplier=1 AND SpareParts=1 AND Purchase=1) OR (@Supplier=0 AND (SpareParts=1 OR Garage=1) AND Customer=1 AND Sales=1))) THROW 52812,'Account disabled.',1;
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
 SET @advance=@advance-CONVERT(decimal(28,3),COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE AdvanceId=@AdvanceId),0));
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
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Accounting=1 AND ((@Supplier=1 AND SpareParts=1 AND Purchase=1) OR (@Supplier=0 AND (SpareParts=1 OR Garage=1) AND Customer=1 AND Sales=1)))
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
ALTER PROCEDURE dbo.PostCashDay
 @BranchId int,@UserId int,@BusinessDate date,@Action int,@Amount decimal(28,9),@Note nvarchar(250),
 @PriorCloseId int=NULL,@ConfirmedExpected decimal(28,3)=NULL,@ConfirmedCount bigint=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action NOT IN(1,2) OR @BusinessDate IS NULL OR @BusinessDate<'19000101'
 OR @BusinessDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR @Amount IS NULL OR @Amount<0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52600,'Check cash date, counted amount and reason.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:CashDay',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52601,'Cash book busy. Retry.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Accounting=1 AND (SpareParts=1 OR Garage=1)) THROW 52602,'Cash book disabled.',1;
 DECLARE @role int,@admin bit=0,@permission nvarchar(60)=CASE WHEN @Action=1 THEN N'CashBook.Add' ELSE N'CashBook.Post' END;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'CashBook.View'),(@permission)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 52603,'Cash book access denied.',1;
 DECLARE @day int,@opening decimal(18,3);
 SELECT @day=Id,@opening=OpeningAmount FROM dbo.CashDays WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND BusinessDate=@BusinessDate;
 IF @Action=1
 BEGIN
  IF @day IS NOT NULL THROW 52604,'Cash opening already recorded.',1;
  INSERT dbo.CashDays(BranchId,BusinessDate,OpeningAmount,OpenedBy,OpenedUtc,Note) VALUES(@BranchId,@BusinessDate,@Amount,@UserId,SYSUTCDATETIME(),@Note);
  SET @day=CONVERT(int,SCOPE_IDENTITY());
  INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@day,N'CashDay',N'Cash opening posted',(SELECT @BranchId BranchId,@BusinessDate BusinessDate,@Amount OpeningAmount,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 END
 ELSE
 BEGIN
  IF @day IS NULL THROW 52604,'Record an actual cash opening first.',1;
  DECLARE @previous int,@prevIn decimal(28,3),@prevOut decimal(28,3),@prevCount bigint,@prevCash decimal(18,3);
  SELECT TOP(1) @previous=Id,@prevIn=InAmount,@prevOut=OutAmount,@prevCount=ActivityCount,@prevCash=CountedAmount FROM dbo.CashClosures WITH(UPDLOCK,HOLDLOCK) WHERE CashDayId=@day ORDER BY Id DESC;
  IF ISNULL(@previous,0)<>ISNULL(@PriorCloseId,0) THROW 52605,'Cash closing changed. Reload.',1;
  IF @previous IS NOT NULL AND @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=N'CashBook.Approve') THROW 52603,'Revised closing requires approval permission.',1;
  DECLARE @cashIn decimal(28,3),@cashOut decimal(28,3),@count bigint,@expected decimal(28,3);
  SELECT @cashIn=InAmount,@cashOut=OutAmount,@count=ActivityCount FROM dbo.CashDayTotals(@BranchId,@BusinessDate);
  SET @expected=CONVERT(decimal(28,3),@opening+@cashIn-@cashOut);
  IF @ConfirmedExpected IS NULL OR @ConfirmedCount IS NULL OR @ConfirmedExpected<>@expected OR @ConfirmedCount<>@count THROW 52605,'Cash activity changed. Review again.',1;
  IF @previous IS NOT NULL AND @prevIn=@cashIn AND @prevOut=@cashOut AND @prevCount=@count AND @prevCash=@Amount THROW 52604,'Identical closing already recorded.',1;
  INSERT dbo.CashClosures(CashDayId,InAmount,OutAmount,ActivityCount,ExpectedAmount,CountedAmount,Note,ClosedBy,ClosedUtc)
  VALUES(@day,@cashIn,@cashOut,@count,@expected,@Amount,@Note,@UserId,SYSUTCDATETIME());
  DECLARE @closeId int=CONVERT(int,SCOPE_IDENTITY());
  INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@closeId,N'CashClosure',CASE WHEN @previous IS NULL THEN N'Cash closing posted' ELSE N'Cash closing revised' END,(SELECT @BranchId BranchId,@BusinessDate BusinessDate,@day CashDayId,@previous PriorCloseId,@cashIn InAmount,@cashOut OutAmount,@count ActivityCount,@expected ExpectedAmount,@Amount CountedAmount,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 END;
 COMMIT; SELECT @day;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""",
"""
ALTER PROCEDURE dbo.PostSalesDelivery
 @BranchId int,@UserId int,@InvoiceId int,@ReceivedBy nvarchar(150),@Note nvarchar(250),@Token uniqueidentifier,@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52820,'Invalid delivery request.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52821,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND (SpareParts=1 OR Garage=1) AND Sales=1) THROW 52822,'Sales disabled.',1;
 DECLARE @role int,@admin bit=0;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Post'),(CASE WHEN @OriginalId IS NULL THEN N'Sales.Post' ELSE N'Sales.Reverse' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))) THROW 52823,'Delivery permission denied.',1;
 DECLARE @jobId int;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId) THROW 52824,'Invoice unavailable.',1;
 SELECT @jobId=JobCardId FROM dbo.SalesInvoices WITH(UPDLOCK,HOLDLOCK) WHERE Id=@InvoiceId AND BranchId=@BranchId;
 IF @jobId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1) THROW 52822,'Spare parts delivery disabled.',1;
 IF @jobId IS NOT NULL
 BEGIN
   IF @OriginalId IS NOT NULL THROW 52824,'Delivered vehicles cannot be reopened here.',1;
   IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1)
   OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'JobCards.View'),(N'JobCards.Approve')) p(Permission)
     WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
     THROW 52823,'Vehicle delivery permission denied.',1;
   IF NOT EXISTS(SELECT 1 FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@jobId AND BranchId=@BranchId AND Status=10)
     THROW 52824,'Job is not ready for delivery.',1;
   IF NOT EXISTS(SELECT 1 FROM (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=@jobId ORDER BY Id DESC) q
     WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1)
     THROW 52824,'Passed quality check required.',1;
   DECLARE @due decimal(28,3),@net decimal(28,3),@paid decimal(28,3);
   SELECT @net=CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)),0)) FROM dbo.SalesLines WHERE InvoiceId=@InvoiceId;
   SET @net=@net-CONVERT(decimal(28,3),COALESCE((SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) FROM dbo.SalesReturnLines WHERE InvoiceId=@InvoiceId),0));
   SELECT @paid=CONVERT(decimal(28,3),COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0)) FROM dbo.SalesPayments WHERE InvoiceId=@InvoiceId;
   SET @paid=@paid+CONVERT(decimal(28,3),COALESCE((SELECT SUM(CONVERT(decimal(28,3),Amount)) FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=@InvoiceId),0));
   SET @due=@net-@paid;
   IF @net<=0 OR @paid<0 OR @due<0 OR (@due>0 AND NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND CreditSales=1))
     THROW 52824,'Confirm payment or enabled credit before vehicle delivery.',1;
 END;
 IF EXISTS(SELECT 1 FROM dbo.SalesDeliveries WHERE RequestToken=@Token OR ReverseToken=@Token) THROW 52824,'Duplicate delivery request.',1;
 DECLARE @id int;
 IF @OriginalId IS NULL
 BEGIN
  IF NULLIF(LTRIM(RTRIM(@ReceivedBy)),N'') IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesDeliveries WHERE InvoiceId=@InvoiceId AND ReversedUtc IS NULL) THROW 52824,'Enter recipient; invoice may already be delivered.',1;
  IF NOT EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=@InvoiceId AND l.Quantity>COALESCE((SELECT SUM(r.Quantity) FROM dbo.SalesReturnLines r WHERE r.InvoiceId=l.InvoiceId AND r.LineId=l.Id),0)) THROW 52824,'No remaining items to deliver.',1;
  INSERT dbo.SalesDeliveries(InvoiceId,ReceivedBy,Note,UserId,PostedUtc,RequestToken) VALUES(@InvoiceId,LTRIM(RTRIM(@ReceivedBy)),LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token);
  SET @id=CONVERT(int,SCOPE_IDENTITY());
  IF @jobId IS NOT NULL
  BEGIN
    UPDATE dbo.JobCards SET Status=11 WHERE Id=@jobId AND Status=10;
    IF @@ROWCOUNT<>1 THROW 52824,'Job changed. Reload.',1;
    INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@jobId,N'JobCard',N'Vehicle delivered',@Note,SYSUTCDATETIME());
  END;
 END
 ELSE
 BEGIN
  UPDATE dbo.SalesDeliveries SET ReversedUtc=SYSUTCDATETIME(),ReversedBy=@UserId,ReverseNote=LTRIM(RTRIM(@Note)),ReverseToken=@Token WHERE Id=@OriginalId AND InvoiceId=@InvoiceId AND ReversedUtc IS NULL;
  IF @@ROWCOUNT<>1 THROW 52824,'Delivery already reversed or unavailable.',1;
  SET @id=@OriginalId;
 END
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@id,N'SalesDelivery',CASE WHEN @OriginalId IS NULL THEN N'Delivery confirmed' ELSE N'Delivery reversed' END,(SELECT @BranchId BranchId,@InvoiceId InvoiceId,@ReceivedBy ReceivedBy,@Note Note,@OriginalId OriginalId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT; SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
"""}) migrationBuilder.Sql("EXEC(N'"+statement.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve posted workshop and retail document history.");
}
