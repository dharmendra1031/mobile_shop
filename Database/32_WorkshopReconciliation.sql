-- Read-only. Run after WorkshopExpenseAttribution (61) on the existing database. No fixtures.
USE [Garage_spare_parts];
GO
SET NOCOUNT ON;
IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261210017000_WorkshopExpenseAttribution')
 THROW 52840,'WorkshopExpenseAttribution has not been applied.',1;
DECLARE @issues TABLE(CheckName nvarchar(120),IssueCount bigint);
INSERT @issues SELECT N'Workshop invoice job state / branch / customer / double stock',COUNT_BIG(*)
FROM dbo.SalesInvoices i JOIN dbo.JobCards j ON j.Id=i.JobCardId
WHERE i.BranchId<>j.BranchId OR i.CustomerId<>j.CustomerId OR j.Status NOT IN(10,11) OR i.InventoryEnabled<>0 OR i.StockVoucherId IS NOT NULL;
INSERT @issues SELECT N'Workshop invoice original estimate snapshot mismatch',COUNT_BIG(*)
FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id
LEFT JOIN dbo.JobEstimateLines e ON e.Id=l.JobEstimateLineId AND e.JobCardId=i.JobCardId
WHERE i.JobCardId IS NOT NULL AND (e.Id IS NULL OR ISNULL(e.ProductId,0)<>ISNULL(l.ProductId,0) OR ISNULL(e.ServiceId,0)<>ISNULL(l.ServiceId,0)
 OR e.Quantity<>l.Quantity OR e.ServiceRate+e.LabourRate<>l.Rate OR e.LabourRate<>l.LabourRate OR e.Discount<>l.Discount
 OR ISNULL(e.TaxId,0)<>ISNULL(l.TaxId,0) OR e.TaxRate<>l.TaxRate OR e.NetAmount<>l.NetAmount OR e.TaxAmount<>l.TaxAmount);
INSERT @issues SELECT N'Unbilled approved line on posted workshop job',COUNT_BIG(*)
FROM dbo.SalesInvoices i JOIN dbo.JobEstimateLines e ON e.JobCardId=i.JobCardId
WHERE NOT EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id AND l.JobEstimateLineId=e.Id);
INSERT @issues SELECT N'Workshop invoice parts not matched to net issue movements',COUNT_BIG(*)
FROM dbo.SalesInvoices i JOIN dbo.SalesLines l ON l.InvoiceId=i.Id AND l.ProductId IS NOT NULL
WHERE i.JobCardId IS NOT NULL AND COALESCE((SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) FROM dbo.JobPartMovements m
 WHERE m.JobCardId=i.JobCardId AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId AND m.UnitId=l.UnitId),0)
 <>-(SELECT SUM(CONVERT(decimal(28,3),x.Quantity)) FROM dbo.SalesLines x WHERE x.InvoiceId=i.Id AND x.ProductId=l.ProductId)
 +COALESCE((SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) FROM dbo.DeliveredPartReturns c JOIN dbo.SalesReturnLines rl ON rl.ReturnId=c.ReturnId AND rl.LineId=c.LineId JOIN dbo.StockMovements m ON m.VoucherId=c.StockVoucherId WHERE rl.InvoiceId=i.Id AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId),0);
INSERT @issues SELECT N'Net issued parts absent from posted job invoice',COUNT_BIG(*)
FROM (SELECT i.Id,m.ProductId,m.UnitId FROM dbo.SalesInvoices i JOIN dbo.JobPartMovements m ON m.JobCardId=i.JobCardId
WHERE NOT EXISTS(SELECT 1 FROM dbo.SalesLines l WHERE l.InvoiceId=i.Id AND l.ProductId=m.ProductId AND l.UnitId=m.UnitId)
GROUP BY i.Id,m.ProductId,m.UnitId HAVING SUM(CONVERT(decimal(28,3),m.Quantity))<>0) mismatch;
INSERT @issues SELECT N'Over-returned original job issue',COUNT_BIG(*)
FROM dbo.JobPartMovements m WHERE m.MovementType=1 AND
 COALESCE((SELECT SUM(CONVERT(decimal(28,3),x.Quantity)) FROM dbo.JobPartMovements x WHERE x.IssueVoucherId=m.VoucherId AND x.ProductId=m.ProductId AND x.BranchId=m.BranchId AND x.MovementType<>1),0)>-m.Quantity;
