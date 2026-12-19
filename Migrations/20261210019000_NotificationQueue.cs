using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210019000_NotificationQueue")]
public sealed class NotificationQueue:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
CREATE TABLE dbo.NotificationChannels(
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),Channel int NOT NULL CHECK(Channel BETWEEN 1 AND 3),
 Enabled bit NOT NULL,Automatic bit NOT NULL,EnabledUtc datetime2 NOT NULL,
 StaffRecipient nvarchar(150) NULL,StaffArabic bit NOT NULL,
 CONSTRAINT PK_NotificationChannels PRIMARY KEY(BranchId,Channel)
);
CREATE TABLE dbo.NotificationConsents(
 CustomerId int NOT NULL REFERENCES dbo.Customers(Id),Channel int NOT NULL CHECK(Channel BETWEEN 1 AND 3),
 Recipient nvarchar(150) NOT NULL,Arabic bit NOT NULL,Allowed bit NOT NULL,
 UpdatedBy int NOT NULL REFERENCES dbo.Users(UserId),UpdatedUtc datetime2 NOT NULL,
 CONSTRAINT PK_NotificationConsents PRIMARY KEY(CustomerId,Channel)
);
CREATE TABLE dbo.NotificationQueue(
 Id int IDENTITY PRIMARY KEY,BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 CustomerId int NULL REFERENCES dbo.Customers(Id),Channel int NOT NULL CHECK(Channel BETWEEN 1 AND 3),
 Kind int NOT NULL CHECK(Kind BETWEEN 1 AND 12),SourceId int NOT NULL,EventUtc datetime2 NOT NULL,
 Recipient nvarchar(150) NOT NULL,Arabic bit NOT NULL,Reference nvarchar(150) NOT NULL,
 RequestKey uniqueidentifier NOT NULL DEFAULT NEWID(),CreatedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 Status int NOT NULL DEFAULT(0) CHECK(Status BETWEEN 0 AND 4),Attempts int NOT NULL DEFAULT(0) CHECK(Attempts BETWEEN 0 AND 3),
 NextUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),LeaseToken uniqueidentifier NULL,LeaseUtc datetime2 NULL,
 AcceptedUtc datetime2 NULL,ProviderReference nvarchar(150) NULL,ErrorCode nvarchar(80) NULL,
 QueuedBy int NULL REFERENCES dbo.Users(UserId),
 CONSTRAINT CK_NotificationQueue_Lease CHECK((Status=1 AND LeaseToken IS NOT NULL AND LeaseUtc IS NOT NULL) OR (Status<>1 AND LeaseToken IS NULL AND LeaseUtc IS NULL)),
 CONSTRAINT CK_NotificationQueue_Accepted CHECK((Status=2 AND AcceptedUtc IS NOT NULL AND ProviderReference IS NOT NULL) OR (Status<>2 AND AcceptedUtc IS NULL AND ProviderReference IS NULL)),
 CONSTRAINT CK_NotificationQueue_Recipient CHECK((Kind=11 AND CustomerId IS NULL) OR (Kind<>11 AND CustomerId IS NOT NULL))
);
CREATE UNIQUE INDEX UX_NotificationQueue_Event ON dbo.NotificationQueue(BranchId,Channel,Kind,SourceId,EventUtc);
CREATE UNIQUE INDEX UX_NotificationQueue_Key ON dbo.NotificationQueue(RequestKey);
CREATE INDEX IX_NotificationQueue_Pending ON dbo.NotificationQueue(Channel,Status,NextUtc,Id);
CREATE INDEX IX_NotificationQueue_Branch ON dbo.NotificationQueue(BranchId,Id DESC);

""");
  foreach(var sql in new[]{"""
