using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210006000_SpecializedServiceChecks")]
public sealed class SpecializedServiceChecks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.JobCards ADD RequireServiceChecks bit NOT NULL CONSTRAINT DF_JobCards_LegacyServiceChecks DEFAULT(0);
ALTER TABLE dbo.JobCards DROP CONSTRAINT DF_JobCards_LegacyServiceChecks;
ALTER TABLE dbo.JobCards ADD CONSTRAINT DF_JobCards_RequireServiceChecks DEFAULT(1) FOR RequireServiceChecks;
CREATE TABLE dbo.JobServiceChecks(
 Id int IDENTITY PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Module int NOT NULL CHECK(Module IN(1,2,3,5,6,7,8,9)),
 Stage int NOT NULL CHECK(Stage IN(1,2)),
 Findings nvarchar(1000) NOT NULL CHECK(LEN(LTRIM(RTRIM(Findings)))>0),
 Measurements nvarchar(1000) NOT NULL CHECK(LEN(LTRIM(RTRIM(Measurements)))>0),
 Passed bit NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 RecordedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 CONSTRAINT CK_JobServiceChecks_Stage CHECK(Stage=2 OR Passed=0)
);
CREATE INDEX IX_JobServiceChecks_Job ON dbo.JobServiceChecks(JobCardId,Module,Stage,Id DESC);
""");
        foreach(var sql in new[]{"""
