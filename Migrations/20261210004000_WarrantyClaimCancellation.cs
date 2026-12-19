using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210004000_WarrantyClaimCancellation")]
public sealed class WarrantyClaimCancellation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DECLARE @statusColumn int=COLUMNPROPERTY(OBJECT_ID(N'dbo.JobWarrantyClaims'),N'Status','ColumnId');
DECLARE @rangeName sysname;
IF (SELECT COUNT(*) FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobWarrantyClaims') AND parent_column_id=@statusColumn)<>1
 THROW 52204,'Unexpected warranty status constraint. Review schema before upgrade.',1;
SELECT @rangeName=name FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobWarrantyClaims') AND parent_column_id=@statusColumn;
DECLARE @dropRangeSql nvarchar(max)=N'ALTER TABLE dbo.JobWarrantyClaims DROP CONSTRAINT '+QUOTENAME(@rangeName);
EXEC sys.sp_executesql @dropRangeSql;
ALTER TABLE dbo.JobWarrantyClaims DROP CONSTRAINT CK_JobWarrantyClaims_Status;
ALTER TABLE dbo.JobWarrantyClaims WITH CHECK ADD CONSTRAINT CK_JobWarrantyClaims_StatusRange CHECK(Status BETWEEN 1 AND 5);
ALTER TABLE dbo.JobWarrantyClaims WITH CHECK ADD CONSTRAINT CK_JobWarrantyClaims_Status CHECK(
  (Status=1 AND RepeatJobId IS NULL AND DecisionNote IS NULL AND DecidedUtc IS NULL AND DecidedBy IS NULL AND ClosedUtc IS NULL AND ClosedBy IS NULL AND ClosureNote IS NULL)
  OR (Status=3 AND RepeatJobId IS NULL AND DecisionNote IS NOT NULL AND DecidedUtc IS NOT NULL AND DecidedBy IS NOT NULL AND ClosedUtc IS NULL AND ClosedBy IS NULL AND ClosureNote IS NULL)
  OR (Status=2 AND RepeatJobId IS NOT NULL AND DecisionNote IS NOT NULL AND DecidedUtc IS NOT NULL AND DecidedBy IS NOT NULL AND ClosedUtc IS NULL AND ClosedBy IS NULL AND ClosureNote IS NULL)
  OR (Status=4 AND RepeatJobId IS NOT NULL AND DecisionNote IS NOT NULL AND DecidedUtc IS NOT NULL AND DecidedBy IS NOT NULL AND ClosedUtc IS NOT NULL AND ClosedBy IS NOT NULL AND ClosureNote IS NOT NULL)
  OR (Status=5 AND ClosedUtc IS NOT NULL AND ClosedBy IS NOT NULL AND ClosureNote IS NOT NULL AND
      ((RepeatJobId IS NULL AND DecisionNote IS NULL AND DecidedUtc IS NULL AND DecidedBy IS NULL)
       OR (RepeatJobId IS NOT NULL AND DecisionNote IS NOT NULL AND DecidedUtc IS NOT NULL AND DecidedBy IS NOT NULL))));
DROP INDEX UX_JobWarrantyClaims_NonRejected ON dbo.JobWarrantyClaims;
CREATE UNIQUE INDEX UX_JobWarrantyClaims_NonRejected ON dbo.JobWarrantyClaims(LineId) WHERE Status<>3 AND Status<>5;
""");
        foreach(var sql in new[]{"""
ALTER TRIGGER dbo.ProtectClaimedWarrantyReturn ON dbo.SalesReturnLines AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted r JOIN dbo.JobWarrantyClaims c ON c.LineId=r.LineId AND c.Status<>3 AND c.Status<>5)
 THROW 51910,'Resolve the warranty claim before refunding the covered service.',1;
