using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261210012000_CommissionPayments")]
public sealed class CommissionPayments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
CREATE TABLE dbo.CommissionApprovals(
 Id int IDENTITY PRIMARY KEY,
 InvoiceId int NOT NULL REFERENCES dbo.JobCommissionTerms(InvoiceId),
 Amount decimal(18,3) NOT NULL CHECK(Amount>0),
 Status int NOT NULL CHECK(Status BETWEEN 1 AND 4),
 RequestToken uniqueidentifier NOT NULL UNIQUE,
 ApprovedBy int NOT NULL REFERENCES dbo.Users(UserId),
 ApprovedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
 Note nvarchar(250) NOT NULL,
 ExpenseId int NULL REFERENCES dbo.Expenses(Id),
 ReverseExpenseId int NULL REFERENCES dbo.Expenses(Id),
 CancelledBy int NULL REFERENCES dbo.Users(UserId),
 CancelledUtc datetime2 NULL,
 CancelReason nvarchar(250) NULL,
 RowVersion rowversion NOT NULL,
 CONSTRAINT CK_CommissionApprovals_Status CHECK(
 (Status=1 AND ExpenseId IS NULL AND ReverseExpenseId IS NULL AND CancelledBy IS NULL AND CancelledUtc IS NULL AND CancelReason IS NULL)
 OR (Status=2 AND ExpenseId IS NOT NULL AND ReverseExpenseId IS NULL AND CancelledBy IS NULL AND CancelledUtc IS NULL AND CancelReason IS NULL)
 OR (Status=3 AND ExpenseId IS NULL AND ReverseExpenseId IS NULL AND CancelledBy IS NOT NULL AND CancelledUtc IS NOT NULL AND CancelReason IS NOT NULL)
 OR (Status=4 AND ExpenseId IS NOT NULL AND ReverseExpenseId IS NOT NULL AND CancelledBy IS NULL AND CancelledUtc IS NULL AND CancelReason IS NULL))
);
CREATE UNIQUE INDEX UX_CommissionApprovals_Open ON dbo.CommissionApprovals(InvoiceId) WHERE Status<>3 AND Status<>4;
CREATE UNIQUE INDEX UX_CommissionApprovals_Expense ON dbo.CommissionApprovals(ExpenseId) WHERE ExpenseId IS NOT NULL;
CREATE UNIQUE INDEX UX_CommissionApprovals_Reverse ON dbo.CommissionApprovals(ReverseExpenseId) WHERE ReverseExpenseId IS NOT NULL;
""");
        foreach(var sql in new[]{"""
CREATE VIEW dbo.CommissionCandidates AS
SELECT i.Id InvoiceId,i.BranchId,i.JobCardId,i.Number InvoiceNumber,i.PostedUtc,c.TechnicianId,t.Name Technician,c.Basis,c.Rate,
 CONVERT(decimal(18,3),ROUND(COALESCE(a.Amount,0)*c.Rate/100,3)) Amount
FROM dbo.JobCommissionTerms c JOIN dbo.SalesInvoices i ON i.Id=c.InvoiceId JOIN dbo.Technicians t ON t.Id=c.TechnicianId
CROSS APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE terms.Basis WHEN 1 THEN
 CASE WHEN l.NetAmount>0 THEN n.Labour-dbo.SalesReturnAllocation(n.Labour,l.NetAmount,CONVERT(decimal(18,3),COALESCE(q.Returned,0))) ELSE 0 END
 ELSE l.NetAmount-COALESCE(q.Returned,0) END)) Amount
 FROM dbo.SalesLines l JOIN dbo.JobCommissionTerms terms ON terms.InvoiceId=l.InvoiceId
 CROSS APPLY(SELECT CASE WHEN l.Rate>0 THEN dbo.SalesReturnAllocation(l.NetAmount,l.Rate,l.LabourRate) ELSE CONVERT(decimal(18,3),0) END Labour) n
 OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),r.NetAmount)) Returned FROM dbo.SalesReturnLines r JOIN dbo.SalesReturns h ON h.Id=r.ReturnId
 WHERE r.LineId=l.Id AND h.InvoiceId=i.Id AND h.BranchId=i.BranchId) q
 WHERE l.InvoiceId=i.Id AND l.ServiceId IS NOT NULL) a;
