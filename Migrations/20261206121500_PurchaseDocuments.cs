using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class PurchaseDocuments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.PurchaseDocuments(
 Id int IDENTITY CONSTRAINT PK_PurchaseDocuments PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), SupplierId int NOT NULL REFERENCES dbo.Suppliers(Id),
 Kind int NOT NULL, Number nvarchar(32) NOT NULL, Status int NOT NULL,
 QuoteId int NULL REFERENCES dbo.PurchaseDocuments(Id), RequestToken uniqueidentifier NOT NULL,
 DocumentDate date NOT NULL, ValidUntil date NULL, SupplierReference nvarchar(100) NULL,
 PaymentTerms nvarchar(100) NULL, Note nvarchar(500) NULL,
 CreatedBy int NOT NULL REFERENCES dbo.Users(UserId), CreatedUtc datetime2 NOT NULL,
 ModifiedBy int NULL REFERENCES dbo.Users(UserId), ModifiedUtc datetime2 NULL,
 ApprovedBy int NULL REFERENCES dbo.Users(UserId), ApprovedUtc datetime2 NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_PurchaseDocuments_Kind CHECK(Kind IN(1,2)),
 CONSTRAINT CK_PurchaseDocuments_Status CHECK(Status IN(0,1)),
 CONSTRAINT CK_PurchaseDocuments_Quote CHECK(QuoteId IS NULL OR Kind=2),
 CONSTRAINT CK_PurchaseDocuments_Validity CHECK(ValidUntil IS NULL OR (Kind=1 AND ValidUntil>=DocumentDate)),
 CONSTRAINT CK_PurchaseDocuments_Approval CHECK((Status=0 AND ApprovedBy IS NULL AND ApprovedUtc IS NULL) OR (Status=1 AND ApprovedBy IS NOT NULL AND ApprovedUtc IS NOT NULL))
);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Number ON dbo.PurchaseDocuments(BranchId,Kind,Number);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Token ON dbo.PurchaseDocuments(RequestToken);
CREATE UNIQUE INDEX UX_PurchaseDocuments_Quote ON dbo.PurchaseDocuments(QuoteId) WHERE QuoteId IS NOT NULL;
CREATE INDEX IX_PurchaseDocuments_BranchKind ON dbo.PurchaseDocuments(BranchId,Kind,Id DESC);
CREATE INDEX IX_PurchaseDocuments_Supplier ON dbo.PurchaseDocuments(SupplierId,Id DESC);
CREATE TABLE dbo.PurchaseLines(
 Id int IDENTITY CONSTRAINT PK_PurchaseLines PRIMARY KEY,
 DocumentId int NOT NULL REFERENCES dbo.PurchaseDocuments(Id),
 ProductId int NOT NULL REFERENCES dbo.Products(Id), UnitId int NOT NULL REFERENCES dbo.Lookups(Id),
 ProductCode nvarchar(30) NOT NULL, ProductName nvarchar(150) NOT NULL, ArabicName nvarchar(150) NULL, UnitCode nvarchar(30) NOT NULL,
 Quantity decimal(18,3) NOT NULL, Rate decimal(18,3) NOT NULL, Discount decimal(18,3) NOT NULL,
 TaxId int NULL REFERENCES dbo.Lookups(Id), TaxRate decimal(7,3) NOT NULL,
 NetAmount decimal(18,3) NOT NULL, TaxAmount decimal(18,3) NOT NULL, Total decimal(18,3) NOT NULL,
 CONSTRAINT CK_PurchaseLines_Amounts CHECK(Quantity>0 AND Rate>=0 AND Discount>=0 AND TaxRate BETWEEN 0 AND 100 AND NetAmount>=0 AND TaxAmount>=0 AND Total=NetAmount+TaxAmount)
);
CREATE UNIQUE INDEX UX_PurchaseLines_Product ON dbo.PurchaseLines(DocumentId,ProductId);
CREATE INDEX IX_PurchaseLines_Product ON dbo.PurchaseLines(ProductId,DocumentId);
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE PROCEDURE dbo.SavePurchaseDocument
 @Operation int,@BranchId int,@UserId int,@Id int=0,@Kind int=1,@Token uniqueidentifier=NULL,
 @Version binary(8)=NULL,@SupplierId int=NULL,@DocumentDate date=NULL,@ValidUntil date=NULL,
 @SupplierReference nvarchar(100)=NULL,@PaymentTerms nvarchar(100)=NULL,@Note nvarchar(500)=NULL,@Lines nvarchar(max)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51200,''Purchase operation requires its own transaction.'',1;
 IF @Operation IS NULL OR @Operation NOT IN(1,2,3) OR @Id IS NULL OR @Id<0
    THROW 51201,''Invalid purchase operation.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:PurchaseDocuments'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51202,''Purchase is busy. Retry.'',1;
 DECLARE @vat bit;
 SELECT @vat=Vat FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Purchase=1;
 IF @vat IS NULL THROW 51203,''Purchase is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51204,''User or branch access denied.'',1;
 DECLARE @admin bit=0,@permission nvarchar(40);
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 SET @permission=CASE WHEN @Operation=2 THEN N''Purchase.Approve'' WHEN @Operation=3 OR @Id=0 THEN N''Purchase.Add'' ELSE N''Purchase.Edit'' END;
 IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Purchase.View''),(@permission)) p(Permission)
    WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission))
    THROW 51204,''User or branch access denied.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
    THROW 51204,''User or branch access denied.'',1;
 DECLARE @oldKind int,@oldStatus int,@quoteId int=NULL,@oldVersion binary(8);
 IF @Id<>0
 BEGIN
    SELECT @oldKind=Kind,@oldStatus=Status,@oldVersion=RowVersion,@quoteId=QuoteId FROM dbo.PurchaseDocuments WHERE Id=@Id AND BranchId=@BranchId;
    IF @oldKind IS NULL THROW 51205,''Document not found.'',1;
    IF @Version IS NULL OR @oldVersion<>@Version THROW 51206,''Document changed. Reopen it.'',1;
 END;
 IF @Operation=2
 BEGIN
    IF @Id=0 OR @oldStatus<>0 THROW 51207,''Only drafts can be approved.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''Inactive supplier, invalid product unit or disabled VAT. Review draft.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND Kind=1 AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''Quotation expired.'',1;
    UPDATE dbo.PurchaseDocuments SET Status=1,ApprovedBy=@UserId,ApprovedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    COMMIT; SELECT @Id; RETURN;
 END;
 IF @Operation=3
 BEGIN
    IF @Id=0 OR @oldKind<>1 OR @oldStatus<>1 OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE QuoteId=@Id)
       THROW 51210,''Only an approved unused quotation can convert.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@Id AND ValidUntil<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
       THROW 51209,''Quotation expired.'',1;
    IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments d JOIN dbo.Suppliers s ON s.Id=d.SupplierId WHERE d.Id=@Id AND s.Active=0)
       OR EXISTS(SELECT 1 FROM dbo.PurchaseLines l JOIN dbo.Products p ON p.Id=l.ProductId WHERE l.DocumentId=@Id AND (p.Active=0 OR p.UnitId<>l.UnitId OR (@vat=0 AND l.TaxId IS NOT NULL)))
       THROW 51208,''Inactive supplier, invalid product unit or disabled VAT.'',1;
    SET @quoteId=@Id; SET @Id=0; SET @Kind=2;
    SELECT @SupplierId=SupplierId,@SupplierReference=SupplierReference,@PaymentTerms=PaymentTerms,@Note=Note FROM dbo.PurchaseDocuments WHERE Id=@quoteId;
    SET @DocumentDate=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())); SET @ValidUntil=NULL;
 END
 ELSE
 BEGIN
    IF @Kind IS NULL OR @Kind NOT IN(1,2) OR (@Id<>0 AND (@oldKind<>@Kind OR @oldStatus<>0))
       THROW 51207,''Only drafts can be edited.'',1;
    IF @DocumentDate IS NULL OR @DocumentDate<''19000101'' OR (@ValidUntil IS NOT NULL AND (@Kind<>1 OR @ValidUntil<@DocumentDate))
       THROW 51201,''Invalid document dates.'',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Suppliers WHERE Id=@SupplierId AND Active=1)
       THROW 51208,''Select an active supplier.'',1;
    IF @quoteId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@quoteId AND SupplierId=@SupplierId)
       THROW 51208,''Converted order must retain its quotation supplier.'',1;
 END;
 IF @Id=0
 BEGIN
    IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE RequestToken=@Token)
       THROW 51211,''Duplicate or invalid purchase request.'',1;
 END;
 DECLARE @items TABLE(ProductId int NULL,Quantity decimal(28,9) NULL,Rate decimal(28,9) NULL,Discount decimal(28,9) NULL,TaxId int NULL);
 DECLARE @calculated TABLE(ProductId int NOT NULL PRIMARY KEY,UnitId int NOT NULL,ProductCode nvarchar(30),ProductName nvarchar(150),ArabicName nvarchar(150),UnitCode nvarchar(30),Quantity decimal(18,3),Rate decimal(18,3),Discount decimal(18,3),TaxId int NULL,TaxRate decimal(7,3),NetAmount decimal(18,3),TaxAmount decimal(18,3),Total decimal(18,3));
 IF @Operation=3
    INSERT @calculated SELECT ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM dbo.PurchaseLines WHERE DocumentId=@quoteId;
 ELSE
 BEGIN
    IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51212,''Invalid purchase lines.'',1;
    INSERT @items SELECT ProductId,Quantity,Rate,Discount,TaxId FROM OPENJSON(@Lines)
       WITH(ProductId int ''$.ProductId'',Quantity decimal(28,9) ''$.Quantity'',Rate decimal(28,9) ''$.Rate'',Discount decimal(28,9) ''$.Discount'',TaxId int ''$.TaxId'');
    IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
       OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Rate IS NULL OR Discount IS NULL OR Quantity<=0 OR Rate<0 OR Discount<0 OR Quantity>999999999 OR Rate>999999999 OR Discount>999999999999 OR Quantity<>ROUND(Quantity,3) OR Rate<>ROUND(Rate,3) OR Discount<>ROUND(Discount,3))
       THROW 51212,''Enter unique products and valid three-decimal quantities and amounts.'',1;
    IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 LEFT JOIN dbo.Lookups u ON u.Id=p.UnitId AND u.Kind=5 AND u.Active=1
       LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId AND t.Kind=2 AND t.Active=1 AND t.Rate BETWEEN 0 AND 100
       WHERE p.Id IS NULL OR u.Id IS NULL OR (i.TaxId IS NOT NULL AND (@vat=0 OR t.Id IS NULL)))
       THROW 51208,''Invalid product, unit or tax selection.'',1;
    IF EXISTS(SELECT 1 FROM @items WHERE Discount>ROUND(CONVERT(decimal(18,3),Quantity)*CONVERT(decimal(18,3),Rate),3))
       THROW 51212,''Discount exceeds line amount.'',1;
    INSERT @calculated
    SELECT p.Id,p.UnitId,p.Code,p.Name,p.ArabicName,u.Code,i.Quantity,i.Rate,i.Discount,i.TaxId,COALESCE(t.Rate,0),n.Amount,v.Amount,n.Amount+v.Amount
    FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId JOIN dbo.Lookups u ON u.Id=p.UnitId LEFT JOIN dbo.Lookups t ON t.Id=i.TaxId
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(CONVERT(decimal(18,3),i.Quantity)*CONVERT(decimal(18,3),i.Rate),3)-i.Discount) Amount) n
    CROSS APPLY (SELECT CONVERT(decimal(18,3),ROUND(n.Amount*COALESCE(t.Rate,0)/100,3)) Amount) v;
 END;
 IF NOT EXISTS(SELECT 1 FROM @calculated) THROW 51212,''Purchase lines missing.'',1;
 IF (SELECT SUM(CONVERT(decimal(38,3),Total)) FROM @calculated)>999999999999999.999 THROW 51212,''Document total exceeds supported range.'',1;
 IF @Id=0
 BEGIN
    DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
    SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=@Kind;
    IF @next IS NULL OR @next>=999999999 THROW 51213,''Configure purchase document numbering.'',1;
    SET @text=CONVERT(nvarchar(10),@next);
    SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
    UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=@Kind;
    INSERT dbo.PurchaseDocuments(BranchId,SupplierId,Kind,Number,Status,QuoteId,RequestToken,DocumentDate,ValidUntil,SupplierReference,PaymentTerms,Note,CreatedBy,CreatedUtc)
    VALUES(@BranchId,@SupplierId,@Kind,@number,0,@quoteId,@Token,@DocumentDate,@ValidUntil,@SupplierReference,@PaymentTerms,@Note,@UserId,SYSUTCDATETIME());
    SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
    UPDATE dbo.PurchaseDocuments SET SupplierId=@SupplierId,DocumentDate=@DocumentDate,ValidUntil=@ValidUntil,SupplierReference=@SupplierReference,PaymentTerms=@PaymentTerms,Note=@Note,ModifiedBy=@UserId,ModifiedUtc=SYSUTCDATETIME() WHERE Id=@Id;
    DELETE dbo.PurchaseLines WHERE DocumentId=@Id;
 END;
 INSERT dbo.PurchaseLines(DocumentId,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total)
 SELECT @Id,ProductId,UnitId,ProductCode,ProductName,ArabicName,UnitCode,Quantity,Rate,Discount,TaxId,TaxRate,NetAmount,TaxAmount,Total FROM @calculated;
 COMMIT; SELECT @Id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM dbo.PurchaseDocuments) THROW 51214,'Purchase documents exist. Restore a verified backup instead.',1;
DROP PROCEDURE dbo.SavePurchaseDocument;
DROP TABLE dbo.PurchaseLines;
DROP TABLE dbo.PurchaseDocuments;
""");
}
