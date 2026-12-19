using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261208120000_SparePartsQuotations")]
public sealed class SparePartsQuotations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.SalesQuotations(
 Id int IDENTITY CONSTRAINT PK_SalesQuotations PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 VehicleId int NULL REFERENCES dbo.Vehicles(Id), Number nvarchar(32) NOT NULL,
 RequestToken uniqueidentifier NOT NULL, Status int NOT NULL CHECK(Status IN(0,1,2,3)),
 DocumentDate date NOT NULL, ValidUntil date NOT NULL, CHECK(ValidUntil>=DocumentDate),
 CustomerCode nvarchar(30) NOT NULL, CustomerName nvarchar(150) NOT NULL,
 Mobile nvarchar(30) NULL, Email nvarchar(150) NULL, Address nvarchar(250) NULL, VehicleNumber nvarchar(30) NULL,
 Note nvarchar(500) NULL, Terms nvarchar(500) NULL, ApprovalNote nvarchar(500) NULL,
 CreatedBy int NOT NULL REFERENCES dbo.Users(UserId), CreatedUtc datetime2 NOT NULL,
 RowVersion rowversion NOT NULL
);
CREATE UNIQUE INDEX UX_SalesQuotations_Number ON dbo.SalesQuotations(BranchId,Number);
CREATE UNIQUE INDEX UX_SalesQuotations_Token ON dbo.SalesQuotations(RequestToken);
CREATE INDEX IX_SalesQuotations_Branch ON dbo.SalesQuotations(BranchId,Id DESC);
CREATE TABLE dbo.SalesQuotationLines(
 Id int IDENTITY CONSTRAINT PK_SalesQuotationLines PRIMARY KEY,
 QuotationId int NOT NULL REFERENCES dbo.SalesQuotations(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), ProductCode nvarchar(30) NOT NULL, Barcode nvarchar(64) NULL,
 ProductName nvarchar(150) NOT NULL, ArabicName nvarchar(150) NULL, UnitCode nvarchar(30) NOT NULL,
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0), Rate decimal(18,3) NOT NULL CHECK(Rate>=0),
 Discount decimal(18,3) NOT NULL CHECK(Discount>=0), QuoteDiscount decimal(18,3) NOT NULL CHECK(QuoteDiscount>=0),
 TaxId int NULL REFERENCES dbo.Lookups(Id), TaxRate decimal(7,3) NOT NULL CHECK(TaxRate BETWEEN 0 AND 100),
 NetAmount decimal(18,3) NOT NULL CHECK(NetAmount>=0), TaxAmount decimal(18,3) NOT NULL CHECK(TaxAmount>=0)
);
CREATE UNIQUE INDEX UX_SalesQuotationLines_Product ON dbo.SalesQuotationLines(QuotationId,ProductId);
""");
        var procedure = """
CREATE PROCEDURE dbo.SaveSalesQuotation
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
 DECLARE @vat bit,@vehicle bit;
 SELECT @vat=Vat,@vehicle=Vehicle FROM dbo.ModuleSettings WITH(HOLDLOCK)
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
 DECLARE @status int,@expiry date,@oldVersion binary(8),@today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()));
 IF @Id>0
 BEGIN
  SELECT @status=Status,@expiry=ValidUntil,@oldVersion=RowVersion FROM dbo.SalesQuotations WITH(UPDLOCK,HOLDLOCK)
  WHERE Id=@Id AND BranchId=@BranchId;
  IF @status IS NULL OR @Version IS NULL OR @Version<>@oldVersion THROW 52403,'Quotation changed or unavailable.',1;
 END;
 IF @Action<>0
 BEGIN
  IF @Id=0 OR @expiry<@today OR NOT ((@Action=1 AND @status=0) OR (@Action IN(2,3) AND @status=1))
  THROW 52404,'Invalid or expired quotation transition.',1;
  IF @Action IN(2,3) AND NULLIF(LTRIM(RTRIM(@ApprovalNote)),N'') IS NULL THROW 52404,'Record the customer decision.',1;
  IF @Action IN(1,2) AND (EXISTS(SELECT 1 FROM dbo.SalesQuotations q JOIN dbo.Customers c WITH(HOLDLOCK) ON c.Id=q.CustomerId WHERE q.Id=@Id AND c.Active=0)
   OR EXISTS(SELECT 1 FROM dbo.SalesQuotations q WHERE q.Id=@Id AND q.VehicleId IS NOT NULL AND (@vehicle=0 OR NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(HOLDLOCK) WHERE v.Id=q.VehicleId AND v.Active=1 AND v.CustomerId=q.CustomerId)))
   OR EXISTS(SELECT 1 FROM dbo.SalesQuotationLines l JOIN dbo.Products p WITH(HOLDLOCK) ON p.Id=l.ProductId WHERE l.QuotationId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL))))
   THROW 52404,'Review inactive records or disabled features.',1;
  UPDATE dbo.SalesQuotations SET Status=@Action,ApprovalNote=CASE WHEN @Action IN(2,3) THEN @ApprovalNote ELSE NULL END WHERE Id=@Id;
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
 VALUES(@UserId,@Id,N'SalesQuotation',CASE @Action WHEN 0 THEN N'Quotation draft saved' WHEN 1 THEN N'Quotation sent' WHEN 2 THEN N'Quotation approved' ELSE N'Quotation rejected' END,@ApprovalNote,SYSUTCDATETIME());
 COMMIT; SELECT @Id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END
""";
        migrationBuilder.Sql("EXEC(N'" + procedure.Replace("'", "''") + "');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve quotation history; restore a verified backup if required.");
}