""","""
CREATE PROCEDURE dbo.RecordCommissionApproval
 @BranchId int,@UserId int,@InvoiceId int,@Action int,@Note nvarchar(250),@Token uniqueidentifier=NULL,@Id int=NULL,@Version binary(8)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Action NOT IN(1,2) OR @Action IS NULL OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL THROW 51606,'Check commission request.',1;
 SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
 BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @lock int,@amount decimal(18,3);
 EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
 IF @lock<0 THROW 51602,'Sales busy.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND JobCard=1 AND TechnicianAssignment=1 AND Accounting=1 AND Sales=1 AND Reports=1)
 THROW 51603,'Commission accounting disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND r.NormalizedName<>N'TECHNICIAN'
 AND (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND NOT EXISTS(SELECT req.Permission FROM (VALUES(N'Expenses.View'),(N'Expenses.Post'),(CASE WHEN @Action=1 THEN N'Expenses.Add' ELSE N'Expenses.Reverse' END),(N'Sales.View'),(N'JobCards.View'),(N'Reports.View')) req(Permission)
 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission)))))
 THROW 51604,'Commission access denied.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices i JOIN dbo.JobCommissionTerms c ON c.InvoiceId=i.Id WHERE i.Id=@InvoiceId AND i.BranchId=@BranchId)
 THROW 51606,'Commission source unavailable.',1;
 IF @Action=1
 BEGIN
   SELECT @amount=Amount FROM dbo.CommissionCandidates WHERE InvoiceId=@InvoiceId AND BranchId=@BranchId;
   IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000' OR @amount IS NULL OR @amount<=0 OR EXISTS(SELECT 1 FROM dbo.CommissionApprovals WHERE InvoiceId=@InvoiceId AND Status IN(1,2))
   THROW 51606,'Commission unavailable or already approved.',1;
   INSERT dbo.CommissionApprovals(InvoiceId,Amount,Status,RequestToken,ApprovedBy,Note) VALUES(@InvoiceId,@amount,1,@Token,@UserId,LTRIM(RTRIM(@Note)));
   SET @Id=CONVERT(int,SCOPE_IDENTITY());
 END
 ELSE
 BEGIN
   UPDATE dbo.CommissionApprovals SET Status=3,CancelledBy=@UserId,CancelledUtc=SYSUTCDATETIME(),CancelReason=LTRIM(RTRIM(@Note))
   WHERE Id=@Id AND InvoiceId=@InvoiceId AND Status=1 AND RowVersion=@Version;
   IF @@ROWCOUNT<>1 THROW 51607,'Commission approval changed or already paid.',1;
 END;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@Id,N'CommissionApproval',CASE @Action WHEN 1 THEN N'Commission approved' ELSE N'Commission cancelled' END,@Note,SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END
