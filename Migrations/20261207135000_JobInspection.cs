using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class JobInspection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
CREATE TABLE dbo.JobInspections(
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Item int NOT NULL CHECK(Item BETWEEN 1 AND 13),
 Result int NOT NULL CHECK(Result BETWEEN 1 AND 3),
 Note nvarchar(250) NULL,
 CONSTRAINT PK_JobInspections PRIMARY KEY(JobCardId,Item)
);
CREATE TABLE dbo.JobPhotos(
 Id int IDENTITY CONSTRAINT PK_JobPhotos PRIMARY KEY,
 JobCardId int NOT NULL REFERENCES dbo.JobCards(Id),
 Stage int NOT NULL CHECK(Stage IN(1,2)),
 Content varbinary(max) NOT NULL CHECK(DATALENGTH(Content) BETWEEN 45 AND 2097152),
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 CreatedUtc datetime2 NOT NULL
);
CREATE INDEX IX_JobPhotos_Job ON dbo.JobPhotos(JobCardId,Stage,Id);
EXEC(N'CREATE PROCEDURE dbo.SaveJobInspection
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Findings nvarchar(2000),@Items nvarchar(max)
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND VehicleInspection=1)
 THROW 52300,''Inspection disabled.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N''ADMIN'' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''garage.permission'' AND p.ClaimValue=N''JobCards.View'')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N''garage.permission'' AND p.ClaimValue=N''JobCards.Edit''))))
 THROW 52301,''Inspection access denied.'',1;
 IF NULLIF(LTRIM(RTRIM(@Findings)),N'''') IS NULL OR ISJSON(@Items)<>1 OR @Items IS NULL THROW 52302,''Invalid inspection.'',1;
 DECLARE @rows TABLE(Item int,Result int,Note nvarchar(max));
 INSERT @rows SELECT Item,Result,Note FROM OPENJSON(@Items) WITH(Item int,Result int,Note nvarchar(max));
 IF (SELECT COUNT(*) FROM @rows)<>13 OR (SELECT COUNT(DISTINCT Item) FROM @rows)<>13
 OR EXISTS(SELECT 1 FROM @rows WHERE Item IS NULL OR Item NOT BETWEEN 1 AND 13 OR Result IS NULL OR Result NOT BETWEEN 1 AND 3 OR DATALENGTH(Note)>500)
 THROW 52302,''Complete the thirteen inspection items.'',1;
 UPDATE dbo.JobCards SET Inspection=LTRIM(RTRIM(@Findings)),Status=2 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version AND Status IN(1,2);
 IF @@ROWCOUNT<>1 THROW 52303,''Job changed or inspection locked.'',1;
 DELETE dbo.JobInspections WHERE JobCardId=@JobId;
 INSERT dbo.JobInspections(JobCardId,Item,Result,Note) SELECT @JobId,Item,Result,NULLIF(LTRIM(RTRIM(Note)),N'''') FROM @rows;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N''JobCard'',N''Inspection saved'',@Findings,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END');
""");
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Restore a verified backup instead of dropping inspection history.");
}