CREATE OR ALTER VIEW dbo.NotificationEvents AS
SELECT b.BranchId,b.CustomerId,1 Kind,b.Id SourceId,b.CreatedUtc EventUtc,CONVERT(nvarchar(150),CONCAT(N'#',b.Id)) Reference
FROM dbo.ServiceBookings b JOIN dbo.GarageServices g ON g.Id=b.ServiceId CROSS JOIN dbo.ModuleSettings m
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Garage=1 AND m.JobCard=1 AND m.Vehicle=1
AND ((g.Module=1 AND m.GeneralService=1) OR (g.Module=9 AND m.WashDetailing=1)) AND b.CancelledUtc IS NULL AND b.JobCardId IS NULL
UNION ALL
SELECT j.BranchId,j.CustomerId,CASE WHEN a.Action=N'Job workflow 3' THEN 2 WHEN a.Action=N'Job workflow 4' THEN 3 ELSE 4 END,j.Id,a.ChangedUtc,j.Number
FROM dbo.JobCards j JOIN dbo.AccessLog a ON a.TargetType=N'JobCard' AND a.TargetId=j.Id CROSS JOIN dbo.ModuleSettings m
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Garage=1 AND m.JobCard=1
AND ((a.Action=N'Job workflow 3' AND j.Status=4 AND m.CustomerApproval=1) OR (a.Action=N'Job workflow 4' AND j.Status BETWEEN 5 AND 10 AND m.CustomerApproval=1) OR (a.Action=N'Job workflow 13' AND j.Status=10))
UNION ALL
SELECT i.BranchId,i.CustomerId,5,d.Id,d.PostedUtc,i.Number FROM dbo.SalesDeliveries d JOIN dbo.SalesInvoices i ON i.Id=d.InvoiceId
CROSS JOIN dbo.ModuleSettings m WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Sales=1 AND d.ReversedUtc IS NULL AND i.CustomerId IS NOT NULL
AND ((i.JobCardId IS NULL AND m.SpareParts=1) OR (i.JobCardId IS NOT NULL AND m.Garage=1 AND m.JobCard=1))
UNION ALL
SELECT i.BranchId,i.CustomerId,6,i.Id,i.PostedUtc,i.Number FROM dbo.SalesInvoices i CROSS JOIN dbo.ModuleSettings m
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Sales=1 AND i.CustomerId IS NOT NULL
AND ((i.JobCardId IS NULL AND m.SpareParts=1) OR (i.JobCardId IS NOT NULL AND m.Garage=1 AND m.JobCard=1))
AND EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id AND l.Quantity>COALESCE((SELECT SUM(r.Quantity) FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id),0))
UNION ALL
SELECT i.BranchId,i.CustomerId,7,p.Id,p.PostedUtc,p.ReceiptNumber FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId CROSS JOIN dbo.ModuleSettings m
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Accounting=1 AND m.Sales=1 AND i.CustomerId IS NOT NULL AND p.ReceiptNumber IS NOT NULL
AND p.OriginalId IS NULL AND p.ReturnId IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.SalesPayments r WHERE r.OriginalId=p.Id)
AND ((i.JobCardId IS NULL AND m.SpareParts=1) OR (i.JobCardId IS NOT NULL AND m.Garage=1 AND m.JobCard=1))
UNION ALL
SELECT j.BranchId,j.CustomerId,8,p.JobCardId,p.UpdatedUtc,j.Number FROM dbo.MaintenancePlans p JOIN dbo.JobCards j ON j.Id=p.JobCardId JOIN dbo.Vehicles v ON v.Id=j.VehicleId
CROSS JOIN dbo.ModuleSettings m WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Garage=1 AND m.JobCard=1 AND m.Vehicle=1 AND m.GeneralService=1
AND p.CompletedJobId IS NULL AND p.CancelledUtc IS NULL AND (p.DueDate<=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR p.DueKm<=v.CurrentKm)
UNION ALL
SELECT i.BranchId,i.CustomerId,9,i.Id,DATEADD(hour,-3,CONVERT(datetime2,CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))),i.Number
FROM dbo.SalesInvoices i CROSS JOIN dbo.ModuleSettings m
CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)) Amount FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) t
CROSS APPLY(SELECT COALESCE(SUM(CONVERT(decimal(28,3),NetAmount+TaxAmount)),0) Amount FROM dbo.SalesReturnLines l WHERE l.InvoiceId=i.Id) r
CROSS APPLY(SELECT COALESCE(SUM(CONVERT(decimal(28,3),CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END)),0) Amount FROM dbo.SalesPayments p WHERE p.InvoiceId=i.Id) p
CROSS APPLY(SELECT COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) Amount FROM dbo.AdvanceAllocations a WHERE a.SalesInvoiceId=i.Id) a
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Accounting=1 AND m.Sales=1 AND i.CustomerId IS NOT NULL
AND ((i.JobCardId IS NULL AND m.SpareParts=1) OR (i.JobCardId IS NOT NULL AND m.Garage=1 AND m.JobCard=1))
AND t.Amount-r.Amount-p.Amount-a.Amount>0
UNION ALL
SELECT i.BranchId,i.CustomerId,10,l.Id,x.ExpiresUtc,i.Number
FROM dbo.PartWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
LEFT JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL CROSS JOIN dbo.ModuleSettings m
CROSS APPLY(SELECT DATEADD(day,w.WarrantyDays,CASE WHEN i.JobCardId IS NULL THEN i.PostedUtc ELSE d.PostedUtc END) ExpiresUtc) x
WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.SpareParts=1 AND m.Warranty=1 AND m.Sales=1 AND i.CustomerId IS NOT NULL
AND (i.JobCardId IS NULL OR (m.Garage=1 AND m.JobCard=1)) AND x.ExpiresUtc>SYSUTCDATETIME() AND x.ExpiresUtc<=DATEADD(day,7,SYSUTCDATETIME())
AND NOT EXISTS(SELECT 1 FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id)
UNION ALL
SELECT i.BranchId,i.CustomerId,10,l.Id,DATEADD(day,w.WarrantyDays,d.PostedUtc),i.Number
FROM dbo.JobWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
CROSS JOIN dbo.ModuleSettings m WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Garage=1 AND m.JobCard=1 AND m.Warranty=1 AND m.Sales=1
AND i.CustomerId IS NOT NULL AND DATEADD(day,w.WarrantyDays,d.PostedUtc)>SYSUTCDATETIME() AND DATEADD(day,w.WarrantyDays,d.PostedUtc)<=DATEADD(day,7,SYSUTCDATETIME())
AND NOT EXISTS(SELECT 1 FROM dbo.SalesReturnLines r WHERE r.LineId=l.Id)
UNION ALL
SELECT b.BranchId,NULL,11,p.Id,DATEADD(hour,-3,CONVERT(datetime2,CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())))),p.Code
FROM dbo.StockBalances b JOIN dbo.Products p ON p.Id=b.ProductId CROSS JOIN dbo.ModuleSettings m
WHERE m.Id=1 AND m.Notifications=1 AND m.SpareParts=1 AND m.Inventory=1 AND p.Active=1 AND b.Quantity<=p.MinimumStock
UNION ALL
SELECT j.BranchId,j.CustomerId,12,j.Id,f.DeliveredUtc,j.Number FROM dbo.FreeWarrantyJobs f JOIN dbo.JobCards j ON j.Id=f.JobCardId
CROSS JOIN dbo.ModuleSettings m WHERE m.Id=1 AND m.Notifications=1 AND m.Customer=1 AND m.Garage=1 AND m.JobCard=1 AND m.Warranty=1 AND f.DeliveredUtc IS NOT NULL AND j.Status=11;
""","""
CREATE OR ALTER VIEW dbo.NotificationRecipients AS
SELECT e.BranchId,e.CustomerId,e.Kind,e.SourceId,e.EventUtc,e.Reference,b.Channel,b.Automatic,b.EnabledUtc,
 CASE WHEN e.Kind=11 THEN b.StaffRecipient ELSE c.Recipient END Recipient,
 CONVERT(bit,CASE WHEN e.Kind=11 THEN b.StaffArabic ELSE c.Arabic END) Arabic
