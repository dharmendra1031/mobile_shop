using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221090000_RetailPieceUnitName")]
public sealed class RetailPieceUnitName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Master codes remain opaque (e.g. 1); PCS/Piece is determined from the unit code or its English name.
        const string pieces="(u.Code=N'PCS' OR UPPER(LTRIM(RTRIM(u.Name))) IN (N'PCS',N'PIECE',N'PIECES'))";
        Patch(migrationBuilder,"PostSalesInvoice"," OR u.Code<>N'PCS'"," OR NOT "+pieces);
        Patch(migrationBuilder,"PostSalesInvoice"," AND u.Code=N'PCS'"," AND "+pieces);
        Patch(migrationBuilder,"RecordRetailBatteryCore"," AND u.Code=N'PCS' AND @Quantity=1"," AND "+pieces+" AND @Quantity=1");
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
        throw new NotSupportedException("Preserve already posted retail battery receipts.");
}
