using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210009000_MaintenancePlans")]
public sealed class MaintenancePlans : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.MaintenancePlans(
 JobCardId int PRIMARY KEY REFERENCES dbo.JobCards(Id),
 DueDate date NULL,
 DueKm int NULL CHECK(DueKm>=0),
 Note nvarchar(500) NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 UpdatedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 CompletedJobId int NULL REFERENCES dbo.JobCards(Id),
 CancelledUtc datetime2 NULL,
 CancellationReason nvarchar(250) NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_MaintenancePlans_Due CHECK(DueDate IS NOT NULL OR DueKm IS NOT NULL),
 CONSTRAINT CK_MaintenancePlans_Status CHECK((CancelledUtc IS NULL AND CancellationReason IS NULL) OR (CancelledUtc IS NOT NULL AND CancellationReason IS NOT NULL AND CompletedJobId IS NULL)),
 CONSTRAINT CK_MaintenancePlans_Completion CHECK(CompletedJobId IS NULL OR CompletedJobId<>JobCardId)
);
CREATE UNIQUE INDEX UX_MaintenancePlans_CompletedJob ON dbo.MaintenancePlans(CompletedJobId) WHERE CompletedJobId IS NOT NULL;
""");
        var sql="""
CREATE PROCEDURE dbo.RecordMaintenancePlan
 @BranchId int,@UserId int,@JobId int,@Action int,@Version binary(8)=NULL,
 @DueDate date=NULL,@DueKm int=NULL,@Note nvarchar(500)=NULL,@FollowupNumber nvarchar(32)=NULL,@Reason nvarchar(250)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @Action IS NULL OR @Action NOT IN(1,2,3) THROW 52204,'Invalid maintenance action.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1 AND GeneralService=1)
 THROW 52200,'Maintenance disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action=1 THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END))))
 THROW 52201,'Maintenance access denied.',1;
 DECLARE @vehicle int,@customer int,@km int,@existing bit=0,@followup int;
 SELECT @vehicle=VehicleId,@customer=CustomerId,@km=Km FROM dbo.JobCards WITH(HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND Status=11;
 IF @vehicle IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=1)
 THROW 52203,'Select a delivered general service job.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Vehicles WITH(UPDLOCK,HOLDLOCK) WHERE Id=@vehicle)
 THROW 52204,'Vehicle missing.',1;
 IF EXISTS(SELECT 1 FROM dbo.MaintenancePlans WITH(UPDLOCK,HOLDLOCK) WHERE JobCardId=@JobId) SET @existing=1;
 IF @existing=1 AND NOT EXISTS(SELECT 1 FROM dbo.MaintenancePlans WHERE JobCardId=@JobId AND RowVersion=@Version AND CompletedJobId IS NULL AND CancelledUtc IS NULL)
 THROW 52202,'Maintenance plan changed or closed.',1;
 IF @existing=0 AND (@Action<>1 OR @Version IS NOT NULL) THROW 52202,'Maintenance plan missing.',1;
 IF @Action=1
 BEGIN
   IF (@DueDate IS NULL AND @DueKm IS NULL) OR (@DueDate IS NOT NULL AND @DueDate<CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))
      OR (@DueKm IS NOT NULL AND @DueKm<@km) OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
     THROW 52204,'Enter a valid next service date or KM and note.',1;
   IF EXISTS(SELECT 1 FROM dbo.MaintenancePlans p JOIN dbo.JobCards j ON j.Id=p.JobCardId
    WHERE j.BranchId=@BranchId AND j.VehicleId=@vehicle AND p.JobCardId<>@JobId AND p.CompletedJobId IS NULL AND p.CancelledUtc IS NULL)
    THROW 52204,'Close the previous open maintenance plan for this vehicle first.',1;
   IF @existing=0 INSERT dbo.MaintenancePlans(JobCardId,DueDate,DueKm,Note,UserId) VALUES(@JobId,@DueDate,@DueKm,LTRIM(RTRIM(@Note)),@UserId);
   ELSE UPDATE dbo.MaintenancePlans SET DueDate=@DueDate,DueKm=@DueKm,Note=LTRIM(RTRIM(@Note)),UserId=@UserId,UpdatedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId;
 END
 ELSE IF @Action=2
 BEGIN
   SELECT @followup=j.Id FROM dbo.JobCards j WITH(HOLDLOCK)
   WHERE j.Number=@FollowupNumber AND j.BranchId=@BranchId AND j.CustomerId=@customer AND j.VehicleId=@vehicle
      AND j.Id>@JobId AND j.Status=11 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=j.Id AND s.Module=1);
   IF @followup IS NULL THROW 52204,'Enter a later delivered general service job for the same customer and vehicle.',1;
   UPDATE dbo.MaintenancePlans SET CompletedJobId=@followup,UserId=@UserId,UpdatedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId;
 END
 ELSE
 BEGIN
   IF NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL THROW 52204,'Cancellation reason required.',1;
   UPDATE dbo.MaintenancePlans SET CancelledUtc=SYSUTCDATETIME(),CancellationReason=LTRIM(RTRIM(@Reason)),UserId=@UserId,UpdatedUtc=SYSUTCDATETIME() WHERE JobCardId=@JobId;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',CASE @Action WHEN 1 THEN N'Maintenance plan saved' WHEN 2 THEN N'Maintenance completed' ELSE N'Maintenance cancelled' END,
 CASE @Action WHEN 1 THEN CONCAT(CONVERT(nvarchar(10),@DueDate,23),N' / ',@DueKm,N' / ',@Note) WHEN 2 THEN @FollowupNumber ELSE @Reason END,SYSUTCDATETIME());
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve maintenance history.");
}
