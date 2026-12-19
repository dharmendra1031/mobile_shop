using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209133000_CashDayClosing")]
public sealed class CashDayClosing : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.CashDays(
 Id int IDENTITY CONSTRAINT PK_CashDays PRIMARY KEY,BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 BusinessDate date NOT NULL,OpeningAmount decimal(18,3) NOT NULL CHECK(OpeningAmount>=0),
 OpenedBy int NOT NULL REFERENCES dbo.Users(UserId),OpenedUtc datetime2 NOT NULL,Note nvarchar(250) NOT NULL
);
CREATE UNIQUE INDEX UX_CashDays_BranchDate ON dbo.CashDays(BranchId,BusinessDate);
CREATE TABLE dbo.CashClosures(
 Id int IDENTITY CONSTRAINT PK_CashClosures PRIMARY KEY,CashDayId int NOT NULL REFERENCES dbo.CashDays(Id),
 InAmount decimal(28,3) NOT NULL CHECK(InAmount>=0),OutAmount decimal(28,3) NOT NULL CHECK(OutAmount>=0),
 ActivityCount bigint NOT NULL CHECK(ActivityCount>=0),ExpectedAmount decimal(28,3) NOT NULL,
 CountedAmount decimal(18,3) NOT NULL CHECK(CountedAmount>=0),Note nvarchar(250) NOT NULL,
 ClosedBy int NOT NULL REFERENCES dbo.Users(UserId),ClosedUtc datetime2 NOT NULL
);
CREATE INDEX IX_CashClosures_Day ON dbo.CashClosures(CashDayId,Id DESC);
""");
        var totals = """
CREATE FUNCTION dbo.CashDayTotals(@BranchId int,@BusinessDate date)
RETURNS TABLE AS RETURN
(
 SELECT CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN x.Amount>0 THEN x.Amount ELSE 0 END),0)) InAmount,
        CONVERT(decimal(28,3),COALESCE(SUM(CASE WHEN x.Amount<0 THEN -x.Amount ELSE 0 END),0)) OutAmount,COUNT_BIG(*) ActivityCount
 FROM (SELECT DATEADD(hour,-3,CONVERT(datetime2,@BusinessDate)) StartUtc,DATEADD(hour,21,CONVERT(datetime2,@BusinessDate)) EndUtc) d
 CROSS APPLY(
  SELECT CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END) Amount
  FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
  WHERE i.BranchId=@BranchId AND p.PaymentCode=N'CASH' AND p.PostedUtc>=d.StartUtc AND p.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL THEN -p.Amount ELSE p.Amount END)
  FROM dbo.SupplierPayments p JOIN dbo.Lookups t ON t.Id=p.PaymentTypeId
  WHERE p.BranchId=@BranchId AND t.Code=N'CASH' AND p.PostedUtc>=d.StartUtc AND p.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),r.RefundAmount)
  FROM dbo.PurchaseReturns r JOIN dbo.Lookups t ON t.Id=r.RefundPaymentTypeId
  WHERE r.BranchId=@BranchId AND r.RefundAmount>0 AND t.Code=N'CASH' AND r.PostedUtc>=d.StartUtc AND r.PostedUtc<d.EndUtc
  UNION ALL
  SELECT CONVERT(decimal(28,3),CASE WHEN e.OriginalId IS NULL THEN -e.Amount ELSE e.Amount END)
  FROM dbo.Expenses e JOIN dbo.Lookups t ON t.Id=e.PaymentTypeId
  WHERE e.BranchId=@BranchId AND t.Code=N'CASH' AND e.PostedUtc>=d.StartUtc AND e.PostedUtc<d.EndUtc
 ) x
)
""";
        var post = """
