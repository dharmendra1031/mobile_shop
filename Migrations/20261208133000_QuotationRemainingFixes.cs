using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261208133000_QuotationRemainingFixes")]
public sealed class QuotationRemainingFixes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.GeneralPreferences ADD QuotationValidityDays int NOT NULL CONSTRAINT DF_GeneralPreferences_QuotationValidityDays DEFAULT(7);
ALTER TABLE dbo.SalesQuotations ADD CustomerApproved bit NOT NULL CONSTRAINT DF_SalesQuotations_CustomerApproved DEFAULT(0);
""");
        // Bind new-column references after the preceding ADD commands, including in idempotent scripts.
        migrationBuilder.Sql("""
EXEC(N'ALTER TABLE dbo.GeneralPreferences ADD CONSTRAINT CK_GeneralPreferences_QuotationValidityDays CHECK(QuotationValidityDays BETWEEN 1 AND 365);');
EXEC(N'UPDATE dbo.SalesQuotations SET CustomerApproved=1 WHERE Status=2;');
EXEC(N'ALTER TABLE dbo.SalesQuotations ADD CONSTRAINT CK_SalesQuotations_CustomerApproved CHECK(CustomerApproved=0 OR Status=2);');
""");
        var save = """
ALTER PROCEDURE dbo.SaveSalesQuotation
 @BranchId int,@UserId int,@Id int,@Action int,@Token uniqueidentifier=NULL,@Version binary(8)=NULL,
 @CustomerId int=NULL,@VehicleId int=NULL,@DocumentDate date=NULL,@ValidUntil date=NULL,
 @Note nvarchar(500)=NULL,@Terms nvarchar(500)=NULL,@ApprovalNote nvarchar(500)=NULL,
 @QuoteDiscount decimal(28,9)=0,@Lines nvarchar(max)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Id IS NULL OR @Id<0 OR @Action IS NULL OR @Action NOT IN(0,1,2,3) THROW 52400,'Invalid quotation action.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @vat bit,@vehicle bit,@customerApproval bit;
 SELECT @vat=Vat,@vehicle=Vehicle,@customerApproval=CustomerApproval FROM dbo.ModuleSettings WITH(HOLDLOCK)
 WHERE Id=1 AND SpareParts=1 AND Sales=1 AND Customer=1 AND EstimateQuotation=1;
 IF @vat IS NULL THROW 52401,'Quotation disabled.',1;
 DECLARE @admin bit=0,@role int;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END
 FROM dbo.Users u WITH(HOLDLOCK) JOIN dbo.Roles r WITH(HOLDLOCK) ON r.RoleId=u.RoleId
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 DECLARE @permission nvarchar(60)=CASE WHEN @Action IN(2,3) THEN N'SalesQuotations.Approve'
 WHEN @Id=0 THEN N'SalesQuotations.Add' ELSE N'SalesQuotations.Edit' END;
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WITH(HOLDLOCK) WHERE b.Id=@BranchId AND b.Active=1
 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WITH(HOLDLOCK) WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'SalesQuotations.View'),(@permission)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WITH(HOLDLOCK) WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 52402,'Quotation access denied.',1;
 DECLARE @status int,@expiry date,@oldVersion binary(8),@customerApproved bit,@invoiceId int,@today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()));
 IF @Id>0
 BEGIN
  SELECT @status=Status,@expiry=ValidUntil,@oldVersion=RowVersion,@customerApproved=CustomerApproved,@invoiceId=InvoiceId FROM dbo.SalesQuotations WITH(UPDLOCK,HOLDLOCK)
  WHERE Id=@Id AND BranchId=@BranchId;
  IF @status IS NULL OR @Version IS NULL OR @Version<>@oldVersion THROW 52403,'Quotation changed or unavailable.',1;
 END;
 IF @Action<>0
 BEGIN
  IF @Id=0 OR @expiry<@today OR @invoiceId IS NOT NULL OR NOT (
   (@Action=1 AND @status=0) OR (@Action IN(2,3) AND @status=1)
   OR (@Action=2 AND @customerApproval=0 AND @status=0)
   OR (@Action=2 AND @customerApproval=1 AND @status=2 AND @customerApproved=0))
  THROW 52404,'Invalid or expired quotation transition.',1;
  IF (@Action=3 OR (@Action=2 AND @customerApproval=1)) AND NULLIF(LTRIM(RTRIM(@ApprovalNote)),N'') IS NULL THROW 52404,'Record the customer decision or rejection reason.',1;
  IF @Action=2 AND @customerApproval=0 SET @ApprovalNote=N'Internal approval (customer approval disabled)';
  IF @Action IN(1,2) AND (EXISTS(SELECT 1 FROM dbo.SalesQuotations q JOIN dbo.Customers c WITH(HOLDLOCK) ON c.Id=q.CustomerId WHERE q.Id=@Id AND c.Active=0)
   OR EXISTS(SELECT 1 FROM dbo.SalesQuotations q WHERE q.Id=@Id AND q.VehicleId IS NOT NULL AND (@vehicle=0 OR NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(HOLDLOCK) WHERE v.Id=q.VehicleId AND v.Active=1 AND v.CustomerId=q.CustomerId)))
   OR EXISTS(SELECT 1 FROM dbo.SalesQuotationLines l JOIN dbo.Products p WITH(HOLDLOCK) ON p.Id=l.ProductId WHERE l.QuotationId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL))))
   THROW 52404,'Review inactive records or disabled features.',1;
  IF @Action IN(1,2) AND EXISTS(SELECT 1 FROM dbo.SalesQuotationLines l
    LEFT JOIN dbo.Lookups t WITH(HOLDLOCK) ON t.Id=l.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate=l.TaxRate
    WHERE l.QuotationId=@Id AND l.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL))
   THROW 52406,'Quotation tax changed. Review the draft.',1;
  UPDATE dbo.SalesQuotations SET Status=@Action,CustomerApproved=CASE WHEN @Action=2 AND @customerApproval=1 THEN 1 ELSE 0 END,
   ApprovalNote=CASE WHEN @Action IN(2,3) THEN @ApprovalNote ELSE NULL END WHERE Id=@Id;
 END
 ELSE
 BEGIN
  IF (@Id>0 AND @status<>0) OR @DocumentDate IS NULL OR @DocumentDate<'19000101' OR @DocumentDate>@today OR @ValidUntil IS NULL OR @ValidUntil<@DocumentDate OR @ValidUntil<@today
   OR @QuoteDiscount IS NULL OR @QuoteDiscount<0 OR @QuoteDiscount>999999999999 OR @QuoteDiscount<>ROUND(@QuoteDiscount,3)
   OR COALESCE(ISJSON(@Lines),0)<>1 THROW 52405,'Invalid quotation draft.',1;
  IF NOT EXISTS(SELECT 1 FROM dbo.Customers WITH(HOLDLOCK) WHERE Id=@CustomerId AND Active=1) OR (@VehicleId IS NOT NULL AND (@vehicle=0 OR NOT EXISTS(SELECT 1 FROM dbo.Vehicles WITH(HOLDLOCK) WHERE Id=@VehicleId AND CustomerId=@CustomerId AND Active=1)))
   THROW 52405,'Select active customer and optional owned vehicle.',1;
  DECLARE @items TABLE(ProductId int,Quantity decimal(28,9),Rate decimal(28,9),Discount decimal(28,9),TaxId int);
  INSERT @items SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
   WITH(ProductId int '$.ProductId',Quantity decimal(28,9) '$.Quantity',Rate decimal(28,9) '$.Rate',Discount decimal(28,9) '$.Discount',TaxId int '$.TaxId');
  IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
   OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL OR Quantity<=0 OR Quantity>999999999 OR Rate<0 OR Rate>999999999 OR Discount<0 OR Discount>999999999999 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
   THROW 52405,'Invalid product quantities or amounts.',1;
  IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p WITH(HOLDLOCK) ON p.Id=i.ProductId AND p.Active=1
   LEFT JOIN dbo.Lookups u WITH(HOLDLOCK) ON u.Id=p.UnitId AND u.Active=1 AND u.Kind=5
   LEFT JOIN dbo.Lookups t WITH(HOLDLOCK) ON t.Id=i.TaxId AND t.Active=1 AND t.Kind=2 AND t.Rate BETWEEN 0 AND 100
   WHERE p.Id IS NULL OR u.Id IS NULL OR p.SellingPrice<>i.Rate OR (i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)))
   THROW 52406,'Product price, unit or tax changed.',1;
  IF (@QuoteDiscount>0 OR EXISTS(SELECT 1 FROM @items WHERE Discount>0)) AND @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WITH(HOLDLOCK) WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=N'SalesQuotations.Approve')
   THROW 52402,'Discount approval permission required.',1;
  DECLARE @amounts TABLE(ProductId int PRIMARY KEY,Base decimal(18,3),Allocated decimal(18,3) NOT NULL DEFAULT(0));
  INSERT @amounts(ProductId,Base) SELECT ProductId,CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),Quantity)*CONVERT(decimal(18,3),Rate),3))-CONVERT(decimal(18,3),Discount) FROM @items;
  DECLARE @base decimal(28,3)=(SELECT SUM(CONVERT(decimal(28,3),Base)) FROM @amounts);
  IF EXISTS(SELECT 1 FROM @amounts WHERE Base<0) OR @base<=0 OR @base>999999999999.999 OR @QuoteDiscount>=@base THROW 52405,'Discount or total outside allowed range.',1;
  IF @QuoteDiscount>0 AND (SELECT COUNT(DISTINCT COALESCE(t.Rate,0)) FROM @items i LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId)>1
   THROW 52407,'Header discount across mixed tax rates requires an approved allocation policy.',1;
  -- Allocate a same-tax header discount in stable product order, without a negative line.
  ;WITH amounts AS (SELECT ProductId,Base,COALESCE(SUM(Base) OVER(ORDER BY ProductId ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING),0) Prior FROM @amounts)
  UPDATE a SET Allocated=CASE WHEN @QuoteDiscount<=x.Prior THEN 0 WHEN @QuoteDiscount>=x.Prior+x.Base THEN x.Base ELSE @QuoteDiscount-x.Prior END
  FROM @amounts a JOIN amounts x ON x.ProductId=a.ProductId;
  IF @Id=0
  BEGIN
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR EXISTS(SELECT 1 FROM dbo.SalesQuotations WITH(UPDLOCK,HOLDLOCK) WHERE RequestToken=@Token) THROW 52408,'Duplicate quotation.',1;
   DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
   SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND Kind=6;
   IF @next IS NULL OR @next>=999999999 THROW 52409,'Configure sales quotation numbering.',1;
   SET @value=CONVERT(nvarchar(10),@next); SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
   UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=6;
   INSERT dbo.SalesQuotations(BranchId,CustomerId,VehicleId,Number,RequestToken,Status,DocumentDate,ValidUntil,CustomerCode,CustomerName,Mobile,Email,Address,VehicleNumber,Note,Terms,CreatedBy,CreatedUtc)
   SELECT @BranchId,c.Id,@VehicleId,@number,@Token,0,@DocumentDate,@ValidUntil,c.Code,c.Name,c.Mobile,c.Email,c.Address,v.Number,@Note,@Terms,@UserId,SYSUTCDATETIME()
   FROM dbo.Customers c LEFT JOIN dbo.Vehicles v ON v.Id=@VehicleId WHERE c.Id=@CustomerId;
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
  END
  ELSE
  BEGIN
   UPDATE q SET CustomerId=c.Id,VehicleId=@VehicleId,DocumentDate=@DocumentDate,ValidUntil=@ValidUntil,CustomerCode=c.Code,CustomerName=c.Name,Mobile=c.Mobile,Email=c.Email,Address=c.Address,VehicleNumber=v.Number,Note=@Note,Terms=@Terms
   FROM dbo.SalesQuotations q CROSS JOIN dbo.Customers c LEFT JOIN dbo.Vehicles v ON v.Id=@VehicleId WHERE q.Id=@Id AND c.Id=@CustomerId;
   DELETE dbo.SalesQuotationLines WHERE QuotationId=@Id;
  END;
  INSERT dbo.SalesQuotationLines(QuotationId,ProductId,UnitId,ProductCode,Barcode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,QuoteDiscount,TaxId,TaxRate,NetAmount,TaxAmount)
  SELECT @Id,p.Id,p.UnitId,p.Code,p.Barcode,p.Name,p.ArabicName,u.Code,i.Quantity,i.Rate,i.Discount,a.Allocated,i.TaxId,COALESCE(t.Rate,0),a.Base-a.Allocated,
   CONVERT(decimal(18,3),ROUND((a.Base-a.Allocated)*COALESCE(t.Rate,0)/100,3))
  FROM @items i JOIN @amounts a ON a.ProductId=i.ProductId JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId;
  IF (SELECT SUM(CONVERT(decimal(28,3),NetAmount)+TaxAmount) FROM dbo.SalesQuotationLines WHERE QuotationId=@Id)>999999999999999.999
    THROW 52405,'Total exceeds supported amount.',1;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'SalesQuotation',CASE @Action WHEN 0 THEN N'Quotation draft saved' WHEN 1 THEN N'Quotation sent' WHEN 2 THEN CASE WHEN @customerApproval=1 THEN N'Customer approval recorded' ELSE N'Internal quotation approval' END ELSE N'Quotation rejected' END,@ApprovalNote,SYSUTCDATETIME());
 COMMIT; SELECT @Id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""";
        migrationBuilder.Sql("EXEC(N'" + save.Replace("'", "''") + "');");
        var post = """
