using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261214100500_ConfirmInvoiceCorrectionTenders")]
public sealed class ConfirmInvoiceCorrectionTenders:Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Normalize the SQL command too: Windows CRLF must match the LF procedure definition.
        migrationBuilder.Sql("""
DECLARE @d nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesReturn',N'P'));
IF @d IS NULL THROW 51906,'Missing invoice procedure.',1;
SET @d=REPLACE(@d,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@d,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13)) SET @d=STUFF(@d,1,1,N'');
IF UPPER(LEFT(@d,15))=N'CREATE OR ALTER' SET @d=STUFF(@d,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@d,7))=N'CREATE ' SET @d=STUFF(@d,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesReturn',@d)<>1 THROW 51906,'Unexpected invoice procedure header.',1;
IF CHARINDEX(N'IF @jobId IS NOT NULL OR @Lines IS NOT NULL OR @ConfirmedReturnAmount IS NULL',@d)=0 THROW 51906,'POS tender anchor 1 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'IF @jobId IS NOT NULL OR @Lines IS NOT NULL OR @ConfirmedReturnAmount IS NULL',N'IF COALESCE(ISJSON(@Refunds),0)<>1 THROW 51907,''Confirm original refund methods.'',1;
   DECLARE @confirmedTenders TABLE(PaymentTypeId int NULL,PaymentCode nvarchar(100) NULL,Amount decimal(28,9) NULL);
   INSERT @confirmedTenders SELECT PaymentTypeId,PaymentCode,Amount FROM OPENJSON(@Refunds) WITH(PaymentTypeId int ''$.PaymentTypeId'',PaymentCode nvarchar(100) ''$.PaymentCode'',Amount decimal(28,9) ''$.Amount'');
   IF (SELECT COUNT(*) FROM @confirmedTenders)>100
      OR EXISTS(SELECT PaymentTypeId,PaymentCode FROM @confirmedTenders GROUP BY PaymentTypeId,PaymentCode HAVING COUNT(*)>1)
      OR EXISTS(SELECT 1 FROM @confirmedTenders WHERE PaymentTypeId IS NULL OR PaymentCode IS NULL OR Amount IS NULL OR Amount<=0 OR Amount<>ROUND(Amount,3))
      OR EXISTS(SELECT PaymentTypeId,PaymentCode,Amount FROM @confirmedTenders EXCEPT SELECT PaymentTypeId,PaymentCode,Amount FROM @available WHERE Amount>0)
      OR EXISTS(SELECT PaymentTypeId,PaymentCode,Amount FROM @available WHERE Amount>0 EXCEPT SELECT PaymentTypeId,PaymentCode,Amount FROM @confirmedTenders)
      THROW 51907,''Original payment methods changed. Reload and confirm.'',1;
   IF @jobId IS NOT NULL OR @Lines IS NOT NULL OR @ConfirmedReturnAmount IS NULL');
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
IF CHARINDEX(N'@CorrectionConfirmed bit=0',@d)=0 THROW 51906,'POS tender anchor 2 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'@CorrectionConfirmed bit=0',N'@CorrectionConfirmed bit=0,@CorrectionRefunds nvarchar(max)=NULL');
IF CHARINDEX(N'@ConfirmedReturnAmount=@OriginalNetTotal,@CancelInvoice=1,@Correction=1;',@d)=0 THROW 51906,'POS tender anchor 3 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'@ConfirmedReturnAmount=@OriginalNetTotal,@CancelInvoice=1,@Correction=1;',N'@ConfirmedReturnAmount=@OriginalNetTotal,@CancelInvoice=1,@Correction=1,@Refunds=@CorrectionRefunds;');
EXEC sys.sp_executesql @d;
""".Replace("\r\n","\n"));
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve refund confirmation safeguards.");
}
