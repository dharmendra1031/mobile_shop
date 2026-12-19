using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210001000_ServicePackages")]
public sealed class ServicePackages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.ServicePackages(
 Id int IDENTITY CONSTRAINT PK_ServicePackages PRIMARY KEY,
 Code nvarchar(30) NOT NULL CONSTRAINT UQ_ServicePackages_Code UNIQUE,
 Name nvarchar(150) NOT NULL,ArabicName nvarchar(150) NULL,
 FixedPrice decimal(18,3) NULL CHECK(FixedPrice BETWEEN 0 AND 999999999.999),
 Active bit NOT NULL,RowVersion rowversion NOT NULL
);
CREATE TABLE dbo.ServicePackageLines(
 Id int IDENTITY CONSTRAINT PK_ServicePackageLines PRIMARY KEY,
 PackageId int NOT NULL REFERENCES dbo.ServicePackages(Id),
 ServiceId int NULL REFERENCES dbo.GarageServices(Id),
 ProductId int NULL REFERENCES dbo.Products(Id),
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0 AND Quantity<=999999),
 CONSTRAINT CK_ServicePackageLines_Source CHECK((ServiceId IS NOT NULL AND ProductId IS NULL) OR (ServiceId IS NULL AND ProductId IS NOT NULL))
);
CREATE UNIQUE INDEX UX_ServicePackageLines_Service ON dbo.ServicePackageLines(PackageId,ServiceId) WHERE ServiceId IS NOT NULL;
CREATE UNIQUE INDEX UX_ServicePackageLines_Product ON dbo.ServicePackageLines(PackageId,ProductId) WHERE ProductId IS NOT NULL;
""");
        var sql="""
CREATE PROCEDURE dbo.AddJobPackage
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@PackageId int,@TaxId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL THROW 52204,'Invalid package request.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @inspection bit,@parts bit,@vat bit,@status int,@fixed decimal(18,3),@code nvarchar(30),@tax decimal(7,3)=0;
 SELECT @inspection=VehicleInspection,@parts=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END,@vat=Vat
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1;
 IF @inspection IS NULL THROW 52200,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit'))))
 THROW 52201,'Job package access denied.',1;
 SELECT @status=Status FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF @status NOT IN(1,2,3) OR (@inspection=1 AND @status=1) THROW 52203,'Complete inspection before adding package.',1;
 SELECT @fixed=FixedPrice,@code=Code FROM dbo.ServicePackages WITH(HOLDLOCK) WHERE Id=@PackageId AND Active=1;
 IF @code IS NULL THROW 52204,'Select an active package.',1;
 IF @TaxId IS NOT NULL
 BEGIN
   SET @tax=NULL;
   IF @vat=1 SELECT @tax=Rate FROM dbo.Lookups WHERE Id=@TaxId AND Active=1 AND Kind=2 AND Rate BETWEEN 0 AND 100;
   IF @tax IS NULL THROW 52204,'Invalid tax.',1;
 END;
 DECLARE @lines TABLE(Id int PRIMARY KEY,ServiceId int NULL,ProductId int NULL,Description nvarchar(150),Quantity decimal(18,3),
    ServiceRate decimal(18,3),LabourRate decimal(18,3),Gross decimal(18,3),Discount decimal(18,3) DEFAULT(0));
 INSERT @lines(Id,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Gross)
 SELECT l.Id,l.ServiceId,l.ProductId,COALESCE(s.Name,p.Name),l.Quantity,COALESCE(s.ServicePrice,p.SellingPrice),COALESCE(s.LabourCharge,0),
   CONVERT(decimal(18,3),ROUND(l.Quantity*(COALESCE(s.ServicePrice,p.SellingPrice)+COALESCE(s.LabourCharge,0)),3))
 FROM dbo.ServicePackageLines l WITH(HOLDLOCK)
 LEFT JOIN dbo.GarageServices s ON s.Id=l.ServiceId AND s.Active=1
 LEFT JOIN dbo.Products p ON p.Id=l.ProductId AND p.Active=1
 CROSS JOIN dbo.ModuleSettings m
 WHERE l.PackageId=@PackageId AND m.Id=1 AND
 ((s.Id IS NOT NULL AND CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1)
 OR (p.Id IS NOT NULL AND @parts=1));
 IF NOT EXISTS(SELECT 1 FROM @lines WHERE ServiceId IS NOT NULL)
 OR (SELECT COUNT(*) FROM @lines)<>(SELECT COUNT(*) FROM dbo.ServicePackageLines WHERE PackageId=@PackageId)
 OR (SELECT COUNT(*) FROM @lines)>100
 THROW 52204,'Package requires active enabled services and permitted parts.',1;
 IF EXISTS(SELECT 1 FROM @lines p JOIN dbo.JobEstimateLines l ON l.JobCardId=@JobId AND (l.ServiceId=p.ServiceId OR l.ProductId=p.ProductId))
 THROW 52204,'Package overlaps existing estimate lines. Remove overlapping lines first.',1;
 DECLARE @gross decimal(28,3)=(SELECT SUM(Gross) FROM @lines);
 IF @gross>999999999.999 OR (@fixed IS NOT NULL AND @fixed>@gross) THROW 52204,'Package price is outside the supported amount or exceeds the current list price.',1;
 -- Fixed pre-tax price below the list total is a package discount.
 -- Allocate integer fils cumulatively in stable line order so the total is exact.
 IF @fixed IS NOT NULL AND @gross>0
 BEGIN
   DECLARE @g decimal(15,0)=@gross*1000,@d decimal(15,0)=(@gross-@fixed)*1000;
   ;WITH sums AS (
     SELECT Id,CONVERT(decimal(15,0),Gross*1000) LineFils,
       CONVERT(decimal(15,0),SUM(Gross) OVER(ORDER BY Id ROWS UNBOUNDED PRECEDING)*1000) Cumulative
     FROM @lines
   ), alloc AS (
     SELECT Id,CONVERT(decimal(18,3),
       (((@d*Cumulative+FLOOR(@g/2))-(@d*Cumulative+FLOOR(@g/2))%@g)/@g-((@d*(Cumulative-LineFils)+FLOOR(@g/2))-(@d*(Cumulative-LineFils)+FLOOR(@g/2))%@g)/@g)/1000.0) Amount FROM sums
   )
   UPDATE l SET Discount=a.Amount FROM @lines l JOIN alloc a ON a.Id=l.Id;
 END;
 INSERT dbo.JobEstimateLines(JobCardId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
 SELECT @JobId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,@TaxId,@tax,Gross-Discount,
    CONVERT(decimal(18,3),ROUND((Gross-Discount)*@tax/100,3)) FROM @lines;
 UPDATE dbo.JobCards SET Status=3 WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Service package added',@code,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""";
        migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve service package history.");
}
