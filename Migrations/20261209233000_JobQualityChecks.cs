using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261209233000_JobQualityChecks")]
public sealed class JobQualityChecks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.JobQualityChecks(
 Id int IDENTITY CONSTRAINT PK_JobQualityChecks PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 WorkVerified bit NOT NULL,SafetyVerified bit NOT NULL,ConditionVerified bit NOT NULL,FinalInspection bit NOT NULL,
 Note nvarchar(1000) NOT NULL,UserId int NOT NULL REFERENCES dbo.Users(UserId),CheckedUtc datetime2 NOT NULL
);
CREATE INDEX IX_JobQualityChecks_Job ON dbo.JobQualityChecks(JobCardId,Id DESC);
""");
        foreach(var sql in new[]{"""
CREATE PROCEDURE dbo.RecordJobQuality
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@WorkVerified bit,@SafetyVerified bit,@ConditionVerified bit,@FinalInspection bit,@Note nvarchar(1000)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @WorkVerified IS NULL OR @SafetyVerified IS NULL OR @ConditionVerified IS NULL OR @FinalInspection IS NULL OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
   THROW 52204,'Complete the quality checklist and notes.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1) THROW 52200,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Approve'))))
 THROW 52201,'Quality approval denied.',1;
 DECLARE @status int;
 SELECT @status=Status FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF @status NOT IN(8,9) THROW 52203,'Quality check is only available after service completion.',1;
 DECLARE @passed bit=CASE WHEN @WorkVerified=1 AND @SafetyVerified=1 AND @ConditionVerified=1 AND @FinalInspection=1 THEN 1 ELSE 0 END;
 INSERT dbo.JobQualityChecks(JobCardId,WorkVerified,SafetyVerified,ConditionVerified,FinalInspection,Note,UserId,CheckedUtc)
 VALUES(@JobId,@WorkVerified,@SafetyVerified,@ConditionVerified,@FinalInspection,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME());
 UPDATE dbo.JobCards SET Status=CASE WHEN @passed=1 THEN 9 ELSE 6 END WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',CASE WHEN @passed=1 THEN N'Quality passed' ELSE N'Quality failed - rework' END,@Note,SYSUTCDATETIME());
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve inspection and rework history.");
}
