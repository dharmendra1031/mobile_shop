using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209213000_SalesDeliveries")]
public sealed class SalesDeliveries:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.Sql("""
CREATE TABLE dbo.SalesDeliveries(
 Id int IDENTITY PRIMARY KEY,InvoiceId int NOT NULL REFERENCES dbo.SalesInvoices(Id),
 ReceivedBy nvarchar(150) NOT NULL,Note nvarchar(250) NOT NULL,UserId int NOT NULL REFERENCES dbo.Users(UserId),
 PostedUtc datetime2 NOT NULL,RequestToken uniqueidentifier NOT NULL,
 ReversedUtc datetime2 NULL,ReversedBy int NULL REFERENCES dbo.Users(UserId),ReverseNote nvarchar(250) NULL,ReverseToken uniqueidentifier NULL,
 CONSTRAINT CK_SalesDeliveries_Reverse CHECK((ReversedUtc IS NULL AND ReversedBy IS NULL AND ReverseNote IS NULL AND ReverseToken IS NULL) OR (ReversedUtc IS NOT NULL AND ReversedBy IS NOT NULL AND ReverseNote IS NOT NULL AND ReverseToken IS NOT NULL)));
CREATE UNIQUE INDEX UX_SalesDeliveries_Active ON dbo.SalesDeliveries(InvoiceId) WHERE ReversedUtc IS NULL;
CREATE UNIQUE INDEX UX_SalesDeliveries_Token ON dbo.SalesDeliveries(RequestToken);
CREATE UNIQUE INDEX UX_SalesDeliveries_ReverseToken ON dbo.SalesDeliveries(ReverseToken) WHERE ReverseToken IS NOT NULL;
""");
 const string post="""
CREATE PROCEDURE dbo.PostSalesDelivery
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
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Sales=1) THROW 52822,'Sales disabled.',1;
 DECLARE @role int,@admin bit=0;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Post'),(CASE WHEN @OriginalId IS NULL THEN N'Sales.Post' ELSE N'Sales.Reverse' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))) THROW 52823,'Delivery permission denied.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@InvoiceId AND BranchId=@BranchId) THROW 52824,'Invoice unavailable.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesDeliveries WHERE RequestToken=@Token OR ReverseToken=@Token) THROW 52824,'Duplicate delivery request.',1;
 DECLARE @id int;
 IF @OriginalId IS NULL
 BEGIN
  IF NULLIF(LTRIM(RTRIM(@ReceivedBy)),N'') IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesDeliveries WHERE InvoiceId=@InvoiceId AND ReversedUtc IS NULL) THROW 52824,'Enter recipient; invoice may already be delivered.',1;
  IF NOT EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=@InvoiceId AND l.Quantity>COALESCE((SELECT SUM(r.Quantity) FROM dbo.SalesReturnLines r WHERE r.InvoiceId=l.InvoiceId AND r.ProductId=l.ProductId),0)) THROW 52824,'No remaining items to deliver.',1;
  INSERT dbo.SalesDeliveries(InvoiceId,ReceivedBy,Note,UserId,PostedUtc,RequestToken) VALUES(@InvoiceId,LTRIM(RTRIM(@ReceivedBy)),LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token);
  SET @id=CONVERT(int,SCOPE_IDENTITY());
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
""";
 migrationBuilder.Sql("EXEC(N'"+post.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve delivery history.");
}
