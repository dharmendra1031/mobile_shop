using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261209234000_WorkshopServiceRecords")]
public sealed class WorkshopServiceRecords : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.MobileDispatches(
 JobCardId int CONSTRAINT PK_MobileDispatches PRIMARY KEY REFERENCES dbo.JobCards(Id),
 RequestType nvarchar(100) NOT NULL,CustomerLocation nvarchar(250) NOT NULL,VehicleLocation nvarchar(250) NOT NULL,
 EmergencyContact nvarchar(30) NOT NULL,MobileTeam nvarchar(100) NULL,
 CreatedBy int NOT NULL REFERENCES dbo.Users(UserId),CreatedUtc datetime2 NOT NULL,
 DispatchedUtc datetime2 NULL,ArrivedUtc datetime2 NULL,StartedUtc datetime2 NULL,CompletedUtc datetime2 NULL,
 CONSTRAINT CK_MobileDispatches_Times CHECK(
 (ArrivedUtc IS NULL OR (DispatchedUtc IS NOT NULL AND ArrivedUtc>=DispatchedUtc)) AND
 (StartedUtc IS NULL OR (ArrivedUtc IS NOT NULL AND StartedUtc>=ArrivedUtc)) AND
 (CompletedUtc IS NULL OR (StartedUtc IS NOT NULL AND CompletedUtc>=StartedUtc)))
);
CREATE TABLE dbo.JobDiagnosticRecords(
 Id int IDENTITY CONSTRAINT PK_JobDiagnosticRecords PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Stage int NOT NULL CHECK(Stage IN(1,2)),
 SystemType int NOT NULL CHECK(SystemType BETWEEN 1 AND 6),
 TroubleCodes nvarchar(250) NULL,Findings nvarchar(1000) NOT NULL,
 LiveData nvarchar(1000) NULL,Cleared bit NOT NULL,ProgrammingNotes nvarchar(500) NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),RecordedUtc datetime2 NOT NULL
);
CREATE INDEX IX_JobDiagnosticRecords_Job ON dbo.JobDiagnosticRecords(JobCardId,Id DESC);
""");
        foreach(var sql in new[]{"""
