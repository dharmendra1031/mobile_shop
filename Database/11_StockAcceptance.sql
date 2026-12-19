-- Writes only to a new isolated acceptance database, never the business database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.StockVouchers)
    THROW 51900,'Use a new isolated acceptance database with no stock vouchers.',1;
DECLARE @source int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @unit int=(SELECT Id FROM dbo.Lookups WHERE Kind=5 AND Code=N'PCS' AND Active=1),
 @destination int,@category int,@product int,@token uniqueidentifier,@opening uniqueidentifier,
 @transfer int,@kind int,@quantity decimal(18,3),@expected decimal(18,3),@lines nvarchar(max),@series int,
 @oldParts bit,@oldInventory bit,@oldNegative bit;
IF @source IS NULL OR @user IS NULL OR @unit IS NULL THROW 51901,'Development seed fixtures missing.',1;
SELECT @oldParts=SpareParts,@oldInventory=Inventory,@oldNegative=NegativeStock FROM dbo.ModuleSettings WHERE Id=1;
IF @oldParts IS NULL THROW 51901,'Module settings missing.',1;
UPDATE dbo.ModuleSettings SET SpareParts=1,Inventory=1,NegativeStock=0 WHERE Id=1;
BEGIN TRY
 INSERT dbo.Branches(Code,Name,ArabicName,Active) VALUES(N'STOCKTEST',N'Stock acceptance destination',N'فرع اختبار المخزون',1);
 SET @destination=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Lookups(Kind,Code,Name,ArabicName,Active) VALUES(6,N'STOCKTEST',N'Stock acceptance category',N'فئة اختبار المخزون',1);
 SET @category=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Products(Code,Name,ArabicName,Barcode,BarcodeFormat,CategoryId,UnitId,PurchasePrice,SellingPrice,MinimumStock,Active)
 VALUES(N'STOCKTEST',N'Stock acceptance part',N'قطعة اختبار المخزون',N'STOCKTEST',1,@category,@unit,0,0,2,1);
 SET @product=CONVERT(int,SCOPE_IDENTITY());
 DECLARE @cases TABLE(Kind int PRIMARY KEY,Quantity decimal(18,3),Expected decimal(18,3));
 INSERT @cases VALUES(1,10,10),(2,5,15),(3,3,12),(4,2,14),(5,1,13),(6,1,12);
 SET @kind=1;
 WHILE @kind<=6
 BEGIN
    SELECT @quantity=Quantity,@expected=Expected FROM @cases WHERE Kind=@kind;
    SET @lines=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":'+CONVERT(nvarchar(32),@quantity)+N'}]';
    SET @token=NEWID();
    IF @kind=1 SET @opening=@token;
    EXEC dbo.PostStockVoucher @source,NULL,@kind,@user,@token,N'Acceptance stock movement',@lines,NULL;
    IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@source AND ProductId=@product AND Quantity=@expected)
       THROW 51902,'Stock movement balance differs.',1;
    SET @kind+=1;
 END;
 SET @lines=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":4}]'; SET @token=NEWID();
 EXEC dbo.PostStockVoucher @source,@destination,7,@user,@token,N'Acceptance transfer',@lines,NULL;
 SELECT @transfer=Id FROM dbo.StockVouchers WHERE RequestToken=@token;
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@source AND ProductId=@product AND Quantity=8)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@destination AND ProductId=@product AND Quantity=4)
    THROW 51903,'Transfer did not reconcile.',1;
 SET @token=NEWID();
 EXEC dbo.PostStockVoucher @source,NULL,8,@user,@token,N'Acceptance transfer reversal',N'[]',@transfer;
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@source AND ProductId=@product AND Quantity=12)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@destination AND ProductId=@product AND Quantity=0)
    THROW 51904,'Transfer reversal did not reconcile.',1;
 SELECT @series=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@source AND Kind=0;
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,1,@user,@opening,N'Duplicate',@lines,NULL;
    THROW 51910,'Duplicate accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51005 THROW; END CATCH;
 SET @token=NEWID();
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,1,@user,@token,N'Repeated opening',@lines,NULL;
    THROW 51911,'Repeated opening accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51008 THROW; END CATCH;
 SET @lines=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":13}]'; SET @token=NEWID();
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,3,@user,@token,N'Insufficient',@lines,NULL;
    THROW 51912,'Insufficient stock accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51010 THROW; END CATCH;
 SET @token=NEWID();
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,8,@user,@token,N'Repeated reversal',N'[]',@transfer;
    THROW 51913,'Repeated reversal accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51006 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Inventory=0 WHERE Id=1; SET @token=NEWID();
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,2,@user,@token,N'Disabled inventory',@lines,NULL;
    THROW 51914,'Disabled inventory accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51003 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Inventory=1,SpareParts=0 WHERE Id=1; SET @token=NEWID();
 BEGIN TRY
    EXEC dbo.PostStockVoucher @source,NULL,2,@user,@token,N'Disabled spare parts',@lines,NULL;
    THROW 51915,'Disabled spare parts accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51003 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Inventory=1,SpareParts=1 WHERE Id=1;
 IF (SELECT COUNT(*) FROM dbo.StockVouchers)<>8 OR (SELECT COUNT(*) FROM dbo.StockMovements)<>10
 OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@source AND Kind=0)<>@series
    THROW 51916,'Rejected operations changed stock or numbering.',1;
 UPDATE dbo.ModuleSettings SET NegativeStock=1 WHERE Id=1; SET @token=NEWID();
 EXEC dbo.PostStockVoucher @source,NULL,3,@user,@token,N'Allowed negative stock',@lines,NULL;
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@source AND ProductId=@product AND Quantity=-1)
    THROW 51917,'Negative stock setting failed.',1;
 DECLARE @negativeVoucher int=(SELECT Id FROM dbo.StockVouchers WHERE RequestToken=@token);
 SET @token=NEWID();
 EXEC dbo.PostStockVoucher @source,NULL,8,@user,@token,N'Restore quantity',N'[]',@negativeVoucher;
 IF NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@source AND ProductId=@product AND Quantity=12)
    THROW 51918,'Negative stock reversal failed.',1;
 IF EXISTS(
    SELECT 1 FROM dbo.StockBalances b FULL JOIN
     (SELECT BranchId,ProductId,SUM(CONVERT(decimal(38,3),Quantity)) Quantity,MIN(UnitId) MinUnit,MAX(UnitId) MaxUnit
      FROM dbo.StockMovements GROUP BY BranchId,ProductId) l ON l.BranchId=b.BranchId AND l.ProductId=b.ProductId
     WHERE b.BranchId IS NULL OR l.BranchId IS NULL OR b.Quantity<>l.Quantity OR b.UnitId<>l.MinUnit OR b.UnitId<>l.MaxUnit)
     THROW 51919,'Stock ledger and balance differ.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@oldParts,Inventory=@oldInventory,NegativeStock=@oldNegative WHERE Id=1;
 SELECT N'PASS: stock movements, transfer, reversal, rejected operations, negative stock and reconciliation.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@oldParts,Inventory=@oldInventory,NegativeStock=@oldNegative WHERE Id=1;
 THROW;
END CATCH;