END
""","""
ALTER PROCEDURE dbo.RecordWarrantyClaim
 @BranchId int,@UserId int,@LineId int,@Action int,@Note nvarchar(1000),@ClaimId int=NULL,@Version binary(8)=NULL,@RepeatJobId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action IS NULL OR @Action NOT BETWEEN 1 AND 5 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Enter warranty claim details.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND Sales=1 AND Warranty=1)
 THROW 52200,'Workshop warranty disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action=1 THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END))))
 THROW 52201,'Warranty claim access denied.',1;
 DECLARE @job int,@customer int,@vehicle int,@service int,@delivered datetime2,@days int,@now datetime2=SYSUTCDATETIME(),@state int,@repeat int;
 SELECT @job=j.Id,@customer=j.CustomerId,@vehicle=j.VehicleId,@service=l.ServiceId,@delivered=d.PostedUtc,@days=w.WarrantyDays
 FROM dbo.JobWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
 JOIN dbo.JobCards j ON j.Id=i.JobCardId JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
 WHERE w.LineId=@LineId AND i.BranchId=@BranchId AND j.BranchId=@BranchId AND j.Status=11;
 IF @job IS NULL THROW 52203,'Delivered warranty source unavailable.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesReturnLines WHERE LineId=@LineId) THROW 52203,'Returned service is not eligible.',1;
 IF @Action=1
 BEGIN
   IF @now<@delivered OR @now>=DATEADD(day,@days,@delivered) OR EXISTS(SELECT 1 FROM dbo.JobWarrantyClaims WHERE LineId=@LineId AND Status<>3 AND Status<>5)
   THROW 52203,'Coverage expired or a claim already exists.',1;
   INSERT dbo.JobWarrantyClaims(LineId,Status,Complaint,ReportedUtc,ReportedBy)
   VALUES(@LineId,1,LTRIM(RTRIM(@Note)),@now,@UserId);
   SET @ClaimId=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
   SELECT @state=Status,@repeat=RepeatJobId FROM dbo.JobWarrantyClaims WITH(UPDLOCK,HOLDLOCK)
     WHERE Id=@ClaimId AND LineId=@LineId AND RowVersion=@Version;
   IF @state IS NULL THROW 52202,'Claim changed. Reload.',1;
   IF @Action=2 AND @state=1
   BEGIN
     IF NOT EXISTS(SELECT 1 FROM dbo.JobCards j WHERE j.Id=@RepeatJobId AND j.Id<>@job AND j.BranchId=@BranchId
        AND j.CustomerId=@customer AND j.VehicleId=@vehicle AND j.Status IN(3,4,5)
        AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines e WHERE e.JobCardId=j.Id AND e.ServiceId=@service)
        AND NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices i WHERE i.JobCardId=j.Id))
       THROW 52204,'Select a new unbilled repeat job for the same vehicle and covered service.',1;
     UPDATE dbo.JobWarrantyClaims SET Status=2,RepeatJobId=@RepeatJobId,DecisionNote=LTRIM(RTRIM(@Note)),DecidedUtc=@now,DecidedBy=@UserId WHERE Id=@ClaimId;
   END
   ELSE IF @Action=3 AND @state=1
     UPDATE dbo.JobWarrantyClaims SET Status=3,DecisionNote=LTRIM(RTRIM(@Note)),DecidedUtc=@now,DecidedBy=@UserId WHERE Id=@ClaimId;
   ELSE IF @Action=5 AND @state IN(1,2)
   BEGIN
     -- A processed claim must not be silently cancelled. Cancel an unworked repeat job first.
     IF @state=2
     BEGIN
       IF NOT EXISTS(SELECT 1 FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@repeat AND BranchId=@BranchId AND Status=12)
          OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE JobCardId=@repeat)
          OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@repeat)
          OR EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE JobCardId=@repeat)
         THROW 52203,'Cancel the unworked repeat job first. Processed claims need a separate correction.',1;
     END;
     UPDATE dbo.JobWarrantyClaims SET Status=5,ClosureNote=LTRIM(RTRIM(@Note)),ClosedUtc=@now,ClosedBy=@UserId WHERE Id=@ClaimId;
   END
   ELSE IF @Action=4 AND @state=2
   BEGIN
     IF NOT EXISTS(SELECT 1 FROM dbo.JobCards j WHERE j.Id=@repeat AND j.BranchId=@BranchId AND j.Status=11)
       THROW 52203,'Complete and deliver the repeat job before closing the claim.',1;
     UPDATE dbo.JobWarrantyClaims SET Status=4,ClosureNote=LTRIM(RTRIM(@Note)),ClosedUtc=@now,ClosedBy=@UserId WHERE Id=@ClaimId;
   END
   ELSE THROW 52203,'Invalid claim transition.',1;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@ClaimId,N'WarrantyClaim',CASE @Action WHEN 1 THEN N'Warranty claim recorded' WHEN 2 THEN N'Warranty claim approved'
 WHEN 3 THEN N'Warranty claim rejected' WHEN 5 THEN N'Warranty claim cancelled' ELSE N'Warranty claim closed' END,CONVERT(nvarchar(20),@LineId),@now);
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve cancelled claim history.");
}
