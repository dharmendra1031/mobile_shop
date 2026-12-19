-- Run only after 15_ReceiptAcceptance.sql in the same isolated database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.PurchaseInvoices) OR EXISTS(SELECT 1 FROM dbo.SupplierPayments)
 THROW 51960,'Use an isolated receipt acceptance database with no billing history.',1;
DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @supplier int=(SELECT Id FROM dbo.Suppliers WHERE Code=N'PURCHASEQA'),
 @cash int=(SELECT Id FROM dbo.Lookups WHERE Kind=1 AND Code=N'CASH' AND Active=1),
 @first int,@second int,@invoice int,@invoice2 int,@token uniqueidentifier=NEWID(),@other uniqueidentifier,
 @today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())),
 @parts bit,@purchase bit,@vat bit,@accounting bit,
 @stockCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockMovements),
 @balanceCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockBalances),
 @voucherCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockVouchers);
SELECT @first=MIN(r.Id),@second=MAX(r.Id) FROM dbo.PurchaseReceipts r JOIN dbo.PurchaseDocuments d ON d.Id=r.OrderId
 WHERE r.BranchId=@branch AND d.SupplierId=@supplier AND r.InventoryEnabled=1;
IF @branch IS NULL OR @user IS NULL OR @cash IS NULL OR @first IS NULL OR @second IS NULL OR @first=@second
 THROW 51961,'Receipt acceptance fixtures missing.',1;
SELECT @parts=SpareParts,@purchase=Purchase,@vat=Vat,@accounting=Accounting FROM dbo.ModuleSettings WHERE Id=1;
BEGIN TRY
 UPDATE dbo.ModuleSettings SET SpareParts=1,Purchase=1,Vat=1,Accounting=0 WHERE Id=1;
 IF (SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceAmounts(@first))<>3.549
 OR (SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceAmounts(@second))<>5.901
  THROW 51962,'Approved PO amount allocation mismatch.',1;
 BEGIN TRY
  EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@first,@Token=@token,@SupplierReference=N'QA-INV-1',@InvoiceDate=@today,@ConfirmedTotal=3.550;
  THROW 51963,'Mismatched supplier invoice accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51408 THROW; END CATCH;
 -- Post in reverse receipt order: amounts must be independent of posting sequence.
 SET @other=NEWID();
 EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@second,@Token=@other,@SupplierReference=N'QA-INV-2',@InvoiceDate=@today,@ConfirmedTotal=5.901;
 SELECT @invoice2=Id FROM dbo.PurchaseInvoices WHERE RequestToken=@other;
 BEGIN TRY
  EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@first,@Token=@token,@SupplierReference=N'QA-INV-2',@InvoiceDate=@today,@ConfirmedTotal=3.549;
  THROW 51964,'Duplicate supplier reference accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51406 THROW; END CATCH;
 EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@first,@Token=@token,@SupplierReference=N'QA-INV-1',@InvoiceDate=@today,@ConfirmedTotal=3.549;
 SELECT @invoice=Id FROM dbo.PurchaseInvoices WHERE RequestToken=@token;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.PostPurchaseInvoice @BranchId=@branch,@UserId=@user,@ReceiptId=@first,@Token=@other,@SupplierReference=N'QA-INV-3',@InvoiceDate=@today,@ConfirmedTotal=3.549;
  THROW 51965,'Duplicate receipt invoiced.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51406 THROW; END CATCH;
 IF (SELECT SUM(NetAmount) FROM dbo.PurchaseInvoiceLines)<>9 OR (SELECT SUM(TaxAmount) FROM dbo.PurchaseInvoiceLines)<>.450
  THROW 51966,'Invoice totals do not reconcile to approved PO.',1;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@other,@PaymentTypeId=@cash,@Amount=1;
  THROW 51967,'Disabled accounting allowed payment.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51403 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Accounting=1 WHERE Id=1;
 EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@other,@PaymentTypeId=@cash,@Amount=1;
 BEGIN TRY
  EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@other,@PaymentTypeId=@cash,@Amount=1;
  THROW 51968,'Duplicate payment accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51406 THROW; END CATCH;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@other,@PaymentTypeId=@cash,@Amount=2.550;
  THROW 51969,'Overpayment accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51408 THROW; END CATCH;
 EXEC dbo.PostSupplierPayment @BranchId=@branch,@UserId=@user,@InvoiceId=@invoice,@Token=@other,@PaymentTypeId=@cash,@Amount=2.549;
 IF (SELECT COUNT(*) FROM dbo.PurchaseInvoices)<>2 OR (SELECT COUNT(*) FROM dbo.SupplierPayments)<>2
 OR (SELECT SUM(Amount) FROM dbo.SupplierPayments WHERE InvoiceId=@invoice)<>3.549
 OR (SELECT SUM(NetAmount+TaxAmount) FROM dbo.PurchaseInvoiceLines)-(SELECT SUM(Amount) FROM dbo.SupplierPayments)<>5.901
 OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@stockCount OR (SELECT COUNT_BIG(*) FROM dbo.StockBalances)<>@balanceCount
 OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@voucherCount
  THROW 51970,'Invoice, payment or stock reconciliation mismatch.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat,Accounting=@accounting WHERE Id=1;
 SELECT N'PASS: allocated amounts, matching supplier invoice, duplicate prevention, partial/final payment, outstanding 5.901 and no stock repost.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat,Accounting=@accounting WHERE Id=1;
 THROW;
END CATCH;
