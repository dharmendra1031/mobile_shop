-- Read-only; no fixtures. Run after WorkshopBilling (migration 43).
USE [Garage_spare_parts];
GO
-- Invoice/payment and per-original-line return totals.
SELECT i.Id,i.Number,i.BranchId,a.Total,COALESCE(r.Returned,0) Returned,COALESCE(p.Paid,0) Paid
FROM dbo.SalesInvoices i
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),l.NetAmount+l.TaxAmount)) Total FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id) a
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),rl.NetAmount+rl.TaxAmount)) Returned FROM dbo.SalesReturnLines rl WHERE rl.InvoiceId=i.Id) r
OUTER APPLY(SELECT SUM(CONVERT(decimal(28,3),CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END)) Paid FROM dbo.SalesPayments p WHERE p.InvoiceId=i.Id) p
WHERE a.Total IS NULL OR a.Total<=0 OR COALESCE(r.Returned,0)>a.Total OR COALESCE(p.Paid,0)<0 OR COALESCE(p.Paid,0)>a.Total-COALESCE(r.Returned,0)
 OR (COALESCE(p.Paid,0)<a.Total-COALESCE(r.Returned,0) AND i.CustomerId IS NULL)
 OR (i.InventoryEnabled=1 AND i.StockVoucherId IS NULL) OR (i.InventoryEnabled=0 AND i.StockVoucherId IS NOT NULL);
SELECT l.InvoiceId,l.ProductId,l.Quantity,COALESCE(r.Quantity,0) ReturnedQuantity
FROM dbo.SalesLines l OUTER APPLY(SELECT SUM(Quantity) Quantity,SUM(Discount) Discount,SUM(NetAmount) NetAmount,SUM(TaxAmount) TaxAmount FROM dbo.SalesReturnLines rl WHERE rl.InvoiceId=l.InvoiceId AND rl.LineId=l.Id) r
WHERE COALESCE(r.Quantity,0)>l.Quantity OR COALESCE(r.Discount,0)<>dbo.SalesReturnAllocation(l.Discount,l.Quantity,CONVERT(decimal(18,3),COALESCE(r.Quantity,0)))
 OR COALESCE(r.NetAmount,0)<>dbo.SalesReturnAllocation(l.NetAmount,l.Quantity,CONVERT(decimal(18,3),COALESCE(r.Quantity,0)))
 OR COALESCE(r.TaxAmount,0)<>dbo.SalesReturnAllocation(l.TaxAmount,l.Quantity,CONVERT(decimal(18,3),COALESCE(r.Quantity,0)));
SELECT i.Id,i.Number,l.ProductId,l.Quantity,m.Quantity SaleMovement
FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
LEFT JOIN dbo.StockMovements m ON m.VoucherId=i.StockVoucherId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId
WHERE i.InventoryEnabled=1 AND (m.Id IS NULL OR m.Quantity<>-l.Quantity OR m.UnitId<>l.UnitId);
SELECT r.Id,r.Number,rl.ProductId,rl.Quantity,m.Quantity ReturnMovement
FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId
LEFT JOIN dbo.SalesReturnLines rl ON rl.ReturnId=r.Id
LEFT JOIN dbo.SalesLines l ON l.InvoiceId=rl.InvoiceId AND l.Id=rl.LineId
LEFT JOIN dbo.StockMovements m ON m.VoucherId=r.StockVoucherId AND m.BranchId=i.BranchId AND m.ProductId=rl.ProductId
WHERE rl.ReturnId IS NULL OR (i.InventoryEnabled=1 AND (m.Id IS NULL OR m.Quantity<>rl.Quantity OR m.UnitId<>l.UnitId))
 OR (i.InventoryEnabled=0 AND r.StockVoucherId IS NOT NULL);
SELECT p.InvoiceId,p.PaymentTypeId,p.PaymentCode,SUM(CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END) NetPaid
FROM dbo.SalesPayments p GROUP BY p.InvoiceId,p.PaymentTypeId,p.PaymentCode HAVING SUM(CASE WHEN p.OriginalId IS NULL AND p.ReturnId IS NULL THEN p.Amount ELSE -p.Amount END)<0;
-- All result sets should be empty. Empty database is not posting acceptance.
