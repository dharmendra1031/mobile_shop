-- Isolated development fixtures only; no business database writes.
SET NOCOUNT ON;
IF DB_NAME() NOT LIKE N'Garage[_]spare[_]parts[_]Acceptance[_]%' OR EXISTS(SELECT 1 FROM dbo.Expenses)
 THROW 51990,'Use an isolated acceptance database without expense history.',1;
DECLARE @branch int=(SELECT Id FROM dbo.Branches WHERE Code=N'DEV' AND Active=1),
 @user int=(SELECT UserId FROM dbo.Users WHERE NormalizedUserName=N'2830'),
 @cash int=(SELECT Id FROM dbo.Lookups WHERE Kind=1 AND Code=N'CASH' AND Active=1),
 @credit int=(SELECT Id FROM dbo.Lookups WHERE Kind=1 AND Code=N'CREDIT' AND Active=1),
 @category int,@expense int,@token uniqueidentifier=NEWID(),@other uniqueidentifier,
 @today date=CONVERT(date,DATEADD(hour,3,SYSUTCDATETIME())),
 @parts bit,@garage bit,@accounting bit,@series int,
 @stock bigint=(SELECT COUNT_BIG(*) FROM dbo.StockMovements);
IF @branch IS NULL OR @user IS NULL OR @cash IS NULL OR @credit IS NULL THROW 51991,'Development fixtures missing.',1;
SELECT @parts=SpareParts,@garage=Garage,@accounting=Accounting FROM dbo.ModuleSettings WHERE Id=1;
SELECT @series=NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=11;
IF @series IS NULL THROW 51991,'Expense numbering missing.',1;
BEGIN TRY
 INSERT dbo.Lookups(Kind,Code,Name,Active) VALUES(4,N'EXPENSEQA',N'Expense QA Category',1);
 SET @category=CONVERT(int,SCOPE_IDENTITY());
 UPDATE dbo.ModuleSettings SET SpareParts=0,Garage=1,Accounting=0 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@category,@PaymentTypeId=@cash,@Amount=2.751,@Note=N'QA expense';
  THROW 51992,'Disabled accounting accepted expense.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51603 THROW; END CATCH;
 UPDATE dbo.ModuleSettings SET Accounting=1 WHERE Id=1;
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@cash,@PaymentTypeId=@cash,@Amount=2.751,@Note=N'QA invalid category';
  THROW 51993,'Invalid expense category accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51606 THROW; END CATCH;
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@category,@PaymentTypeId=@credit,@Amount=2.751,@Note=N'QA credit expense';
  THROW 51994,'Credit payment type accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51606 THROW; END CATCH;
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=-1,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@category,@PaymentTypeId=@cash,@Amount=2.751,@Note=N'QA invalid branch';
  THROW 51995,'Invalid branch accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51604 THROW; END CATCH;
 IF EXISTS(SELECT 1 FROM dbo.Expenses) OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=11)<>@series
 THROW 51996,'Rejected expense consumed data or number.',1;
 EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@category,@PaymentTypeId=@cash,@Amount=2.751,@Note=N'QA actual expense';
 SELECT @expense=Id FROM dbo.Expenses WHERE RequestToken=@token;
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@token,@ExpenseDate=@today,@CategoryId=@category,@PaymentTypeId=@cash,@Amount=2.751,@Note=N'QA duplicate';
  THROW 51997,'Duplicate request accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51605 THROW; END CATCH;
 SET @other=NEWID();
 UPDATE dbo.ModuleSettings SET SpareParts=1,Garage=0 WHERE Id=1;
 EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@other,@ExpenseDate=@today,@Note=N'QA actual correction',@OriginalId=@expense;
 SET @other=NEWID();
 BEGIN TRY
  EXEC dbo.PostExpense @BranchId=@branch,@UserId=@user,@Token=@other,@ExpenseDate=@today,@Note=N'QA repeated correction',@OriginalId=@expense;
  THROW 51998,'Duplicate reversal accepted.',1;
 END TRY BEGIN CATCH IF ERROR_NUMBER()<>51607 THROW; END CATCH;
 IF (SELECT COUNT(*) FROM dbo.Expenses)<>2 OR (SELECT SUM(CASE WHEN OriginalId IS NULL THEN Amount ELSE -Amount END) FROM dbo.Expenses)<>0
 OR NOT EXISTS(SELECT 1 FROM dbo.Expenses WHERE OriginalId=@expense AND Amount=2.751 AND CategoryId=@category AND PaymentTypeId=@cash)
 OR (SELECT NextNumber FROM dbo.DocumentSeries WHERE BranchId=@branch AND Kind=11)<>@series+2
 OR (SELECT COUNT_BIG(*) FROM dbo.StockMovements)<>@stock
 THROW 51999,'Expense reversal or numbering reconciliation mismatch.',1;
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Garage=@garage,Accounting=@accounting WHERE Id=1;
 SELECT N'PASS: expense posting, module/branch/master checks, duplicate prevention, linked reversal, zero net expense and no stock effect.' Result;
END TRY
BEGIN CATCH
 UPDATE dbo.ModuleSettings SET SpareParts=@parts,Garage=@garage,Accounting=@accounting WHERE Id=1;
 THROW;
END CATCH;