ALTER PROCEDURE dbo.PostSalesInvoice
 @BranchId int,@UserId int,@TerminalId int,@CustomerId int=NULL,@Token uniqueidentifier,
 @Lines nvarchar(max),@Payments nvarchar(max),@ConfirmedTotal decimal(28,9),@QuotationId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51700,'Sales requires its own transaction.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
    OR COALESCE(ISJSON(@Lines),0)<>1 OR COALESCE(ISJSON(@Payments),0)<>1
    OR @ConfirmedTotal IS NULL OR @ConfirmedTotal<=0 OR @ConfirmedTotal<>ROUND(@ConfirmedTotal,3)
    THROW 51701,'Check invoice lines, payments and total.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51702,'Stock is busy. Retry.',1;
 DECLARE @inventory bit,@vat bit,@credit bit,@split bit,@customer bit;
 SELECT @inventory=Inventory,@vat=Vat,@credit=CreditSales,@split=SplitPayment,@customer=Customer
 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1;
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
 DECLARE @calculated TABLE(ProductId int PRIMARY KEY,UnitId int,ProductCode nvarchar(30),ProductName nvarchar(150),
 ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),
 TaxId int,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3));
 IF @QuotationId IS NULL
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
 INSERT @calculated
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
 IF @paid>@total OR (@paid<@total AND (@credit=0 OR @CustomerId IS NULL))
 THROW 51710,'Payment must equal total unless credit sales and a customer are available.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10),@posted datetime2=SYSUTCDATETIME();
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=7;
 IF @next IS NULL OR @next>=999999999 THROW 51711,'Configure invoice numbering.',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=7;
 INSERT dbo.SalesInvoices(BranchId,Number,CustomerId,CustomerName,CustomerMobile,TerminalId,InventoryEnabled,RequestToken,UserId,PostedUtc)
 VALUES(@BranchId,@number,@CustomerId,@name,@mobile,@TerminalId,@inventory,@Token,@UserId,@posted);
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY()),@voucher int;
 INSERT dbo.SalesLines(InvoiceId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
 SELECT @id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount FROM @calculated;
 INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)
 SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;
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
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""";
        migrationBuilder.Sql("EXEC(N'" + post.Replace("'", "''") + "');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Restore a verified backup; preserve approval history.");
}
