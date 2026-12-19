using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210011000_PartWarrantyReplacement")]
public sealed class PartWarrantyReplacement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.PartWarrantyClaims(
 Id int IDENTITY PRIMARY KEY,
 LineId int NOT NULL REFERENCES dbo.PartWarrantyTerms(LineId),
 Quantity decimal(18,3) NOT NULL CHECK(Quantity>0),
 Status int NOT NULL CHECK(Status BETWEEN 1 AND 6),
 Complaint nvarchar(1000) NOT NULL,
 RequestToken uniqueidentifier NOT NULL UNIQUE,
 ReportedBy int NOT NULL REFERENCES dbo.Users(UserId),
 ReportedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 DecisionNote nvarchar(1000) NULL,
 DecidedBy int NULL REFERENCES dbo.Users(UserId),
 DecidedUtc datetime2 NULL,
 StockVoucherId int NULL REFERENCES dbo.StockVouchers(Id),
 DefectiveIdentity nvarchar(150) NULL,
 ReplacementIdentity nvarchar(150) NULL,
 ReplacementNote nvarchar(1000) NULL,
 ReplacedBy int NULL REFERENCES dbo.Users(UserId),
 ReplacedUtc datetime2 NULL,
 ReverseToken uniqueidentifier NULL,
 ReverseVoucherId int NULL REFERENCES dbo.StockVouchers(Id),
 ReversalNote nvarchar(1000) NULL,
 ReversedBy int NULL REFERENCES dbo.Users(UserId),
 ReversedUtc datetime2 NULL,
 CancellationNote nvarchar(1000) NULL,
 CancelledBy int NULL REFERENCES dbo.Users(UserId),
 CancelledUtc datetime2 NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_PartWarrantyClaims_Replacement CHECK(
 (Status IN(4,5) AND StockVoucherId IS NOT NULL AND DefectiveIdentity IS NOT NULL AND ReplacementIdentity IS NOT NULL AND ReplacementNote IS NOT NULL AND ReplacedBy IS NOT NULL AND ReplacedUtc IS NOT NULL)
 OR (Status NOT IN(4,5) AND StockVoucherId IS NULL AND DefectiveIdentity IS NULL AND ReplacementIdentity IS NULL AND ReplacementNote IS NULL AND ReplacedBy IS NULL AND ReplacedUtc IS NULL)),
 CONSTRAINT CK_PartWarrantyClaims_Reversal CHECK(
 (Status=5 AND ReverseToken IS NOT NULL AND ReverseVoucherId IS NOT NULL AND ReversalNote IS NOT NULL AND ReversedBy IS NOT NULL AND ReversedUtc IS NOT NULL)
 OR (Status<>5 AND ReverseVoucherId IS NULL AND ReversalNote IS NULL AND ReversedBy IS NULL AND ReversedUtc IS NULL)),
 CONSTRAINT CK_PartWarrantyClaims_Cancellation CHECK(
 (Status=6 AND CancellationNote IS NOT NULL AND CancelledBy IS NOT NULL AND CancelledUtc IS NOT NULL)
 OR (Status<>6 AND CancellationNote IS NULL AND CancelledBy IS NULL AND CancelledUtc IS NULL)),
 CONSTRAINT CK_PartWarrantyClaims_Decision CHECK(
 (Status IN(2,3,4,5) AND DecisionNote IS NOT NULL AND DecidedBy IS NOT NULL AND DecidedUtc IS NOT NULL)
 OR (Status=1 AND DecisionNote IS NULL AND DecidedBy IS NULL AND DecidedUtc IS NULL)
 OR (Status=6 AND ((DecisionNote IS NULL AND DecidedBy IS NULL AND DecidedUtc IS NULL) OR (DecisionNote IS NOT NULL AND DecidedBy IS NOT NULL AND DecidedUtc IS NOT NULL))))
);
CREATE UNIQUE INDEX UX_PartWarrantyClaims_Active ON dbo.PartWarrantyClaims(LineId) WHERE Status<>3 AND Status<>5 AND Status<>6;
CREATE UNIQUE INDEX UX_PartWarrantyClaims_Stock ON dbo.PartWarrantyClaims(StockVoucherId) WHERE StockVoucherId IS NOT NULL;
CREATE UNIQUE INDEX UX_PartWarrantyClaims_Reverse ON dbo.PartWarrantyClaims(ReverseVoucherId) WHERE ReverseVoucherId IS NOT NULL;
CREATE UNIQUE INDEX UX_PartWarrantyClaims_ReverseToken ON dbo.PartWarrantyClaims(ReverseToken) WHERE ReverseToken IS NOT NULL;
CREATE INDEX IX_PartWarrantyClaims_Line ON dbo.PartWarrantyClaims(LineId,Id DESC);
""");
        foreach(var sql in new[]{"""
