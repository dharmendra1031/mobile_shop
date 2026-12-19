using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
public partial class ExpenseEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.Expenses(
 Id int IDENTITY CONSTRAINT PK_Expenses PRIMARY KEY,
 BranchId int NOT NULL REFERENCES dbo.Branches(Id),
 Number nvarchar(32) NOT NULL,
 CategoryId int NOT NULL REFERENCES dbo.Lookups(Id),
 PaymentTypeId int NOT NULL REFERENCES dbo.Lookups(Id),
 ExpenseDate date NOT NULL,
 Amount decimal(18,3) NOT NULL CONSTRAINT CK_Expenses_Amount CHECK(Amount>0),
 Note nvarchar(250) NOT NULL,
 UserId int NOT NULL REFERENCES dbo.Users(UserId),
 PostedUtc datetime2 NOT NULL,
 RequestToken uniqueidentifier NOT NULL,
 OriginalId int NULL REFERENCES dbo.Expenses(Id)
);
CREATE UNIQUE INDEX UX_Expenses_Number ON dbo.Expenses(BranchId,Number);
CREATE UNIQUE INDEX UX_Expenses_Token ON dbo.Expenses(RequestToken);
CREATE UNIQUE INDEX UX_Expenses_Original ON dbo.Expenses(OriginalId) WHERE OriginalId IS NOT NULL;
CREATE INDEX IX_Expenses_BranchDate ON dbo.Expenses(BranchId,ExpenseDate DESC,Id DESC);
""");
        migrationBuilder.Sql("""
EXEC(N'CREATE PROCEDURE dbo.PostExpense
 @BranchId int,@UserId int,@Token uniqueidentifier,@ExpenseDate date,
 @CategoryId int=NULL,@PaymentTypeId int=NULL,@Amount decimal(28,9)=NULL,
 @Note nvarchar(250),@OriginalId int=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 THROW 51600,''Expense requires its own transaction.'',1;
 IF @Token IS NULL OR @Token=''00000000-0000-0000-0000-000000000000''
 OR @ExpenseDate IS NULL OR @ExpenseDate<''19000101'' OR @ExpenseDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
 OR NULLIF(LTRIM(RTRIM(@Note)),N'''') IS NULL
 THROW 51601,''Check expense date and description.'',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int;
 EXEC @lock=sys.sp_getapplock @Resource=N''GarageERP:Expenses'',@LockMode=''Exclusive'',@LockOwner=''Transaction'',@LockTimeout=10000;
 IF @lock<0 THROW 51602,''Expenses busy. Retry.'',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND (Garage=1 OR SpareParts=1))
 THROW 51603,''Expense accounting disabled.'',1;
 DECLARE @admin bit=0;
 IF EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N''ADMIN'') SET @admin=1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
 OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
 OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Expenses.View''),(N''Expenses.Post''),(CASE WHEN @OriginalId IS NULL THEN N''Expenses.Add'' ELSE N''Expenses.Reverse'' END)) p(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.UserRoles ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))
 THROW 51604,''User or branch access denied.'',1;
 IF EXISTS(SELECT 1 FROM dbo.Expenses WHERE RequestToken=@Token) THROW 51605,''Expense already posted.'',1;
 IF @OriginalId IS NULL
 BEGIN
   IF @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@CategoryId AND Kind=4 AND Active=1)
   OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N''CREDIT'')
     THROW 51606,''Check category, payment type and amount.'',1;
 END
 ELSE
 BEGIN
   SET @Amount=NULL;
   DECLARE @originalDate date;
   SELECT @CategoryId=CategoryId,@PaymentTypeId=PaymentTypeId,@Amount=Amount,@originalDate=ExpenseDate
   FROM dbo.Expenses WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
   IF @Amount IS NULL OR @ExpenseDate<@originalDate OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@OriginalId)
     THROW 51607,''Expense cannot be reversed.'',1;
 END;
 DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
 SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=11;
 IF @next IS NULL OR @next>=999999999 THROW 51608,''Configure expense numbering.'',1;
 SET @value=CONVERT(nvarchar(10),@next);
 SET @number=@prefix+REPLICATE(N''0'',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
 UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=11;
 INSERT dbo.Expenses(BranchId,Number,CategoryId,PaymentTypeId,ExpenseDate,Amount,Note,UserId,PostedUtc,RequestToken,OriginalId)
 VALUES(@BranchId,@number,@CategoryId,@PaymentTypeId,@ExpenseDate,@Amount,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token,@OriginalId);
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH;
END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF EXISTS(SELECT 1 FROM dbo.Expenses) THROW 51609,'Expense history exists. Restore a verified backup instead.',1;
DROP PROCEDURE dbo.PostExpense;
DROP TABLE dbo.Expenses;
""");
}
