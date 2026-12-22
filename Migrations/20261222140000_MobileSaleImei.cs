using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261222140000_MobileSaleImei")]
public sealed class MobileSaleImei : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name:"MobileUnits",table:"SalesLines",type:"nvarchar(max)",nullable:true);
        migrationBuilder.Sql("""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P')),
                @anchor nvarchar(300)=N'INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,CashReceived,ChangeAmount)';
            IF CHARINDEX(N'CREATE   PROCEDURE dbo.PostSalesInvoice',@sql)=1 SET @sql=STUFF(@sql,1,8,N'ALTER');
            IF CHARINDEX(N'CREATE PROCEDURE dbo.PostSalesInvoice',@sql)=1 SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR (CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1
                AND CHARINDEX(N'CREATE OR ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1)
                OR CHARINDEX(N'GarageERP:StockPosting',@sql)=0
                THROW 51906,'Unexpected invoice procedure. Stop upgrade.',1;
            IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@anchor,N''))<>DATALENGTH(@anchor)
                THROW 51906,'Unexpected invoice procedure. Stop upgrade.',1;
            DECLARE @guard nvarchar(max)=N'-- Mobile handset identity is captured solely on sale. The existing posting lock
            -- serializes this check with other sales and returns, inside the invoice transaction.
            IF @@TRANCOUNT=0 THROW 51713,''Mobile details require a posting transaction.'',1;
            DECLARE @mobilePayload TABLE(ProductId int NULL,Units nvarchar(max) NULL);
            INSERT @mobilePayload SELECT ProductId,Units FROM OPENJSON(@Lines)
            WITH(ProductId int ''$.ProductId'',Units nvarchar(max) ''$.MobileUnits'' AS JSON);
            IF EXISTS(SELECT 1 FROM dbo.SalesLines l JOIN dbo.Products p ON p.Id=l.ProductId
                LEFT JOIN @mobilePayload d ON d.ProductId=l.ProductId
                WHERE l.InvoiceId=@id AND p.ProductType=1 AND
                    (d.Units IS NULL OR LEFT(LTRIM(d.Units),1)<>''['' OR l.Quantity<1 OR l.Quantity>100
                      OR l.Quantity<>(SELECT COUNT(*) FROM OPENJSON(d.Units))))
             OR EXISTS(SELECT 1 FROM @mobilePayload d
                  WHERE COALESCE((SELECT COUNT(*) FROM OPENJSON(d.Units)),0)>0
                   AND NOT EXISTS(SELECT 1 FROM dbo.SalesLines l JOIN dbo.Products p ON p.Id=l.ProductId
                    WHERE l.InvoiceId=@id AND l.ProductId=d.ProductId AND p.ProductType=1))
             OR EXISTS(SELECT ProductId FROM @mobilePayload GROUP BY ProductId HAVING COUNT(*)>1)
             THROW 51713,''IMEI details must match mobile quantities.'',1;
            
            DECLARE @handsets TABLE(Imei1 nvarchar(4000),Imei2 nvarchar(4000),Warranty nvarchar(4000));
            INSERT @handsets
            SELECT JSON_VALUE(u.value,''$.Imei1''),NULLIF(JSON_VALUE(u.value,''$.Imei2''),N''''),JSON_VALUE(u.value,''$.WarrantyDays'')
            FROM @mobilePayload d CROSS APPLY OPENJSON(d.Units) u
            WHERE u.type=5;
            IF (SELECT COUNT(*) FROM @handsets)<>(SELECT COUNT(*) FROM @mobilePayload d CROSS APPLY OPENJSON(d.Units))
             OR (SELECT COUNT(*) FROM @handsets)>100
             OR EXISTS(SELECT 1 FROM @handsets
                WHERE Imei1 IS NULL OR DATALENGTH(Imei1)<>30 OR Imei1 COLLATE Latin1_General_100_BIN2 LIKE N''%[^0-9]%''
                  OR (Imei2 IS NOT NULL AND (DATALENGTH(Imei2)<>30 OR Imei2 COLLATE Latin1_General_100_BIN2 LIKE N''%[^0-9]%''))
                  OR TRY_CONVERT(int,Warranty) IS NULL OR TRY_CONVERT(int,Warranty) NOT BETWEEN 0 AND 36500
                  OR Warranty COLLATE Latin1_General_100_BIN2 LIKE N''%[^0-9]%'')
             THROW 51713,''Invalid IMEI or warranty.'',1;
            DECLARE @imeis TABLE(Imei nvarchar(15) NOT NULL);
            INSERT @imeis SELECT Imei1 FROM @handsets UNION ALL SELECT Imei2 FROM @handsets WHERE Imei2 IS NOT NULL;
            IF EXISTS(SELECT Imei FROM @imeis GROUP BY Imei HAVING COUNT(*)>1)
             THROW 51713,''Duplicate IMEI in invoice.'',1;
            -- Identity of a partially returned multi-handset line is not yet known. Keep
            -- those identifiers reserved until the entire line is returned.
            IF EXISTS(SELECT 1 FROM dbo.SalesLines prior
                CROSS APPLY OPENJSON(prior.MobileUnits) WITH(Imei1 nvarchar(15),Imei2 nvarchar(15)) u
                JOIN @imeis k ON k.Imei=u.Imei1 OR k.Imei=u.Imei2
                WHERE prior.InvoiceId<>@id AND prior.MobileUnits IS NOT NULL
                  AND prior.Quantity>COALESCE((SELECT SUM(r.Quantity) FROM dbo.SalesReturnLines r WHERE r.InvoiceId=prior.InvoiceId AND r.LineId=prior.Id),0))
             THROW 51714,''IMEI already sold.'',1;
            UPDATE l SET MobileUnits=d.Units
            FROM dbo.SalesLines l JOIN dbo.Products p ON p.Id=l.ProductId
            JOIN @mobilePayload d ON d.ProductId=l.ProductId
            WHERE l.InvoiceId=@id AND p.ProductType=1;
            ';
            SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@anchor,@guard+@anchor);
            EXEC sys.sp_executesql @sql;
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve saved sale IMEI and warranty.");
}
