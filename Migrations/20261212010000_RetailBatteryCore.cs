using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261212010000_RetailBatteryCore")]
public sealed class RetailBatteryCore : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
ALTER TABLE dbo.Products ADD BatteryCoreEligible bit NOT NULL CONSTRAINT DF_Products_BatteryCoreEligible DEFAULT(0);
ALTER TABLE dbo.BatteryCores ADD RetailLineId int NULL REFERENCES dbo.SalesLines(Id);
""");
  // SQL Server must finish adding the column before compiling constraints and indexes that reference it.
  migrationBuilder.Sql("""
ALTER TABLE dbo.BatteryCores DROP CONSTRAINT CK_BatteryCores_Source;
ALTER TABLE dbo.BatteryCores ADD CONSTRAINT CK_BatteryCores_Source CHECK(
 (CASE WHEN JobCardId IS NULL THEN 0 ELSE 1 END)+(CASE WHEN ClaimId IS NULL THEN 0 ELSE 1 END)+(CASE WHEN RetailLineId IS NULL THEN 0 ELSE 1 END)=1);
CREATE INDEX IX_BatteryCores_RetailLine ON dbo.BatteryCores(RetailLineId) INCLUDE(Quantity) WHERE RetailLineId IS NOT NULL;
""");
  foreach(var sql in new[]{"""
CREATE OR ALTER PROCEDURE dbo.RecordBatteryCore
 @BranchId int,@UserId int,@Action int,@Note nvarchar(500),@Id int=NULL,@Version binary(8)=NULL,
 @JobNumber nvarchar(32)=NULL,@ClaimId int=NULL,@Identity nvarchar(150)=NULL,@Quantity int=NULL,@Location nvarchar(250)=NULL,@Token uniqueidentifier=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action IS NULL OR @Action NOT BETWEEN 1 AND 4 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Confirm physical receipt or disposition with notes.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@job int,@claimQty decimal(18,3),@claim int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Battery=1)
 THROW 52200,'Battery module disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT req.Permission FROM (VALUES(N'JobCards.View'),(CASE WHEN @Action=1 THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END)) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 52201,'Battery core access denied.',1;
 IF @Action=1
 BEGIN
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NULLIF(LTRIM(RTRIM(@Location)),N'') IS NULL
     OR (@ClaimId IS NULL AND NULLIF(LTRIM(RTRIM(@JobNumber)),N'') IS NULL)
     OR (@ClaimId IS NOT NULL AND NULLIF(LTRIM(RTRIM(@JobNumber)),N'') IS NOT NULL)
   THROW 52204,'Choose exactly one source and enter custody location.',1;
   IF @ClaimId IS NOT NULL
   BEGIN
     IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Warranty=1 AND Sales=1)
     OR NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId
        AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.View')
        AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.Reverse'))))
       THROW 52201,'Warranty source access denied.',1;
     SELECT @Identity=c.DefectiveIdentity,@claimQty=c.Quantity FROM dbo.PartWarrantyClaims c WITH(UPDLOCK,HOLDLOCK)
     JOIN dbo.SalesLines l ON l.Id=c.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
     WHERE c.Id=@ClaimId AND c.Status=4 AND i.BranchId=@BranchId
       AND i.JobCardId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines e JOIN dbo.GarageServices g ON g.Id=e.ServiceId WHERE e.JobCardId=i.JobCardId AND g.Module=7);
     IF @claimQty IS NULL OR @claimQty<1 OR @claimQty>100 OR @claimQty<>FLOOR(@claimQty) OR @Identity IS NULL
       THROW 52204,'Select a replaced whole-battery claim from a battery service job.',1;
     SET @Quantity=CONVERT(int,@claimQty);
   END
   ELSE
   BEGIN
     SELECT @job=j.Id FROM dbo.JobCards j WITH(HOLDLOCK) WHERE j.BranchId=@BranchId AND j.Number=@JobNumber AND j.Status BETWEEN 5 AND 11
       AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices g ON g.Id=l.ServiceId WHERE l.JobCardId=j.Id AND g.Module=7);
     IF @job IS NULL THROW 52204,'Select an approved or delivered battery service job.',1;
   END;
   IF @Quantity IS NULL OR @Quantity NOT BETWEEN 1 AND 100 OR NULLIF(LTRIM(RTRIM(@Identity)),N'') IS NULL
     THROW 52204,'Enter battery identity and whole quantity.',1;
   INSERT dbo.BatteryCores(BranchId,JobCardId,ClaimId,[Identity],Quantity,Location,Status,RequestToken,ReceivedBy)
   VALUES(@BranchId,@job,@ClaimId,LTRIM(RTRIM(@Identity)),@Quantity,LTRIM(RTRIM(@Location)),1,@Token,@UserId);
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
   SELECT @claim=ClaimId FROM dbo.BatteryCores WITH(UPDLOCK,HOLDLOCK) WHERE Id=@Id AND BranchId=@BranchId AND Status=1 AND RowVersion=@Version AND RetailLineId IS NULL;
   IF @@ROWCOUNT<>1 THROW 52202,'Core changed or already released.',1;
   IF @claim IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId
       AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.View')
       AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.Reverse'))))
     THROW 52201,'Warranty source access denied.',1;
   UPDATE dbo.BatteryCores SET Status=@Action,DispositionNote=LTRIM(RTRIM(@Note)),DisposedBy=@UserId,DisposedUtc=SYSUTCDATETIME() WHERE Id=@Id;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'BatteryCore',CASE WHEN @Action=1 THEN N'Battery core received' ELSE N'Battery core disposition '+CONVERT(nvarchar(10),@Action) END,@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END