""","""
ALTER PROCEDURE dbo.PostExpense
             @BranchId int,@UserId int,@Token uniqueidentifier,@ExpenseDate date,
             @CategoryId int=NULL,@PaymentTypeId int=NULL,@Amount decimal(28,9)=NULL,
             @Note nvarchar(250),@OriginalId int=NULL,@CommissionId int=NULL,@CommissionVersion binary(8)=NULL,@CommissionReverse bit=0
            AS
            BEGIN
             SET NOCOUNT ON; SET XACT_ABORT ON;
             IF @@TRANCOUNT<>0 THROW 51600,'Expense requires its own transaction.',1;
             IF @Token IS NULL OR @Token='00000000-0000-0000-0000-000000000000'
             OR @ExpenseDate IS NULL OR @ExpenseDate<'19000101' OR @ExpenseDate>CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()))
             OR NULLIF(LTRIM(RTRIM(@Note)),N'') IS NULL
             THROW 51601,'Check expense date and description.',1;
             SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
             BEGIN TRY
             BEGIN TRANSACTION;
             DECLARE @lock int;
             IF @CommissionId IS NOT NULL
             BEGIN
               EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:SalesDocuments',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
               IF @lock<0 THROW 51602,'Sales busy.',1;
             END;
             EXEC @lock=sys.sp_getapplock @Resource=N'GarageERP:Expenses',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
             IF @lock<0 THROW 51602,'Expenses busy. Retry.',1;
             IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Accounting=1 AND (Garage=1 OR SpareParts=1))
             THROW 51603,'Expense accounting disabled.',1;
             IF @CommissionId IS NOT NULL
             BEGIN
               IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND Garage=1 AND JobCard=1 AND TechnicianAssignment=1 AND Accounting=1 AND Sales=1 AND Reports=1)
               THROW 51603,'Commission accounting disabled.',1;
               DECLARE @commissionAmount decimal(18,3),@commissionExpense int;
               SELECT @commissionAmount=a.Amount,@commissionExpense=a.ExpenseId
               FROM dbo.CommissionApprovals a WITH(UPDLOCK,HOLDLOCK) JOIN dbo.SalesInvoices i ON i.Id=a.InvoiceId
               WHERE a.Id=@CommissionId AND a.RowVersion=@CommissionVersion AND i.BranchId=@BranchId AND a.Status=CASE WHEN @CommissionReverse=1 THEN 2 ELSE 1 END;
               IF @commissionAmount IS NULL OR @OriginalId IS NOT NULL THROW 51607,'Commission changed. Reload.',1;
               IF @CommissionReverse=1 SET @OriginalId=@commissionExpense;
               ELSE SET @Amount=@commissionAmount;
               IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND r.NormalizedName<>N'TECHNICIAN'
                 AND (r.NormalizedName=N'ADMIN' OR NOT EXISTS(SELECT req.Permission FROM (VALUES(N'Sales.View'),(N'JobCards.View'),(N'Reports.View')) req(Permission)
                 WHERE NOT EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=req.Permission))))
                 THROW 51604,'Commission access denied.',1;
             END
             ELSE IF @OriginalId IS NOT NULL AND EXISTS(SELECT 1 FROM dbo.CommissionApprovals WHERE ExpenseId=@OriginalId)
               THROW 51607,'Reverse commission from commission history.',1;
             DECLARE @admin bit=0;
             IF EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.Roles r ON r.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND r.NormalizedName=N'ADMIN') SET @admin=1;
             IF NOT EXISTS(SELECT 1 FROM dbo.Users WHERE UserId=@UserId AND (LockoutEnd IS NULL OR LockoutEnd<=SYSUTCDATETIME()))
             OR NOT EXISTS(SELECT 1 FROM dbo.Branches b WHERE b.Id=@BranchId AND b.Active=1 AND (@admin=1 OR EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=@UserId AND ub.BranchId=b.Id)))
             OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N'Expenses.View'),(N'Expenses.Post'),(CASE WHEN @OriginalId IS NULL THEN N'Expenses.Add' ELSE N'Expenses.Reverse' END)) p(Permission)
             WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N'garage.permission' AND rp.ClaimValue=p.Permission)))
             THROW 51604,'User or branch access denied.',1;
             IF EXISTS(SELECT 1 FROM dbo.Expenses WHERE RequestToken=@Token) THROW 51605,'Expense already posted.',1;
             IF @OriginalId IS NULL
             BEGIN
               IF @Amount IS NULL OR @Amount<=0 OR @Amount>999999999999999.999 OR @Amount<>ROUND(@Amount,3)
               OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@CategoryId AND Kind=4 AND Active=1)
               OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@PaymentTypeId AND Kind=1 AND Active=1 AND Code<>N'CREDIT')
                 THROW 51606,'Check category, payment type and amount.',1;
             END
             ELSE
             BEGIN
               SET @Amount=NULL;
               DECLARE @originalDate date;
               SELECT @CategoryId=CategoryId,@PaymentTypeId=PaymentTypeId,@Amount=Amount,@originalDate=ExpenseDate
               FROM dbo.Expenses WHERE Id=@OriginalId AND BranchId=@BranchId AND OriginalId IS NULL;
               IF @Amount IS NULL OR @ExpenseDate<@originalDate OR EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@OriginalId)
                 THROW 51607,'Expense cannot be reversed.',1;
             END;
             DECLARE @prefix nvarchar(16),@next int,@digits int,@number nvarchar(32),@value nvarchar(10);
             SELECT @prefix=Prefix,@next=NextNumber,@digits=Digits FROM dbo.DocumentSeries WITH(UPDLOCK) WHERE BranchId=@BranchId AND Kind=11;
             IF @next IS NULL OR @next>=999999999 THROW 51608,'Configure expense numbering.',1;
             SET @value=CONVERT(nvarchar(10),@next);
             SET @number=@prefix+REPLICATE(N'0',CASE WHEN @digits>LEN(@value) THEN @digits-LEN(@value) ELSE 0 END)+@value;
             UPDATE dbo.DocumentSeries SET NextNumber=NextNumber+1 WHERE BranchId=@BranchId AND Kind=11;
             INSERT dbo.Expenses(BranchId,Number,CategoryId,PaymentTypeId,ExpenseDate,Amount,Note,UserId,PostedUtc,RequestToken,OriginalId)
             VALUES(@BranchId,@number,@CategoryId,@PaymentTypeId,@ExpenseDate,@Amount,LTRIM(RTRIM(@Note)),@UserId,SYSUTCDATETIME(),@Token,@OriginalId);
             DECLARE @expenseId int=CONVERT(int,SCOPE_IDENTITY());
             IF @CommissionId IS NOT NULL
             BEGIN
               IF @CommissionReverse=1 UPDATE dbo.CommissionApprovals SET Status=4,ReverseExpenseId=@expenseId WHERE Id=@CommissionId;
               ELSE UPDATE dbo.CommissionApprovals SET Status=2,ExpenseId=@expenseId WHERE Id=@CommissionId;
               INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
               VALUES(@UserId,@CommissionId,N'CommissionApproval',CASE WHEN @CommissionReverse=1 THEN N'Commission payment reversed' ELSE N'Commission paid' END,CONVERT(nvarchar(20),@expenseId),SYSUTCDATETIME());
             END;
             INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc) VALUES(@UserId,@expenseId,N'Expense',CASE WHEN @OriginalId IS NULL THEN N'Expense posted' ELSE N'Expense reversed' END,(SELECT @BranchId BranchId,@number Number,@ExpenseDate ExpenseDate,@CategoryId CategoryId,@PaymentTypeId PaymentTypeId,@Amount Amount,@OriginalId OriginalId,@Note Note FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),SYSUTCDATETIME());
             COMMIT;
             END TRY
             BEGIN CATCH
             IF XACT_STATE()<>0 ROLLBACK;
             THROW;
             END CATCH;
            END
