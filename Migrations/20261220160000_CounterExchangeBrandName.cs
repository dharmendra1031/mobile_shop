using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220160000_CounterExchangeBrandName")]
public sealed class CounterExchangeBrandName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Keep the older BrandId parameter for compatibility with existing callers.
        (string Old,string New)[] changes=[
            ("@VehicleLabel nvarchar(150)=NULL","@VehicleLabel nvarchar(150)=NULL,@ExchangeBrandName nvarchar(80)=NULL"),
            ("IF @ExchangeProductId IS NOT NULL OR @ExchangeBrandId IS NOT NULL",
             "SET @ExchangeBrandName=NULLIF(LTRIM(RTRIM(@ExchangeBrandName)),N''); IF @ExchangeBrandName IS NOT NULL OR @ExchangeProductId IS NOT NULL OR @ExchangeBrandId IS NOT NULL"),
            ("OR @ExchangeProductId IS NULL OR @ExchangeBrandId IS NULL","OR @ExchangeProductId IS NULL"),
            ("OR NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@ExchangeBrandId AND Kind=7 AND Active=1)",
             "OR (@ExchangeBrandName IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Lookups WHERE Id=@ExchangeBrandId AND Kind=7 AND Active=1))"),
            ("SELECT @coreIdentity=LEFT(Name+","SET @coreIdentity=LEFT(COALESCE(@ExchangeBrandName,(SELECT Name FROM dbo.Lookups WHERE Id=@ExchangeBrandId))+"),
            ("FROM dbo.Lookups WHERE Id=@ExchangeBrandId;",";"),
            ("@ExchangeBrandId BrandId,@ExchangeModel Model","@ExchangeBrandId BrandId,@ExchangeBrandName BrandName,@ExchangeModel Model")
        ];
        static string Quote(string value)=>"N'"+value.Replace("'","''")+"'";
        var patch=string.Join("\n",changes.Select(pair=>$"""
            SET @old={Quote(pair.Old)};
            IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                THROW 51906,'Unexpected exchange procedure. Stop upgrade.',1;
            SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,{Quote(pair.New)});
            """));
        migrationBuilder.Sql($"""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P')),@old nvarchar(max);
            IF CHARINDEX(N'CREATE PROCEDURE dbo.PostSalesInvoice',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1
                THROW 51906,'Missing expected invoice procedure.',1;
            {patch}
            EXEC sys.sp_executesql @sql;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve recorded exchange brand names.");
}
