-- Regression cases that reject before posting. Run against the existing Garage database only.
SET NOCOUNT ON;
IF DB_NAME()<>N'Garage_spare_parts' THROW 51000,'Connect to Garage_spare_parts first.',1;

BEGIN TRY
    EXEC dbo.PostSalesInvoice @BranchId=0,@UserId=0,@TerminalId=0,@Token=NULL,
        @Lines=N'[]',@Payments=N'[]',@ConfirmedTotal=0;
    THROW 51000,'Invalid invoice unexpectedly accepted.',1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>51701 THROW;
END CATCH;

BEGIN TRY
    EXEC dbo.PostCustomerReceipt @BranchId=0,@UserId=0,@InvoiceId=0,@Token=NULL,
        @PaymentTypeId=0,@Amount=0;
    THROW 51000,'Invalid receipt unexpectedly accepted.',1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>51801 THROW;
END CATCH;

BEGIN TRY
    EXEC dbo.PostSalesReturn @BranchId=0,@UserId=0,@InvoiceId=0,@Token=NULL,
        @Note=N'',@ConfirmedRefund=-1,@Confirmed=0;
    THROW 51000,'Invalid return unexpectedly accepted.',1;
END TRY
BEGIN CATCH
    IF ERROR_NUMBER()<>51901 THROW;
END CATCH;

SELECT N'PASS: invoice, receipt and return rejected invalid inputs before posting.' AS Result;

-- Scalar allocation checks are read-only, no business records inserted.
IF dbo.SalesReturnAllocation(0.005,2,1)<>0.003 OR dbo.SalesReturnAllocation(0.005,2,2)<>0.005
 OR dbo.SalesReturnAllocation(1.005,3,3)<>1.005 OR dbo.SalesReturnAllocation(1,3,4) IS NOT NULL
 THROW 51000,'Partial return allocation contract mismatch.',1;
SELECT N'PASS: partial return allocation boundaries.' AS Result;
