using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220170000_RetailBatteryWithoutMasterFlag")]
public sealed class RetailBatteryWithoutMasterFlag : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Keep the legacy column and its values. Retail battery billing uses whole-piece lines.
        Patch(migrationBuilder,"PostSalesInvoice",
            " OR p.BatteryCoreEligible<>1 OR u.Code<>N'PCS'"," OR u.Code<>N'PCS'");
        Patch(migrationBuilder,"PostSalesInvoice",
            " AND p.BatteryCoreEligible=1 AND u.Code=N'PCS'"," AND u.Code=N'PCS'");
        Patch(migrationBuilder,"RecordRetailBatteryCore",
            " AND p.BatteryCoreEligible=1 AND u.Code=N'PCS';"," AND u.Code=N'PCS';");
        Patch(migrationBuilder,"RecordRetailBatteryCore",
            "Select a posted retail battery line configured for core receipt in pieces.",
            "Select a posted retail battery line sold in pieces.");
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
        throw new NotSupportedException("Preserve retail battery receipts posted without the legacy master flag.");
}
