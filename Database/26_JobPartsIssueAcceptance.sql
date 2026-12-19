-- Run ONLY on a disposable migrated development acceptance database, with DEV/admin 2830 seeded.
-- Creates synthetic masters, stock and job cards. Do not run on the business database.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.JobCards)
 THROW 52400,'Use a disposable migrated acceptance database without job cards.',1;

DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT u.UserId FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId WHERE u.NormalizedUserName=N'2830' AND r.NormalizedName=N'ADMIN'),
 @unit int=(SELECT Id FROM dbo.Lookups WHERE Kind=5 AND Code=N'PCS' AND Active=1),
 @category int,@make int,@model int,@customer int,@vehicle int,@service int,@product int,
 @token uniqueidentifier,@lines nvarchar(max),@version binary(8),@job int,@voucher int,
 @quantity decimal(18,3),@case int=1,@first int,@second int,@third int,@series int,@count int;
IF @branch IS NULL OR @user IS NULL OR @unit IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=9)
 THROW 52401,'Development branch, admin, unit or job number series missing.',1;

SELECT Garage,JobCard,Vehicle,Customer,GeneralService,SpareParts,Inventory,NegativeStock,
 VehicleInspection,CustomerApproval,TechnicianAssignment,AutoDeductParts INTO #Settings FROM dbo.ModuleSettings WHERE Id=1;
