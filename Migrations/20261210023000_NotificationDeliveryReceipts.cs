using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210023000_NotificationDeliveryReceipts")]
public sealed class NotificationDeliveryReceipts:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
IF COL_LENGTH(N'dbo.NotificationQueue',N'DeliveryStatus') IS NULL
 ALTER TABLE dbo.NotificationQueue ADD DeliveryStatus int NULL;
IF COL_LENGTH(N'dbo.NotificationQueue',N'DeliveryCheckedUtc') IS NULL
 ALTER TABLE dbo.NotificationQueue ADD DeliveryCheckedUtc datetime2 NULL;
IF COL_LENGTH(N'dbo.NotificationQueue',N'DeliveryError') IS NULL
 ALTER TABLE dbo.NotificationQueue ADD DeliveryError nvarchar(80) NULL;

""");
  migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM (VALUES(N'DeliveryStatus',56,4),(N'DeliveryCheckedUtc',42,8),(N'DeliveryError',231,160)) e(Name,TypeId,MaxLength)
 WHERE NOT EXISTS(SELECT 1 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'dbo.NotificationQueue',N'U') AND c.name=e.Name AND c.system_type_id=e.TypeId AND c.max_length=e.MaxLength AND c.is_nullable=1 AND c.is_computed=0))
 THROW 52204,'Incompatible notification delivery columns.',1;
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.NotificationQueue',N'U') AND name=N'CK_NotificationQueue_DeliveryStatus')
 ALTER TABLE dbo.NotificationQueue WITH CHECK ADD CONSTRAINT CK_NotificationQueue_DeliveryStatus CHECK(
 (DeliveryStatus IS NULL OR (Status=2 AND DeliveryStatus BETWEEN 0 AND 2))
 AND (DeliveryStatus IS NULL OR DeliveryCheckedUtc IS NOT NULL));
IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.NotificationQueue',N'U') AND name=N'CK_NotificationQueue_DeliveryStatus' AND (is_disabled=1 OR is_not_trusted=1))
 THROW 52204,'Existing notification delivery constraint is not trusted.',1;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.NotificationQueue',N'U') AND name=N'IX_NotificationQueue_DeliveryPoll')
 CREATE INDEX IX_NotificationQueue_DeliveryPoll ON dbo.NotificationQueue(Channel,DeliveryCheckedUtc,Id) WHERE Status=2;
""");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve provider delivery history.");
}
