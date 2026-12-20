using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220122000_CounterExchangePermission")]
public sealed class CounterExchangePermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Exchange credit is already validated and recorded separately. The ordinary-discount
        // permission must see only the cashier-entered discount, not the accepted old battery.
        migrationBuilder.Sql("""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P'));
            DECLARE @old nvarchar(400)=N'IF EXISTS(SELECT 1 FROM @input WHERE Discount>0) AND @admin=0 AND NOT EXISTS(';
            DECLARE @new nvarchar(400)=N'IF EXISTS(SELECT 1 FROM @input WHERE Discount>CASE WHEN ProductId=@ExchangeProductId THEN COALESCE(@ExchangeCredit,0) ELSE 0 END) AND @admin=0 AND NOT EXISTS(';
            IF CHARINDEX(N'CREATE PROCEDURE dbo.PostSalesInvoice',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1
                OR DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                THROW 51906,'Unexpected Counter POS discount permission anchor. Stop upgrade.',1;
            IF CHARINDEX(N'UPDATE @input SET Discount=Discount+@ExchangeCredit WHERE ProductId=@ExchangeProductId;',@sql)=0
                OR CHARINDEX(N'UPDATE @input SET Discount=Discount+@ExchangeCredit WHERE ProductId=@ExchangeProductId;',@sql)>=CHARINDEX(@old,@sql)
                THROW 51906,'Missing validated exchange credit. Stop upgrade.',1;
            SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,@new);
            EXEC sys.sp_executesql @sql;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve posted exchange and ordinary-discount permissions.");
}
