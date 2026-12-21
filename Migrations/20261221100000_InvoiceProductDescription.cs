using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261221100000_InvoiceProductDescription")]
public sealed class InvoiceProductDescription : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name:"ProductDescription",table:"SalesLines",type:"nvarchar(500)",maxLength:500,nullable:true);
        migrationBuilder.Sql("""
            DECLARE @sql nvarchar(max)=OBJECT_DEFINITION(OBJECT_ID(N'dbo.PostSalesInvoice',N'P')),
                @old nvarchar(300)=N'INSERT dbo.SalesPayments(InvoiceId,PaymentTypeId,PaymentCode,Amount,UserId,PostedUtc,CashReceived,ChangeAmount)';
            IF CHARINDEX(N'CREATE   PROCEDURE dbo.PostSalesInvoice',@sql)=1
                SET @sql=STUFF(@sql,1,8,N'ALTER');
            IF CHARINDEX(N'CREATE PROCEDURE dbo.PostSalesInvoice',@sql)=1
                SET @sql=STUFF(@sql,1,6,N'ALTER');
            IF @sql IS NULL OR (CHARINDEX(N'ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1
                AND CHARINDEX(N'CREATE OR ALTER PROCEDURE dbo.PostSalesInvoice',@sql)<>1)
                THROW 51906,'Missing expected invoice procedure.',1;
            IF DATALENGTH(@sql)-DATALENGTH(REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,N''))<>DATALENGTH(@old)
                THROW 51906,'Unexpected invoice procedure. Stop upgrade.',1;
            SET @sql=REPLACE(@sql COLLATE Latin1_General_100_BIN2,@old,
                N'UPDATE l SET ProductDescription=p.Description
                  FROM dbo.SalesLines l JOIN dbo.Products p ON p.Id=l.ProductId
                  WHERE l.InvoiceId=@id;
                '+@old);
            EXEC sys.sp_executesql @sql;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve product descriptions on saved invoices.");
}