""","""
CREATE OR ALTER PROCEDURE dbo.RecordRetailBatteryCore
 @BranchId int,@UserId int,@Action int,@Note nvarchar(500),@Id int=NULL,@Version binary(8)=NULL,
 @LineId int=NULL,@Identity nvarchar(150)=NULL,@Quantity int=NULL,@Location nvarchar(250)=NULL,@Token uniqueidentifier=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action IS NULL OR @Action NOT BETWEEN 1 AND 4 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Confirm physical receipt or disposition with notes.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@sold decimal(28,3),@returned decimal(28,3),@received decimal(28,3);
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND SpareParts=1 AND Sales=1)
 THROW 52200,'Retail sales disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT req.Permission FROM (VALUES(N'Sales.View'),(CASE WHEN @Action=1 THEN N'Sales.Add' ELSE N'Sales.Reverse' END)) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 52201,'Retail battery core access denied.',1;
 IF @Action=1
 BEGIN
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR @Quantity IS NULL OR @Quantity NOT BETWEEN 1 AND 100
     OR NULLIF(LTRIM(RTRIM(@Identity)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Location)),N'') IS NULL
   THROW 52204,'Enter physical identity, whole quantity and custody location.',1;
   SELECT @sold=l.Quantity FROM dbo.SalesLines l WITH(HOLDLOCK) JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
   JOIN dbo.Products p ON p.Id=l.ProductId JOIN dbo.Lookups u ON u.Id=l.UnitId
   WHERE l.Id=@LineId AND i.BranchId=@BranchId AND i.JobCardId IS NULL AND p.BatteryCoreEligible=1 AND u.Code=N'PCS';
   IF @sold IS NULL THROW 52204,'Select a posted retail battery line configured for core receipt in pieces.',1;
   SELECT @returned=COALESCE(SUM(CONVERT(decimal(28,3),Quantity)),0) FROM dbo.SalesReturnLines WHERE LineId=@LineId;
   SELECT @received=COALESCE(SUM(CONVERT(decimal(28,3),Quantity)),0) FROM dbo.BatteryCores WITH(UPDLOCK,HOLDLOCK) WHERE RetailLineId=@LineId;
   IF @received+@Quantity>@sold-@returned THROW 52204,'Core quantity exceeds unreturned sold quantity.',1;
   INSERT dbo.BatteryCores(BranchId,RetailLineId,[Identity],Quantity,Location,Status,RequestToken,ReceivedBy)
   VALUES(@BranchId,@LineId,LTRIM(RTRIM(@Identity)),@Quantity,LTRIM(RTRIM(@Location)),1,@Token,@UserId);
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
   UPDATE dbo.BatteryCores SET Status=@Action,DispositionNote=LTRIM(RTRIM(@Note)),DisposedBy=@UserId,DisposedUtc=SYSUTCDATETIME()
   WHERE Id=@Id AND BranchId=@BranchId AND RetailLineId IS NOT NULL AND Status=1 AND RowVersion=@Version;
   IF @@ROWCOUNT<>1 THROW 52202,'Core changed or already released.',1;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'BatteryCore',CASE WHEN @Action=1 THEN N'Retail battery core received' ELSE N'Retail battery core disposition '+CONVERT(nvarchar(10),@Action) END,@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
"""})
   migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve battery custody history.");
}
