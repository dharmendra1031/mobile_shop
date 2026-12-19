-- Phase 1 verification on the existing named database. SELECT only; no fixtures, no posting, no DDL.
SET NOCOUNT ON;
IF DB_NAME()<>N'Garage_spare_parts' THROW 52900,'Select the existing Garage_spare_parts database first.',1;
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209223000_CashMovementReports')
 THROW 52901,'Latest Phase 1 migration has not been applied.',1;
DECLARE @issues TABLE(CheckName nvarchar(100),IssueCount bigint);
INSERT @issues SELECT N'Migration count',CASE WHEN COUNT(*)=40 THEN 0 ELSE 1 END FROM dbo.__EFMigrationsHistory WHERE MigrationId<=N'20261209223000_CashMovementReports';
INSERT @issues SELECT N'Disabled or untrusted FK',COUNT_BIG(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1;
INSERT @issues SELECT N'Disabled or untrusted CHECK',COUNT_BIG(*) FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1;
;WITH Ledger AS (
 SELECT BranchId,ProductId,SUM(CONVERT(decimal(38,3),Quantity)) Quantity,MIN(UnitId) MinUnit,MAX(UnitId) MaxUnit
 FROM dbo.StockMovements GROUP BY BranchId,ProductId
)
INSERT @issues SELECT N'Stock balance vs movements',COUNT_BIG(*) FROM dbo.StockBalances b FULL JOIN Ledger l ON l.BranchId=b.BranchId AND l.ProductId=b.ProductId
 WHERE b.BranchId IS NULL OR l.BranchId IS NULL OR b.Quantity<>l.Quantity OR b.UnitId<>l.MinUnit OR b.UnitId<>l.MaxUnit;
INSERT @issues SELECT N'Advance over-allocation or reversed advance with allocation',COUNT_BIG(*)
 FROM dbo.PartyAccountEntries e CROSS APPLY(SELECT CONVERT(decimal(28,3),COALESCE(SUM(a.Amount),0)) Used FROM dbo.AdvanceAllocations a WHERE a.AdvanceId=e.Id) x
 WHERE e.Kind=3 AND e.OriginalId IS NULL AND (x.Used<0 OR x.Used>-e.Amount OR (x.Used<>0 AND EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)));
INSERT @issues SELECT N'Allocation party/branch mismatch',COUNT_BIG(*)
 FROM dbo.AdvanceAllocations a JOIN dbo.PartyAccountEntries e ON e.Id=a.AdvanceId
 LEFT JOIN dbo.SalesInvoices s ON s.Id=a.SalesInvoiceId LEFT JOIN dbo.PurchaseInvoices p ON p.Id=a.PurchaseInvoiceId
 WHERE e.Kind<>3 OR e.OriginalId IS NOT NULL
 OR (a.SalesInvoiceId IS NOT NULL AND (s.CustomerId IS NULL OR e.CustomerId IS NULL OR s.CustomerId<>e.CustomerId OR s.BranchId<>e.BranchId))
 OR (a.PurchaseInvoiceId IS NOT NULL AND (e.SupplierId IS NULL OR p.SupplierId<>e.SupplierId OR p.BranchId<>e.BranchId));
INSERT @issues SELECT N'Invalid allocation reversal',COUNT_BIG(*) FROM dbo.AdvanceAllocations a JOIN dbo.AdvanceAllocations o ON o.Id=a.OriginalId
 WHERE o.OriginalId IS NOT NULL OR a.AdvanceId<>o.AdvanceId OR ISNULL(a.SalesInvoiceId,0)<>ISNULL(o.SalesInvoiceId,0) OR ISNULL(a.PurchaseInvoiceId,0)<>ISNULL(o.PurchaseInvoiceId,0) OR a.Amount<>-o.Amount;
INSERT @issues SELECT N'Negative invoice due',COUNT_BIG(*) FROM dbo.AdvanceInvoiceBalances WHERE Balance<0;
INSERT @issues SELECT N'Invalid opening settlement link',COUNT_BIG(*) FROM dbo.PartyAccountEntries s JOIN dbo.PartyAccountEntries e ON e.Id=s.OpeningId
 WHERE s.Kind<>4 OR e.Kind<>1 OR e.OriginalId IS NOT NULL OR s.BranchId<>e.BranchId OR ISNULL(s.CustomerId,0)<>ISNULL(e.CustomerId,0) OR ISNULL(s.SupplierId,0)<>ISNULL(e.SupplierId,0) OR (s.OriginalId IS NULL AND SIGN(s.Amount)=SIGN(e.Amount));
