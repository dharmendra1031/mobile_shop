using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class JobCardIntake : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.JobCards(
 Id int IDENTITY CONSTRAINT PK_JobCards PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL,
 CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 VehicleId int NOT NULL REFERENCES dbo.Vehicles(Id),
 Km int NOT NULL CONSTRAINT CK_JobCards_Km CHECK(Km>=0),
 FuelLevel int NOT NULL CONSTRAINT CK_JobCards_Fuel CHECK(FuelLevel BETWEEN 0 AND 4),
 Complaint nvarchar(1000) NOT NULL,
 Inspection nvarchar(2000) NULL,
 Status int NOT NULL CONSTRAINT CK_JobCards_Status CHECK(Status IN(1,2)),
 CreatedUtc datetime2 NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 RequestToken uniqueidentifier NOT NULL,
 RowVersion rowversion NOT NULL
);
CREATE UNIQUE INDEX UX_JobCards_Number ON dbo.JobCards(BranchId,Number);
CREATE UNIQUE INDEX UX_JobCards_Token ON dbo.JobCards(RequestToken);
CREATE INDEX IX_JobCards_BranchId ON dbo.JobCards(BranchId,Id DESC);
CREATE INDEX IX_JobCards_VehicleId ON dbo.JobCards(VehicleId,Id DESC);
EXEC(N'CREATE PROCEDURE dbo.SaveJobCard
 @BranchId int,@UserId int,@Token uniqueidentifier,@CustomerId int,@VehicleId int,@Km int,@FuelLevel int,@Complaint nvarchar(1000)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1)
 THROW 52100,''Job cards disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N''ADMIN'' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''garage.permission'' AND p.ClaimValue=N''JobCards.View'')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''garage.permission'' AND p.ClaimValue=N''JobCards.Add''))))
 THROW 52101,''Job card access denied.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000'' OR @Km IS NULL OR @Km<0 OR @FuelLevel IS NULL OR @FuelLevel NOT BETWEEN 0 AND 4 OR NULLIF(LTRIM(RTRIM(@Complaint)),N'''') IS NULL
 THROW 52102,''Invalid job card.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Vehicles v WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Customers c ON c.Id=v.CustomerId AND c.Active=1 WHERE v.Id=@VehicleId AND v.CustomerId=@CustomerId AND v.Active=1 AND @Km>=v.CurrentKm)
 THROW 52103,''Check customer, vehicle and KM reading.'',1;
 IF EXISTS(SELECT 1 FROM dbo.JobCards WHERE RequestToken=@Token) THROW 52104,''Job card already saved.'',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND Kind=9;
 IF @next IS NULL OR @next>=999999999 THROW 52105,''Configure job card numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=9;
 INSERT dbo.JobCards(BranchId,Number,CustomerId,VehicleId,Km,FuelLevel,Complaint,Status,CreatedUtc,UserId,RequestToken)
 VALUES(@BranchId,@number,@CustomerId,@VehicleId,@Km,@FuelLevel,LTRIM(RTRIM(@Complaint)),1,SYSUTCDATETIME(),@UserId,@Token);
 UPDATE dbo.Vehicles SET CurrentKm=@Km WHERE Id=@VehicleId;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Restore a verified backup instead of dropping job card history.");
}
