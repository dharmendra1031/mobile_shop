using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220180000_OneRetailBatteryPerInvoice")]
public sealed class OneRetailBatteryPerInvoice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Preserve historical receipts. Apply the one-unit rule only to new postings.
        Patch(migrationBuilder,"PostSalesInvoice",
            "@CoreCount BETWEEN 1 AND i.Quantity","@CoreCount=1 AND i.Quantity>=1");

        // Serialize receipts on the invoice even when two cashiers choose different lines.
        Patch(migrationBuilder,"RecordRetailBatteryCore"," AND u.Code=N'PCS';",
            """
             AND u.Code=N'PCS' AND @Quantity=1 AND @@TRANCOUNT>0
             AND NOT EXISTS(
                 SELECT 1 FROM dbo.SalesLines chosen
                 JOIN dbo.SalesLines sibling WITH (UPDLOCK,HOLDLOCK) ON sibling.InvoiceId=chosen.InvoiceId
                 JOIN dbo.BatteryCores previousCore WITH (UPDLOCK,HOLDLOCK) ON previousCore.RetailLineId=sibling.Id
                 WHERE chosen.Id=@LineId);
            """);
    }

    private static void Patch(MigrationBuilder migrationBuilder,string procedure,string oldText,string newText)
    {
        static string Quote(string value)=>"N'"+value.Replace("'","''")+"'";
        migrationBuilder.Sql($"""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.{procedure}',N'P')),
                @old nvarchar(300)={Quote(oldText)};
            IF CHARINDEX(N'CREATE   PROCEDURE dbo.{procedure}',@sql)=1
                SET @sql=STUFF(@sql,1,8,N'ALTER');
            IF CHARINDEX(N'CREATE PROCEDURE dbo.{procedure}',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR (CHARINDEX(N'ALTER PROCEDURE dbo.{procedure}',@sql)<>1
                AND CHARINDEX(N'CREATE OR ALTER PROCEDURE dbo.{procedure}',@sql)<>1)
                THROW 51906,'Missing expected retail battery procedure.',1;
            IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                THROW 51906,'Unexpected retail battery procedure. Stop upgrade.',1;
            SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,{Quote(newText)});
            EXEC sys.sp_executesql @sql;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve the one-battery receipt rule.");
}
