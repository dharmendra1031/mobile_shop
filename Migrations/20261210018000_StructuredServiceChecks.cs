using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210018000_StructuredServiceChecks")]
public sealed class StructuredServiceChecks:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
IF COL_LENGTH(N'dbo.JobCards',N'RequireStructuredChecks') IS NULL
 ALTER TABLE dbo.JobCards ADD RequireStructuredChecks bit NOT NULL CONSTRAINT DF_JobCards_LegacyStructuredChecks DEFAULT(0);

""");
  migrationBuilder.Sql("""
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.JobCards',N'U') AND name=N'RequireStructuredChecks' AND system_type_id=104 AND is_nullable=0 AND is_computed=0)
 THROW 52204,'Incompatible JobCards.RequireStructuredChecks column.',1;
IF EXISTS(SELECT 1 FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobCards',N'U') AND name=N'DF_JobCards_LegacyStructuredChecks' AND parent_column_id=COLUMNPROPERTY(parent_object_id,N'RequireStructuredChecks','ColumnId'))
 ALTER TABLE dbo.JobCards DROP CONSTRAINT DF_JobCards_LegacyStructuredChecks;
IF NOT EXISTS(SELECT 1 FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobCards',N'U') AND parent_column_id=COLUMNPROPERTY(parent_object_id,N'RequireStructuredChecks','ColumnId'))
 ALTER TABLE dbo.JobCards ADD CONSTRAINT DF_JobCards_RequireStructuredChecks DEFAULT(1) FOR RequireStructuredChecks;
IF NOT EXISTS(SELECT 1 FROM sys.default_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobCards',N'U') AND parent_column_id=COLUMNPROPERTY(parent_object_id,N'RequireStructuredChecks','ColumnId') AND REPLACE(REPLACE(REPLACE(definition,N'(',N''),N')',N''),N' ',N'')=N'1')
 THROW 52204,'Incompatible JobCards.RequireStructuredChecks default.',1;

""");
  migrationBuilder.Sql("""
IF COL_LENGTH(N'dbo.JobServiceChecks',N'EstimateLineId') IS NULL
 ALTER TABLE dbo.JobServiceChecks ADD EstimateLineId int NULL;
IF COL_LENGTH(N'dbo.JobServiceChecks',N'Component') IS NULL
 ALTER TABLE dbo.JobServiceChecks ADD Component nvarchar(40) NULL;
IF COL_LENGTH(N'dbo.JobServiceChecks',N'ReadingsJson') IS NULL
 ALTER TABLE dbo.JobServiceChecks ADD ReadingsJson nvarchar(2000) NULL;

""");
  migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM (VALUES(N'EstimateLineId',56,4),(N'Component',231,80),(N'ReadingsJson',231,4000)) e(Name,TypeId,MaxLength)
 WHERE NOT EXISTS(SELECT 1 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'dbo.JobServiceChecks',N'U') AND c.name=e.Name AND c.system_type_id=e.TypeId AND c.max_length=e.MaxLength AND c.is_nullable=1 AND c.is_computed=0))
 THROW 52204,'Incompatible JobServiceChecks structured columns.',1;
IF NOT EXISTS(SELECT 1 FROM sys.foreign_keys f JOIN sys.foreign_key_columns c ON c.constraint_object_id=f.object_id
 WHERE f.parent_object_id=OBJECT_ID(N'dbo.JobServiceChecks',N'U') AND f.referenced_object_id=OBJECT_ID(N'dbo.JobEstimateLines',N'U')
 AND c.parent_column_id=COLUMNPROPERTY(f.parent_object_id,N'EstimateLineId','ColumnId') AND c.referenced_column_id=COLUMNPROPERTY(f.referenced_object_id,N'Id','ColumnId')
 AND f.is_disabled=0 AND f.is_not_trusted=0 AND f.delete_referential_action=0 AND f.update_referential_action=0
 AND (SELECT COUNT(*) FROM sys.foreign_key_columns x WHERE x.constraint_object_id=f.object_id)=1)
 ALTER TABLE dbo.JobServiceChecks WITH CHECK ADD CONSTRAINT FK_JobServiceChecks_EstimateLine FOREIGN KEY(EstimateLineId) REFERENCES dbo.JobEstimateLines(Id);
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobServiceChecks',N'U') AND name=N'CK_JobServiceChecks_Structured')
 ALTER TABLE dbo.JobServiceChecks WITH CHECK ADD CONSTRAINT CK_JobServiceChecks_Structured CHECK(
 (EstimateLineId IS NULL AND Component IS NULL AND ReadingsJson IS NULL) OR
 (EstimateLineId IS NOT NULL AND Component IS NOT NULL AND ReadingsJson IS NOT NULL AND ISJSON(ReadingsJson)=1));
IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.JobServiceChecks',N'U') AND name=N'CK_JobServiceChecks_Structured' AND (is_disabled=1 OR is_not_trusted=1))
 THROW 52204,'Existing structured service check constraint is not trusted.',1;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.JobServiceChecks',N'U') AND name=N'IX_JobServiceChecks_LineComponent')
 CREATE INDEX IX_JobServiceChecks_LineComponent ON dbo.JobServiceChecks(EstimateLineId,Component,Stage,Id DESC) WHERE EstimateLineId IS NOT NULL;
""");
  var sql="""
ALTER PROCEDURE dbo.RecordJobServiceCheck
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Module int,@Stage int,
 @Findings nvarchar(1000),@Measurements nvarchar(1000),@Passed bit,@EstimateLineId int=NULL,@Component nvarchar(40)=NULL,@ReadingsJson nvarchar(2000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Module IS NULL OR @Module NOT IN(1,2,3,5,6,7,8,9)
 OR @Stage IS NULL OR @Stage NOT IN(1,2) OR @Passed IS NULL OR (@Stage=1 AND @Passed=1)
 OR NULLIF(LTRIM(RTRIM(@Findings)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@Measurements)),N'') IS NULL
 THROW 52204,'Invalid specialized service record.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1
 AND CASE @Module WHEN 1 THEN GeneralService WHEN 2 THEN Mechanical WHEN 3 THEN Electrical WHEN 5 THEN AirConditioning WHEN 6 THEN TyreWheel WHEN 7 THEN Battery WHEN 8 THEN BodyPaint WHEN 9 THEN WashDetailing ELSE 0 END=1)
 THROW 52200,'Service module disabled.',1;
 DECLARE @status int,@tech int,@role nvarchar(256);
 SELECT @role=r.NormalizedName FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId
 JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit')));
 IF @role IS NULL THROW 52201,'Job access denied.',1;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF @role=N'TECHNICIAN' AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND TechnicianAssignment=1)
 OR NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(HOLDLOCK) WHERE Id=@tech AND UserId=@UserId AND Active=1))
 THROW 52201,'Technician can only record assigned work.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=@Module)
 THROW 52204,'Select this service on the job estimate first.',1;
 IF (@Stage=1 AND @status NOT IN(5,6)) OR (@Stage=2 AND @status<>6)
 THROW 52203,'Record initial findings before final test while the job is active.',1;
 IF @EstimateLineId IS NULL OR @Component IS NULL OR @ReadingsJson IS NULL OR ISJSON(@ReadingsJson)<>1
 OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices g ON g.Id=l.ServiceId WHERE l.Id=@EstimateLineId AND l.JobCardId=@JobId AND g.Module=@Module)
 OR NOT ((@Module=1 AND @Component IN('minor','major','full','oil','oil-filter','air-filter','fuel-filter','spark-plugs','fluids','coolant','inspection')) OR
 (@Module=2 AND @Component IN('engine','overhaul','gearbox','clutch','brakes','suspension','shock','steering','radiator','water-pump','cooling','timing','drive-belt','bearing','exhaust')) OR
 (@Module=3 AND @Component IN('battery','alternator','starter','wiring','fuse','relay','lights','sensor','window','lock','fault')) OR
 (@Module=5 AND @Component IN('refill','leak','compressor','condenser','evaporator','filter','blower','electrical','cooling')) OR
 (@Module=6 AND @Component IN('sale','replace','puncture','balance','alignment','rotation','pressure','inspection','rim')) OR
 (@Module=7 AND @Component IN('test','sale','replace','charge','jump','warranty','core')) OR
 (@Module=8 AND @Component IN('accident','dent','panel','bumper','scratch','alignment','paint','polish','quality')) OR
 (@Module=9 AND @Component IN('wash','exterior','interior','vacuum','dashboard','wax','detail','engine','ceramic')))
 THROW 52204,'Select the actual estimate line and valid component.',1;
 DECLARE @fields TABLE(Module int,FieldName nvarchar(40),Kind int,MinValue decimal(18,3) NULL,MaxValue decimal(18,3) NULL,PRIMARY KEY(Module,FieldName));
 INSERT @fields VALUES (1,N'oilGrade',1,NULL,NULL),
 (1,N'oilLitres',2,0,1000),
 (1,N'filterReference',1,NULL,NULL),
 (1,N'fluidCondition',1,NULL,NULL),
 (2,N'location',1,NULL,NULL),
 (2,N'fault',1,NULL,NULL),
 (2,N'repair',1,NULL,NULL),
 (2,N'functionalTest',1,NULL,NULL),
 (3,N'circuit',1,NULL,NULL),
 (3,N'voltage',2,0,1000),
 (3,N'resistance',2,0,10000000),
 (3,N'continuity',1,NULL,NULL),
 (5,N'refrigerant',1,NULL,NULL),
 (5,N'gasGrams',2,0,100000),
 (5,N'lowPsi',2,-15,10000),
 (5,N'highPsi',2,-15,10000),
 (5,N'ventC',2,-100,200),
 (5,N'leakResult',1,NULL,NULL),
 (6,N'wheel',1,NULL,NULL),
 (6,N'size',1,NULL,NULL),
 (6,N'pressurePsi',2,0,1000),
 (6,N'toeDeg',2,-180,180),
 (6,N'camberDeg',2,-180,180),
 (6,N'balanceGrams',2,0,10000),
 (6,N'condition',1,NULL,NULL),
 (7,N'identity',1,NULL,NULL),
 (7,N'voltage',2,0,1000),
 (7,N'capacityAh',2,0,100000),
 (7,N'cca',2,0,100000),
 (7,N'testResult',1,NULL,NULL),
 (8,N'area',1,NULL,NULL),
 (8,N'severity',1,NULL,NULL),
 (8,N'paintCode',1,NULL,NULL),
 (8,N'material',1,NULL,NULL),
 (8,N'finish',1,NULL,NULL),
 (9,N'area',1,NULL,NULL),
 (9,N'treatment',1,NULL,NULL),
 (9,N'condition',1,NULL,NULL);
 IF EXISTS(SELECT [key] FROM OPENJSON(@ReadingsJson) GROUP BY [key] HAVING COUNT(*)>1)
 OR EXISTS(SELECT 1 FROM OPENJSON(@ReadingsJson) j LEFT JOIN @fields f ON f.Module=@Module AND f.FieldName COLLATE Latin1_General_BIN2 = j.[key]
 WHERE f.FieldName IS NULL OR j.type<>f.Kind OR (f.Kind=1 AND (LEN(j.value)>150 OR NULLIF(LTRIM(RTRIM(j.value)),N'') IS NULL))
 OR (f.Kind=2 AND (TRY_CONVERT(decimal(28,9),j.value) IS NULL OR TRY_CONVERT(decimal(28,9),j.value)<f.MinValue OR TRY_CONVERT(decimal(28,9),j.value)>f.MaxValue OR TRY_CONVERT(decimal(28,9),j.value)<>ROUND(TRY_CONVERT(decimal(28,9),j.value),3))))
 THROW 52204,'Invalid structured measurement or unit.',1;
 IF @Stage=2 AND NOT EXISTS(SELECT 1 FROM dbo.JobServiceChecks WHERE JobCardId=@JobId AND EstimateLineId=@EstimateLineId AND Component=@Component AND Stage=1)
 THROW 52203,'Record initial findings for the same line and component first.',1;
 INSERT dbo.JobServiceChecks(JobCardId,Module,Stage,Findings,Measurements,Passed,UserId,EstimateLineId,Component,ReadingsJson)
 VALUES(@JobId,@Module,@Stage,LTRIM(RTRIM(@Findings)),LTRIM(RTRIM(@Measurements)),@Passed,@UserId,@EstimateLineId,@Component,@ReadingsJson);
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Specialized service check recorded',CONCAT(N'Module ',@Module,N'; stage ',@Stage,N'; passed ',@Passed),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END

""";
  migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
  migrationBuilder.Sql("""
DECLARE @definition nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.UpdateJobEstimate',N'P'));
DECLARE @anchor nvarchar(150)=N'     SET @newStatus=8;';
IF @definition IS NULL THROW 52204,'Missing job workflow procedure definition; stop upgrade.',1;
-- OBJECT_DEFINITION may return the original CREATE header. Never execute it unchanged.
WHILE LEFT(@definition,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @definition=STUFF(@definition,1,1,N'');
IF UPPER(LEFT(@definition,15))=N'CREATE OR ALTER' SET @definition=STUFF(@definition,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@definition,7))=N'CREATE ' SET @definition=STUFF(@definition,1,6,N'ALTER');
ELSE IF UPPER(LEFT(@definition,6))<>N'ALTER ' THROW 52204,'Unexpected job workflow procedure header; stop upgrade.',1;
IF CHARINDEX(N'Complete passing final tests for each checked service and component.',@definition)>0
BEGIN
 IF CHARINDEX(N'Record an after-scan for every diagnosed system.',@definition)=0
 THROW 52204,'Incomplete structured job workflow patch; stop upgrade.',1;
 RETURN;
END;
IF @definition IS NULL OR CHARINDEX(@anchor,@definition)=0 OR (LEN(@definition)-LEN(REPLACE(@definition,@anchor,N'')))<>LEN(@anchor)
 THROW 52204,'Unexpected job workflow definition; stop upgrade.',1;
SET @definition=REPLACE(@definition,@anchor,N'     IF EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@JobId AND RequireStructuredChecks=1)
     BEGIN
       IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId
         WHERE l.JobCardId=@JobId AND s.Module IN(1,2,3,5,6,7,8,9)
         AND NOT EXISTS(SELECT 1 FROM dbo.JobServiceChecks c WHERE c.JobCardId=@JobId AND c.EstimateLineId=l.Id AND c.Stage=1))
       OR EXISTS(SELECT 1 FROM dbo.JobServiceChecks c JOIN dbo.JobEstimateLines l ON l.Id=c.EstimateLineId AND l.JobCardId=@JobId
         OUTER APPLY(SELECT TOP(1) f.Id,f.Passed FROM dbo.JobServiceChecks f WHERE f.EstimateLineId=c.EstimateLineId AND f.Component=c.Component AND f.Stage=2 ORDER BY f.Id DESC) q
         WHERE c.JobCardId=@JobId AND c.Stage=1 AND (q.Id IS NULL OR q.Id<c.Id OR q.Passed=0))
       THROW 52206,''Complete passing final tests for each checked service and component.'',1;
       IF EXISTS(SELECT 1 FROM dbo.JobDiagnosticRecords d WHERE d.JobCardId=@JobId AND d.Stage=1
         AND NOT EXISTS(SELECT 1 FROM dbo.JobDiagnosticRecords f WHERE f.JobCardId=d.JobCardId AND f.SystemType=d.SystemType AND f.Stage=2 AND f.Id>d.Id))
       THROW 52206,''Record an after-scan for every diagnosed system.'',1;
     END;
'+@anchor);
EXEC sys.sp_executesql @definition;
""");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve specialized measurement history.");
}
