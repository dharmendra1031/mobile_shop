-- Writes test fixtures only to a freshly initialized isolated acceptance database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.PurchaseDocuments)
 THROW 51930,'Use an isolated acceptance database with no purchase documents.',1;
DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @unit int=(SELECT Id FROM dbo.Lookups WHERE Kind=5 AND Code=N'PCS' AND Active=1),
 @supplier int,@category int,@product int,@tax int,@quote int,@order int,@version binary(8),@newVersion binary(8),
 @token uniqueidentifier=NEWID(),@other uniqueidentifier,@lines nvarchar(max),
 @today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())),
 @parts bit,@purchase bit,@vat bit,
 @stockCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockMovements),
 @balanceCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockBalances),
 @voucherCount bigint=(SELECT COUNT_BIG(*) FROM dbo.StockVouchers);
IF @branch IS NULL OR @user IS NULL OR @unit IS NULL THROW 51931,'Development seed fixtures missing.',1;
SELECT @parts=SpareParts,@purchase=Purchase,@vat=Vat FROM dbo.ModuleSettings WHERE Id=1;
IF @parts IS NULL THROW 51931,'Module settings missing.',1;
BEGIN TRY
 UPDATE dbo.ModuleSettings SET SpareParts=1,Purchase=1,Vat=1 WHERE Id=1;
 INSERT dbo.Suppliers(Code,Name,CreditLimit,Active) VALUES(N'PURCHASEQA',N'Purchase QA Supplier',0,1);
 SET @supplier=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Lookups(Kind,Code,Name,Active) VALUES(6,N'PURCHASEQA',N'Purchase QA Category',1);
 SET @category=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Products(Code,Name,Barcode,BarcodeFormat,CategoryId,UnitId,PurchasePrice,SellingPrice,MinimumStock,Active)
 VALUES(N'PURCHASEQA',N'Purchase QA Part',N'PURCHASEQA',1,@category,@unit,5,8,0,1);
 SET @product=CONVERT(int,SCOPE_IDENTITY());
 -- Arbitrary 5% fixture exercises the tax calculation; it is not a business tax default.
 INSERT dbo.Lookups(Kind,Code,Name,Rate,Active) VALUES(2,N'PURCHASEQA',N'Purchase QA Tax',5,1);
 SET @tax=CONVERT(int,SCOPE_IDENTITY());
 SET @lines=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":2,"Rate":5,"Discount":1,"TaxId":'+CONVERT(nvarchar(12),@tax)+N'}]';
 EXEC dbo.SavePurchaseDocument @Operation=1,@BranchId=@branch,@UserId=@user,@Kind=1,@Token=@token,@SupplierId=@supplier,@DocumentDate=@today,@ValidUntil=@today,@Lines=@lines;
 SELECT @quote=Id,@version=RowVersion FROM dbo.PurchaseDocuments WHERE RequestToken=@token;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseLines WHERE DocumentId=@quote AND NetAmount=9 AND TaxAmount=.450 AND Total=9.450)
  THROW 51932,'Purchase calculation mismatch.',1;
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=1,@BranchId=@branch,@UserId=@user,@Kind=1,@Token=@token,@SupplierId=@supplier,@DocumentDate=@today,@Lines=@lines;
  THROW 51933,'Duplicate request accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51211 THROW; END CATCH;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=3,@BranchId=@branch,@UserId=@user,@Id=@quote,@Version=@version,@Token=@other;
  THROW 51934,'Unapproved quotation converted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51210 THROW; END CATCH;
 EXEC dbo.SavePurchaseDocument @Operation=1,@BranchId=@branch,@UserId=@user,@Id=@quote,@Kind=1,@Version=@version,@SupplierId=@supplier,@DocumentDate=@today,@ValidUntil=@today,@Lines=@lines;
 SELECT @newVersion=RowVersion FROM dbo.PurchaseDocuments WHERE Id=@quote;
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@quote,@Version=@version;
  THROW 51935,'Stale rowversion accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51206 THROW; END CATCH;
 EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@quote,@Version=@newVersion;
 SELECT @version=RowVersion FROM dbo.PurchaseDocuments WHERE Id=@quote;
 SET @other=NEWID();
 EXEC dbo.SavePurchaseDocument @Operation=3,@BranchId=@branch,@UserId=@user,@Id=@quote,@Version=@version,@Token=@other;
 SELECT @order=Id,@newVersion=RowVersion FROM dbo.PurchaseDocuments WHERE RequestToken=@other;
 IF NOT EXISTS(SELECT 1 FROM dbo.PurchaseDocuments WHERE Id=@order AND QuoteId=@quote AND Status=0 AND Kind=2 AND SupplierId=@supplier)
 OR NOT EXISTS(SELECT 1 FROM dbo.PurchaseLines WHERE DocumentId=@order AND ProductId=@product AND Total=9.450)
  THROW 51936,'Converted order does not retain quotation.',1;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=3,@BranchId=@branch,@UserId=@user,@Id=@quote,@Version=@version,@Token=@other;
  THROW 51937,'Duplicate conversion accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51210 THROW; END CATCH;
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=-1,@UserId=@user,@Id=@order,@Version=@newVersion;
  THROW 51938,'Invalid branch accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51204 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Vat=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@order,@Version=@newVersion;
  THROW 51939,'Approval with disabled VAT accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51208 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Vat=1,Purchase=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@order,@Version=@newVersion;
  THROW 51940,'Disabled purchase accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51203 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Purchase=1 WHERE Id=1;
 EXEC dbo.SavePurchaseDocument @Operation=2,@BranchId=@branch,@UserId=@user,@Id=@order,@Version=@newVersion;
 IF (SELECT COUNT(*) FROM dbo.PurchaseDocuments)<>2 OR (SELECT COUNT(*) FROM dbo.PurchaseDocuments WHERE Status=1)<>2
 OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@stockCount OR (SELECT COUNT_BIG(*) FROM dbo.StockBalances)<>@balanceCount
 OR (SELECT COUNT_BIG(*) FROM dbo.StockVouchers)<>@voucherCount
  THROW 51941,'Unexpected purchase or stock effects.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat WHERE Id=1;
 SELECT N'PASS: quotation calculation, draft edit, approval, conversion, duplicate/stale/branch/module/VAT rejection and no stock posting.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Purchase=@purchase,Vat=@vat WHERE Id=1;
 THROW;
END CATCH;
