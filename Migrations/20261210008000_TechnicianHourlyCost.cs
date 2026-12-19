using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210008000_TechnicianHourlyCost")]
public sealed class TechnicianHourlyCost : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.Technicians ADD HourlyCost decimal(18,3) NULL CONSTRAINT CK_Technicians_HourlyCost CHECK(HourlyCost>=0 AND HourlyCost<=999999.999);
ALTER TABLE dbo.TechnicianWorkSessions ADD HourlyCost decimal(18,3) NULL CONSTRAINT CK_TechnicianWorkSessions_HourlyCost CHECK(HourlyCost>=0 AND HourlyCost<=999999.999);
""");
        var sql="""
ALTER PROCEDURE dbo.RecordTechnicianWork
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Start bit,@Note nvarchar(250)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Start IS NULL THROW 52204,'Invalid work time request.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND TechnicianAssignment=1)
 THROW 52200,'Technician assignment disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN r.NormalizedName=N'TECHNICIAN' THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END))))
 THROW 52201,'Work time supervisor access denied.',1;
 DECLARE @status int,@tech int,@now datetime2=SYSUTCDATETIME();
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND r.NormalizedName=N'TECHNICIAN')
    AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(HOLDLOCK) WHERE Id=@tech AND UserId=@UserId AND Active=1)
   THROW 52201,'Technician can only record time on assigned jobs.',1;
 IF @status<>6 THROW 52203,'Work time is available only during service.',1;
 IF @Start=1
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(UPDLOCK,HOLDLOCK) WHERE Id=@tech AND Active=1) THROW 52204,'Assign an active technician first.',1;
   IF EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE TechnicianId=@tech AND EndedUtc IS NULL)
       OR EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE JobCardId=@JobId AND EndedUtc IS NULL)
     THROW 52204,'A work session is already running.',1;
   INSERT dbo.TechnicianWorkSessions(JobCardId,TechnicianId,StartedUtc,StartedBy,HourlyCost)
   SELECT @JobId,@tech,@now,@UserId,HourlyCost FROM dbo.Technicians WHERE Id=@tech;
 END
 ELSE
 BEGIN
   IF NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52204,'Enter pause reason.',1;
   UPDATE dbo.TechnicianWorkSessions SET EndedUtc=CASE WHEN @now<StartedUtc THEN StartedUtc ELSE @now END,EndedBy=@UserId,EndReason=LTRIM(RTRIM(@Note))
    WHERE JobCardId=@JobId AND EndedUtc IS NULL;
   IF @@ROWCOUNT<>1 THROW 52204,'No running work session.',1;
 END;
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',CASE WHEN @Start=1 THEN N'Technician work started' ELSE N'Technician work paused' END,@Note,@now);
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve recorded technician costs.");
}
