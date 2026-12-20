using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220190000_DirectPurchaseTransaction")]
public sealed class DirectPurchaseTransaction : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        Patch(migrationBuilder, "SavePurchaseDocument", 51200, "Purchase operation", 2);
        Patch(migrationBuilder, "PostPurchaseReceipt", 51300, "Receipt", 1);
        Patch(migrationBuilder, "PostPurchaseInvoice", 51400, "Invoice", 1);
    }

    private static void Patch(MigrationBuilder builder, string procedure, int error, string operation, int commits)
    {
        builder.Sql($"""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.{procedure}',N'P'));
            IF CHARINDEX(N'CREATE PROCEDURE dbo.{procedure}',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR CHARINDEX(N'ALTER PROCEDURE dbo.{procedure}',@sql)<>1
                THROW 51906,'Unexpected purchase procedure header.',1;

            -- The direct purchase caller holds both locks and commits only after invoicing.
            DECLARE @changes TABLE(Id int PRIMARY KEY, OldText nvarchar(200), NewText nvarchar(800), Expected int);
            INSERT @changes VALUES
            (1,N'IF @@TRANCOUNT<>0 THROW {error},''{operation} requires its own transaction.'',1;',
               N'DECLARE @ownsTransaction bit=CASE WHEN @@TRANCOUNT=0 THEN 1 ELSE 0 END;
                 IF @ownsTransaction=0 AND (@@TRANCOUNT<>1 OR XACT_STATE()<>1
                    OR ISNULL(APPLOCK_MODE(''public'',''GarageERP:StockPosting'',''Transaction''),'''')<>''Exclusive''
                    OR ISNULL(APPLOCK_MODE(''public'',''GarageERP:PurchaseDocuments'',''Transaction''),'''')<>''Exclusive'')
                    THROW {error},''Unexpected purchase transaction.'',1;',1),
            (2,N'BEGIN TRANSACTION;',N'IF @ownsTransaction=1 BEGIN TRANSACTION;',1),
            (3,N'COMMIT;',N'IF @ownsTransaction=1 COMMIT;',{commits}),
            (4,N'IF XACT_STATE()<>0 ROLLBACK;',N'IF @ownsTransaction=1 AND XACT_STATE()<>0 ROLLBACK;',1);

            DECLARE @i int=1,@old nvarchar(200),@new nvarchar(800),@expected int;
            WHILE @i<=4
            BEGIN
                SELECT @old=OldText,@new=NewText,@expected=Expected FROM @changes WHERE Id=@i;
                IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>@expected*DATALENGTH(@old)
                    THROW 51906,'Unexpected purchase transaction handling.',1;
                SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,@new);
                SET @i+=1;
            END;
            EXEC sys.sp_executesql @sql;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Direct purchase requires atomic order, receipt and invoice posting.");
}
