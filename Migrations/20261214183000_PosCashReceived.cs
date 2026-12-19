using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261214183000_PosCashReceived")]
public sealed class PosCashReceived:Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
ALTER TABLE dbo.SalesPayments ADD CashReceived decimal(18,3) NULL, ChangeAmount decimal(18,3) NULL;
""");
        migrationBuilder.Sql("""
ALTER TABLE dbo.SalesPayments ADD CONSTRAINT CK_SalesPayments_CashChange CHECK(
 (CashReceived IS NULL AND ChangeAmount IS NULL) OR
 (CashReceived IS NOT NULL AND ChangeAmount IS NOT NULL AND PaymentCode=N'CASH' AND OriginalId IS NULL AND ReturnId IS NULL
  AND CashReceived>=Amount AND ChangeAmount>=0 AND CashReceived-Amount=ChangeAmount));
""");
        migrationBuilder.Sql("""
DECLARE @d nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P'));
IF @d IS NULL THROW 51906,'Missing sales posting procedure.',1;
WHILE UNICODE(LEFT(@d,1)) IN(9,10,13,32) SET @d=STUFF(@d,1,1,N'');
IF UPPER(LEFT(@d,15))=N'CREATE OR ALTER' SET @d=STUFF(@d,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@d,7))=N'CREATE ' SET @d=STUFF(@d,1,6,N'ALTER');
IF CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@d)<>1 THROW 51906,'Unexpected sales procedure header.',1;
IF CHARINDEX(N'DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);',@d)=0 THROW 51906,'Cash received anchor 1 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL);',N'DECLARE @tenders TABLE(PaymentTypeId int NULL,Amount decimal(28,9) NULL,CashReceived decimal(28,9) NULL);');
IF CHARINDEX(N'INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''$.PaymentTypeId'',Amount decimal(28,9) ''$.Amount'');',@d)=0 THROW 51906,'Cash received anchor 2 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'INSERT @tenders SELECT PaymentTypeId,Amount FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''$.PaymentTypeId'',Amount decimal(28,9) ''$.Amount'');',N'INSERT @tenders SELECT PaymentTypeId,Amount,CashReceived FROM OPENJSON(@Payments) WITH(PaymentTypeId int ''$.PaymentTypeId'',Amount decimal(28,9) ''$.Amount'',CashReceived decimal(28,9) ''$.CashReceived'');');
IF CHARINDEX(N'DECLARE @paid decimal(18,3);',@d)=0 THROW 51906,'Cash received anchor 3 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'DECLARE @paid decimal(18,3);',N'IF EXISTS(SELECT 1 FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId WHERE t.CashReceived IS NOT NULL
 AND (l.Code<>N''CASH'' OR t.CashReceived<t.Amount OR t.CashReceived>999999999999999.999 OR t.CashReceived<>ROUND(t.CashReceived,3)))
 THROW 51710,''Invalid cash received amount.'',1;
 DECLARE @paid decimal(18,3);');
IF CHARINDEX(N'INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)',@d)=0 THROW 51906,'Cash received anchor 4 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc)',N'INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,CashReceived,ChangeAmount)');
IF CHARINDEX(N'SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;',@d)=0 THROW 51906,'Cash received anchor 5 missing; stop upgrade.',1;
SET @d=REPLACE(@d,N'SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;',N'SELECT @id,t.PaymentTypeId,l.Code,t.Amount,@UserId,@posted,t.CashReceived,CASE WHEN t.CashReceived IS NOT NULL THEN t.CashReceived-t.Amount END FROM @tenders t JOIN dbo.Lookups l ON l.Id=t.PaymentTypeId;');
EXEC sys.sp_executesql @d;
""".Replace("\r\n","\n"));
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Preserve actual cash received and change history.");
}