BEGIN TRY
 UPDATE dbo.ModuleSettings SET Garage=1,JobCard=1,Vehicle=1,Customer=1,GeneralService=1,SpareParts=1,Inventory=1,NegativeStock=0,
  VehicleInspection=0,CustomerApproval=0,TechnicianAssignment=0,AutoDeductParts=0 WHERE Id=1;
 INSERT dbo.Lookups(Kind,Code,Name,Active) VALUES(6,N'JOBISSUEQA',N'Job issue category',1);
 SET @category=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Lookups(Kind,Code,Name,Active) VALUES(9,N'JOBISSUEQA',N'Job issue make',1);
 SET @make=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Lookups(Kind,ParentId,Code,Name,Active) VALUES(10,@make,N'JOBISSUEQA',N'Job issue model',1);
 SET @model=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Customers(Code,Name,Mobile,Active) VALUES(N'JOBISSUEQA',N'QA customer',N'01234567',1);
 SET @customer=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Vehicles(Number,CustomerId,MakeId,ModelId,CurrentKm,Active) VALUES(N'JOBISSUEQA',@customer,@make,@model,0,1);
 SET @vehicle=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.GarageServices(Code,Name,Module,LabourCharge,ServicePrice,EstimatedMinutes,WarrantyDays,Active)
 VALUES(N'JOBISSUEQA',N'QA service',1,2,3,30,0,1);
 SET @service=CONVERT(int,SCOPE_IDENTITY());
 INSERT dbo.Products(Code,Name,Barcode,BarcodeFormat,CategoryId,UnitId,PurchasePrice,SellingPrice,MinimumStock,Active)
 VALUES(N'JOBISSUEQA',N'QA part',N'JOBISSUEQA',1,@category,@unit,1,2,0,1);
 SET @product=CONVERT(int,SCOPE_IDENTITY());
 SET @token=NEWID();
 SET @lines=N'[{"ProductId":'+CONVERT(nvarchar(12),@product)+N',"Quantity":10}]';
 EXEC dbo.PostStockVoucher @BranchId=@branch,@DestinationId=NULL,@Kind=1,@UserId=@user,@Token=@token,@Note=N'Job issue QA opening',@Lines=@lines,@OriginalId=NULL;

 WHILE @case<=3
 BEGIN
  SET @token=NEWID();
  SET @quantity=CASE @case WHEN 1 THEN 2 WHEN 2 THEN 3 ELSE 6 END;
  EXEC dbo.SaveJobCard @BranchId=@branch,@UserId=@user,@Token=@token,@CustomerId=@customer,@VehicleId=@vehicle,@Km=0,@FuelLevel=2,@Complaint=N'QA issue';
  SELECT @job=Id,@version=RowVersion FROM dbo.JobCards WHERE RequestToken=@token;
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@job,@Version=@version,@Action=1,@ServiceId=@service,@Quantity=1,@Discount=0;
  SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@job;
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@job,@Version=@version,@Action=1,@ProductId=@product,@Quantity=@quantity,@Discount=0;
  SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@job;
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@job,@Version=@version,@Action=3;
  SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@job;
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@job,@Version=@version,@Action=7;
  IF @case=1 SET @first=@job;
  ELSE IF @case=2 SET @second=@job;
  ELSE SET @third=@job;
  SET @case+=1;
 END;

 SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@first;
 BEGIN TRY
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@first,@Version=@version,@Action=10;
  THROW 52402,'Manual mode completed without issuing parts.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>52205 THROW; END CATCH;
 EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@first,@Version=@version,@Action=14;
 SELECT @voucher=StockVoucherId FROM dbo.JobPartsIssues WHERE JobCardId=@first;
 IF @voucher IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.StockMovements WHERE VoucherId=@voucher AND BranchId=@branch AND ProductId=@product AND Quantity=-2)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=8)
  THROW 52403,'Manual issue stock and link did not reconcile.',1;
 BEGIN TRY
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@first,@Version=@version,@Action=14;
  THROW 52404,'Stale duplicate accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>52202 THROW; END CATCH;
 SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@first;
 BEGIN TRY
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@first,@Version=@version,@Action=14;
  THROW 52405,'Fresh duplicate accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>52205 THROW; END CATCH;
 SET @token=NEWID();
 BEGIN TRY
  EXEC dbo.PostStockVoucher @BranchId=@branch,@DestinationId=NULL,@Kind=8,@UserId=@user,@Token=@token,@Note=N'Invalid direct reversal',@Lines=N'[]',@OriginalId=@voucher;
  THROW 52406,'Job-linked stock issue independently reversed.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51006 THROW; END CATCH;
 EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@first,@Version=@version,@Action=10;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@first AND Status=8)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=8)
  THROW 52407,'Completion duplicated manual issue or failed.',1;

 UPDATE dbo.ModuleSettings SET AutoDeductParts=1 WHERE Id=1;
 SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@second;
 EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@second,@Version=@version,@Action=10;
 IF NOT EXISTS(SELECT 1 FROM dbo.JobPartsIssues i JOIN dbo.StockMovements m ON m.VoucherId=i.StockVoucherId
   WHERE i.JobCardId=@second AND m.ProductId=@product AND m.BranchId=@branch AND m.Quantity=-3)
 OR NOT EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@second AND Status=8)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=5)
  THROW 52408,'Automatic issue and completion failed.',1;

 SELECT @version=RowVersion FROM dbo.JobCards WHERE Id=@third;
 SELECT @series=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=0;
 SELECT @count=COUNT(*) FROM dbo.StockVouchers;
 BEGIN TRY
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@third,@Version=@version,@Action=10;
  THROW 52409,'Insufficient stock accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51010 THROW; END CATCH;
 IF EXISTS(SELECT 1 FROM dbo.JobPartsIssues WHERE JobCardId=@third)
 OR NOT EXISTS(SELECT 1 FROM dbo.JobCards WHERE Id=@third AND Status=6 AND RowVersion=@version)
 OR NOT EXISTS(SELECT 1 FROM dbo.StockBalances WHERE BranchId=@branch AND ProductId=@product AND Quantity=5)
 OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=0)<>@series
 OR (SELECT COUNT(*) FROM dbo.StockVouchers)<>@count
  THROW 52410,'Failed auto issue did not roll back atomically.',1;
 UPDATE dbo.ModuleSettings SET Inventory=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.UpdateJobEstimate @BranchId=@branch,@UserId=@user,@JobId=@third,@Version=@version,@Action=14;
  THROW 52411,'Disabled inventory accepted job issue.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>52205 THROW; END CATCH;
 IF (SELECT COUNT(*) FROM dbo.JobPartsIssues)<>2
 OR (SELECT SUM(Quantity) FROM dbo.StockMovements WHERE BranchId=@branch AND ProductId=@product)<>5
  THROW 52412,'Job issue ledger reconciliation failed.',1;

 UPDATE m SET Garage=s.Garage,JobCard=s.JobCard,Vehicle=s.Vehicle,Customer=s.Customer,GeneralService=s.GeneralService,
 SpareParts=s.SpareParts,Inventory=s.Inventory,NegativeStock=s.NegativeStock,VehicleInspection=s.VehicleInspection,
 CustomerApproval=s.CustomerApproval,TechnicianAssignment=s.TechnicianAssignment,AutoDeductParts=s.AutoDeductParts
 FROM dbo.ModuleSettings m CROSS JOIN #Settings s WHERE m.Id=1;
 SELECT N'PASS: manual and automatic parts issue, duplicate/stale protection, reversal protection, stock rollback and ledger reconciliation.' Result;
END TRY
BEGIN CATCH
 UPDATE m SET Garage=s.Garage,JobCard=s.JobCard,Vehicle=s.Vehicle,Customer=s.Customer,GeneralService=s.GeneralService,
 SpareParts=s.SpareParts,Inventory=s.Inventory,NegativeStock=s.NegativeStock,VehicleInspection=s.VehicleInspection,
 CustomerApproval=s.CustomerApproval,TechnicianAssignment=s.TechnicianAssignment,AutoDeductParts=s.AutoDeductParts
 FROM dbo.ModuleSettings m CROSS JOIN #Settings s WHERE m.Id=1;
 THROW;
END CATCH;
