using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221120000_OptionalExchangeBrand")]
public sealed class OptionalExchangeBrand : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Preserve actual optional brand/model in the audit. A generic custody label is
        // used only when neither detail was provided; the price and one-battery guard stay.
        migrationBuilder.Sql("""
DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P'));
IF @sql IS NULL THROW 51906,'Invoice posting definition unavailable.',1;
SET @sql=REPLACE(@sql,NCHAR(13)+NCHAR(10),NCHAR(10));
WHILE LEFT(@sql,1) IN(N' ',NCHAR(9),NCHAR(10),NCHAR(13),NCHAR(65279)) SET @sql=STUFF(@sql,1,1,N'');
IF UPPER(LEFT(@sql,15))=N'CREATE OR ALTER' SET @sql=STUFF(@sql,1,15,N'ALTER');
ELSE IF UPPER(LEFT(@sql,7))=N'CREATE ' SET @sql=STUFF(@sql,1,6,N'ALTER');
IF UPPER(LEFT(@sql,5))<>N'ALTER' OR CHARINDEX(N'POSTSALESINVOICE',UPPER(LEFT(@sql,100)))=0
    OR CHARINDEX(N'@CoreCount=1',@sql)=0
    THROW 51906,'Unexpected invoice posting definition. Stop upgrade.',1;
DECLARE @old nvarchar(max)=N'OR (@ExchangeBrandName IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@ExchangeBrandId AND Kind=7 AND Active=1))';
DECLARE @new nvarchar(max)=N'OR (@ExchangeBrandName IS NULL AND @ExchangeBrandId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@ExchangeBrandId AND Kind=7 AND Active=1))';
IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Exchange brand validation anchor missing or repeated.',1;
SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,@new);
SET @old=N'SET @coreIdentity=LEFT(COALESCE(@ExchangeBrandName,(SELECT Name FROM dbo.Lookups WHERE Id=@ExchangeBrandId))+COALESCE(N'' / ''+NULLIF(LTRIM(RTRIM(@ExchangeModel)),N''''),N''''),150)';
SET @new=N'SET @coreIdentity=LEFT(COALESCE(NULLIF(CONCAT_WS(N'' / '',COALESCE(@ExchangeBrandName,(SELECT Name FROM dbo.Lookups WHERE Id=@ExchangeBrandId)),NULLIF(LTRIM(RTRIM(@ExchangeModel)),N'''')),N''''),N''Old battery''),150)';
IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
    THROW 51906,'Exchange identity anchor missing or repeated.',1;
SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,@new);
SET @sql=REPLACE(@sql,N'Check old battery brand, eligible line, and exchange credit.',N'Check the eligible battery line and exchange credit.');
EXEC sys.sp_executesql @sql;
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve optional exchange brands in recorded invoices.");
}