INSERT @issues SELECT N'Financial return stock posting on workshop invoice',COUNT_BIG(*)
FROM dbo.SalesReturns r JOIN dbo.SalesInvoices i ON i.Id=r.InvoiceId WHERE i.JobCardId IS NOT NULL AND r.StockVoucherId IS NOT NULL;
INSERT @issues SELECT N'Return source product mismatch',COUNT_BIG(*)
FROM dbo.SalesReturnLines r JOIN dbo.SalesLines l ON l.InvoiceId=r.InvoiceId AND l.Id=r.LineId WHERE ISNULL(r.ProductId,0)<>ISNULL(l.ProductId,0);
INSERT @issues SELECT N'Workshop delivery state mismatch',COUNT_BIG(*)
FROM dbo.SalesInvoices i JOIN dbo.JobCards j ON j.Id=i.JobCardId
WHERE (j.Status=11 AND NOT EXISTS(SELECT 1 FROM dbo.SalesDeliveries d WHERE d.InvoiceId=i.Id AND d.ReversedUtc IS NULL))
 OR (j.Status<>11 AND EXISTS(SELECT 1 FROM dbo.SalesDeliveries d WHERE d.InvoiceId=i.Id AND d.ReversedUtc IS NULL));
INSERT @issues SELECT N'Workshop invoice without latest passed quality check',COUNT_BIG(*)
FROM dbo.SalesInvoices i WHERE i.JobCardId IS NOT NULL AND NOT EXISTS(SELECT 1 FROM
 (SELECT TOP(1) WorkVerified,SafetyVerified,ConditionVerified,FinalInspection FROM dbo.JobQualityChecks WHERE JobCardId=i.JobCardId ORDER BY Id DESC) q
 WHERE q.WorkVerified=1 AND q.SafetyVerified=1 AND q.ConditionVerified=1 AND q.FinalInspection=1);
INSERT @issues SELECT N'Cancelled approved warranty claim has processed repeat job',COUNT_BIG(*)
FROM dbo.JobWarrantyClaims c LEFT JOIN dbo.JobCards j ON j.Id=c.RepeatJobId
WHERE c.Status=5 AND c.RepeatJobId IS NOT NULL AND
 (j.Id IS NULL OR j.Status<>12 OR EXISTS(SELECT 1 FROM dbo.SalesInvoices i WHERE i.JobCardId=j.Id)
 OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues p WHERE p.JobCardId=j.Id)
 OR EXISTS(SELECT 1 FROM dbo.TechnicianWorkSessions w WHERE w.JobCardId=j.Id));
INSERT @issues SELECT N'Duplicate non-rejected / non-cancelled warranty coverage claims',COUNT_BIG(*)
FROM (SELECT LineId FROM dbo.JobWarrantyClaims WHERE Status<>3 AND Status<>5 GROUP BY LineId HAVING COUNT_BIG(*)>1) duplicate;
INSERT @issues SELECT N'Duplicate technician login links',COUNT_BIG(*)
FROM (SELECT UserId FROM dbo.Technicians WHERE UserId IS NOT NULL GROUP BY UserId HAVING COUNT_BIG(*)>1) duplicate;
INSERT @issues SELECT N'Part warranty replacement stock mismatch',COUNT_BIG(*)
FROM dbo.PartWarrantyClaims c JOIN dbo.SalesLines l ON l.Id=c.LineId JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
LEFT JOIN dbo.StockVouchers v ON v.Id=c.StockVoucherId
LEFT JOIN dbo.StockMovements m ON m.VoucherId=v.Id AND m.BranchId=i.BranchId AND m.ProductId=l.ProductId AND m.UnitId=l.UnitId
WHERE c.Status IN(4,5) AND (v.Id IS NULL OR v.Kind<>3 OR v.BranchId<>i.BranchId OR m.Id IS NULL OR m.Quantity<>-c.Quantity);
INSERT @issues SELECT N'Part warranty reversal mismatch',COUNT_BIG(*)
FROM dbo.PartWarrantyClaims c LEFT JOIN dbo.StockVouchers v ON v.Id=c.ReverseVoucherId
WHERE (c.Status=5 AND (v.Id IS NULL OR v.Kind<>8 OR v.OriginalId<>c.StockVoucherId OR v.RequestToken<>c.ReverseToken))
 OR (c.Status<>5 AND c.ReverseToken IS NOT NULL);
