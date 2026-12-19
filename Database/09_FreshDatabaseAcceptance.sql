-- Read-only acceptance of the sole existing Garage_spare_parts database.
-- No seed data, credentials, sample transactions or destructive operations.
SET NOCOUNT ON;
IF DB_NAME() <> N'Garage_spare_parts'
    THROW 51100, 'Select the intended application database.', 1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261208190000_PartialSalesReturns')
    THROW 51101, 'Latest migration not recorded.', 1;
IF OBJECT_ID(N'dbo.UserRoles',N'U') IS NOT NULL
    THROW 52011,'UserRoles mapping remains.',1;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Users') AND name=N'RoleId' AND system_type_id=56 AND is_nullable=0)
    THROW 52012,'Users.RoleId must be required INT.',1;
IF OBJECT_ID(N'dbo.UserClaims',N'U') IS NOT NULL
    THROW 52008,'Unused per-user claims table remains.',1;
IF OBJECT_ID(N'dbo.UserLogins',N'U') IS NOT NULL OR OBJECT_ID(N'dbo.UserTokens',N'U') IS NOT NULL
    THROW 52006,'Unused external authentication tables remain.',1;
IF EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Users') AND name IN(N'Email',N'NormalizedEmail',N'EmailConfirmed',N'PhoneNumber',N'PhoneNumberConfirmed',N'TwoFactorEnabled'))
    THROW 52004,'Unused user contact columns remain.',1;
IF EXISTS(SELECT 1 FROM sys.columns c JOIN sys.tables t ON t.object_id=c.object_id
 WHERE t.schema_id=SCHEMA_ID(N'dbo') AND ((t.name=N'AccessLog' AND c.name IN(N'LegacyActorId',N'LegacyTargetId'))
 OR (t.name IN(N'LoginLog',N'SettingsLog') AND c.name=N'LegacyUserId')))
    THROW 52002, 'Legacy audit columns remain after simplification.', 1;
IF OBJECT_ID(N'dbo.AspNetUsers',N'U') IS NOT NULL OR OBJECT_ID(N'dbo.AspNetRoles',N'U') IS NOT NULL
    THROW 51102, 'Legacy Identity tables remain.', 1;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Users') AND name=N'UserId' AND system_type_id=56 AND is_identity=1)
    THROW 51103, 'Users.UserId must be INT IDENTITY.', 1;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Roles') AND name=N'RoleId' AND system_type_id=56 AND is_identity=1)
    THROW 51104, 'Roles.RoleId must be INT IDENTITY.', 1;
IF EXISTS(SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
    THROW 51105, 'Disabled or untrusted foreign key found.', 1;

DECLARE @Expected TABLE (TableName sysname, ColumnName sysname);
INSERT @Expected VALUES (N'Users',N'RoleId'),(N'UserBranches',N'UserId'),
    (N'RolePermissions',N'RoleId');
IF EXISTS(SELECT 1 FROM @Expected e WHERE NOT EXISTS(
    SELECT 1 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'dbo.'+e.TableName) AND c.name=e.ColumnName AND c.system_type_id=56))
    THROW 51106, 'Numeric relationship keys missing.', 1;

IF NOT EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Roles r ON r.RoleId=u.RoleId JOIN dbo.UserBranches ub ON ub.UserId=u.UserId
    JOIN dbo.Branches b ON b.Id=ub.BranchId
    WHERE r.NormalizedName=N'ADMIN' AND b.Active=1
      AND u.PasswordHash IS NOT NULL AND (u.LockoutEnd IS NULL OR u.LockoutEnd<=SYSUTCDATETIME()))
    THROW 51107, 'Active administrator or active branch assignment missing.', 1;

