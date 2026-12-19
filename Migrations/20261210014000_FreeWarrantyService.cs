using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210014000_FreeWarrantyService")]
public sealed class FreeWarrantyService : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.FreeWarrantyJobs(
 JobCardId int PRIMARY KEY REFERENCES dbo.JobCards(Id),
 ClaimId int NOT NULL UNIQUE REFERENCES dbo.JobWarrantyClaims(Id),
 ApprovedUtc datetime2 NOT NULL,
 DeliveredUtc datetime2 NULL,
 DeliveredBy int NULL REFERENCES dbo.Users(UserId),
 ReceivedBy nvarchar(150) NULL,
 DeliveryNote nvarchar(250) NULL,
 RequestToken uniqueidentifier NULL,
 CONSTRAINT CK_FreeWarrantyJobs_Delivery CHECK(
 (DeliveredUtc IS NULL AND DeliveredBy IS NULL AND ReceivedBy IS NULL AND DeliveryNote IS NULL AND RequestToken IS NULL)
 OR (DeliveredUtc IS NOT NULL AND DeliveredBy IS NOT NULL AND ReceivedBy IS NOT NULL AND DeliveryNote IS NOT NULL AND RequestToken IS NOT NULL))
);
CREATE UNIQUE INDEX UX_FreeWarrantyJobs_Token ON dbo.FreeWarrantyJobs(RequestToken) WHERE RequestToken IS NOT NULL;
""");
        foreach(var sql in new[]{"""
ALTER PROCEDURE dbo.RecordWarrantyClaim
 @BranchId int,@UserId int,@LineId int,@Action int,@Note nvarchar(1000),@ClaimId int=NULL,@Version binary(8)=NULL,@RepeatJobId int=NULL,@FreeService bit=0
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
     IF @FreeService=1
     BEGIN
       IF NOT EXISTS(SELECT 1 FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@RepeatJobId AND BranchId=@BranchId AND Status=3)
       OR (SELECT COUNT(*) FROM dbo.JobEstimateLines WHERE JobCardId=@RepeatJobId)<>1
       OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines e JOIN dbo.SalesLines l ON l.Id=@LineId WHERE e.JobCardId=@RepeatJobId AND e.ServiceId=@service
           AND e.ProductId IS NULL AND e.Quantity<=l.Quantity)
       OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@RepeatJobId)
       OR EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE JobCardId=@RepeatJobId)
         THROW 52204,'Free service requires a draft estimate containing only the covered service within the original quantity.',1;
       UPDATE dbo.JobEstimateLines SET Discount=CONVERT(decimal(18,3),ROUND(Quantity*(ServiceRate+LabourRate),3)),NetAmount=0,TaxAmount=0
       WHERE JobCardId=@RepeatJobId;
       UPDATE dbo.JobCards SET Status=Status WHERE Id=@RepeatJobId;
     END;
     UPDATE dbo.JobWarrantyClaims SET Status=2,RepeatJobId=@RepeatJobId,DecisionNote=LTRIM(RTRIM(@Note)),DecidedUtc=@now,DecidedBy=@UserId WHERE Id=@ClaimId;
     IF @FreeService=1
     BEGIN
       INSERT dbo.FreeWarrantyJobs(JobCardId,ClaimId,ApprovedUtc) VALUES(@RepeatJobId,@ClaimId,@now);
       INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
       VALUES(@UserId,@RepeatJobId,N'JobCard',N'No-charge warranty service approved',@Note,@now);
     END;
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

""","""
CREATE TRIGGER dbo.ProtectFreeWarrantyEstimate ON dbo.JobEstimateLines AFTER INSERT,UPDATE,DELETE
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM (SELECT JobCardId FROM inserted UNION SELECT JobCardId FROM deleted) a
 JOIN dbo.FreeWarrantyJobs f ON f.JobCardId=a.JobCardId)
 THROW 52204,'No-charge warranty estimate is locked to the covered service.',1;
END
""","""
CREATE TRIGGER dbo.ProtectFreeWarrantyInvoice ON dbo.SalesInvoices AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted i JOIN dbo.FreeWarrantyJobs f ON f.JobCardId=i.JobCardId)
 THROW 51701,'No-charge warranty service uses warranty handover, not a paid invoice.',1;
END
""","""
CREATE PROCEDURE dbo.DeliverFreeWarrantyJob
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Token uniqueidentifier,@ReceivedBy nvarchar(150),@Note nvarchar(250)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
 OR NULLIF(LTRIM(RTRIM(@ReceivedBy)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Enter valid physical handover details.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@claim int,@line int,@now datetime2=SYSUTCDATETIME();
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND JobCard=1 AND Warranty=1 AND Sales=1 AND Vehicle=1 AND Customer=1)
 THROW 52200,'Warranty delivery disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT req.Permission FROM (VALUES(N'JobCards.View'),(N'JobCards.Approve'),(N'Sales.View'),(N'Sales.Post')) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 52201,'Warranty handover access denied.',1;
 SELECT @claim=c.Id,@line=c.LineId FROM dbo.FreeWarrantyJobs f WITH(UPDLOCK,HOLDLOCK)
 JOIN dbo.JobWarrantyClaims c ON c.Id=f.ClaimId AND c.Status=2 AND c.RepeatJobId=f.JobCardId
 JOIN dbo.JobCards j WITH(UPDLOCK,HOLDLOCK) ON j.Id=f.JobCardId AND j.BranchId=@BranchId AND j.Status=10 AND j.RowVersion=@Version
 WHERE f.JobCardId=@JobId AND f.DeliveredUtc IS NULL;
 IF @claim IS NULL THROW 52202,'Warranty job changed or unavailable.',1;
 IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE JobCardId=@JobId)
 OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@JobId)
 OR EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions WHERE JobCardId=@JobId AND EndedUtc IS NULL)
 OR EXISTS(SELECT 1 FROM dbo.SalesReturnLines WHERE LineId=@line)
 OR (SELECT COUNT(*) FROM dbo.JobEstimateLines WHERE JobCardId=@JobId)<>1
 OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines e JOIN dbo.SalesLines l ON l.Id=@line WHERE e.JobCardId=@JobId AND e.ServiceId=l.ServiceId
    AND e.ProductId IS NULL AND e.Quantity<=l.Quantity AND e.NetAmount=0 AND e.TaxAmount=0)
 OR NOT EXISTS(SELECT 1 FROM (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=@JobId ORDER BY Id DESC) q
    WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1)
 THROW 52203,'Complete quality checks and close work; covered service only, no parts or invoice.',1;
 UPDATE dbo.FreeWarrantyJobs SET DeliveredUtc=@now,DeliveredBy=@UserId,ReceivedBy=LTRIM(RTRIM(@ReceivedBy)),DeliveryNote=LTRIM(RTRIM(@Note)),RequestToken=@Token WHERE JobCardId=@JobId;
 UPDATE dbo.JobCards SET Status=11 WHERE Id=@JobId;
 UPDATE dbo.JobWarrantyClaims SET Status=4,ClosureNote=CONCAT(N'No-charge service handover: ',@Note),ClosedUtc=@now,ClosedBy=@UserId WHERE Id=@claim;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'No-charge warranty service delivered',CONCAT(@ReceivedBy,N' / ',@Note),@now);
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@claim,N'WarrantyClaim',N'No-charge warranty claim closed',CONVERT(nvarchar(20),@JobId),@now);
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve no-charge warranty service history.");
}
