using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261212012000_CompleteServiceTaskCatalog")]
public sealed class CompleteServiceTaskCatalog : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  // Preserve all workflow, locking and authorization logic; extend only the existing component allowlists.
  migrationBuilder.Sql("""
DECLARE @definition nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.RecordJobServiceCheck',N'P'));
IF @definition IS NULL THROW 52204,'Missing service-check procedure; stop upgrade.',1;
WHILE LEFT(@definition,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @definition=STUFF(@definition,1,1,N'');
IF UPPER(LEFT(@definition,15))=N'CREATE OR ALTER' SET @definition=STUFF(@definition,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@definition,7))=N'CREATE ' SET @definition=STUFF(@definition,1,6,N'ALTER');
ELSE IF UPPER(LEFT(@definition,6))<>N'ALTER ' THROW 52204,'Unexpected service-check procedure header; stop upgrade.',1;
DECLARE @patch TABLE(OldText nvarchar(1000),NewText nvarchar(1000));
INSERT @patch VALUES
(N'@Module=1 AND @Component IN(''minor'',''major'',''full'',''oil'',''oil-filter'',''air-filter'',''fuel-filter'',''spark-plugs'',''fluids'',''coolant'',''inspection'')',N'@Module=1 AND @Component IN(''minor'',''major'',''full'',''oil'',''oil-filter'',''air-filter'',''fuel-filter'',''spark-plugs'',''fluids'',''coolant'',''inspection'',''periodic'')'),
(N'@Module=2 AND @Component IN(''engine'',''overhaul'',''gearbox'',''clutch'',''brakes'',''suspension'',''shock'',''steering'',''radiator'',''water-pump'',''cooling'',''timing'',''drive-belt'',''bearing'',''exhaust'')',N'@Module=2 AND @Component IN(''engine'',''overhaul'',''gearbox'',''clutch'',''brakes'',''suspension'',''shock'',''steering'',''radiator'',''water-pump'',''cooling'',''timing'',''drive-belt'',''bearing'',''exhaust'',''brake-pad'')'),
(N'@Module=3 AND @Component IN(''battery'',''alternator'',''starter'',''wiring'',''fuse'',''relay'',''lights'',''sensor'',''window'',''lock'',''fault'')',N'@Module=3 AND @Component IN(''battery'',''alternator'',''starter'',''wiring'',''fuse'',''relay'',''lights'',''sensor'',''window'',''lock'',''fault'',''inspection'')'),
(N'@Module=5 AND @Component IN(''refill'',''leak'',''compressor'',''condenser'',''evaporator'',''filter'',''blower'',''electrical'',''cooling'')',N'@Module=5 AND @Component IN(''refill'',''leak'',''compressor'',''condenser'',''evaporator'',''filter'',''blower'',''electrical'',''cooling'',''inspection'',''gas-check'')'),
(N'@Module=6 AND @Component IN(''sale'',''replace'',''puncture'',''balance'',''alignment'',''rotation'',''pressure'',''inspection'',''rim'')',N'@Module=6 AND @Component IN(''sale'',''replace'',''puncture'',''balance'',''alignment'',''rotation'',''pressure'',''inspection'',''rim'',''repair'')'),
(N'@Module=8 AND @Component IN(''accident'',''dent'',''panel'',''bumper'',''scratch'',''alignment'',''paint'',''polish'',''quality'')',N'@Module=8 AND @Component IN(''accident'',''dent'',''panel'',''bumper'',''scratch'',''alignment'',''paint'',''polish'',''quality'',''damage-assessment'',''full-paint'',''paint-match'')'),
(N'@Module=9 AND @Component IN(''wash'',''exterior'',''interior'',''vacuum'',''dashboard'',''wax'',''detail'',''engine'',''ceramic'')',N'@Module=9 AND @Component IN(''wash'',''exterior'',''interior'',''vacuum'',''dashboard'',''wax'',''detail'',''engine'',''ceramic'',''polish'',''interior-detail'',''exterior-detail'')');
DECLARE @old nvarchar(1000),@new nvarchar(1000);
DECLARE patches CURSOR LOCAL FAST_FORWARD FOR SELECT OldText,NewText FROM @patch;
OPEN patches;
FETCH NEXT FROM patches INTO @old,@new;
WHILE @@FETCH_STATUS=0
BEGIN
 IF CHARINDEX(@old,@definition)=0 OR (LEN(@definition)-LEN(REPLACE(@definition,@old,N'')))<>LEN(@old)
  THROW 52204,'Unexpected service-check component list; stop upgrade.',1;
 SET @definition=REPLACE(@definition,@old,@new);
 FETCH NEXT FROM patches INTO @old,@new;
END;
CLOSE patches;
DEALLOCATE patches;
EXEC sys.sp_executesql @definition;
""");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Service task history is preserved; restore a verified backup if rollback is required.");
}
