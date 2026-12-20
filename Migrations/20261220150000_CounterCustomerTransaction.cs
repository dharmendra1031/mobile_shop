using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220150000_CounterCustomerTransaction")]
public sealed class CounterCustomerTransaction : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P'));
            IF CHARINDEX(N'CREATE PROCEDURE dbo.PostSalesInvoice',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1
                THROW 51906,'Unexpected invoice procedure header.',1;

            -- SalesController owns the transaction when it saves or verifies a counter customer.
            DECLARE @changes TABLE (Id int PRIMARY KEY, OldText nvarchar(500), NewText nvarchar(500));
            INSERT @changes VALUES
            (1,N'IF @@TRANCOUNT<>0 THROW 51700,''Sales requires its own transaction.'',1;',
               N'DECLARE @ownsTransaction bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
                 IF @ownsTransaction=0 AND (@@TRANCOUNT<>1 OR XACT_STATE()<>1 OR ISNULL(@Counter,0)=0
                    OR @CustomerId IS NULL OR @JobId IS NOT NULL OR @QuotationId IS NOT NULL)
                    THROW 51700,''Unexpected invoice transaction.'',1;'),
            (2,N'BEGIN TRANSACTION;',N'IF @ownsTransaction=1 BEGIN TRANSACTION;'),
            (3,N'COMMIT;',N'IF @ownsTransaction=1 COMMIT;'),
            (4,N'IF XACT_STATE()<>0 ROLLBACK;',N'IF @ownsTransaction=1 AND XACT_STATE()<>0 ROLLBACK;');

            DECLARE @i int=1,@old nvarchar(500),@new nvarchar(500);
            WHILE @i<=4
            BEGIN
                SELECT @old=OldText,@new=NewText FROM @changes WHERE Id=@i;
                IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                    THROW 51906,'Unexpected invoice transaction handling.',1;
                SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,@new);
                SET @i+=1;
            END;
            EXEC sys.sp_executesql @sql;
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Counter customer saves require atomic invoice posting.");
}
