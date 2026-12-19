using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261208193000_JobPartsIssue")]
public sealed class JobPartsIssue : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.JobPartsIssues(
 JobCardId int NOT NULL CONSTRAINT PK_JobPartsIssues PRIMARY KEY REFERENCES dbo.JobCards(Id),
 StockVoucherId int NOT NULL CONSTRAINT UQ_JobPartsIssues_Voucher UNIQUE REFERENCES dbo.StockVouchers(Id)
);
""");
        var stock = """
ALTER PROCEDURE dbo.PostStockVoucherCore
 @BranchId int, @DestinationId int=NULL, @Kind int, @UserId int,
 @Token uniqueidentifier, @Note nvarchar(250), @Lines nvarchar(max), @OriginalId int=NULL, @ReceiptId int=NULL, @VoucherId int OUTPUT, @ReturnId int=NULL, @SaleId int=NULL, @SalesReturnId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT=0 THROW 51000,'Stock core requires a caller transaction.',1;
 IF @Kind IS NULL OR @Kind NOT BETWEEN 1 AND 8 OR @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
    OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 51001,'Invalid stock voucher.',1;

 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:StockPosting', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
 IF @lock<0 THROW 51002,'Stock is busy. Retry.',1;
 DECLARE @negative bit;
 SELECT @negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1 AND Inventory=1 AND SpareParts=1;
 IF @negative IS NULL THROW 51003,'Inventory is disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
    THROW 51004,'User is not active.',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
 IF @SalesReturnId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @SaleId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
       WHERE r.Id=@SalesReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND i.InventoryEnabled=1 AND i.StockVoucherId IS NOT NULL)
       THROW 51001,'Invalid sales return source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,'Sales is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Post'),(N'Sales.Reverse')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))
       THROW 51004,'Sales return permission denied.',1;
    IF EXISTS(SELECT 1 FROM dbo.SalesReturnLines rl JOIN dbo.SalesLines l ON l.InvoiceId=rl.InvoiceId AND l.ProductId=rl.ProductId
       JOIN dbo.Products p ON p.Id=l.ProductId WHERE rl.ReturnId=@SalesReturnId AND l.UnitId<>p.UnitId)
       THROW 51009,'Return unit differs from original stock unit.',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesReturnLines WHERE ReturnId=@SalesReturnId FOR JSON PATH);
 END
 ELSE IF @SaleId IS NOT NULL
 BEGIN
    IF @Kind<>3 OR @OriginalId IS NOT NULL OR @ReceiptId IS NOT NULL OR @ReturnId IS NOT NULL OR @DestinationId IS NOT NULL
       OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId AND UserId=@UserId
       AND RequestToken=@Token AND StockVoucherId IS NULL AND InventoryEnabled=1)
       THROW 51001,'Invalid sales source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Sales=1 AND SpareParts=1)
       THROW 51003,'Sales is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Sales.View'),(N'Sales.Add'),(N'Sales.Post')) p(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
       WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission))
       THROW 51004,'Sales permission denied.',1;
    SET @Lines=(SELECT ProductId,Quantity FROM dbo.SalesLines WHERE InvoiceId=@SaleId FOR JSON PATH);
 END
 ELSE IF @ReturnId IS NOT NULL
 BEGIN
    IF @Kind<>8 OR @ReceiptId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId
       JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
       WHERE r.Id=@ReturnId AND r.BranchId=@BranchId AND r.UserId=@UserId AND r.RequestToken=@Token
       AND r.StockVoucherId IS NULL AND gr.InventoryEnabled=1 AND gr.StockVoucherId=@OriginalId)
       THROW 51001,'Invalid purchase return source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,'Purchase is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Post'),(N'Purchase.Reverse')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
       THROW 51004,'Purchase return permission denied.',1;
 END
 ELSE IF @ReceiptId IS NOT NULL
 BEGIN
    IF @Kind<>2 OR @OriginalId IS NOT NULL OR @DestinationId IS NOT NULL OR NOT EXISTS(
       SELECT 1 FROM dbo.PurchaseReceipts WHERE Id=@ReceiptId AND BranchId=@BranchId AND UserId=@UserId AND RequestToken=@Token AND InventoryEnabled=1 AND StockVoucherId IS NULL)
       THROW 51001,'Invalid receipt source.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Purchase=1) THROW 51003,'Purchase is disabled.',1;
    IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Purchase.View'),(N'Purchase.Receive')) required(Permission)
       WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
       THROW 51004,'Purchase receipt permission denied.',1;
    SET @Lines=(SELECT l.ProductId,rl.Quantity FROM dbo.PurchaseReceiptLines rl JOIN dbo.PurchaseLines l ON l.Id=rl.OrderLineId WHERE rl.ReceiptId=@ReceiptId FOR JSON PATH);
 END
 ELSE IF @admin=0 AND EXISTS(SELECT required.Permission FROM (VALUES(N'Inventory.View'),(N'Inventory.Post'),(CASE WHEN @Kind=8 THEN N'Inventory.Reverse' ELSE N'Inventory.Add' END)) required(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=required.Permission))
    THROW 51004,'Stock permission denied.',1;
 IF EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE RequestToken=@Token) THROW 51005,'This request was already posted. Check history.',1;
 DECLARE @delta TABLE(BranchId int NOT NULL, ProductId int NOT NULL, UnitId int NOT NULL, Quantity decimal(18,3) NOT NULL, PRIMARY KEY(BranchId,ProductId));
 IF @Kind=8
 BEGIN
   SET @DestinationId=NULL;
   IF NOT EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE Id=@OriginalId AND BranchId=@BranchId AND Kind<>8) OR EXISTS(SELECT 1 FROM dbo.StockVouchers WHERE OriginalId=@OriginalId) OR (@ReturnId IS NULL AND EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE StockVoucherId=@OriginalId)) OR EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE StockVoucherId=@OriginalId) OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE StockVoucherId=@OriginalId)
      THROW 51006,'Voucher cannot be reversed.',1;
   SELECT @DestinationId=DestinationId FROM dbo.StockVouchers WHERE Id=@OriginalId;
   INSERT @delta SELECT BranchId,ProductId,UnitId,-Quantity FROM dbo.StockMovements WHERE VoucherId=@OriginalId;
 END
 ELSE
 BEGIN
   IF @OriginalId IS NOT NULL OR (@Kind=7 AND (@DestinationId IS NULL OR @DestinationId=@BranchId)) OR (@Kind<>7 AND @DestinationId IS NOT NULL)
      THROW 51001,'Invalid stock voucher.',1;
   IF COALESCE(ISJSON(@Lines),0)<>1 THROW 51001,'Invalid stock voucher.',1;
   DECLARE @items TABLE(ProductId int NULL, Quantity decimal(38,10) NULL);
   INSERT @items SELECT ProductId,Quantity FROM OPENJSON(@Lines) WITH(ProductId int '$.ProductId', Quantity decimal(38,10) '$.Quantity');
   IF (SELECT COUNT(*) FROM @items) NOT BETWEEN 1 AND 100 OR EXISTS(SELECT 1 FROM @items WHERE ProductId IS NULL OR Quantity IS NULL OR Quantity<=0 OR Quantity>999999999999999.999 OR Quantity<>ROUND(Quantity,3)) OR EXISTS(SELECT ProductId FROM @items GROUP BY ProductId HAVING COUNT(*)>1)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF EXISTS(SELECT 1 FROM @items i LEFT JOIN dbo.Products p ON p.Id=i.ProductId AND (p.Active=1 OR @SalesReturnId IS NOT NULL) WHERE p.Id IS NULL)
      THROW 51007,'Enter unique active products and positive quantities with up to three decimals.',1;
   IF @Kind=1 AND EXISTS(SELECT 1 FROM @items i JOIN dbo.StockBalances b ON b.ProductId=i.ProductId AND b.BranchId=@BranchId)
      THROW 51008,'Opening stock is allowed before the first stock movement only.',1;
   INSERT @delta SELECT @BranchId,p.Id,p.UnitId,CONVERT(decimal(18,3),CASE WHEN @Kind IN(3,5,6,7) THEN -i.Quantity ELSE i.Quantity END)
      FROM @items i JOIN dbo.Products p ON p.Id=i.ProductId;
   IF @Kind=7 INSERT @delta SELECT @DestinationId,ProductId,UnitId,-Quantity FROM @delta WHERE BranchId=@BranchId;
 END;
 IF NOT EXISTS(SELECT 1 FROM @delta) THROW 51001,'Invalid stock voucher.',1;
 IF EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.Branches b ON b.Id=d.BranchId AND b.Active=1 WHERE b.Id IS NULL OR (@admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=d.BranchId)))
    THROW 51004,'Branch access denied.',1;
 IF EXISTS(SELECT 1 FROM @delta d JOIN dbo.StockBalances b ON b.ProductId=d.ProductId WHERE b.UnitId<>d.UnitId)
    THROW 51009,'Product unit does not match existing stock.',1;
 IF @negative=0 AND EXISTS(SELECT 1 FROM @delta d LEFT JOIN dbo.StockBalances b ON b.BranchId=d.BranchId AND b.ProductId=d.ProductId WHERE COALESCE(b.Quantity,0)+d.Quantity<0)
    THROW 51010,'Insufficient available stock.',1;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@text nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=0;
 IF @next IS NULL OR @next>=999999999 THROW 51011,'Configure available stock document numbering.',1;
 SET @text=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@text) THEN @digits-LEN(@text) ELSE 0 END)+@text;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=0;
 INSERT dbo.StockVouchers(BranchId,DestinationId,Kind,Number,RequestToken,OriginalId,Note,UserId,PostedUtc)
 VALUES(@BranchId,@DestinationId,@Kind,@number,@Token,@OriginalId,@Note,@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE b SET Quantity=b.Quantity+d.Quantity FROM dbo.StockBalances b JOIN @delta d ON d.BranchId=b.BranchId AND d.ProductId=b.ProductId;
 INSERT dbo.StockBalances(BranchId,ProductId,UnitId,Quantity)
 SELECT d.BranchId,d.ProductId,d.UnitId,d.Quantity FROM @delta d WHERE NOT EXISTS(SELECT 1 FROM dbo.StockBalances b WHERE b.BranchId=d.BranchId AND b.ProductId=d.ProductId);
 INSERT dbo.StockMovements(VoucherId,BranchId,ProductId,UnitId,Quantity) SELECT @id,BranchId,ProductId,UnitId,Quantity FROM @delta;
 SET @VoucherId=@id;
END
""";
        var job = """
ALTER PROCEDURE dbo.UpdateJobEstimate
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Action int,
 @ServiceId int=NULL,@ProductId int=NULL,@Quantity decimal(28,9)=NULL,@Discount decimal(28,9)=NULL,@TaxId int=NULL,
 @LineId int=NULL,@TechnicianId int=NULL,@Note nvarchar(1000)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @status int,@approval bit,@estimate bit,@assign bit,@inspect bit,@parts bit,@vat bit,@tech int,@newStatus int,@autoDeduct bit,@jobNumber nvarchar(32);
 SELECT @approval=CustomerApproval,@estimate=EstimateQuotation,@assign=TechnicianAssignment,@inspect=VehicleInspection,@parts=CASE WHEN SpareParts=1 AND Inventory=1 THEN 1 ELSE 0 END,@vat=Vat,@autoDeduct=AutoDeductParts
 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Vehicle=1 AND Customer=1;
 IF @estimate IS NULL THROW 52200,'Job cards disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=CASE WHEN @Action IN(4,5,12) THEN N'JobCards.Approve' ELSE N'JobCards.Edit' END))))
 THROW 52201,'Job access denied.',1;
 SELECT @status=Status,@tech=TechnicianId,@jobNumber=Number FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK)
 WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 SET @newStatus=@status;
 IF @Action=1
 BEGIN
   IF @status NOT IN(1,2,3) OR (@inspect=1 AND @status=1) THROW 52203,'Complete required inspection first.',1;
   IF (@ServiceId IS NULL AND @ProductId IS NULL) OR (@ServiceId IS NOT NULL AND @ProductId IS NOT NULL)
   OR @Quantity IS NULL OR @Quantity<=0 OR @Quantity>999999 OR @Quantity<>ROUND(@Quantity,3)
   OR @Discount IS NULL OR @Discount<0 OR @Discount<>ROUND(@Discount,3) THROW 52204,'Invalid estimate line.',1;
   DECLARE @name nvarchar(150),@rate decimal(18,3),@labour decimal(18,3)=0,@tax decimal(7,3)=0,@net decimal(18,3),@taxAmount decimal(18,3);
   IF @ServiceId IS NOT NULL
     SELECT @name=s.Name,@rate=s.ServicePrice,@labour=s.LabourCharge FROM dbo.GarageServices s CROSS JOIN dbo.ModuleSettings m WHERE s.Id=@ServiceId AND s.Active=1 AND m.Id=1 AND CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1;
   ELSE IF @parts=1 SELECT @name=Name,@rate=SellingPrice FROM dbo.Products WHERE Id=@ProductId AND Active=1;
   IF @name IS NULL THROW 52204,'Select an active enabled service or part.',1;
   IF @TaxId IS NOT NULL
   BEGIN
     SET @tax=NULL;
     IF @vat=1 SELECT @tax=Rate FROM dbo.Lookups WHERE Id=@TaxId AND Active=1 AND Kind=2 AND Rate BETWEEN 0 AND 100;
     IF @tax IS NULL THROW 52204,'Invalid tax.',1;
   END;
   SET @net=CONVERT(decimal(18,3),ROUND(@Quantity*(@rate+@labour),3)-@Discount);
   IF @net<0 THROW 52204,'Discount exceeds amount.',1;
   SET @taxAmount=CONVERT(decimal(18,3),ROUND(@net*@tax/100,3));
   INSERT dbo.JobEstimateLines(JobCardId,ServiceId,ProductId,Description,Quantity,ServiceRate,LabourRate,Discount,TaxId,TaxRate,NetAmount,TaxAmount)
   VALUES(@JobId,@ServiceId,@ProductId,@name,@Quantity,@rate,@labour,@Discount,@TaxId,@tax,@net,@taxAmount);
   SET @newStatus=3;
 END
 ELSE IF @Action=2 AND @status=3
 BEGIN
   DELETE dbo.JobEstimateLines WHERE Id=@LineId AND JobCardId=@JobId;
   IF @@ROWCOUNT<>1 THROW 52204,'Line missing.',1;
 END
 ELSE IF @Action=3 AND @status=3
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ServiceId IS NOT NULL) THROW 52204,'Add a service first.',1;
   IF EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId CROSS JOIN dbo.ModuleSettings m
    WHERE l.JobCardId=@JobId AND m.Id=1 AND (s.Active=0 OR NOT(CASE s.Module WHEN 1 THEN m.GeneralService WHEN 2 THEN m.Mechanical WHEN 3 THEN m.Electrical WHEN 4 THEN m.ComputerDiagnosis WHEN 5 THEN m.AirConditioning WHEN 6 THEN m.TyreWheel WHEN 7 THEN m.Battery WHEN 8 THEN m.BodyPaint WHEN 9 THEN m.WashDetailing WHEN 10 THEN m.MobileGarage ELSE 0 END=1)))
    OR (@parts=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL))
    OR (@vat=0 AND EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND TaxId IS NOT NULL))
    THROW 52204,'Estimate contains disabled items or tax.',1;
   SET @newStatus=CASE WHEN @approval=1 THEN 4 ELSE 5 END;
 END
 ELSE IF @Action=4 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=5;
 ELSE IF @Action=5 AND @status=4 AND @approval=1 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=3;
 ELSE IF @Action=6 AND @status=5 AND @assign=1
 BEGIN
   IF NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@TechnicianId AND Active=1) THROW 52204,'Select active technician.',1;
   SET @tech=@TechnicianId;
 END
 ELSE IF @Action=7 AND @status=5
 BEGIN
   IF @assign=1 AND NOT EXISTS(SELECT 1 FROM dbo.Technicians WHERE Id=@tech AND Active=1) THROW 52204,'Assign technician.',1;
   SET @newStatus=6;
 END
 ELSE IF @Action=8 AND @status=6 SET @newStatus=7;
 ELSE IF @Action=9 AND @status=7 SET @newStatus=6;
 ELSE IF (@Action=10 AND @status=6) OR (@Action=14 AND @status IN(6,7))
 BEGIN
   DECLARE @hasParts bit=CASE WHEN EXISTS(SELECT 1 FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL) THEN 1 ELSE 0 END;
   DECLARE @issued bit=CASE WHEN EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@JobId) THEN 1 ELSE 0 END;
   IF @Action=14 AND (@hasParts=0 OR @issued=1) THROW 52205,'No outstanding parts to issue.',1;
   IF @hasParts=1 AND @issued=0
   BEGIN
     IF @parts=0 OR (@Action=10 AND @autoDeduct=0) THROW 52205,'Issue the approved parts before completion.',1;
     -- The stock core also requires Inventory.View/Add/Post, active products, branch membership and valid stock.
     DECLARE @stockLines nvarchar(max)=(SELECT ProductId,Quantity FROM dbo.JobEstimateLines WHERE JobCardId=@JobId AND ProductId IS NOT NULL FOR JSON PATH);
     DECLARE @stockToken uniqueidentifier=NEWID(),@stockId int,@stockNote nvarchar(250)=N'Job parts issue '+@jobNumber;
     EXEC dbo.PostStockVoucherCore @BranchId=@BranchId,@Kind=3,@UserId=@UserId,@Token=@stockToken,
          @Note=@stockNote,@Lines=@stockLines,@VoucherId=@stockId OUTPUT;
     INSERT dbo.JobPartsIssues(JobCardId,StockVoucherId) VALUES(@JobId,@stockId);
     INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
       VALUES(@UserId,@JobId,N'JobCard',N'Job parts issued',CONVERT(nvarchar(20),@stockId),SYSUTCDATETIME());
   END
   IF @Action=10 SET @newStatus=8;
 END
 ELSE IF @Action=11 AND @status=8 AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=9;
 ELSE IF @Action=12 AND @status IN(1,2,3,4,5) AND NULLIF(LTRIM(RTRIM(@Note)),N'') IS NOT NULL SET @newStatus=12;
 ELSE IF @Action=13 AND @status=9 SET @newStatus=10;
 ELSE THROW 52203,'Invalid status transition.',1;
 UPDATE dbo.JobCards SET Status=@newStatus,TechnicianId=@tech,Notes=COALESCE(NULLIF(LTRIM(RTRIM(@Note)),N''),Notes) WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Job workflow '+CONVERT(nvarchar(10),@Action),@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""";
        foreach(var sql in new[]{stock,job})
            migrationBuilder.Sql("EXEC(N'" + sql.Replace("'", "''") + "');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Restore a verified backup; preserve issued parts and stock history.");
}
