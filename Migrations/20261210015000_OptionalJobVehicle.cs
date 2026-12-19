using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210015000_OptionalJobVehicle")]
public sealed class OptionalJobVehicle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DROP INDEX IX_JobCards_VehicleId ON dbo.JobCards;
ALTER TABLE dbo.JobCards ALTER COLUMN VehicleId int NULL;
ALTER TABLE dbo.JobCards ALTER COLUMN Km int NULL;
ALTER TABLE dbo.JobCards ALTER COLUMN FuelLevel int NULL;
ALTER TABLE dbo.JobCards WITH CHECK ADD CONSTRAINT CK_JobCards_VehicleFields CHECK(
 (VehicleId IS NULL AND Km IS NULL AND FuelLevel IS NULL) OR (VehicleId IS NOT NULL AND Km IS NOT NULL AND FuelLevel IS NOT NULL));
CREATE INDEX IX_JobCards_VehicleId ON dbo.JobCards(VehicleId,Id DESC);
""");
        var intake="""
ALTER PROCEDURE dbo.SaveJobCard
 @BranchId int,@UserId int,@Token uniqueidentifier,@CustomerId int,@VehicleId int,@Km int,@FuelLevel int,@Complaint nvarchar(1000),@BookingId int=NULL,@BookingVersion binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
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
 IF @vehicleEnabled=1 UPDATE dbo.Vehicles SET CurrentKm=@Km WHERE Id=@VehicleId;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END

""";
        migrationBuilder.Sql("EXEC(N'"+intake.Replace("'","''")+"');");
        migrationBuilder.Sql("""
-- Alter only the reviewed current core procedures; fail atomically if an expected definition differs.
DECLARE @procedures TABLE(Name sysname PRIMARY KEY);
INSERT @procedures VALUES(N'UpdateJobEstimate'),(N'AddJobPackage'),(N'RecordJobQuality'),(N'UpdateMobileDispatch'),
 (N'RecordJobDiagnostic'),(N'RecordJobServiceCheck'),(N'RecordTechnicianWork'),(N'PostJobPartMovement'),
 (N'PostSalesInvoice'),(N'PostSalesDelivery'),(N'RecordWarrantyClaim'),(N'DeliverFreeWarrantyJob');
DECLARE @name sysname,@definition nvarchar(max),@old nvarchar(max);
WHILE EXISTS(SELECT 1 FROM @procedures)
BEGIN
 SELECT TOP(1) @name=Name FROM @procedures ORDER BY Name;
 SET @definition=OBJECT_DEFINITION(OBJECT_ID(N'dbo.'+@name,N'P'));
 IF @definition IS NULL OR (LEN(@definition)-LEN(REPLACE(@definition,N' AND Vehicle=1',N'')))<>LEN(N' AND Vehicle=1')
 THROW 52204,'Unexpected vehicle dependency in reviewed procedure. Stop upgrade.',1;
 SET @definition=REPLACE(@definition,N' AND Vehicle=1',N'');
 SET @definition=REPLACE(@definition,N'CREATE PROCEDURE dbo.'+@name,N'ALTER PROCEDURE dbo.'+@name);
 IF CHARINDEX(N'ALTER PROCEDURE dbo.'+@name,@definition)=0 THROW 52204,'Unexpected procedure header.',1;
 IF @name=N'UpdateJobEstimate' OR @name=N'AddJobPackage'
 BEGIN
   SET @old=CASE WHEN @name=N'UpdateJobEstimate' THEN N'@inspect=VehicleInspection' ELSE N'@inspection=VehicleInspection' END;
   IF CHARINDEX(@old,@definition)=0 THROW 52204,'Unexpected inspection switch.',1;
   SET @definition=REPLACE(@definition,@old,CASE WHEN @name=N'UpdateJobEstimate' THEN N'@inspect=CASE WHEN Vehicle=1 THEN VehicleInspection ELSE 0 END' ELSE N'@inspection=CASE WHEN Vehicle=1 THEN VehicleInspection ELSE 0 END' END);
   SET @old=N'IF @status IS NULL THROW 52202,''Job changed. Reload.'',1;';
   IF CHARINDEX(@old,@definition)=0 THROW 52204,'Unexpected job status guard.',1;
   SET @definition=REPLACE(@definition,@old,@old+NCHAR(10)+N' IF NOT EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@JobId AND VehicleId IS NOT NULL) SET '+CASE WHEN @name=N'UpdateJobEstimate' THEN N'@inspect' ELSE N'@inspection' END+N'=0;');
 END;
 IF @name=N'RecordWarrantyClaim'
 BEGIN
   SET @old=N'j.VehicleId=@vehicle';
   IF CHARINDEX(@old,@definition)=0 THROW 52204,'Unexpected repeat-job vehicle guard.',1;
   SET @definition=REPLACE(@definition,@old,N'(j.VehicleId=@vehicle OR (j.VehicleId IS NULL AND @vehicle IS NULL))');
 END;
 EXEC sys.sp_executesql @definition;
 DELETE @procedures WHERE Name=@name;
END;
-- Vehicle inspection remains vehicle-dependent; a vehicle-free historical job must never gain fake readings.
SET @definition=OBJECT_DEFINITION(OBJECT_ID(N'dbo.SaveJobInspection',N'P'));
SET @old=N'AND RowVersion=@Version AND Status IN(1,2)';
IF @definition IS NULL OR CHARINDEX(@old,@definition)=0 THROW 52204,'Unexpected inspection definition.',1;
SET @definition=REPLACE(@definition,N'CREATE PROCEDURE dbo.SaveJobInspection',N'ALTER PROCEDURE dbo.SaveJobInspection');
SET @definition=REPLACE(@definition,@old,@old+N' AND VehicleId IS NOT NULL');
EXEC sys.sp_executesql @definition;
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve jobs created without vehicle records.");
}