CREATE PROCEDURE dbo.UpdateMobileDispatch
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,
 @RequestType nvarchar(100)=NULL,@CustomerLocation nvarchar(250)=NULL,@VehicleLocation nvarchar(250)=NULL,@EmergencyContact nvarchar(30)=NULL,@MobileTeam nvarchar(100)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Action IS NULL OR @Action NOT IN(1,2,3) THROW 52204,'Invalid dispatch request.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND MobileGarage=1) THROW 52200,'Service module disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit'))))
 THROW 52201,'Service record access denied.',1;
 DECLARE @status int,@tech int;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=10)
 THROW 52203,'Select a service from this module on the job first.',1;
 IF @Action=1
 BEGIN
    IF @status NOT IN(3,4,5) OR EXISTS(SELECT 1 FROM dbo.MobileDispatches WHERE JobCardId=@JobId AND DispatchedUtc IS NOT NULL)
      THROW 52203,'Dispatch details cannot be edited after departure.',1;
    IF NULLIF(LTRIM(RTRIM(@RequestType)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@CustomerLocation)),N'') IS NULL
      OR NULLIF(LTRIM(RTRIM(@VehicleLocation)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@EmergencyContact)),N'') IS NULL
      THROW 52204,'Enter request, locations and emergency contact.',1;
    UPDATE dbo.MobileDispatches SET RequestType=LTRIM(RTRIM(@RequestType)),CustomerLocation=LTRIM(RTRIM(@CustomerLocation)),
      VehicleLocation=LTRIM(RTRIM(@VehicleLocation)),EmergencyContact=LTRIM(RTRIM(@EmergencyContact)),MobileTeam=NULLIF(LTRIM(RTRIM(@MobileTeam)),N'')
      WHERE JobCardId=@JobId;
    IF @@ROWCOUNT=0 INSERT dbo.MobileDispatches(JobCardId,RequestType,CustomerLocation,VehicleLocation,EmergencyContact,MobileTeam,CreatedBy,CreatedUtc)
      VALUES(@JobId,LTRIM(RTRIM(@RequestType)),LTRIM(RTRIM(@CustomerLocation)),LTRIM(RTRIM(@VehicleLocation)),LTRIM(RTRIM(@EmergencyContact)),NULLIF(LTRIM(RTRIM(@MobileTeam)),N''),@UserId,SYSUTCDATETIME());
 END
 ELSE IF @Action=2
 BEGIN
    IF @status<>5 OR NOT EXISTS(SELECT 1 FROM dbo.MobileDispatches WHERE JobCardId=@JobId AND DispatchedUtc IS NULL AND (MobileTeam IS NOT NULL OR @tech IS NOT NULL))
      THROW 52203,'Approve work and assign a technician or mobile team before dispatch.',1;
    IF EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND TechnicianAssignment=1)
      AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@tech AND Active=1) THROW 52204,'Assign an active technician.',1;
    UPDATE dbo.MobileDispatches SET DispatchedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId;
 END
 ELSE
 BEGIN
    IF @status<>5 OR NOT EXISTS(SELECT 1 FROM dbo.MobileDispatches WHERE JobCardId=@JobId AND DispatchedUtc IS NOT NULL AND ArrivedUtc IS NULL)
      THROW 52203,'Dispatch the team before recording arrival.',1;
    UPDATE dbo.MobileDispatches SET ArrivedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId;
 END;
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',CASE @Action WHEN 1 THEN N'Mobile request saved' WHEN 2 THEN N'Mobile team dispatched' ELSE N'Mobile team arrived' END,NULL,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
CREATE PROCEDURE dbo.RecordJobDiagnostic
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Stage int,@SystemType int,@TroubleCodes nvarchar(250)=NULL,
 @Findings nvarchar(1000),@LiveData nvarchar(1000)=NULL,@Cleared bit,@ProgrammingNotes nvarchar(500)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Stage IS NULL OR @Stage NOT IN(1,2) OR @SystemType IS NULL OR @SystemType NOT BETWEEN 1 AND 6
  OR @Cleared IS NULL OR NULLIF(LTRIM(RTRIM(@Findings)),N'') IS NULL THROW 52204,'Enter valid diagnostic details.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND ComputerDiagnosis=1) THROW 52200,'Service module disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit'))))
 THROW 52201,'Service record access denied.',1;
 DECLARE @status int,@tech int;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=4)
 THROW 52203,'Select a service from this module on the job first.',1;
 IF (@Stage=1 AND @status NOT IN(3,4,5,6)) OR (@Stage=2 AND @status NOT IN(6,7,8,9))
  THROW 52203,'Diagnostic stage is unavailable for this job status.',1;
 IF @Cleared=1 AND NULLIF(LTRIM(RTRIM(@TroubleCodes)),N'') IS NULL THROW 52204,'Record codes that were cleared.',1;
 INSERT dbo.JobDiagnosticRecords(JobCardId,Stage,SystemType,TroubleCodes,Findings,LiveData,Cleared,ProgrammingNotes,UserId,RecordedUtc)
 VALUES(@JobId,@Stage,@SystemType,NULLIF(LTRIM(RTRIM(@TroubleCodes)),N''),LTRIM(RTRIM(@Findings)),NULLIF(LTRIM(RTRIM(@LiveData)),N''),@Cleared,NULLIF(LTRIM(RTRIM(@ProgrammingNotes)),N''),@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Diagnostic record added',CONVERT(nvarchar(20),@id),SYSUTCDATETIME());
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
   DECLARE @hasParts bit=CASE WHEN EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL) THEN 1 ELSE 0 END;
   DECLARE @issued bit=CASE WHEN EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@JobId) THEN 1 ELSE 0 END;
   IF @Action=14 AND (@hasParts=0 OR @issued=1) THROW 52205,'No outstanding parts to issue.',1;
   IF @hasParts=1 AND @issued=0
   BEGIN
     IF @parts=0 OR (@Action=10 AND @autoDeduct=0) THROW 52205,'Issue the approved parts before completion.',1;
     -- The stock core also requires Inventory.View/Add/Post, active products, branch membership and valid stock.
     DECLARE @stockLines nvarchar(max)=(SELECT ProductId,SUM(Quantity) Quantity FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL GROUP BY ProductId FOR JSON PATH);
     DECLARE @stockToken uniqueidentifier=NEWID(),@stockId int,@stockNote nvarchar(250)=N'Job parts issue '+@jobNumber;
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@stockToken,
          @Note=@stockNote,@Lines=@stockLines,@VoucherId=@stockId OUTPUT;
     INSERT dbo.JobPartsIssues(JobCardId,StockVoucherId) VALUES(@JobId,@stockId);
     INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
       VALUES(@UserId,@JobId,N'JobCard',N'Job parts issued',CONVERT(nvarchar(20),@stockId),SYSUTCDATETIME());
   END
   IF @Action=10 SET @newStatus=8;
 END
 -- Quality results must be recorded by dbo.RecordJobQuality; action 11 is retired.
 ELSE IF @Action=12 AND @status IN(1,2,3,4,5) AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=12;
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve mobile and diagnostic history.");
}