SELECT DB_NAME() AS DatabaseName, COUNT(*) AS TableCount FROM sys.tables WHERE is_ms_shipped=0;
SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT (SELECT COUNT_BIG(*) FROM dbo.Users) AS Users,
       (SELECT COUNT_BIG(*) FROM dbo.Roles) AS Roles,
       (SELECT COUNT_BIG(*) FROM dbo.UserBranches) AS BranchAssignments,
       (SELECT COUNT_BIG(*) FROM dbo.Lookups) AS LookupRows,
       (SELECT COUNT_BIG(*) FROM dbo.GeneralPreferences) AS GeneralSettings,
       (SELECT COUNT_BIG(*) FROM dbo.DocumentSeries) AS NumberingRows,
       (SELECT COUNT_BIG(*) FROM dbo.PosTerminals) AS PosTerminals,
       (SELECT COUNT_BIG(*) FROM dbo.PrintProfiles) AS PrinterProfiles;
SELECT t.name AS TableName,c.name AS ColumnName,TYPE_NAME(c.user_type_id) AS DataType,c.is_identity
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
WHERE (t.name=N'Users' AND c.name=N'UserId') OR (t.name=N'Roles' AND c.name=N'RoleId')
   OR EXISTS(SELECT 1 FROM @Expected e WHERE e.TableName=t.name AND e.ColumnName=c.name)
ORDER BY t.name,c.name;
-- Run twice, before and after restart: counts must remain identical.
-- Actual authentication and password hashing behavior require runtime tests.

IF OBJECT_ID(N'dbo.StockVouchers',N'U') IS NULL OR OBJECT_ID(N'dbo.StockBalances',N'U') IS NULL OR OBJECT_ID(N'dbo.StockMovements',N'U') IS NULL OR OBJECT_ID(N'dbo.PostStockVoucher',N'P') IS NULL
    THROW 51108,'Stock foundation missing.',1;

