using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210021000_SupplementalWorkshopJobs")]
public sealed class SupplementalWorkshopJobs:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
CREATE TABLE dbo.JobSupplementLinks(
 JobCardId int PRIMARY KEY REFERENCES dbo.JobCards(Id),
 OriginalInvoiceId int NOT NULL REFERENCES dbo.SalesInvoices(Id),
 ReturnId int NULL,
 ReturnLineId int NULL,
 Reason nvarchar(250) NOT NULL CHECK(LEN(LTRIM(RTRIM(Reason)))>0),
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 CreatedUtc datetime2 NOT NULL,
 CONSTRAINT FK_JobSupplementLinks_Return FOREIGN KEY(ReturnId,ReturnLineId) REFERENCES dbo.SalesReturnLines(ReturnId,LineId),
 CONSTRAINT CK_JobSupplementLinks_Source CHECK((ReturnId IS NULL AND ReturnLineId IS NULL) OR (ReturnId IS NOT NULL AND ReturnLineId IS NOT NULL))
);
CREATE INDEX IX_JobSupplementLinks_Original ON dbo.JobSupplementLinks(OriginalInvoiceId,JobCardId);
CREATE INDEX IX_JobSupplementLinks_Return ON dbo.JobSupplementLinks(ReturnId,ReturnLineId) WHERE ReturnId IS NOT NULL;
""");
  foreach(var sql in new[]{"""