INSERT @issues SELECT N'Opening settlement exceeds opening or reversed opening still settled',COUNT_BIG(*)
 FROM dbo.PartyAccountEntries e CROSS APPLY(SELECT CONVERT(decimal(28,3),COALESCE(SUM(s.Amount),0)) Settled FROM dbo.PartyAccountEntries s WHERE s.OpeningId=e.Id) x
 WHERE e.Kind=1 AND e.OriginalId IS NULL AND (ABS(x.Settled)>ABS(e.Amount) OR (x.Settled<>0 AND SIGN(x.Settled)=SIGN(e.Amount)) OR (x.Settled<>0 AND EXISTS(SELECT 1 FROM dbo.PartyAccountEntries r WHERE r.OriginalId=e.Id)));
INSERT @issues SELECT N'Invalid opening settlement reversal',COUNT_BIG(*) FROM dbo.PartyAccountEntries s JOIN dbo.PartyAccountEntries o ON o.Id=s.OriginalId
 WHERE s.Kind=4 AND (o.Kind<>4 OR o.OriginalId IS NOT NULL OR ISNULL(s.OpeningId,0)<>ISNULL(o.OpeningId,0) OR s.Amount<>-o.Amount OR s.PaymentTypeId<>o.PaymentTypeId);
INSERT @issues SELECT N'Duplicate active delivery',COUNT_BIG(*) FROM (SELECT InvoiceId FROM dbo.SalesDeliveries WHERE ReversedUtc IS NULL GROUP BY InvoiceId HAVING COUNT_BIG(*)>1) d;
-- Compare actual-money views against independent signed sources. Allocations must never appear as cash.
DECLARE @customer decimal(28,3),@supplier decimal(28,3),@customerView decimal(28,3),@supplierView decimal(28,3);
SELECT @customer=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM (
 SELECT CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END Amount FROM dbo.SalesPayments
 UNION ALL SELECT -Amount FROM dbo.PartyAccountEntries WHERE CustomerId IS NOT NULL AND Kind IN(3,4)) x;
SELECT @supplier=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM (
 SELECT CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END Amount FROM dbo.SupplierPayments
 UNION ALL SELECT -RefundAmount FROM dbo.PurchaseReturns WHERE RefundAmount>0
 UNION ALL SELECT -Amount FROM dbo.PartyAccountEntries WHERE SupplierId IS NOT NULL AND Kind IN(3,4)) x;
SELECT @customerView=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM dbo.CustomerCashMovements;
SELECT @supplierView=COALESCE(SUM(CONVERT(decimal(28,3),Amount)),0) FROM dbo.SupplierCashMovements;
INSERT @issues VALUES(N'Customer cash movement totals',CASE WHEN @customer=@customerView THEN 0 ELSE 1 END),(N'Supplier cash movement totals',CASE WHEN @supplier=@supplierView THEN 0 ELSE 1 END);
SELECT CheckName,IssueCount,CASE WHEN IssueCount=0 THEN 'PASS' ELSE 'FAIL' END Result FROM @issues ORDER BY CheckName;
SELECT (SELECT COUNT_BIG(*) FROM dbo.Products) Products,(SELECT COUNT_BIG(*) FROM dbo.PurchaseInvoices) PurchaseInvoices,(SELECT COUNT_BIG(*) FROM dbo.SalesInvoices) SalesInvoices,(SELECT COUNT_BIG(*) FROM dbo.PartyAccountEntries WHERE Kind=4) OpeningSettlementEntries,(SELECT COUNT_BIG(*) FROM dbo.AdvanceAllocations) AdvanceAllocations,(SELECT COUNT_BIG(*) FROM dbo.SalesDeliveries) DeliveryEntries;
IF EXISTS(SELECT 1 FROM @issues WHERE IssueCount<>0) THROW 52902,'Phase 1 reconciliation found differences. Inspect records without changing business data.',1;
SELECT N'PASS: read-only checks on currently stored rows. Zero transaction rows do not establish functional acceptance.' Result;
