-- Run only after 13_PurchaseAcceptance.sql in the same isolated database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.PurchaseReceipts)
 THROW 51950,'Use an isolated purchase acceptance database without receipts.',1;
DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @supplier int=(SELECT Id FROM dbo.Suppliers WHERE Code=N'PURCHASEQA'),
 @product int=(SELECT Id FROM dbo.Products WHERE Code=N'PURCHASEQA'),
 @order int,@line int,@token uniqueidentifier=NEWID(),@other uniqueidentifier,@receipt int,@stock int,
 @version binary(8),@order2 int,@line2 int,@lines nvarchar(max),@doc nvarchar(max),
 @today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())),
 @parts bit,@purchase bit,@inventory bit,@stockSeries int,@receiptSeries int,
 @initial decimal(18,3),@vouchers bigint=(SELECT COUNT_BIG(*) FROM dbo.StockVouchers),
 @movements bigint=(SELECT COUNT_BIG(*) FROM dbo.StockMovements);
SELECT @order=d.Id,@line=l.Id FROM dbo.PurchaseDocuments d JOIN dbo.PurchaseLines l ON l.DocumentId=d.Id
 WHERE d.BranchId=@branch AND d.SupplierId=@supplier AND d.Kind=2 AND d.Status=1 AND l.ProductId=@product AND l.Quantity=2;
IF @branch IS NULL OR @user IS NULL OR @line IS NULL THROW 51951,'Purchase acceptance fixtures missing.',1;
SELECT @parts=SpareParts,@purchase=Purchase,@inventory=Inventory FROM dbo.ModuleSettings WHERE Id=1;
SELECT @stockSeries=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=0;
SELECT @receiptSeries=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=3;
SELECT @initial=COALESCE((SELECT Quantity FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product),0);
BEGIN TRY
 UPDATE dbo.ModuleSettings SET SpareParts=1,Purchase=1,Inventory=1 WHERE Id=1;
 SET @lines=N'[{"OrderLineId":'+CONVERT(nvarchar(12),@line)+N',"Quantity":0.751}]';
 -- Force failure after receipt insert, at the stock number allocation boundary.
 UPDATE dbo.DocumentSeries SET NextNumber=999999999 WHERE BranchId=@branch AND Kind=0;
 BEGIN TRY
  EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order,@Token=@token,@Lines=@lines;
  THROW 51952,'Receipt survived failed stock posting.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51011 THROW; END CATCH;
 UPDATE dbo.DocumentSeries SET NextNumber=@stockSeries WHERE BranchId=@branch AND Kind=0;
 IF EXISTS(SELECT 1 FROM dbo.PurchaseReceipts) OR EXISTS(SELECT 1 FROM dbo.PurchaseReceiptLines)
 OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@vouchers OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@movements
 OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=3)<>@receiptSeries
  THROW 51953,'Receipt rollback was incomplete.',1;
 EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order,@Token=@token,@Lines=@lines;
 SELECT @receipt=Id,@stock=StockVoucherId FROM dbo.PurchaseReceipts WHERE RequestToken=@token;
 IF @stock IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.StockMovements WHERE VoucherId=@stock AND ProductId=@product AND Quantity=.751)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=@initial+.751)
  THROW 51954,'Partial receipt stock mismatch.',1;
 BEGIN TRY
  EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order,@Token=@token,@Lines=@lines;
  THROW 51955,'Duplicate receipt accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51305 THROW; END CATCH;
 SET @other=NEWID();
 SET @lines=N'[{"OrderLineId":'+CONVERT(nvarchar(12),@line)+N',"Quantity":1.250}]';
 BEGIN TRY
  EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order,@Token=@other,@Lines=@lines;
  THROW 51956,'Over-receipt accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51308 THROW; END CATCH;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.PostStockVoucher @branch,NULL,8,@user,@other,N'Unlinked manual reversal',N'[]',@stock;
  THROW 51957,'Manual reversal of linked receipt accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51006 THROW; END CATCH;
 SET @other=NEWID();
 SET @lines=N'[{"OrderLineId":'+CONVERT(nvarchar(12),@line)+N',"Quantity":1.249}]';
 EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order,@Token=@other,@Lines=@lines;
 IF (SELECT SUM(Quantity) FROM dbo.PurchaseReceiptLines WHERE OrderLineId=@line)<>2
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=@initial+2)
  THROW 51958,'Final receipt quantity mismatch.',1;
 -- Separate approved order: physical receipt with Inventory OFF has no stock effect.
 SET @other=NEWID();
 SET @doc=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":1,"Rate":5,"Discount":0,"TaxId":null}]';
 EXEC dbo.SavePurchaseDocument @Operation=1,@BranchId=@branch,@UserId=@user,@Kind=2,@Token=@other,@SupplierId=@supplier,@DocumentDate=@today,@Lines=@doc;
 SELECT @order2=Id,@version=RowVersion FROM dbo.PurchaseDocuments WHERE RequestToken=@other;
 SELECT @line2=Id FROM dbo.PurchaseLines WHERE DocumentId=@order2;
 EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@order2,@Version=@version;
 SET @other=NEWID();
 SET @lines=N'[{"OrderLineId":'+CONVERT(nvarchar(12),@line2)+N',"Quantity":1}]';
 UPDATE dbo.ModuleSettings SET Inventory=0 WHERE Id=1;
 EXEC dbo.PostPurchaseReceipt @BranchId=@branch,@UserId=@user,@OrderId=@order2,@Token=@other,@Lines=@lines;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseReceipts WHERE RequestToken=@other AND InventoryEnabled=0 AND StockVoucherId IS NULL)
 OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@vouchers+2 OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@movements+2
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=@initial+2)
  THROW 51959,'Disabled inventory received stock.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Inventory=@inventory WHERE Id=1;
 SELECT N'PASS: partial/full receipt, atomic rollback, duplicate/over-receipt rejection, linked reversal rejection, inventory-off receipt.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Inventory=@inventory WHERE Id=1;
 -- Restore the artificial exhaustion only if it has not already been restored.
 UPDATE dbo.DocumentSeries SET NextNumber=@stockSeries WHERE BranchId=@branch AND Kind=0 AND NextNumber=999999999;
 THROW;
END CATCH;