INSERT @issues SELECT N'Active warranty claim on returned line',COUNT_BIG(*) FROM dbo.PartWarrantyClaims c
WHERE c.Status IN(1,2,4) AND EXISTS(SELECT 1 FROM dbo.SalesReturnLines r WHERE r.LineId=c.LineId);
INSERT @issues SELECT N'Commission payment or reversal mismatch',COUNT_BIG(*) FROM dbo.CommissionApprovals a
JOIN dbo.SalesInvoices i ON i.Id=a.InvoiceId LEFT JOIN dbo.Expenses e ON e.Id=a.ExpenseId LEFT JOIN dbo.Expenses r ON r.Id=a.ReverseExpenseId
WHERE (a.Status IN(2,4) AND (e.Id IS NULL OR e.BranchId<>i.BranchId OR e.Amount<>a.Amount OR e.OriginalId IS NOT NULL))
 OR (a.Status=4 AND (r.Id IS NULL OR r.OriginalId<>e.Id OR r.Amount<>e.Amount OR r.BranchId<>e.BranchId))
 OR (a.Status=2 AND EXISTS(SELECT 1 FROM dbo.Expenses x WHERE x.OriginalId=e.Id));
INSERT @issues SELECT N'Commission approved amount differs from current calculation',COUNT_BIG(*) FROM dbo.CommissionApprovals a
JOIN dbo.CommissionCandidates c ON c.InvoiceId=a.InvoiceId WHERE a.Status IN(1,2) AND a.Amount<>c.Amount;
INSERT @issues SELECT N'Battery custody source mismatch',COUNT_BIG(*) FROM dbo.BatteryCores c
LEFT JOIN dbo.JobCards j ON j.Id=c.JobCardId LEFT JOIN dbo.PartWarrantyClaims p ON p.Id=c.ClaimId
LEFT JOIN dbo.SalesLines l ON l.Id=p.LineId LEFT JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
WHERE (c.JobCardId IS NOT NULL AND (j.Id IS NULL OR j.BranchId<>c.BranchId))
 OR (c.ClaimId IS NOT NULL AND (p.Id IS NULL OR i.BranchId<>c.BranchId OR p.Quantity<>c.Quantity OR p.Status NOT IN(4,5) OR (p.Status=5 AND c.Status<>4)));
INSERT @issues SELECT N'Part warranty cumulative quantity exceeds original',COUNT_BIG(*)
FROM (SELECT LineId,SUM(CONVERT(decimal(28,3),Quantity)) Quantity FROM dbo.PartWarrantyClaims WHERE Status IN(1,2,4) GROUP BY LineId) c
JOIN dbo.SalesLines l ON l.Id=c.LineId WHERE c.Quantity>l.Quantity;
INSERT @issues SELECT N'Retail battery custody source mismatch',COUNT_BIG(*) FROM dbo.BatteryCores c
LEFT JOIN dbo.SalesLines l ON l.Id=c.RetailLineId LEFT JOIN dbo.SalesInvoices i ON i.Id=l.InvoiceId
WHERE c.RetailLineId IS NOT NULL AND (l.Id IS NULL OR i.Id IS NULL OR i.BranchId<>c.BranchId OR i.JobCardId IS NOT NULL);
INSERT @issues SELECT N'Retail battery custody exceeds originally sold quantity',COUNT_BIG(*)
FROM (SELECT RetailLineId,SUM(CONVERT(decimal(28,3),Quantity)) Quantity FROM dbo.BatteryCores WHERE RetailLineId IS NOT NULL GROUP BY RetailLineId) c
JOIN dbo.SalesLines l ON l.Id=c.RetailLineId WHERE c.Quantity>l.Quantity;
INSERT @issues SELECT N'No-charge warranty job consistency',COUNT_BIG(*) FROM dbo.FreeWarrantyJobs f
JOIN dbo.JobCards j ON j.Id=f.JobCardId JOIN dbo.JobWarrantyClaims c ON c.Id=f.ClaimId JOIN dbo.SalesLines l ON l.Id=c.LineId
WHERE c.RepeatJobId<>f.JobCardId OR EXISTS(SELECT 1 FROM dbo.SalesInvoices i WHERE i.JobCardId=f.JobCardId)
 OR EXISTS(SELECT 1 FROM dbo.JobPartsIssues p WHERE p.JobCardId=f.JobCardId)
 OR (SELECT COUNT(*) FROM dbo.JobEstimateLines e WHERE e.JobCardId=f.JobCardId)<>1
 OR NOT EXISTS(SELECT 1 FROM dbo.JobEstimateLines e WHERE e.JobCardId=f.JobCardId AND e.ServiceId=l.ServiceId AND e.ProductId IS NULL AND e.NetAmount=0 AND e.TaxAmount=0 AND e.Quantity<=l.Quantity)
 OR (f.DeliveredUtc IS NOT NULL AND (c.Status<>4 OR j.Status<>11))
 OR (f.DeliveredUtc IS NULL AND j.Status=11);
