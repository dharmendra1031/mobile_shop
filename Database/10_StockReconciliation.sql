-- Read-only: no rows means balance quantity equals signed movements.
WITH Ledger AS (
 SELECT BranchId,ProductId,SUM(CONVERT(decimal(38,3),Quantity)) Quantity, MIN(UnitId) MinUnit,MAX(UnitId) MaxUnit
 FROM dbo.StockMovements GROUP BY BranchId,ProductId
)
SELECT COALESCE(b.BranchId,l.BranchId) BranchId,COALESCE(b.ProductId,l.ProductId) ProductId,
 b.Quantity Balance,l.Quantity LedgerQuantity,b.UnitId,l.MinUnit,l.MaxUnit
FROM dbo.StockBalances b FULL JOIN Ledger l ON b.BranchId=l.BranchId AND b.ProductId=l.ProductId
WHERE b.BranchId IS NULL OR l.BranchId IS NULL OR b.Quantity<>l.Quantity OR b.UnitId<>l.MinUnit OR b.UnitId<>l.MaxUnit;