CREATE PROCEDURE dbo.RecordJobServiceCheck
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Module int,@Stage int,
 @Findings nvarchar(1000),@Measurements nvarchar(1000),@Passed bit
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Module IS NULL OR @Module NOT IN(1,2,3,5,6,7,8,9)
 OR @Stage IS NULL OR @Stage NOT IN(1,2) OR @Passed IS NULL OR (@Stage=1 AND @Passed=1)
 OR NULLIF(LTRIM(RTRIM(@Findings)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Measurements)),N'') IS NULL
 THROW 52204,'Invalid specialized service record.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1
 AND CASE @Module WHEN 1 THEN GeneralService WHEN 2 THEN Mechanical WHEN 3 THEN Electrical WHEN 5 THEN AirConditioning WHEN 6 THEN TyreWheel WHEN 7 THEN Battery WHEN 8 THEN BodyPaint WHEN 9 THEN WashDetailing ELSE 0 END=1)
 THROW 52200,'Service module disabled.',1;
 DECLARE @status int,@tech int,@role nvarchar(256);
 SELECT @role=r.NormalizedName FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId
 JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit')));
 IF @role IS NULL THROW 52201,'Job access denied.',1;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF @role=N'TECHNICIAN' AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND TechnicianAssignment=1)
 OR NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(HOLDLOCK) WHERE Id=@tech AND UserId=@UserId AND Active=1))
 THROW 52201,'Technician can only record assigned work.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=@Module)
 THROW 52204,'Select this service on the job estimate first.',1;
 IF (@Stage=1 AND @status NOT IN(5,6)) OR (@Stage=2 AND @status<>6)
 THROW 52203,'Record initial findings before final test while the job is active.',1;
 IF @Stage=2 AND NOT EXISTS(SELECT 1 FROM dbo.JobServiceChecks WHERE JobCardId=@JobId AND Module=@Module AND Stage=1)
 THROW 52203,'Record initial findings first.',1;
 INSERT dbo.JobServiceChecks(JobCardId,Module,Stage,Findings,Measurements,Passed,UserId)
 VALUES(@JobId,@Module,@Stage,LTRIM(RTRIM(@Findings)),LTRIM(RTRIM(@Measurements)),@Passed,@UserId);
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Specialized service check recorded',CONCAT(N'Module ',@Module,N'; stage ',@Stage,N'; passed ',@Passed),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
ALTER PROCEDURE dbo.UpdateJobEstimate
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,
 @ServiceId int=NULL,@ProductId int=NULL,@Quantity decimal(28,9)=NULL,@Discount decimal(28,9)=NULL,@TaxId int=NULL,
 @LineId int=NULL,@TechnicianId int=NULL,@Note nvarchar(1000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF @Action IN(10,14)
 BEGIN
    DECLARE @stockLock int;
    EXEC @stockLock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
    IF @stockLock<0 THROW 51002,'Stock busy.',1;
 END;
 DECLARE @status int,@approval bit,@estimate bit,@assign bit,@inspect bit,@parts bit,@vat bit,@tech int,@newStatus int,@autoDeduct bit,@jobNumber nvarchar(32);
 SELECT @approval=CustomerApproval,@estimate=EstimateQuotation,@assign=TechnicianAssignment,@inspect=VehicleInspection,@parts=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END,@vat=Vat,@autoDeduct=AutoDeductParts
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1;
 IF @estimate IS NULL THROW 52200,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action IN(4,5,12) THEN N'JobCards.Approve' ELSE N'JobCards.Edit' END))))
 THROW 52201,'Job access denied.',1;
 SELECT @status=Status,@tech=TechnicianId,@jobNumber=Number FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 DECLARE @isTechnician bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND r.NormalizedName=N'TECHNICIAN') SET @isTechnician=1;
 IF @isTechnician=1 AND (@assign<>1 OR @Action NOT IN(7,8,9,10) OR
    NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(HOLDLOCK) WHERE Id=@tech AND UserId=@UserId AND Active=1))
   THROW 52201,'Technician can only update assigned service work.',1;
 SET @newStatus=@status;
 IF @Action=1
 BEGIN
   IF @status NOT IN(1,2,3) OR (@inspect=1 AND @status=1) THROW 52203,'Complete required inspection first.',1;
   IF (@ServiceId IS NULL AND @ProductId IS NULL) OR (@ServiceId IS NOT NULL AND @ProductId IS NOT NULL)
   OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>999999 OR @Quantity<>ROUND(@Quantity,3)
   OR @Discount IS NULL OR @Discount<0 OR @Discount<>ROUND(@Discount,3) THROW 52204,'Invalid estimate line.',1;
   DECLARE @name nvarchar(150),@rate decimal(18,3),@labour decimal(18,3)=0,@tax decimal(7,3)=0,@net decimal(18,3),@taxAmount decimal(18,3);
   IF @ServiceId IS NOT NULL
     SELECT @name=s.Name,@rate=s.ServicePrice,@labour=s.LabourCharge FROM dbo.GarageServices s CROSS JOIN dbo.ModuleSettings m WHERE s.Id=@ServiceId AND s.Active=1 AND m.Id=1 AND CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1;
   ELSE IF @parts=1 SELECT @name=Name,@rate=SellingPrice FROM dbo.Products WHERE Id=@ProductId AND Active=1;
   IF @name IS NULL THROW 52204,'Select an active enabled service or part.',1;
   IF @TaxId IS NOT NULL
   BEGIN
     SET @tax=NULL;
     IF @vat=1 SELECT @tax=Rate FROM dbo.Lookups WHERE Id=@TaxId AND Active=1 AND Kind=2 AND Rate BETWEEN 0 AND 100;
     IF @tax IS NULL THROW 52204,'Invalid tax.',1;
   END;
   SET @net=CONVERT(decimal(18,3),ROUND(@Quantity*(@rate+@labour),3)-@Discount);
   IF @net<0 THROW 52204,'Discount exceeds amount.',1;
   SET @taxAmount=CONVERT(decimal(18,3),ROUND(@net*@tax/100,3));
   INSERT dbo.JobEstimateLines(JobCardId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
   VALUES(@JobId,@ServiceId,@ProductId,@name,@Quantity,@rate,@labour,@Discount,@TaxId,@tax,@net,@taxAmount);
   SET @newStatus=3;
 END
 ELSE IF @Action=2 AND @status=3
 BEGIN
   DELETE dbo.JobEstimateLines WHERE Id=@LineId AND JobCardId=@JobId;
   IF @@ROWCOUNT<>1 THROW 52204,'Line missing.',1;
 END
 ELSE IF @Action=3 AND @status=3
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ServiceId IS NOT NULL) THROW 52204,'Add a service first.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId CROSS JOIN dbo.ModuleSettings m
    WHERE l.JobCardId=@JobId AND m.Id=1 AND (s.Active=0 OR NOT(CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1)))
    OR (@parts=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL))
    OR (@vat=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND TaxId IS NOT NULL))
    THROW 52204,'Estimate contains disabled items or tax.',1;
   SET @newStatus=CASE WHEN @approval=1 THEN 4 ELSE 5 END;
 END
 ELSE IF @Action=4 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=5;
 ELSE IF @Action=5 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=3;
 ELSE IF @Action=6 AND @status=5 AND @assign=1
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@TechnicianId AND Active=1) THROW 52204,'Select active technician.',1;
   SET @tech=@TechnicianId;
 END
 ELSE IF @Action=7 AND @status=5
 BEGIN
   IF @assign=1 AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@tech AND Active=1) THROW 52204,'Assign technician.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=10)
     AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND MobileGarage=1)
       OR NOT EXISTS(SELECT 1 FROM dbo.MobileDispatches WHERE JobCardId=@JobId AND ArrivedUtc IS NOT NULL AND StartedUtc IS NULL))
      THROW 52203,'Record mobile dispatch and arrival before starting service.',1;
   SET @newStatus=6;
 END
 ELSE IF @Action=8 AND @status=6 SET @newStatus=7;
 ELSE IF @Action=9 AND @status=7 SET @newStatus=6;
 ELSE IF (@Action=10 AND @status=6) OR (@Action=14 AND @status IN(6,7))
 BEGIN
   DECLARE @required TABLE(ProductId int PRIMARY KEY,Quantity decimal(28,3),Outstanding decimal(28,3));
   INSERT @required
   SELECT l.ProductId,SUM(CONVERT(decimal(28,3),l.Quantity)),SUM(CONVERT(decimal(28,3),l.Quantity))+COALESCE(q.NetMovement,0)
   FROM dbo.JobEstimateLines l
   OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) NetMovement FROM dbo.JobPartMovements m WHERE m.JobCardId=@JobId AND m.ProductId=l.ProductId AND m.BranchId=@BranchId) q
   WHERE l.JobCardId=@JobId AND l.ProductId IS NOT NULL GROUP BY l.ProductId,q.NetMovement;
   IF EXISTS(SELECT 1 FROM @required WHERE Outstanding<0 OR Outstanding>Quantity)
      OR EXISTS(SELECT 1 FROM dbo.JobPartMovements m WHERE m.JobCardId=@JobId AND m.BranchId=@BranchId
          AND NOT EXISTS(SELECT 1 FROM @required r WHERE r.ProductId=m.ProductId)
          GROUP BY m.ProductId HAVING SUM(CONVERT(decimal(28,3),m.Quantity))<>0)
      THROW 52205,'Reconcile job part issues before completion.',1;
   IF @Action=14 AND NOT EXISTS(SELECT 1 FROM @required WHERE Outstanding>0) THROW 52205,'No outstanding parts to issue.',1;
   IF EXISTS(SELECT 1 FROM @required WHERE Outstanding>0)
   BEGIN
     IF @isTechnician=1 THROW 52205,'Issue approved parts before technician completion.',1;
     IF @parts=0 OR (@Action=10 AND @autoDeduct=0) THROW 52205,'Issue the outstanding approved parts before completion.',1;
     DECLARE @stockLines nvarchar(max)=(SELECT ProductId,Outstanding Quantity FROM @required WHERE Outstanding>0 FOR JSON PATH);
     DECLARE @stockToken uniqueidentifier=NEWID(),@stockId int,@stockNote nvarchar(250)=N'Job outstanding parts issue '+@jobNumber;
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@stockToken,
          @Note=@stockNote,@Lines=@stockLines,@VoucherId=@stockId OUTPUT;
     INSERT dbo.JobPartsIssues(JobCardId,StockVoucherId) VALUES(@JobId,@stockId);
     INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
       VALUES(@UserId,@JobId,N'JobCard',N'Job parts issued',CONVERT(nvarchar(20),@stockId),SYSUTCDATETIME());
   END
   IF @Action=10
   BEGIN
     IF EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@JobId AND RequireServiceChecks=1)
     BEGIN
       IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId
         OUTER APPLY(SELECT TOP(1) Id,Passed FROM dbo.JobServiceChecks c WHERE c.JobCardId=@JobId AND c.Module=s.Module AND c.Stage=2 ORDER BY c.Id DESC) q
         WHERE l.JobCardId=@JobId AND s.Module IN(1,2,3,5,6,7,8,9)
           AND (q.Passed IS NULL OR q.Passed=0 OR EXISTS(SELECT 1 FROM dbo.JobServiceChecks c WHERE c.JobCardId=@JobId AND c.Module=s.Module AND c.Stage=1 AND c.Id>q.Id)))
         THROW 52206,'Complete specialized service checks and record a passing final test.',1;
       IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=4)
         AND (NOT EXISTS(SELECT 1 FROM dbo.JobDiagnosticRecords WHERE JobCardId=@JobId AND Stage=1)
           OR NOT EXISTS(SELECT 1 FROM dbo.JobDiagnosticRecords d WHERE JobCardId=@JobId AND d.Stage=2 AND d.Id>(SELECT MAX(Id) FROM dbo.JobDiagnosticRecords WHERE JobCardId=@JobId AND Stage=1)))
         THROW 52206,'Record before and after diagnostic scans.',1;
     END;
     SET @newStatus=8;
   END;
 END
 -- Quality results must be recorded by dbo.RecordJobQuality; action 11 is retired.
 ELSE IF @Action=12 AND @status IN(1,2,3,4,5,6,7) AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL
 BEGIN
   IF EXISTS(SELECT 1 FROM dbo.JobPartMovements WHERE JobCardId=@JobId AND BranchId=@BranchId GROUP BY ProductId HAVING SUM(CONVERT(decimal(28,3),Quantity))<>0)
      THROW 52205,'Return all net issued parts before cancelling the job.',1;
   SET @newStatus=12;
 END
 ELSE IF @Action=13 AND @status=9
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=@JobId ORDER BY Id DESC) q WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1)
      THROW 52203,'A passed quality checklist is required.',1;
   SET @newStatus=10;
 END
 ELSE THROW 52203,'Invalid status transition.',1;
 IF @Action=7
    UPDATE dbo.MobileDispatches SET StartedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId AND ArrivedUtc IS NOT NULL AND StartedUtc IS NULL;
 IF @Action=10
    UPDATE dbo.MobileDispatches SET CompletedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId AND StartedUtc IS NOT NULL;
 UPDATE dbo.JobCards SET Status=@newStatus,TechnicianId=@tech,Notes=COALESCE(NULLIF(LTRIM(RTRIM(@Note)),N''),Notes) WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Job workflow '+CONVERT(nvarchar(10),@Action),@Note,SYSUTCDATETIME());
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve recorded service checks.");
}
