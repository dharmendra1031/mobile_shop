using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class StockFoundation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.ModuleSettings ADD NegativeStock bit NOT NULL CONSTRAINT DF_ModuleSettings_NegativeStock DEFAULT(0);
CREATE TABLE dbo.StockVouchers(
 Id int IDENTITY PRIMARY KEY, BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 DestinationId int NULL REFERENCES dbo.Branches(Id), Kind int NOT NULL,
 Number nvarchar(32) NOT NULL, RequestToken uniqueidentifier NOT NULL,
 OriginalId int NULL REFERENCES dbo.StockVouchers(Id), Note nvarchar(250) NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId), PostedUtc datetime2 NOT NULL,
 CONSTRAINT CK_StockVouchers_Kind CHECK(Kind BETWEEN 1 AND 8),
 CONSTRAINT CK_StockVouchers_Transfer CHECK((Kind=7 AND DestinationId IS NOT NULL AND DestinationId<>BranchId) OR (Kind=8 AND (DestinationId IS NULL OR DestinationId<>BranchId)) OR (Kind NOT IN(7,8) AND DestinationId IS NULL)),
 CONSTRAINT CK_StockVouchers_Reversal CHECK((Kind=8 AND OriginalId IS NOT NULL) OR (Kind<>8 AND OriginalId IS NULL))
);
CREATE UNIQUE INDEX IX_StockVouchers_Number ON dbo.StockVouchers(BranchId,Number);
CREATE UNIQUE INDEX IX_StockVouchers_Request ON dbo.StockVouchers(RequestToken);
CREATE UNIQUE INDEX IX_StockVouchers_Original ON dbo.StockVouchers(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE INDEX IX_StockVouchers_Destination ON dbo.StockVouchers(DestinationId,Id);
CREATE TABLE dbo.StockBalances(
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), Quantity decimal(18,3) NOT NULL,
 CONSTRAINT PK_StockBalances PRIMARY KEY(BranchId,ProductId)
);
CREATE INDEX IX_StockBalances_Product ON dbo.StockBalances(ProductId);
CREATE TABLE dbo.StockMovements(
 Id bigint IDENTITY PRIMARY KEY, VoucherId int NOT NULL REFERENCES dbo.StockVouchers(Id),
 BranchId int NOT NULL REFERENCES dbo.Branches(Id), ProductId int NOT NULL REFERENCES dbo.Products(Id),
 UnitId int NOT NULL REFERENCES dbo.Lookups(Id), Quantity decimal(18,3) NOT NULL,
 CONSTRAINT CK_StockMovements_Quantity CHECK(Quantity<>0),
 CONSTRAINT UQ_StockMovements_Source UNIQUE(VoucherId,BranchId,ProductId)
);
CREATE INDEX IX_StockMovements_BranchProduct ON dbo.StockMovements(BranchId,ProductId,Id) INCLUDE(Quantity,UnitId,VoucherId);
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE PROCEDURE dbo.PostStockVoucher
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51000, ''Stock posting requires its own transaction.'',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
    OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL THROW 51001,''Invalid stock voucher.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:StockPosting'', @LockMode=''Exclusive'', @LockOwner=''Transaction'', @LockTimeout=10000;
 IF @lock<0 THROW 51002,''Stock is busy. Retry.'',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,''Inventory is disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,''User is not active.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N''Inventory.View''),(N''Inventory.Post''),(CASE WHEN @Kind=8 THEN N''Inventory.Reverse'' ELSE N''Inventory.Add'' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=required.Permission))
    THROW 51004,''Stock permission denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,''This request was already posted. Check history.'',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId)
      THROW 51006,''Voucher cannot be reversed.'',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,''Invalid stock voucher.'',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,''Invalid stock voucher.'',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int ''$.ProductId'', Quantity decimal(38,10) ''$.Quantity'');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND p.Active=1 WHERE p.Id IS NULL)
      THROW 51007,''Enter unique active products and positive quantities with up to three decimals.'',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,''Opening stock is allowed before the first stock movement only.'',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,''Invalid stock voucher.'',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,''Branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,''Product unit does not match existing stock.'',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,''Insufficient available stock.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,''Configure available stock document numbering.'',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 COMMIT;
 SELECT @id;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM dbo.StockVouchers) THROW 51012,'Stock history exists. Restore a verified backup instead of dropping transaction data.',1;
DROP PROCEDURE dbo.PostStockVoucher;
DROP TABLE dbo.StockMovements;
DROP TABLE dbo.StockBalances;
DROP TABLE dbo.StockVouchers;
ALTER TABLE dbo.ModuleSettings DROP CONSTRAINT DF_ModuleSettings_NegativeStock;
ALTER TABLE dbo.ModuleSettings DROP COLUMN NegativeStock;
""");
}