""","""
CREATE TRIGGER dbo.ProtectCommissionSalesReturn ON dbo.SalesReturnLines AFTER INSERT
AS
BEGIN
 SET NOCOUNT ON;
 IF EXISTS(SELECT 1 FROM inserted r JOIN dbo.SalesLines l ON l.Id=r.LineId JOIN dbo.CommissionApprovals a ON a.InvoiceId=l.InvoiceId
 WHERE l.ServiceId IS NOT NULL AND a.Status IN(1,2))
 THROW 51910,'Cancel unpaid commission approval or reverse recovered payment before returning service.',1;
END
""","""
ALTER PROCEDURE dbo.RecordJobDiagnostic
 @BranchId int,@UserId int,@JobId int,@Version binary(8),@Stage int,@SystemType int,@TroubleCodes nvarchar(250)=NULL,
 @Findings nvarchar(1000),@LiveData nvarchar(1000)=NULL,@Cleared bit,@ProgrammingNotes nvarchar(500)=NULL
AS
BEGIN
 SET NOCOUNT ON; SET XACT_ABORT ON;
 IF @@TRANCOUNT<>0 OR @Version IS NULL OR @Stage IS NULL OR @Stage NOT IN(1,2) OR @SystemType IS NULL OR @SystemType NOT BETWEEN 1 AND 6
  OR @Cleared IS NULL OR NULLIF(LTRIM(RTRIM(@Findings)),N'') IS NULL THROW 52204,'Enter valid diagnostic details.',1;
 BEGIN TRY
 BEGIN TRANSACTION;
 IF NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WITH(HOLDLOCK) WHERE Id=1 AND Garage=1 AND JobCard=1 AND Customer=1 AND Vehicle=1 AND ComputerDiagnosis=1) THROW 52200,'Service module disabled.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.Branches b ON b.Id=@BranchId AND b.Active=1
 WHERE u.UserId=@UserId AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()) AND
 (r.NormalizedName=N'ADMIN' OR (EXISTS(SELECT 1 FROM dbo.UserBranches ub WHERE ub.UserId=u.UserId AND ub.BranchId=b.Id)
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.View')
 AND EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.RoleId=r.RoleId AND p.ClaimType=N'garage.permission' AND p.ClaimValue=N'JobCards.Edit'))))
 THROW 52201,'Service record access denied.',1;
 DECLARE @status int,@tech int;
 SELECT @status=Status,@tech=TechnicianId FROM dbo.JobCards WITH(UPDLOCK,HOLDLOCK) WHERE Id=@JobId AND BranchId=@BranchId AND RowVersion=@Version;
 IF @status IS NULL THROW 52202,'Job changed. Reload.',1;
 IF EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.UserId=@UserId AND r.NormalizedName=N'TECHNICIAN')
 AND (NOT EXISTS(SELECT 1 FROM dbo.ModuleSettings WHERE Id=1 AND TechnicianAssignment=1)
 OR NOT EXISTS(SELECT 1 FROM dbo.Technicians WITH(HOLDLOCK) WHERE Id=@tech AND UserId=@UserId AND Active=1)
 OR @status NOT IN(5,6,7))
 THROW 52201,'Technician can only diagnose assigned active work.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines l JOIN dbo.GarageServices s ON s.Id=l.ServiceId WHERE l.JobCardId=@JobId AND s.Module=4)
 THROW 52203,'Select a service from this module on the job first.',1;
 IF (@Stage=1 AND @status NOT IN(3,4,5,6)) OR (@Stage=2 AND @status NOT IN(6,7,8,9))
  THROW 52203,'Diagnostic stage is unavailable for this job status.',1;
 IF @Cleared=1 AND NULLIF(LTRIM(RTRIM(@TroubleCodes)),N'') IS NULL THROW 52204,'Record codes that were cleared.',1;
 INSERT dbo.JobDiagnosticRecords(JobCardId,Stage,SystemType,TroubleCodes,Findings,LiveData,Cleared,ProgrammingNotes,UserId,RecordedUtc)
 VALUES(@JobId,@Stage,@SystemType,NULLIF(LTRIM(RTRIM(@TroubleCodes)),N''),LTRIM(RTRIM(@Findings)),NULLIF(LTRIM(RTRIM(@LiveData)),N''),@Cleared,NULLIF(LTRIM(RTRIM(@ProgrammingNotes)),N''),@UserId,SYSUTCDATETIME());
 DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
 UPDATE dbo.JobCards SET Status=Status WHERE Id=@JobId;
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@JobId,N'JobCard',N'Diagnostic record added',CONVERT(nvarchar(20),@id),SYSUTCDATETIME());
 COMMIT;
 END TRY
 BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
 END CATCH
END

"""})
            migrationBuilder.Sql("EXEC(N'"+sql.Replace("'","''")+"');");
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Preserve commission payment history.");
}