ALTER PROCEDURE dbo.SaveJobCard
 @BranchId int,@UserId int,@Token uniqueidentifier,@CustomerId int,@VehicleId int,@Km int,@FuelLevel int,@Complaint nvarchar(1000),@BookingId int=NULL,@BookingVersion binary(8)=NULL,@OriginalJobId int=NULL,@ReturnId int=NULL,@ReturnLineId int=NULL,@SupplementReason nvarchar(250)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @sourceInvoice int,@salesLock int;
 IF @OriginalJobId IS NOT NULL
 BEGIN
   EXEC @salesLock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
   IF @salesLock<0 THROW 52107,'Supplemental job source busy.',1;
 END;
 DECLARE @vehicleEnabled bit;
 SELECT @vehicleEnabled=Vehicle FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1;
 IF @vehicleEnabled IS NULL THROW 52100,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Add'))))
 THROW 52101,'Job card access denied.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR (@vehicleEnabled=1 AND (@VehicleId IS NULL OR @Km IS NULL OR @Km<0 OR @FuelLevel IS NULL OR @FuelLevel NOT BETWEEN 0 AND 4))
 OR (@vehicleEnabled=0 AND (@VehicleId IS NOT NULL OR @Km IS NOT NULL OR @FuelLevel IS NOT NULL OR @BookingId IS NOT NULL)) OR NULLIF(LTRIM(RTRIM(@Complaint)),N'') IS NULL
 THROW 52102,'Invalid job card.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Customers WITH(HOLDLOCK) WHERE Id=@CustomerId AND Active=1)
 OR (@vehicleEnabled=1 AND NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(UPDLOCK,HOLDLOCK) WHERE v.Id=@VehicleId AND v.CustomerId=@CustomerId AND v.Active=1 AND @Km>=v.CurrentKm))
 THROW 52103,'Check active customer and applicable vehicle/KM.',1;
 IF @BookingId IS NOT NULL AND NOT EXISTS(
   SELECT 1 FROM dbo.ServiceBookings b WITH(UPDLOCK,HOLDLOCK) JOIN dbo.GarageServices s ON s.Id=b.ServiceId
   CROSS JOIN dbo.ModuleSettings m WHERE b.Id=@BookingId AND b.BranchId=@BranchId AND b.CustomerId=@CustomerId
   AND b.VehicleId=@VehicleId AND b.RowVersion=@BookingVersion AND b.JobCardId IS NULL AND b.CancelledUtc IS NULL
   AND s.Active=1 AND m.Id=1 AND ((s.Module=1 AND m.GeneralService=1) OR(s.Module=9 AND m.WashDetailing=1)))
 THROW 52106,'Booking changed, converted, cancelled or disabled.',1;
 IF (@OriginalJobId IS NULL AND (@ReturnId IS NOT NULL OR @ReturnLineId IS NOT NULL OR @SupplementReason IS NOT NULL))
 OR (@OriginalJobId IS NOT NULL AND (@BookingId IS NOT NULL OR @BookingVersion IS NOT NULL OR NULLIF(LTRIM(RTRIM(@SupplementReason)),N'') IS NULL
 OR (@ReturnId IS NULL AND @ReturnLineId IS NOT NULL) OR (@ReturnId IS NOT NULL AND @ReturnLineId IS NULL)))
 THROW 52107,'Invalid supplemental job source.',1;
 IF @OriginalJobId IS NOT NULL
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1)
    OR NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND r.NormalizedName<>N'TECHNICIAN'
    AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.View')
      AND (@ReturnId IS NULL OR EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'Sales.Reverse')))))
    THROW 52101,'Supplemental job permission denied.',1;
   SELECT @sourceInvoice=i.Id FROM dbo.JobCards j WITH(UPDLOCK,HOLDLOCK)
    JOIN dbo.SalesInvoices i ON i.JobCardId=j.Id AND i.BranchId=j.BranchId AND i.CustomerId=j.CustomerId
    JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
    WHERE j.Id=@OriginalJobId AND j.BranchId=@BranchId AND j.Status=11 AND j.CustomerId=@CustomerId
    AND (@vehicleEnabled=0 OR j.VehicleId=@VehicleId);
   IF @sourceInvoice IS NULL THROW 52107,'Original delivered job, customer or vehicle changed.',1;
   IF @ReturnId IS NOT NULL
   BEGIN
     IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND SpareParts=1 AND Inventory=1)
      OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns rr ON rr.Id=l.ReturnId AND rr.InvoiceId=l.InvoiceId
      WHERE rr.Id=@ReturnId AND rr.InvoiceId=@sourceInvoice AND rr.BranchId=@BranchId AND l.LineId=@ReturnLineId AND l.ProductId IS NOT NULL)
      OR EXISTS(SELECT 1 FROM dbo.JobSupplementLinks x JOIN dbo.JobCards j ON j.Id=x.JobCardId
        WHERE x.ReturnId=@ReturnId AND x.ReturnLineId=@ReturnLineId AND j.Status<>12)
      THROW 52107,'Replacement requires an eligible credited part and no existing non-cancelled replacement job.',1;
   END;
 END;
 IF EXISTS(SELECT 1 FROM dbo.JobCards WHERE RequestToken=@Token) THROW 52104,'Job card already saved.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND Kind=9;
 IF @next IS NULL OR @next>=999999999 THROW 52105,'Configure job card numbering.',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=9;
 INSERT dbo.JobCards(BranchId,Number,CustomerId,VehicleId,Km,FuelLevel,Complaint,Status,CreatedUtc,UserId,RequestToken)
 VALUES(@BranchId,@number,@CustomerId,@VehicleId,@Km,@FuelLevel,LTRIM(RTRIM(@Complaint)),1,SYSUTCDATETIME(),@UserId,@Token);
 DECLARE @newJob int=CONVERT(int,SCOPE_IDENTITY());
 IF @sourceInvoice IS NOT NULL
 BEGIN
   INSERT dbo.JobSupplementLinks(JobCardId,OriginalInvoiceId,ReturnId,ReturnLineId,Reason,UserId,CreatedUtc)
   VALUES(@newJob,@sourceInvoice,@ReturnId,@ReturnLineId,LTRIM(RTRIM(@SupplementReason)),@UserId,SYSUTCDATETIME());
   INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
   VALUES(@UserId,@newJob,N'JobCard',N'Supplemental job created',
    (SELECT @OriginalJobId OriginalJobId,@sourceInvoice OriginalInvoiceId,@ReturnId ReturnId,@ReturnLineId LineId,@SupplementReason Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 END;
 IF @BookingId IS NOT NULL
 BEGIN
   UPDATE dbo.ServiceBookings SET JobCardId=@newJob WHERE Id=@BookingId;
   INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
   VALUES(@UserId,@BookingId,N'ServiceBooking',N'Booking converted',CONVERT(nvarchar(20),@newJob),SYSUTCDATETIME());
 END;
 IF @vehicleEnabled=1 UPDATE dbo.Vehicles SET CurrentKm=@Km WHERE Id=@VehicleId;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END

""","""
CREATE OR ALTER TRIGGER dbo.ProtectSupplementSourceDelivery ON dbo.SalesDeliveries AFTER UPDATE
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted i JOIN deleted d ON d.Id=i.Id
 JOIN dbo.JobSupplementLinks x ON x.OriginalInvoiceId=i.InvoiceId JOIN dbo.JobCards j ON j.Id=x.JobCardId
 WHERE d.ReversedUtc IS NULL AND i.ReversedUtc IS NOT NULL AND j.Status<>12)
 THROW 52824,'Cancel unworked supplementary jobs before reversing their source delivery.',1;
END
"""})migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve supplemental job links and original document history.");
}
