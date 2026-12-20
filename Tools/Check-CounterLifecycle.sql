-- Read-only check of EXISTING posted documents. Supply the branch and both invoice IDs.
-- Use a full direct purchase and a subsequent sale of the same product(s).
-- Balance is the current branch balance, not the balance at the time of receipt.
SET NOCOUNT ON;
DECLARE @BranchId int=NULL, @PurchaseId int=NULL, @SaleId int=NULL;
IF NOT EXISTS (SELECT 1 FROM dbo.PurchaseInvoices WHERE Id=@PurchaseId AND BranchId=@BranchId)
    THROW 50001,'Select a purchase invoice in this branch.',1;
IF NOT EXISTS (SELECT 1 FROM dbo.SalesInvoices WHERE Id=@SaleId AND BranchId=@BranchId)
    THROW 50002,'Select a sales invoice in this branch.',1;

-- Full receipt, stock posting and movement ledger versus current stock.
SELECT i.Number AS PurchaseInvoice,d.Number AS PurchaseOrder,r.Number AS GRN,
       l.ProductId,l.ProductCode,l.Quantity AS Ordered,rl.Quantity AS Received,
       r.StockVoucherId,m.Incoming,m.LedgerQty,b.Quantity AS Balance,s.Sold,
       CASE WHEN r.InventoryEnabled=0 THEN 'Inventory disabled'
            WHEN d.SupplierId<>i.SupplierId OR r.StockVoucherId IS NULL OR rl.Quantity IS NULL
              OR rl.Quantity<>l.Quantity OR m.Incoming IS NULL OR m.Incoming<>rl.Quantity
              OR b.Quantity IS NULL OR b.Quantity<>m.LedgerQty OR il.OrderLineId IS NULL THEN 'Check'
            ELSE 'Matched' END AS ReceiptCheck
FROM dbo.PurchaseInvoices i
JOIN dbo.PurchaseReceipts r ON r.Id=i.ReceiptId AND r.BranchId=i.BranchId
JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId AND d.BranchId=i.BranchId
JOIN dbo.PurchaseLines l ON l.DocumentId=d.Id
LEFT JOIN dbo.PurchaseReceiptLines rl ON rl.ReceiptId=r.Id AND rl.OrderLineId=l.Id
LEFT JOIN dbo.PurchaseInvoiceLines il ON il.InvoiceId=i.Id AND il.OrderLineId=l.Id
LEFT JOIN dbo.StockBalances b ON b.BranchId=i.BranchId AND b.ProductId=l.ProductId
OUTER APPLY (SELECT SUM(CASE WHEN x.VoucherId=r.StockVoucherId THEN x.Quantity END) Incoming,
                    SUM(x.Quantity) LedgerQty
             FROM dbo.StockMovements x WHERE x.BranchId=i.BranchId AND x.ProductId=l.ProductId) m
OUTER APPLY (SELECT SUM(x.Quantity) Sold FROM dbo.SalesLines x
             WHERE x.InvoiceId=@SaleId AND x.ProductId=l.ProductId) s
WHERE i.Id=@PurchaseId AND i.BranchId=@BranchId;

-- Supplier invoice contribution after reversals, advance allocations, returns and refunds.
SELECT i.Number,i.SupplierId,i.SupplierReference,t.Total,paid.NetPaid,adv.Applied,ret.Credit,refund.Amount AS Refunded,
       t.Total-paid.NetPaid-adv.Applied-ret.Credit+refund.Amount AS SupplierDue,
       (SELECT COUNT(*) FROM dbo.PurchaseInvoices dup WHERE dup.BranchId=i.BranchId
        AND dup.SupplierId=i.SupplierId AND dup.SupplierReference=i.SupplierReference) AS ReferenceCount
FROM dbo.PurchaseInvoices i
OUTER APPLY (SELECT SUM(NetAmount+TaxAmount) Total FROM dbo.PurchaseInvoiceLines WHERE InvoiceId=i.Id) t
OUTER APPLY (SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END),0) NetPaid
             FROM dbo.SupplierPayments WHERE InvoiceId=i.Id) paid
OUTER APPLY (SELECT COALESCE(SUM(Amount),0) Applied FROM dbo.AdvanceAllocations WHERE PurchaseInvoiceId=i.Id) adv
OUTER APPLY (SELECT COALESCE(SUM(NetAmount+TaxAmount),0) Credit FROM dbo.PurchaseReturnLines WHERE InvoiceId=i.Id) ret
OUTER APPLY (SELECT COALESCE(SUM(RefundAmount),0) Amount FROM dbo.PurchaseReturns WHERE InvoiceId=i.Id) refund
WHERE i.Id=@PurchaseId AND i.BranchId=@BranchId;

-- Posted line totals already include the exchange credit. Do not deduct it twice.
SELECT i.Number,i.TerminalId,t.Total,t.ExchangeCredit,p.NetPaid,a.Applied,r.Credit,
       t.Total-p.NetPaid-a.Applied-r.Credit AS CustomerDue
FROM dbo.SalesInvoices i
OUTER APPLY (SELECT SUM(NetAmount+TaxAmount) Total,SUM(ExchangeCredit) ExchangeCredit
             FROM dbo.SalesLines WHERE InvoiceId=i.Id) t
OUTER APPLY (SELECT COALESCE(SUM(CASE WHEN OriginalId IS NULL AND ReturnId IS NULL THEN Amount ELSE -Amount END),0) NetPaid
             FROM dbo.SalesPayments WHERE InvoiceId=i.Id) p
OUTER APPLY (SELECT COALESCE(SUM(Amount),0) Applied FROM dbo.AdvanceAllocations WHERE SalesInvoiceId=i.Id) a
OUTER APPLY (SELECT COALESCE(SUM(NetAmount+TaxAmount),0) Credit FROM dbo.SalesReturnLines WHERE InvoiceId=i.Id) r
WHERE i.Id=@SaleId AND i.BranchId=@BranchId;
SELECT p.PaymentCode,p.Amount,p.CashReceived,p.ChangeAmount,p.OriginalId,p.ReturnId
FROM dbo.SalesPayments p JOIN dbo.SalesInvoices i ON i.Id=p.InvoiceId
WHERE i.Id=@SaleId AND i.BranchId=@BranchId;