INSERT @issues SELECT N'Delivered correction exceeds credited quantity',COUNT_BIG(*) FROM dbo.SalesReturnLines rl
WHERE COALESCE((SELECT SUM(CONVERT(decimal(28,3),m.Quantity)) FROM dbo.DeliveredPartReturns c JOIN dbo.StockMovements m ON m.VoucherId=c.StockVoucherId WHERE c.ReturnId=rl.ReturnId AND c.LineId=rl.LineId),0)>rl.Quantity;
INSERT @issues SELECT N'Delivered correction source mismatch',COUNT_BIG(*) FROM dbo.DeliveredPartReturns c JOIN dbo.JobPartReturns p ON p.StockVoucherId=c.StockVoucherId
JOIN dbo.JobPartsIssues ji ON ji.StockVoucherId=p.IssueVoucherId JOIN dbo.SalesReturnLines rl ON rl.ReturnId=c.ReturnId AND rl.LineId=c.LineId
JOIN dbo.SalesInvoices i ON i.Id=rl.InvoiceId JOIN dbo.StockMovements m ON m.VoucherId=c.StockVoucherId
WHERE ji.JobCardId<>i.JobCardId OR m.BranchId<>i.BranchId OR m.ProductId<>rl.ProductId OR m.Quantity<=0;
INSERT @issues SELECT N'Workshop expense attribution mismatch',COUNT_BIG(*) FROM dbo.WorkshopExpenseAttributions a
JOIN dbo.Expenses e ON e.Id=a.ExpenseId LEFT JOIN dbo.SalesInvoices i ON i.Id=a.InvoiceId
WHERE a.GarageAmount>e.Amount OR e.OriginalId IS NOT NULL OR (a.Scope=1 AND (i.JobCardId IS NULL OR i.BranchId<>e.BranchId))
 OR EXISTS(SELECT 1 FROM dbo.CommissionApprovals c WHERE c.ExpenseId=e.Id);
SELECT * FROM @issues;
SELECT t.Id TechnicianId,t.UserId,u.UserName,r.Name CurrentRole,t.Active TechnicianActive
FROM dbo.Technicians t JOIN dbo.Users u ON u.UserId=t.UserId JOIN dbo.Roles r ON r.RoleId=u.RoleId
WHERE r.NormalizedName<>N'TECHNICIAN' OR t.Active=0; -- Inactive links are not authorized for work.
SELECT COUNT_BIG(*) WorkshopInvoices FROM dbo.SalesInvoices WHERE JobCardId IS NOT NULL;
SELECT COUNT_BIG(*) LegacyDeliveredJobsWithoutInvoice FROM dbo.JobCards j WHERE j.Status=11 AND NOT EXISTS(SELECT 1 FROM dbo.SalesInvoices i WHERE i.JobCardId=j.Id) AND NOT EXISTS(SELECT 1 FROM dbo.FreeWarrantyJobs f WHERE f.JobCardId=j.Id AND f.DeliveredUtc IS NOT NULL);
IF EXISTS(SELECT 1 FROM @issues WHERE IssueCount<>0) THROW 52840,'Workshop reconciliation reported issues.',1;
-- Empty business data is not transaction acceptance. Run Database/24_SalesReconciliation.sql and 31_Phase1Reconciliation.sql as well.
