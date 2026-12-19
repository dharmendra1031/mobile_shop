-- Run only after 17_PurchaseBillingAcceptance.sql in the same isolated database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.PurchaseReturns)
 OR EXISTS(SELECT 1 FROM dbo.SupplierPayments WHERE OriginalId IS NOT NULL)
 THROW 51971,'Use an isolated billing acceptance database without corrections.',1;
DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @supplier int=(SELECT Id FROM dbo.Suppliers WHERE Code=N'PURCHASEQA'),
 @product int=(SELECT Id FROM dbo.Products WHERE Code=N'PURCHASEQA'),
 @cash int=(SELECT Id FROM dbo.Lookups WHERE Kind=1 AND Code=N'CASH' AND Active=1),
 @invoice int,@invoice2 int,@invoice3 int,@receipt3 int,@payment1 int,@payment2 int,@token uniqueidentifier=NEWID(),
 @parts bit,@purchase bit,@vat bit,@accounting bit,@inventory bit,@negative bit,
 @stockSeries int,@returnSeries int,
 @vouchers bigint=(SELECT COUNT_BIG(*) FROM dbo.StockVouchers),
 @movements bigint=(SELECT COUNT_BIG(*) FROM dbo.StockMovements),
 @today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME()));
SELECT @invoice=Id FROM dbo.PurchaseInvoices WHERE SupplierId=@supplier AND SupplierReference=N'QA-INV-1';
SELECT @invoice2=Id FROM dbo.PurchaseInvoices WHERE SupplierId=@supplier AND SupplierReference=N'QA-INV-2';
SELECT @payment1=MIN(Id),@payment2=MAX(Id) FROM dbo.SupplierPayments WHERE InvoiceId=@invoice;
SELECT @receipt3=r.Id FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
 WHERE r.BranchId=@branch AND d.SupplierId=@supplier AND r.InventoryEnabled=0;
IF @branch IS NULL OR @user IS NULL OR @cash IS NULL OR @invoice IS NULL OR @invoice2 IS NULL OR @payment1 IS NULL OR @payment1=@payment2 OR @receipt3 IS NULL
 THROW 51972,'Billing acceptance fixtures missing.',1;
IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=2)
 THROW 51972,'Expected receipt stock fixture missing.',1;
SELECT @parts=SpareParts,@purchase=Purchase,@vat=Vat,@accounting=Accounting,@inventory=Inventory,@negative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1;
SELECT @stockSeries=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=0;
SELECT @returnSeries=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=5;
BEGIN TRY
 UPDATE dbo.ModuleSettings SET SpareParts=1,Purchase=1,Vat=1,Accounting=1,Inventory=1,NegativeStock=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@token,@Note=N'Paid invoice must reject';
  THROW 51973,'Paid invoice returned without payment correction.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51507 THROW; END CATCH;
 EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=0,@Token=@token,@PaymentTypeId=0,@Amount=0,@Reference=N'QA actual payment reversal',@OriginalId=@payment1;
 SET @token=NEWID();
 BEGIN TRY
  EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=0,@Token=@token,@PaymentTypeId=0,@Amount=0,@Reference=N'Duplicate',@OriginalId=@payment1;
  THROW 51974,'Duplicate reversal accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51411 THROW; END CATCH;
 EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=0,@Token=@token,@PaymentTypeId=0,@Amount=0,@Reference=N'QA actual payment reversal',@OriginalId=@payment2;
 IF (SELECT SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END) FROM dbo.SupplierPayments WHERE InvoiceId=@invoice)<>0
  THROW 51975,'Net payments not zero after reversals.',1;
 SET @token=NEWID();
 UPDATE dbo.ModuleSettings SET Inventory=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice2,@Token=@token,@Note=N'Inventory disabled';
  THROW 51976,'Linked stock return allowed while inventory disabled.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51508 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Inventory=1 WHERE Id=1;
 UPDATE dbo.DocumentSeries SET NextNumber=999999999 WHERE BranchId=@branch AND Kind=0;
 BEGIN TRY
  EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice2,@Token=@token,@Note=N'Force stock posting rollback';
  THROW 51977,'Return survived failed stock posting.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51011 THROW; END CATCH;
 UPDATE dbo.DocumentSeries SET NextNumber=@stockSeries WHERE BranchId=@branch AND Kind=0;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReturns) OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@vouchers
 OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=5)<>@returnSeries
  THROW 51978,'Return transaction rollback incomplete.',1;
 EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice2,@Token=@token,@Note=N'QA full return';
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=.751)
 OR NOT EXISTS(SELECT 1 FROM dbo.PurchaseReturns r JOIN dbo.StockVouchers v ON v.Id=r.StockVoucherId
   JOIN dbo.PurchaseInvoices i ON i.Id=r.InvoiceId JOIN dbo.PurchaseReceipts gr ON gr.Id=i.ReceiptId
   WHERE r.InvoiceId=@invoice2 AND v.OriginalId=gr.StockVoucherId)
  THROW 51979,'Return stock link or quantity mismatch.',1;
 SET @token=NEWID();
 BEGIN TRY
  EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice2,@Token=@token,@Note=N'Duplicate';
  THROW 51980,'Duplicate purchase return accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51506 THROW; END CATCH;
 BEGIN TRY
  EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice2,@Token=@token,@PaymentTypeId=@cash,@Amount=1;
  THROW 51981,'Returned invoice accepted payment.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51412 THROW; END CATCH;
 EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@token,@Note=N'QA full return after payment corrections';
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=0)
  THROW 51982,'Stock did not return to zero.',1;
 -- Original receipt with inventory disabled never creates a compensating stock movement.
 SET @token=NEWID();
 EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@receipt3,@Token=@token,@SupplierReference=N'QA-INV-3',@InvoiceDate=@today,@ConfirmedTotal=5;
 SELECT @invoice3=Id FROM dbo.PurchaseInvoices WHERE RequestToken=@token;
 SET @token=NEWID();
 EXEC dbo.PostPurchaseReturn @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice3,@Token=@token,@Note=N'QA inventory-off original receipt';
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseReturns WHERE InvoiceId=@invoice3 AND StockVoucherId IS NULL)
 OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@vouchers+2 OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@movements+2
 OR (SELECT COUNT(*) FROM dbo.PurchaseReturns)<>3 OR (SELECT COUNT(*) FROM dbo.SupplierPayments)<>4
 OR (SELECT SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END) FROM dbo.SupplierPayments)<>0
 OR EXISTS(SELECT 1 FROM dbo.PurchaseInvoices i WHERE NOT EXISTS(SELECT 1 FROM dbo.PurchaseReturns r WHERE r.InvoiceId=i.Id))
  THROW 51983,'Purchase correction or stock reconciliation mismatch.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat,Accounting=@accounting,Inventory=@inventory,NegativeStock=@negative WHERE Id=1;
 SELECT N'PASS: full return, actual payment correction, atomic rollback, source stock reversal, no duplicate or later payment, zero payable.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat,Accounting=@accounting,Inventory=@inventory,NegativeStock=@negative WHERE Id=1;
 UPDATE dbo.DocumentSeries SET NextNumber=@stockSeries WHERE BranchId=@branch AND Kind=0 AND NextNumber=999999999;
 THROW;
END CATCH;
