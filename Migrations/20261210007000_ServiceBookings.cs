using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210007000_ServiceBookings")]
public sealed class ServiceBookings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.ServiceBookings(
 Id int IDENTITY PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 VehicleId int NOT NULL REFERENCES dbo.Vehicles(Id),
 ServiceId int NOT NULL REFERENCES dbo.GarageServices(Id),
 ScheduledUtc datetime2 NOT NULL,
 Note nvarchar(1000) NOT NULL,
 RequestToken uniqueidentifier NOT NULL UNIQUE,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 CreatedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 JobCardId int NULL REFERENCES dbo.JobCards(Id),
 CancelledUtc datetime2 NULL,
 CancelledBy int NULL REFERENCES dbo.Users(UserId),
 CancellationReason nvarchar(250) NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_ServiceBookings_Cancel CHECK((CancelledUtc IS NULL AND CancelledBy IS NULL AND CancellationReason IS NULL)
 OR (CancelledUtc IS NOT NULL AND CancelledBy IS NOT NULL AND CancellationReason IS NOT NULL AND JobCardId IS NULL))
);
CREATE UNIQUE INDEX UX_ServiceBookings_Job ON dbo.ServiceBookings(JobCardId) WHERE JobCardId IS NOT NULL;
CREATE UNIQUE INDEX UX_ServiceBookings_OpenSlot ON dbo.ServiceBookings(BranchId,VehicleId,ScheduledUtc) WHERE JobCardId IS NULL AND CancelledUtc IS NULL;
CREATE INDEX IX_ServiceBookings_BranchDate ON dbo.ServiceBookings(BranchId,ScheduledUtc,Id);
""");
        foreach(var sql in new[]{"""
CREATE PROCEDURE dbo.RecordServiceBooking
 @BranchId int,@UserId int,@Action int,@Id int=0,@Version binary(8)=NULL,
 @CustomerId int=NULL,@VehicleId int=NULL,@ServiceId int=NULL,@ScheduledUtc datetime2=NULL,
 @Note nvarchar(1000)=NULL,@Token uniqueidentifier=NULL,@Reason nvarchar(250)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @Action IS NULL OR @Action NOT IN(1,2,3) THROW 52204,'Invalid booking action.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1 AND (GeneralService=1 OR WashDetailing=1))
 THROW 52200,'Booking disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE @Action WHEN 1 THEN N'JobCards.Add' WHEN 2 THEN N'JobCards.Edit' ELSE N'JobCards.Approve' END))))
 THROW 52201,'Booking access denied.',1;
 IF @Action<>1
 BEGIN
   SELECT @CustomerId=CustomerId,@VehicleId=VehicleId,@ServiceId=ServiceId
   FROM dbo.ServiceBookings WITH(UPDLOCK,HOLDLOCK) WHERE Id=@Id AND BranchId=@BranchId AND RowVersion=@Version AND JobCardId IS NULL AND CancelledUtc IS NULL;
   IF @@ROWCOUNT<>1 THROW 52202,'Booking changed. Reload.',1;
 END;
 IF NOT EXISTS(SELECT 1 FROM dbo.GarageServices s CROSS JOIN dbo.ModuleSettings m WHERE s.Id=@ServiceId AND m.Id=1
 AND ((s.Module=1 AND m.GeneralService=1) OR(s.Module=9 AND m.WashDetailing=1)) AND (@Action=3 OR s.Active=1))
 THROW 52204,'Select an enabled booking service.',1;
 IF @Action IN(1,2) AND (@ScheduledUtc IS NULL OR @ScheduledUtc<DATEADD(minute,-1,SYSUTCDATETIME()) OR @ScheduledUtc>DATEADD(year,2,SYSUTCDATETIME()) OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL)
 THROW 52204,'Enter a future appointment and request details.',1;
 IF @Action=1
 BEGIN
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR NOT EXISTS(SELECT 1 FROM dbo.Vehicles v JOIN dbo.Customers c ON c.Id=v.CustomerId AND c.Active=1 WHERE v.Id=@VehicleId AND v.CustomerId=@CustomerId AND v.Active=1)
   THROW 52204,'Check customer and vehicle.',1;
   INSERT dbo.ServiceBookings(BranchId,CustomerId,VehicleId,ServiceId,ScheduledUtc,Note,RequestToken,UserId)
   VALUES(@BranchId,@CustomerId,@VehicleId,@ServiceId,@ScheduledUtc,LTRIM(RTRIM(@Note)),@Token,@UserId);
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE IF @Action=2 UPDATE dbo.ServiceBookings SET ScheduledUtc=@ScheduledUtc,Note=LTRIM(RTRIM(@Note)) WHERE Id=@Id;
 ELSE
 BEGIN
   IF NULLIF(LTRIM(RTRIM(@Reason)),N'') IS NULL THROW 52204,'Cancellation reason required.',1;
   UPDATE dbo.ServiceBookings SET CancelledUtc=SYSUTCDATETIME(),CancelledBy=@UserId,CancellationReason=LTRIM(RTRIM(@Reason)) WHERE Id=@Id;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'ServiceBooking',CASE @Action WHEN 1 THEN N'Booking created' WHEN 2 THEN N'Booking rescheduled' ELSE N'Booking cancelled' END,
 CASE WHEN @Action=3 THEN @Reason ELSE CONVERT(nvarchar(30),@ScheduledUtc,126) END,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
ALTER PROCEDURE dbo.SaveJobCard
 @BranchId int,@UserId int,@Token uniqueidentifier,@CustomerId int,@VehicleId int,@Km int,@FuelLevel int,@Complaint nvarchar(1000),@BookingId int=NULL,@BookingVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1)
 THROW 52100,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Add'))))
 THROW 52101,'Job card access denied.',1;
 IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR @Km IS NULL OR @Km<0 OR @FuelLevel IS NULL OR @FuelLevel NOT BETWEEN 0 AND 4 OR NULLIF(LTRIM(RTRIM(@Complaint)),N'') IS NULL
 THROW 52102,'Invalid job card.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Customers c ON c.Id=v.CustomerId AND c.Active=1 WHERE v.Id=@VehicleId AND v.CustomerId=@CustomerId AND v.Active=1 AND @Km>=v.CurrentKm)
 THROW 52103,'Check customer, vehicle and KM reading.',1;
 IF @BookingId IS NOT NULL AND NOT EXISTS(
   SELECT 1 FROM dbo.ServiceBookings b WITH(UPDLOCK,HOLDLOCK) JOIN dbo.GarageServices s ON s.Id=b.ServiceId
   CROSS JOIN dbo.ModuleSettings m WHERE b.Id=@BookingId AND b.BranchId=@BranchId AND b.CustomerId=@CustomerId
   AND b.VehicleId=@VehicleId AND b.RowVersion=@BookingVersion AND b.JobCardId IS NULL AND b.CancelledUtc IS NULL
   AND s.Active=1 AND m.Id=1 AND ((s.Module=1 AND m.GeneralService=1) OR(s.Module=9 AND m.WashDetailing=1)))
 THROW 52106,'Booking changed, converted, cancelled or disabled.',1;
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
 IF @BookingId IS NOT NULL
 BEGIN
   UPDATE dbo.ServiceBookings SET JobCardId=@newJob WHERE Id=@BookingId;
   INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
   VALUES(@UserId,@BookingId,N'ServiceBooking',N'Booking converted',CONVERT(nvarchar(20),@newJob),SYSUTCDATETIME());
 END;
 UPDATE dbo.Vehicles SET CurrentKm=@Km WHERE Id=@VehicleId;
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
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve booking and job history.");
}
