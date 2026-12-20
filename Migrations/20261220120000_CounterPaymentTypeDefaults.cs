using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Garage_spare_parts.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261220120000_CounterPaymentTypeDefaults")]
public sealed class CounterPaymentTypeDefaults : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        INSERT dbo.Lookups (Kind, Code, Name, ArabicName, Active)
        SELECT 1, p.Code, p.Name, p.ArabicName, 1
        FROM (VALUES (N'CASH', N'Cash', N'نقداً'), (N'KNET', N'KNET', N'كي نت'),
                     (N'WAMD', N'WAMD', N'ومض'), (N'LINK', N'Link', N'رابط الدفع')) p(Code, Name, ArabicName)
        WHERE NOT EXISTS (
            SELECT 1 FROM dbo.Lookups l WITH (UPDLOCK, HOLDLOCK)
            WHERE l.Kind = 1 AND (
                UPPER(LTRIM(RTRIM(l.Code))) = p.Code
                OR UPPER(LTRIM(RTRIM(l.Name))) = UPPER(p.Name)
                OR LTRIM(RTRIM(l.ArabicName)) = p.ArabicName
                OR (p.Code = N'LINK' AND UPPER(LTRIM(RTRIM(l.Name))) IN (N'PAYMENT LINK', N'PAY BY LINK'))
            )
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Preserve configured payment types and invoice references.");
}