IF (SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ModuleSettings') AND system_type_id=104 AND is_nullable=0 AND name IN (N'JobCard',N'VehicleInspection',N'EstimateQuotation',N'CustomerApproval',N'TechnicianAssignment',N'ServiceHistory',N'PhotoUpload',N'Warranty',N'BarcodeScanning',N'AutoDeductParts',N'CreditSales',N'SplitPayment',N'Vat',N'NegativeStock'))<>14
 THROW 51109,'Feature setting columns missing.',1;

IF OBJECT_ID(N'dbo.PurchaseDocuments',N'U') IS NULL OR OBJECT_ID(N'dbo.PurchaseLines',N'U') IS NULL OR OBJECT_ID(N'dbo.SavePurchaseDocument',N'P') IS NULL
 THROW 51110,'Purchase document foundation missing.',1;

IF OBJECT_ID(N'dbo.PurchaseReceipts',N'U') IS NULL OR OBJECT_ID(N'dbo.PurchaseReceiptLines',N'U') IS NULL OR OBJECT_ID(N'dbo.PostPurchaseReceipt',N'P') IS NULL OR OBJECT_ID(N'dbo.PostStockVoucherCore',N'P') IS NULL
 THROW 51111,'Goods receipt foundation missing.',1;

IF OBJECT_ID(N'dbo.PurchaseInvoices',N'U') IS NULL OR OBJECT_ID(N'dbo.PurchaseInvoiceLines',N'U') IS NULL OR OBJECT_ID(N'dbo.SupplierPayments',N'U') IS NULL OR OBJECT_ID(N'dbo.PostPurchaseInvoice',N'P') IS NULL OR OBJECT_ID(N'dbo.PostSupplierPayment',N'P') IS NULL OR OBJECT_ID(N'dbo.PurchaseInvoiceAmounts',N'IF') IS NULL
 THROW 51112,'Purchase billing foundation missing.',1;

IF OBJECT_ID(N'dbo.PurchaseReturns',N'U') IS NULL OR OBJECT_ID(N'dbo.PostPurchaseReturn',N'P') IS NULL OR COL_LENGTH(N'dbo.SupplierPayments',N'OriginalId') IS NULL
 THROW 51113,'Purchase correction foundation missing.',1;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.SupplierPayments') AND name=N'UX_SupplierPayments_Original' AND is_unique=1 AND has_filter=1 AND is_disabled=0)
 THROW 51115,'Supplier payment reversal unique filtered index missing.',1;

IF OBJECT_ID(N'dbo.Expenses',N'U') IS NULL OR OBJECT_ID(N'dbo.PostExpense',N'P') IS NULL THROW 51114,'Expense foundation missing.',1;

SELECT name AS ProjectDatabase FROM sys.databases WHERE name LIKE N'Garage[_]spare[_]parts%' ORDER BY name;
SELECT COUNT(*) AS ProjectDatabaseCount FROM sys.databases WHERE name LIKE N'Garage[_]spare[_]parts%';
IF OBJECT_ID(N'dbo.SalesInvoices',N'U') IS NULL OR OBJECT_ID(N'dbo.SalesLines',N'U') IS NULL OR OBJECT_ID(N'dbo.SalesPayments',N'U') IS NULL OR OBJECT_ID(N'dbo.PostSalesInvoice',N'P') IS NULL
 THROW 51117,'Sales invoice foundation missing.',1;
IF OBJECT_ID(N'dbo.SalesReturns',N'U') IS NULL OR OBJECT_ID(N'dbo.PostCustomerReceipt',N'P') IS NULL OR OBJECT_ID(N'dbo.PostSalesReturn',N'P') IS NULL
 OR COL_LENGTH(N'dbo.SalesPayments',N'OriginalId') IS NULL OR COL_LENGTH(N'dbo.SalesPayments',N'ReturnId') IS NULL
 THROW 51118,'Sales corrections missing.',1;
SELECT N'PASS: required schema, numeric Identity keys, trusted foreign keys, feature flags and posting objects verified.' AS Result;
-- This is read-only structural acceptance, not a substitute for actual posting or browser tests.

IF OBJECT_ID(N'dbo.JobCards',N'U') IS NULL OR OBJECT_ID(N'dbo.SaveJobCard',N'P') IS NULL THROW 52106,'Job card intake missing.',1;

IF OBJECT_ID(N'dbo.JobEstimateLines',N'U') IS NULL OR OBJECT_ID(N'dbo.UpdateJobEstimate',N'P') IS NULL THROW 52206,'Job estimate workflow missing.',1;

IF OBJECT_ID(N'dbo.JobInspections',N'U') IS NULL OR OBJECT_ID(N'dbo.JobPhotos',N'U') IS NULL OR OBJECT_ID(N'dbo.SaveJobInspection',N'P') IS NULL THROW 52306,'Job inspection foundation missing.',1;

IF OBJECT_ID(N'dbo.SalesReturnLines',N'U') IS NULL OR OBJECT_ID(N'dbo.SalesReturnAllocation',N'FN') IS NULL
    THROW 51101,'Partial sales return schema missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261208193000_JobPartsIssue') OR OBJECT_ID(N'dbo.JobPartsIssues',N'U') IS NULL
 THROW 52206,'Job parts issue migration missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209113000_QuotationRevisionDiscount') OR COL_LENGTH(N'dbo.SalesQuotations',N'RevisionOfId') IS NULL
 THROW 52400,'Quotation revision migration missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209123000_PartialPurchaseReturns') OR OBJECT_ID(N'dbo.PurchaseReturnLines',N'U') IS NULL THROW 51511,'Partial purchase return migration missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209133000_CashDayClosing') OR OBJECT_ID(N'dbo.CashDays',N'U') IS NULL OR OBJECT_ID(N'dbo.CashClosures',N'U') IS NULL OR OBJECT_ID(N'dbo.CashDayTotals',N'IF') IS NULL OR OBJECT_ID(N'dbo.PostCashDay',N'P') IS NULL THROW 52600,'Cash book foundation missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209143000_SupplierCreditControl') OR COL_LENGTH(N'dbo.Suppliers',N'CreditDays') IS NULL OR OBJECT_ID(N'dbo.SupplierCreditExposure',N'IF') IS NULL THROW 51413,'Supplier credit control migration missing.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId=N'20261209153000_InventoryCosting') OR COL_LENGTH(N'dbo.StockBalances',N'CostValue') IS NULL OR COL_LENGTH(N'dbo.StockMovements',N'CostAmount') IS NULL OR OBJECT_ID(N'dbo.SetStockCostBaseline',N'P') IS NULL THROW 52700,'Inventory costing migration missing.',1;
