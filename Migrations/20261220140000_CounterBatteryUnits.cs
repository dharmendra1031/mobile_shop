using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220140000_CounterBatteryUnits")]
public sealed class CounterBatteryUnits : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF COL_LENGTH('dbo.SalesLines','ExchangeCredit') IS NULL
                OR COL_LENGTH('dbo.SalesInvoices','RequestToken') IS NULL
                OR COL_LENGTH('dbo.BatteryCores','RetailLineId') IS NULL
                OR COL_LENGTH('dbo.SalesInvoices','VehicleLabel') IS NOT NULL
                OR COL_LENGTH('dbo.SalesLines','ExtraBatteryUnits') IS NOT NULL
                THROW 51906,'Unexpected counter schema. Stop upgrade.',1;
            ALTER TABLE dbo.SalesInvoices ADD VehicleLabel nvarchar(150) NULL;
            ALTER TABLE dbo.SalesLines ADD ExtraBatteryUnits nvarchar(max) NULL;
            """);

        const string update="UPDATE l SET BatterySerial=i.BatterySerial";
        const string units="""
            DECLARE @extraUnits TABLE(ProductId int PRIMARY KEY,Units nvarchar(max));
            INSERT @extraUnits(ProductId,Units)
            SELECT src.ProductId,src.Units FROM OPENJSON(@Lines)
            WITH(ProductId int '$.ProductId',Units nvarchar(max) '$.ExtraUnits' AS JSON) AS src
            WHERE EXISTS(SELECT 1 FROM OPENJSON(src.Units));

            IF EXISTS(SELECT 1 FROM @input i LEFT JOIN @extraUnits e ON e.ProductId=i.ProductId
                WHERE (e.ProductId IS NOT NULL AND i.BatterySerial IS NULL)
                    OR (i.BatterySerial IS NOT NULL AND
                        (i.Quantity>100 OR i.Quantity<>1+(SELECT COUNT(*) FROM OPENJSON(e.Units)))))
                OR EXISTS(SELECT 1 FROM @extraUnits e CROSS APPLY OPENJSON(e.Units)
                    WITH(SerialNo nvarchar(max) '$.BatterySerial',Months int '$.WarrantyMonths') u
                    WHERE NULLIF(LTRIM(RTRIM(u.SerialNo)),N'') IS NULL OR LEN(u.SerialNo)>80
                        OR u.Months NOT BETWEEN 1 AND 1200)
                THROW 51712,'Invalid battery units.',1;

            IF @VehicleLabel IS NOT NULL
                UPDATE dbo.SalesInvoices SET VehicleLabel=@VehicleLabel WHERE Id=@id AND BranchId=@BranchId;
            UPDATE l SET ExtraBatteryUnits=(SELECT Units FROM @extraUnits e WHERE e.ProductId=i.ProductId),
                BatterySerial=i.BatterySerial
            """;
        (string Old,string New)[] changes=[
            ("@ExchangeCredit decimal(28,9)=NULL","@ExchangeCredit decimal(28,9)=NULL,@CoreCount int=1,@VehicleLabel nvarchar(150)=NULL"),
            ("(i.BatterySerial IS NOT NULL AND i.Quantity<>1)","(i.BatterySerial IS NOT NULL AND i.Quantity<>1 AND ISNULL(@Counter,0)<>1)"),
            ("i.Quantity>=1 AND @ExchangeCredit","@CoreCount BETWEEN 1 AND i.Quantity AND @ExchangeCredit"),
            (update,units),
            ("@coreIdentity,1,@coreLocation","@coreIdentity,@CoreCount,@coreLocation"),
            ("@ExchangeModel Model,@ExchangeCredit Credit","@ExchangeModel Model,@CoreCount Quantity,@ExchangeCredit Credit")
        ];
        static string Quote(string value)=>"N'"+value.Replace("'","''")+"'";
        var patch=string.Join("\n",changes.Select(pair=>$"""
            SET @old={Quote(pair.Old)};
            IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                THROW 51906,'Unexpected counter procedure. Stop upgrade.',1;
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
        throw new NotSupportedException("Preserve vehicle and battery history.");
}
