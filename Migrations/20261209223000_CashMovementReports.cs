using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261209223000_CashMovementReports")]
public sealed class CashMovementReports:Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
 foreach(var statement in new[]{"""
CREATE VIEW dbo.CustomerCashMovements AS
 SELECT i.BranchId,i.CustomerId,p.UserId,p.PaymentTypeId,p.PaymentCode,p.PostedUtc,
 CONVERT(decimal(18,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END) Amount,CONVERT(bit,0) AccountEntry
 FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
 UNION ALL
 SELECT e.BranchId,e.CustomerId,e.UserId,e.PaymentTypeId,e.PaymentCode,e.PostedUtc,-e.Amount,CONVERT(bit,1)
 FROM dbo.PartyAccountEntries e WHERE e.CustomerId IS NOT NULL AND e.Kind IN(3,4)
""","""
CREATE VIEW dbo.SupplierCashMovements AS
 SELECT p.BranchId,i.SupplierId,p.PostedUtc,CONVERT(decimal(18,3),CASE WHEN p.OriginalId IS NULL THEN p.Amount ELSE -p.Amount END) Amount
 FROM dbo.SupplierPayments p JOIN dbo.PurchaseInvoices i ON i.Id=p.InvoiceId AND i.BranchId=p.BranchId
 UNION ALL
 SELECT r.BranchId,i.SupplierId,r.PostedUtc,-r.RefundAmount FROM dbo.PurchaseReturns r JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId AND i.BranchId=r.BranchId WHERE r.RefundAmount>0
 UNION ALL
 SELECT e.BranchId,e.SupplierId,e.PostedUtc,-e.Amount FROM dbo.PartyAccountEntries e WHERE e.SupplierId IS NOT NULL AND e.Kind IN(3,4)
"""})migrationBuilder.Sql("EXEC(N'"+statement.Replace("'","''")+"');");
 }
 protected override void Down(MigrationBuilder migrationBuilder)
 {
 migrationBuilder.Sql("DROP VIEW dbo.CustomerCashMovements; DROP VIEW dbo.SupplierCashMovements;");
 }
}