FROM dbo.NotificationEvents e JOIN dbo.NotificationChannels b ON b.BranchId=e.BranchId AND b.Enabled=1
JOIN dbo.Branches br ON br.Id=e.BranchId AND br.Active=1
LEFT JOIN dbo.NotificationConsents c ON c.CustomerId=e.CustomerId AND c.Channel=b.Channel AND c.Allowed=1
LEFT JOIN dbo.Customers u ON u.Id=e.CustomerId AND u.Active=1
WHERE (e.Kind=11 AND NULLIF(b.StaffRecipient,N'') IS NOT NULL)
OR (e.Kind<>11 AND c.Recipient=CASE b.Channel WHEN 1 THEN u.WhatsApp WHEN 2 THEN u.Mobile WHEN 3 THEN u.Email END);
""","""
CREATE OR ALTER PROCEDURE dbo.EnqueueNotifications
 @Channel int,@BranchId int=NULL,@Kind int=NULL,@SourceId int=NULL,@EventUtc datetime2=NULL,@UserId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @Channel NOT BETWEEN 1 AND 3 OR @Channel IS NULL THROW 52204,'Invalid notification channel.',1;
 IF @UserId IS NOT NULL AND (@BranchId IS NULL OR @Kind IS NULL OR @SourceId IS NULL OR @EventUtc IS NULL
 OR NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND r.NormalizedName=N'ADMIN' AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME())))
 THROW 52201,'Notification access denied.',1;
 IF @UserId IS NULL AND (@BranchId IS NOT NULL OR @Kind IS NOT NULL OR @SourceId IS NOT NULL OR @EventUtc IS NOT NULL)
 THROW 52204,'Invalid automatic notification request.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:NotificationQueue',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=3000;
 IF @lock<0 THROW 52204,'Notification queue busy.',1;
 INSERT dbo.NotificationQueue(BranchId,CustomerId,Channel,Kind,SourceId,EventUtc,Recipient,Arabic,Reference,QueuedBy)
 SELECT TOP(50) e.BranchId,e.CustomerId,e.Channel,e.Kind,e.SourceId,e.EventUtc,e.Recipient,e.Arabic,e.Reference,@UserId
 FROM dbo.NotificationRecipients e
 WHERE e.Channel=@Channel AND ((@UserId IS NOT NULL AND e.BranchId=@BranchId AND e.Kind=@Kind AND e.SourceId=@SourceId AND e.EventUtc=@EventUtc)
 OR (@UserId IS NULL AND e.Automatic=1 AND e.Kind IN(1,2,3,4,5,6,7,12) AND e.EventUtc>=e.EnabledUtc AND e.EventUtc>=DATEADD(day,-2,SYSUTCDATETIME())))
 AND NOT EXISTS(SELECT 1 FROM dbo.NotificationQueue q WITH(UPDLOCK,HOLDLOCK) WHERE q.BranchId=e.BranchId AND q.Channel=e.Channel AND q.Kind=e.Kind AND q.SourceId=e.SourceId AND q.EventUtc=e.EventUtc)
 ORDER BY e.EventUtc,e.SourceId;
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
CREATE OR ALTER PROCEDURE dbo.ClaimNotification @Channel int,@LeaseToken uniqueidentifier
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Notifications=1) RETURN;
 DECLARE @now datetime2=SYSUTCDATETIME();
 UPDATE dbo.NotificationQueue SET Status=3,LeaseToken=NULL,LeaseUtc=NULL,ErrorCode=N'Lease expired; verify gateway before retry'
 WHERE Channel=@Channel AND Status=1 AND Attempts>=3 AND LeaseUtc<DATEADD(minute,-2,@now);
 ;WITH pick AS(
 SELECT TOP(1) q.* FROM dbo.NotificationQueue q WITH(UPDLOCK,READPAST,ROWLOCK)
 WHERE q.Channel=@Channel AND q.Attempts<3 AND ((q.Status=0 AND q.NextUtc<=@now) OR(q.Status=1 AND q.LeaseUtc<DATEADD(minute,-2,@now)))
 ORDER BY q.Id)
 UPDATE pick SET Status=1,Attempts=Attempts+1,LeaseToken=@LeaseToken,LeaseUtc=@now,ErrorCode=NULL
 OUTPUT inserted.Id,inserted.BranchId,inserted.Channel,inserted.Kind,inserted.Recipient,inserted.Arabic,inserted.Reference,inserted.RequestKey,inserted.Attempts;
END
""","""
CREATE OR ALTER PROCEDURE dbo.FinishNotification
 @Id int,@LeaseToken uniqueidentifier,@Result int,@ProviderReference nvarchar(150)=NULL,@ErrorCode nvarchar(80)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @Result IS NULL OR @Result NOT IN(0,2,3,4) OR (@Result=2 AND NULLIF(@ProviderReference,N'') IS NULL) THROW 52204,'Invalid delivery result.',1;
 UPDATE dbo.NotificationQueue SET Status=CASE WHEN @Result=0 AND Attempts>=3 THEN 3 ELSE @Result END,LeaseToken=NULL,LeaseUtc=NULL,
 AcceptedUtc=CASE WHEN @Result=2 THEN SYSUTCDATETIME() END,ProviderReference=CASE WHEN @Result=2 THEN @ProviderReference END,
 ErrorCode=@ErrorCode,NextUtc=DATEADD(minute,CASE WHEN Attempts=1 THEN 2 ELSE 5 END,SYSUTCDATETIME())
 WHERE Id=@Id AND Status=1 AND LeaseToken=@LeaseToken;
END
"""}) migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve consent and notification audit.");
}