CREATE PROCEDURE dbo.PostCashDay
 @BranchId int,@UserId int,@BusinessDate date,@Action int,@Amount decimal(28,9),@Note nvarchar(250),
 @PriorCloseId int=NULL,@ConfirmedExpected decimal(28,3)=NULL,@ConfirmedCount bigint=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action NOT IN(1,2) OR @BusinessDate IS NULL OR @BusinessDate<'19000101'
 OR @BusinessDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())) OR @Amount IS NULL OR @Amount<0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 52600,'Check cash date, counted amount and reason.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:CashDay',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 52601,'Cash book busy. Retry.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Accounting=1 AND SpareParts=1) THROW 52602,'Cash book disabled.',1;
 DECLARE @role int,@admin bit=0,@permission nvarchar(60)=CASE WHEN @Action=1 THEN N'CashBook.Add' ELSE N'CashBook.Post' END;
 SELECT @role=u.RoleId,@admin=CASE WHEN r.NormalizedName=N'ADMIN' THEN 1 ELSE 0 END FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME());
 IF @role IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'CashBook.View'),(@permission)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions rp WHERE rp.RoleId=@role AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
 THROW 52603,'Cash book access denied.',1;
 DECLARE @day int,@opening decimal(18,3);
 SELECT @day=Id,@opening=OpeningAmount FROM dbo.CashDays WITH(UPDLOCK,HOLDLOCK) WHERE BranchId=@BranchId AND BusinessDate=@BusinessDate;
 IF @Action=1
 BEGIN
  IF @day IS NOT NULL THROW 52604,'Cash opening already recorded.',1;
  INSERT dbo.CashDays(BranchId,BusinessDate,OpeningAmount,OpenedBy,OpenedUtc,Note) VALUES(@BranchId,@BusinessDate,@Amount,@UserId,SYSUTCDATETIME(),@Note);
  SET @day=CONVERT(int,SCOPE_IDENTITY());
  INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@day,N'CashDay',N'Cash opening posted',@Note,SYSUTCDATETIME());
 END
 ELSE
 BEGIN
  IF @day IS NULL THROW 52604,'Record an actual cash opening first.',1;
  DECLARE @previous int,@prevIn decimal(28,3),@prevOut decimal(28,3),@prevCount bigint,@prevCash decimal(18,3);
  SELECT TOP(1) @previous=Id,@prevIn=InAmount,@prevOut=OutAmount,@prevCount=ActivityCount,@prevCash=CountedAmount FROM dbo.CashClosures WITH(UPDLOCK,HOLDLOCK) WHERE CashDayId=@day ORDER BY Id DESC;
  IF ISNULL(@previous,0)<>ISNULL(@PriorCloseId,0) THROW 52605,'Cash closing changed. Reload.',1;
  IF @previous IS NOT NULL AND @admin=0 AND NOT EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE RoleId=@role AND ClaimType=N'garage.permission' AND ClaimValue=N'CashBook.Approve') THROW 52603,'Revised closing requires approval permission.',1;
  DECLARE @cashIn decimal(28,3),@cashOut decimal(28,3),@count bigint,@expected decimal(28,3);
  SELECT @cashIn=InAmount,@cashOut=OutAmount,@count=ActivityCount FROM dbo.CashDayTotals(@BranchId,@BusinessDate);
  SET @expected=CONVERT(decimal(28,3),@opening+@cashIn-@cashOut);
  IF @ConfirmedExpected IS NULL OR @ConfirmedCount IS NULL OR @ConfirmedExpected<>@expected OR @ConfirmedCount<>@count THROW 52605,'Cash activity changed. Review again.',1;
  IF @previous IS NOT NULL AND @prevIn=@cashIn AND @prevOut=@cashOut AND @prevCount=@count AND @prevCash=@Amount THROW 52604,'Identical closing already recorded.',1;
  INSERT dbo.CashClosures(CashDayId,InAmount,OutAmount,ActivityCount,ExpectedAmount,CountedAmount,Note,ClosedBy,ClosedUtc)
  VALUES(@day,@cashIn,@cashOut,@count,@expected,@Amount,@Note,@UserId,SYSUTCDATETIME());
  DECLARE @closeId int=CONVERT(int,SCOPE_IDENTITY());
  INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@closeId,N'CashClosure',CASE WHEN @previous IS NULL THEN N'Cash closing posted' ELSE N'Cash closing revised' END,@Note,SYSUTCDATETIME());
 END;
 COMMIT; SELECT @day;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""";
        foreach(var sql in new[]{totals,post}) migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve cash opening and closing history.");
}
