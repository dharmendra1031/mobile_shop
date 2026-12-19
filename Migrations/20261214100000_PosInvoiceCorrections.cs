using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261214100000_PosInvoiceCorrections")]
public sealed class PosInvoiceCorrections:Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE dbo.GeneralPreferences ADD AllowPaidInvoiceEditCancel bit NOT NULL CONSTRAINT DF_GeneralPreferences_AllowPaidInvoiceEditCancel DEFAULT(0);");
        // Retain existing posting validation and locks; the outer sale commits or rolls back both documents.
        // Normalize the SQL command too: Windows CRLF must match the LF procedure definition.
        migrationBuilder.Sql("""
DECLARE @d nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesReturn',N'P'));
IF @d IS NULL THROW 51906,'Missing invoice procedure.',1;
SET @d=REPLACE(@d,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@d,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @d=STUFF(@d,1,1,N'');
IF UPPER(LEFT(@d,15))=N'CREATE OR ALTER' SET @d=STUFF(@d,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@d,7))=N'CREATE ' SET @d=STUFF(@d,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesReturn',@d)<>1 THROW 51906,'Unexpected invoice procedure header.',1;
IF CHARINDEX(N'@ConfirmedReturnAmount decimal(28,9)=NULL',@d)=0 THROW 51906,'POS correction anchor 1 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'@ConfirmedReturnAmount decimal(28,9)=NULL',N'@ConfirmedReturnAmount decimal(28,9)=NULL,@CancelInvoice bit=0,@Correction bit=0');
IF CHARINDEX(N'IF @@TRANCOUNT<>0 THROW 51900,''Return requires its own transaction.'',1;',@d)=0 THROW 51906,'POS correction anchor 2 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'IF @@TRANCOUNT<>0 THROW 51900,''Return requires its own transaction.'',1;',N'IF (@Correction=0 AND @@TRANCOUNT<>0) OR (@Correction=1 AND (@@TRANCOUNT<>1 OR @CancelInvoice<>1)) THROW 51900,''Invalid return transaction.'',1;');
IF CHARINDEX(N' SET @refund=CASE WHEN @paid>@netBefore-@returnAmount',@d)=0 THROW 51906,'POS correction anchor 3 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N' SET @refund=CASE WHEN @paid>@netBefore-@returnAmount',N' IF @CancelInvoice=1
 BEGIN
   IF @jobId IS NOT NULL OR @Lines IS NOT NULL OR @ConfirmedReturnAmount IS NULL OR EXISTS(SELECT 1 FROM dbo.SalesDeliveries WHERE InvoiceId=@InvoiceId AND ReversedUtc IS NULL)
   OR EXISTS(SELECT 1 FROM dbo.AccessLog WHERE TargetType=N''SalesInvoice'' AND TargetId=@InvoiceId AND Action=N''Invoice cancelled'')
   OR (@paid>0 AND NOT EXISTS(SELECT 1 FROM dbo.GeneralPreferences WHERE BranchId=@BranchId AND AllowPaidInvoiceEditCancel=1))
   OR (@Correction=1 AND (EXISTS(SELECT 1 FROM dbo.SalesReturns WHERE InvoiceId=@InvoiceId) OR EXISTS(SELECT 1 FROM dbo.SalesQuotations WHERE InvoiceId=@InvoiceId)
     OR (@admin=0 AND EXISTS(SELECT p.Permission FROM (VALUES(N''Sales.Add''),(N''Sales.Approve'')) p(Permission)
         WHERE NOT EXISTS(SELECT 1 FROM dbo.Users ur JOIN dbo.RolePermissionClaims rp ON rp.RoleId=ur.RoleId WHERE ur.UserId=@UserId AND rp.ClaimType=N''garage.permission'' AND rp.ClaimValue=p.Permission)))))
      THROW 51906,''Invoice cancellation or correction is not allowed.'',1;
 END;
 SET @refund=CASE WHEN @paid>@netBefore-@returnAmount');
-- Locate the single commit statement, without depending on indentation or line endings.
DECLARE @commit int=CHARINDEX(N'COMMIT',UPPER(@d));
IF @commit=0 OR CHARINDEX(N'COMMIT',UPPER(@d),@commit+6)>0
 THROW 51906,'POS correction anchor 4: expected a single COMMIT; stop upgrade.',1;
DECLARE @tail nvarchar(200)=UPPER(SUBSTRING(@d,@commit,200));
SET @tail=REPLACE(REPLACE(REPLACE(REPLACE(@tail,NCHAR(13),N''),NCHAR(10),N''),NCHAR(9),N''),N' ',N'');
IF NOT (LEFT(@tail,LEN(N'COMMIT;ENDTRY'))=N'COMMIT;ENDTRY'
 OR LEFT(@tail,LEN(N'COMMITENDTRY'))=N'COMMITENDTRY'
 OR LEFT(@tail,LEN(N'COMMITTRAN;ENDTRY'))=N'COMMITTRAN;ENDTRY'
 OR LEFT(@tail,LEN(N'COMMITTRANENDTRY'))=N'COMMITTRANENDTRY'
 OR LEFT(@tail,LEN(N'COMMITTRANSACTION;ENDTRY'))=N'COMMITTRANSACTION;ENDTRY'
 OR LEFT(@tail,LEN(N'COMMITTRANSACTIONENDTRY'))=N'COMMITTRANSACTIONENDTRY')
 THROW 51906,'POS correction anchor 4: unexpected COMMIT tail; stop upgrade.',1;
SET @d=STUFF(@d,@commit,0,N'IF @CancelInvoice=1
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@InvoiceId,N''SalesInvoice'',N''Invoice cancelled'',(SELECT @BranchId BranchId,@returnId ReturnId,@number ReturnNumber,@Note Reason,@refund Refund,@Correction Correction FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
 ');
EXEC sys.sp_executesql @d;
""".Replace("\r\n","\n"));
        migrationBuilder.Sql("""
DECLARE @d nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P'));
IF @d IS NULL THROW 51906,'Missing invoice procedure.',1;
SET @d=REPLACE(@d,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@d,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @d=STUFF(@d,1,1,N'');
IF UPPER(LEFT(@d,15))=N'CREATE OR ALTER' SET @d=STUFF(@d,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@d,7))=N'CREATE ' SET @d=STUFF(@d,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@d)<>1 THROW 51906,'Unexpected invoice procedure header.',1;
IF CHARINDEX(N'@AdvanceAmount decimal(28,9)=0',@d)=0 THROW 51906,'POS correction anchor 5 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'@AdvanceAmount decimal(28,9)=0',N'@AdvanceAmount decimal(28,9)=0,@CorrectsInvoiceId int=NULL,@CorrectionReturnToken uniqueidentifier=NULL,@CorrectionReason nvarchar(250)=NULL,@OriginalNetTotal decimal(28,9)=0,@OriginalPaid decimal(28,9)=0,@CorrectionConfirmed bit=0');
IF CHARINDEX(N' IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''Invoice already posted. Check history.'',1;',@d)=0 THROW 51906,'POS correction anchor 6 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N' IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''Invoice already posted. Check history.'',1;',N' IF EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE RequestToken=@Token) THROW 51705,''Invoice already posted. Check history.'',1;
 IF @CorrectsInvoiceId IS NOT NULL
 BEGIN
   IF @CorrectsInvoiceId<=0 OR @JobId IS NOT NULL OR @QuotationId IS NOT NULL OR ISNULL(@CorrectionConfirmed,0)<>1 OR @OriginalNetTotal<=0 OR @OriginalPaid<0
      OR @CorrectionReturnToken IS NULL OR @CorrectionReturnToken=@Token OR NULLIF(LTRIM(RTRIM(@CorrectionReason)),N'''') IS NULL
      OR NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices WHERE Id=@CorrectsInvoiceId AND BranchId=@BranchId AND JobCardId IS NULL)
      THROW 51701,''Invalid correction request.'',1;
   EXEC dbo.PostSalesReturn @BranchId=@BranchId,@UserId=@UserId,@InvoiceId=@CorrectsInvoiceId,@Token=@CorrectionReturnToken,
      @Note=@CorrectionReason,@ConfirmedRefund=@OriginalPaid,@Confirmed=@CorrectionConfirmed,@ConfirmedReturnAmount=@OriginalNetTotal,@CancelInvoice=1,@Correction=1;
 END;');
-- Locate the single commit statement, without depending on indentation or line endings.
DECLARE @commit int=CHARINDEX(N'COMMIT',UPPER(@d));
IF @commit=0 OR CHARINDEX(N'COMMIT',UPPER(@d),@commit+6)>0
 THROW 51906,'POS correction anchor 7: expected a single COMMIT; stop upgrade.',1;
DECLARE @tail nvarchar(200)=UPPER(SUBSTRING(@d,@commit,200));
SET @tail=REPLACE(REPLACE(REPLACE(REPLACE(@tail,NCHAR(13),N''),NCHAR(10),N''),NCHAR(9),N''),N' ',N'');
IF NOT (LEFT(@tail,LEN(N'COMMIT;SELECT@ID;'))=N'COMMIT;SELECT@ID;'
 OR LEFT(@tail,LEN(N'COMMITSELECT@ID;'))=N'COMMITSELECT@ID;'
 OR LEFT(@tail,LEN(N'COMMITTRAN;SELECT@ID;'))=N'COMMITTRAN;SELECT@ID;'
 OR LEFT(@tail,LEN(N'COMMITTRANSELECT@ID;'))=N'COMMITTRANSELECT@ID;'
 OR LEFT(@tail,LEN(N'COMMITTRANSACTION;SELECT@ID;'))=N'COMMITTRANSACTION;SELECT@ID;'
 OR LEFT(@tail,LEN(N'COMMITTRANSACTIONSELECT@ID;'))=N'COMMITTRANSACTIONSELECT@ID;')
 THROW 51906,'POS correction anchor 7: unexpected COMMIT tail; stop upgrade.',1;
SET @d=STUFF(@d,@commit,0,N'IF @CorrectsInvoiceId IS NOT NULL
 INSERT dbo.AccessLog(ActorId,TargetId,TargetType,Action,Details,ChangedUtc)
 VALUES(@UserId,@id,N''SalesInvoice'',N''Invoice corrected'',(SELECT @BranchId BranchId,@CorrectsInvoiceId OriginalInvoiceId,@id ReplacementInvoiceId,@CorrectionReason Reason FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),@posted);
 ');
EXEC sys.sp_executesql @d;
""".Replace("\r\n","\n"));
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve invoice correction audit and posting safeguards.");
}