CREATE PROCEDURE dbo.RecordPartWarrantyClaim
 @BranchId int,@UserId int,@LineId int,@Action int,@Note nvarchar(1000),@Id int=NULL,@Version binary(8)=NULL,
 @Token uniqueidentifier=NULL,@Quantity decimal(28,9)=NULL,@DefectiveIdentity nvarchar(150)=NULL,@ReplacementIdentity nvarchar(150)=NULL,@Confirmed bit=0
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action IS NULL OR @Action NOT BETWEEN 1 AND 6 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
 THROW 52204,'Enter valid warranty details.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 -- Same lock order as sales and stock posting.
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Stock busy.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52204,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND SpareParts=1 AND Sales=1 AND Warranty=1 AND (@Action NOT IN(4,5) OR Inventory=1))
 THROW 52200,'Parts warranty or inventory disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT req.Permission FROM (VALUES(N'Sales.View'),(CASE WHEN @Action=1 THEN N'Sales.Add' ELSE N'Sales.Reverse' END),
 (CASE WHEN @Action IN(4,5) THEN N'Inventory.View' ELSE N'Sales.View' END),
 (CASE WHEN @Action IN(4,5) THEN N'Inventory.Post' ELSE N'Sales.View' END),
 (CASE @Action WHEN 4 THEN N'Inventory.Add' WHEN 5 THEN N'Inventory.Reverse' ELSE N'Sales.View' END)) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 52201,'Parts warranty access denied.',1;
 DECLARE @start datetime2,@days int,@now datetime2=SYSUTCDATETIME(),@status int,@product int,@unit int,@sold decimal(18,3),@qty decimal(18,3),@original int,@voucher int,@stockNote nvarchar(250),@lines nvarchar(max);
 SELECT @start=CASE WHEN i.JobCardId IS NULL THEN i.PostedUtc ELSE d.PostedUtc END,@days=w.WarrantyDays,
 @product=l.ProductId,@unit=l.UnitId,@sold=l.Quantity
 FROM dbo.PartWarrantyTerms w JOIN dbo.SalesLines l ON l.Id=w.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
 LEFT JOIN dbo.SalesDeliveries d ON d.InvoiceId=i.Id AND d.ReversedUtc IS NULL
 WHERE w.LineId=@LineId AND i.BranchId=@BranchId;
 IF @days IS NULL OR @product IS NULL THROW 52203,'Warranty source unavailable.',1;
 IF @Action IN(1,2,4) AND (@start IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesReturnLines WHERE LineId=@LineId))
 THROW 52203,'Undelivered or returned line is not eligible.',1;
 IF @Action=1
 BEGIN
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>@sold OR @Quantity<>ROUND(@Quantity,3)
   THROW 52204,'Check requested quantity and token.',1;
   IF @now<@start OR @now>=DATEADD(day,@days,@start) OR EXISTS(SELECT 1 FROM dbo.PartWarrantyClaims WHERE LineId=@LineId AND Status IN(1,2,4))
   THROW 52203,'Coverage expired or an active claim exists.',1;
   INSERT dbo.PartWarrantyClaims(LineId,Quantity,Status,Complaint,RequestToken,ReportedBy)
   VALUES(@LineId,@Quantity,1,LTRIM(RTRIM(@Note)),@Token,@UserId);
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
   SELECT @status=Status,@qty=Quantity,@original=StockVoucherId FROM dbo.PartWarrantyClaims WITH(UPDLOCK,HOLDLOCK)
   WHERE Id=@Id AND LineId=@LineId AND RowVersion=@Version;
   IF @status IS NULL THROW 52202,'Claim changed. Reload.',1;
   IF @Action IN(2,3) AND @status=1
     UPDATE dbo.PartWarrantyClaims SET Status=@Action,DecisionNote=LTRIM(RTRIM(@Note)),DecidedBy=@UserId,DecidedUtc=@now WHERE Id=@Id;
   ELSE IF @Action=6 AND @status IN(1,2)
     UPDATE dbo.PartWarrantyClaims SET Status=6,CancellationNote=LTRIM(RTRIM(@Note)),CancelledBy=@UserId,CancelledUtc=@now WHERE Id=@Id;
   ELSE IF @Action=4 AND @status=2
   BEGIN
     IF COALESCE(@Confirmed,0)<>1 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
       OR NULLIF(LTRIM(RTRIM(@DefectiveIdentity)),N'') IS NULL OR NULLIF(LTRIM(RTRIM(@ReplacementIdentity)),N'') IS NULL
       THROW 52204,'Confirm physical defective receipt and replacement handover, with identities.',1;
     IF NOT EXISTS(SELECT 1 FROM dbo.Products p WHERE p.Id=@product AND p.UnitId=@unit AND p.Active=1)
        OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WITH(UPDLOCK,HOLDLOCK) WHERE b.BranchId=@BranchId AND b.ProductId=@product AND b.UnitId=@unit AND b.Quantity>=@qty)
       THROW 51010,'Insufficient available matching stock.',1;
     SET @stockNote=CONCAT(N'Warranty replacement claim #',@Id);
     SET @lines=(SELECT @product ProductId,@qty Quantity FOR JSON PATH);
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=@lines,@VoucherId=@voucher OUTPUT;
     UPDATE dbo.PartWarrantyClaims SET Status=4,StockVoucherId=@voucher,DefectiveIdentity=LTRIM(RTRIM(@DefectiveIdentity)),
       ReplacementIdentity=LTRIM(RTRIM(@ReplacementIdentity)),ReplacementNote=LTRIM(RTRIM(@Note)),ReplacedBy=@UserId,ReplacedUtc=@now WHERE Id=@Id;
   END
   ELSE IF @Action=5 AND @status=4
   BEGIN
     IF COALESCE(@Confirmed,0)<>1 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
       THROW 52204,'Confirm sellable replacement returned and defective item released.',1;
     IF NOT EXISTS(SELECT 1 FROM dbo.Products p WHERE p.Id=@product AND p.UnitId=@unit)
       THROW 52204,'Product unit differs from original.',1;
     -- Authorization marker is private to this transaction; generic reversal is blocked by the trigger.
     UPDATE dbo.PartWarrantyClaims SET ReverseToken=@Token WHERE Id=@Id;
     SET @stockNote=CONCAT(N'Warranty replacement reversal claim #',@Id);
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=8,@UserId=@UserId,@Token=@Token,@Note=@stockNote,@Lines=N'[]',@OriginalId=@original,@VoucherId=@voucher OUTPUT;
     UPDATE dbo.PartWarrantyClaims SET Status=5,ReverseVoucherId=@voucher,ReversalNote=LTRIM(RTRIM(@Note)),ReversedBy=@UserId,ReversedUtc=@now WHERE Id=@Id;
   END
   ELSE THROW 52203,'Invalid claim transition.',1;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'PartWarrantyClaim',N'Part warranty action '+CONVERT(nvarchar(10),@Action),CONCAT(N'Invoice line ',@LineId,N'; stock voucher ',@voucher,N'; ',@Note),@now);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
CREATE TRIGGER dbo.ProtectWarrantyStockReversal ON dbo.StockVouchers AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted v JOIN dbo.PartWarrantyClaims c ON c.StockVoucherId=v.OriginalId
 WHERE c.Status<>4 OR c.ReverseToken IS NULL OR c.ReverseToken<>v.RequestToken OR v.Kind<>8)
 THROW 52204,'Reverse warranty replacement through the claim.',1;
END
""","""
CREATE TRIGGER dbo.ProtectPartWarrantySalesReturn ON dbo.SalesReturnLines AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted r JOIN dbo.PartWarrantyClaims c ON c.LineId=r.LineId WHERE c.Status IN(1,2,4))
 THROW 51910,'Resolve or reverse the parts warranty claim before refunding the original line.',1;
END
"""})
            migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve warranty replacement history.");
}
