using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210017000_WorkshopExpenseAttribution")]
public sealed class WorkshopExpenseAttribution:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.Sql("""
CREATE TABLE dbo.WorkshopExpenseAttributions(
 Id int IDENTITY PRIMARY KEY,
 ExpenseId int NOT NULL REFERENCES dbo.Expenses(Id),
 InvoiceId int NULL REFERENCES dbo.SalesInvoices(Id),
 Scope int NOT NULL CHECK(Scope BETWEEN 1 AND 4),
 GarageAmount decimal(18,3) NOT NULL CHECK(GarageAmount>=0),
 AttributedBy int NOT NULL REFERENCES dbo.Users(UserId),
 AttributedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 Note nvarchar(250) NOT NULL,
 RevokedBy int NULL REFERENCES dbo.Users(UserId),
 RevokedUtc datetime2 NULL,
 RevokeNote nvarchar(250) NULL,
 CONSTRAINT CK_WorkshopExpenseAttributions_Scope CHECK(
 (Scope=1 AND InvoiceId IS NOT NULL AND GarageAmount>0) OR (Scope=2 AND InvoiceId IS NULL AND GarageAmount>0)
 OR (Scope IN(3,4) AND InvoiceId IS NULL AND GarageAmount=0)),
 CONSTRAINT CK_WorkshopExpenseAttributions_Revoke CHECK(
 (RevokedBy IS NULL AND RevokedUtc IS NULL AND RevokeNote IS NULL) OR
 (RevokedBy IS NOT NULL AND RevokedUtc IS NOT NULL AND RevokeNote IS NOT NULL))
);
CREATE UNIQUE INDEX UX_WorkshopExpenseAttributions_Active ON dbo.WorkshopExpenseAttributions(ExpenseId) WHERE RevokedUtc IS NULL;
CREATE INDEX IX_WorkshopExpenseAttributions_Invoice ON dbo.WorkshopExpenseAttributions(InvoiceId) WHERE InvoiceId IS NOT NULL;

""");
  var sql="""
CREATE PROCEDURE dbo.RecordWorkshopExpenseAttribution
 @BranchId int,@UserId int,@ExpenseId int,@Scope int,@GarageAmount decimal(28,9),@InvoiceNumber nvarchar(32)=NULL,@Note nvarchar(250),@RevokeId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL OR (@RevokeId IS NULL AND
 (@Scope IS NULL OR @Scope NOT BETWEEN 1 AND 4 OR @GarageAmount IS NULL OR @GarageAmount<0 OR @GarageAmount<>ROUND(@GarageAmount,3)))
 THROW 51606,'Enter attribution reason and valid amount.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@invoice int,@amount decimal(18,3);
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51606,'Sales busy.',1;
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:Expenses',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51606,'Expenses busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND Accounting=1 AND JobCard=1 AND Sales=1 AND Reports=1)
 THROW 51603,'Workshop expense attribution disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT 1 FROM (VALUES(N'Expenses.View'),(N'Expenses.Post'),(N'Sales.View'),(N'JobCards.View'),(N'Reports.View'),
 (CASE WHEN @RevokeId IS NULL THEN N'Expenses.Add' ELSE N'Expenses.Reverse' END)) x(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=x.Permission)))))
 THROW 51604,'Attribution access denied.',1;
 SELECT @amount=e.Amount FROM dbo.Expenses e WITH(UPDLOCK,HOLDLOCK) WHERE e.Id=@ExpenseId AND e.BranchId=@BranchId AND e.OriginalId IS NULL;
 IF @amount IS NULL OR EXISTS(SELECT 1 FROM dbo.CommissionApprovals WHERE ExpenseId=@ExpenseId OR ReverseExpenseId=@ExpenseId)
 THROW 51606,'Only original non-commission expenses can be classified.',1;
 IF @RevokeId IS NOT NULL
 BEGIN
  UPDATE dbo.WorkshopExpenseAttributions SET RevokedBy=@UserId,RevokedUtc=SYSUTCDATETIME(),RevokeNote=LTRIM(RTRIM(@Note))
  WHERE Id=@RevokeId AND ExpenseId=@ExpenseId AND RevokedUtc IS NULL;
  IF @@ROWCOUNT<>1 THROW 51606,'Classification changed. Reload.',1;
 END
 ELSE
 BEGIN
  IF EXISTS(SELECT 1 FROM dbo.WorkshopExpenseAttributions WHERE ExpenseId=@ExpenseId AND RevokedUtc IS NULL)
   OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@ExpenseId)
   OR (@Scope IN(1,2) AND (@GarageAmount<=0 OR @GarageAmount>@amount))
   OR (@Scope IN(3,4) AND @GarageAmount<>0)
   OR (@Scope<>1 AND NULLIF(LTRIM(RTRIM(@InvoiceNumber)),N'') IS NOT NULL)
  THROW 51606,'Check classification, amount and original expense.',1;
  IF @Scope=1
  BEGIN
   SELECT @invoice=i.Id FROM dbo.SalesInvoices i JOIN dbo.JobCards j ON j.Id=i.JobCardId AND j.BranchId=i.BranchId
    WHERE i.BranchId=@BranchId AND i.Number=LTRIM(RTRIM(@InvoiceNumber));
   IF @invoice IS NULL THROW 51606,'Select an existing workshop invoice in this branch.',1;
  END;
  INSERT dbo.WorkshopExpenseAttributions(ExpenseId,InvoiceId,Scope,GarageAmount,AttributedBy,Note)
  VALUES(@ExpenseId,@invoice,@Scope,@GarageAmount,@UserId,LTRIM(RTRIM(@Note)));
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@ExpenseId,N'Expense',CASE WHEN @RevokeId IS NOT NULL THEN N'Workshop expense classification revoked' ELSE N'Workshop expense classified' END,
 (SELECT @invoice InvoiceId,@Scope Scope,@GarageAmount GarageAmount,@RevokeId RevokedId,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""";
  migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve expense classification history.");
}
