-- READ ONLY. Run on the existing Garage_spare_parts database, not master.
USE [Garage_spare_parts];
GO
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName;
DECLARE @expected TABLE (Ordinal int PRIMARY KEY, MigrationId nvarchar(150) NOT NULL UNIQUE);
INSERT @expected VALUES
(1,N'20261205100232_InitialSchema'),
(2,N'20261205103348_LoginAuditHistory'),
(3,N'20261205104029_OperationalBranchSettings'),
(4,N'20261205110000_NumericIdentity'),
(5,N'20261205113000_CompanyLogo'),
(6,N'20261205130000_StockFoundation'),
(7,N'20261206062409_FeatureSettings'),
(8,N'20261206121500_PurchaseDocuments'),
(9,N'20261206123000_PurchaseReceipts'),
(10,N'20261206124500_PurchaseBilling'),
(11,N'20261206130000_PurchaseCorrections'),
(12,N'20261206133000_ExpenseEntries'),
(13,N'20261206163000_SalesInvoices'),
(14,N'20261206164500_SalesCorrections'),
(15,N'20261207103000_RemoveUnusedLegacyAuditIds'),
(16,N'20261207110500_SimplifyUserContactFields'),
(17,N'20261207112000_RemoveUnusedExternalLoginTables'),
(18,N'20261207113000_RemoveUnusedUserClaims'),
(19,N'20261207114500_DirectUserRole'),
(20,N'20261207123000_JobCardIntake'),
(21,N'20261207131000_JobCardEstimate'),
(22,N'20261207135000_JobInspection'),
(23,N'20261208120000_SparePartsQuotations'),
(24,N'20261208124500_QuotationConversion'),
(25,N'20261208133000_QuotationRemainingFixes'),
(26,N'20261208183000_SalesCustomerRequirements'),
(27,N'20261208190000_PartialSalesReturns'),
(28,N'20261208193000_JobPartsIssue'),
(29,N'20261209113000_QuotationRevisionDiscount'),
(30,N'20261209123000_PartialPurchaseReturns'),
(31,N'20261209133000_CashDayClosing'),
(32,N'20261209143000_SupplierCreditControl'),
(33,N'20261209153000_InventoryCosting'),
(34,N'20261209163000_PartyAccountEntries'),
(35,N'20261209173000_AdvanceAllocations'),
(36,N'20261209183000_OperationalPrintSettings'),
(37,N'20261209193000_FinancialAuditAndPrecision'),
(38,N'20261209203000_OpeningSettlements'),
(39,N'20261209213000_SalesDeliveries'),
(40,N'20261209223000_CashMovementReports'),
(41,N'20261209233000_JobQualityChecks'),
(42,N'20261209234000_WorkshopServiceRecords'),
(43,N'20261209235000_WorkshopBilling'),
(44,N'20261210000000_TechnicianWorkSessions'),
(45,N'20261210001000_ServicePackages'),
(46,N'20261210002000_WorkshopWarranty'),
(47,N'20261210003000_MultipleJobPartsMovements'),
(48,N'20261210004000_WarrantyClaimCancellation'),
(49,N'20261210005000_TechnicianAccounts'),
(50,N'20261210006000_SpecializedServiceChecks'),
(51,N'20261210007000_ServiceBookings'),
(52,N'20261210008000_TechnicianHourlyCost'),
(53,N'20261210009000_MaintenancePlans'),
(54,N'20261210010000_PartWarrantyCommission'),
(55,N'20261210011000_PartWarrantyReplacement'),
(56,N'20261210012000_CommissionPayments'),
(57,N'20261210013000_BatteryCoreCustody'),
(58,N'20261210014000_FreeWarrantyService'),
(59,N'20261210015000_OptionalJobVehicle'),
(60,N'20261210016000_DeliveredPartReturns'),
(61,N'20261210017000_WorkshopExpenseAttribution'),
(62,N'20261210018000_StructuredServiceChecks'),
(63,N'20261210019000_NotificationQueue'),
(64,N'20261210020000_MobileChargeClassification'),
(65,N'20261210021000_SupplementalWorkshopJobs'),
(66,N'20261210022000_JobIntakePlanning'),
(67,N'20261210023000_NotificationDeliveryReceipts'),
(68,N'20261210024000_CompanyLogoPath'),
(69,N'20261210025000_NumericMasterCodes'),
(70,N'20261212010000_RetailBatteryCore'),
(71,N'20261212011000_SequentialPartWarrantyClaims'),
(72,N'20261212012000_CompleteServiceTaskCatalog'),
(73,N'20261212013000_UserProfileDetails'),
(74,N'20261212014000_RolePermissionMatrix'),
(75,N'20261212015000_SparseRolePermissions');
IF OBJECT_ID(N'dbo.__EFMigrationsHistory',N'U') IS NULL
BEGIN
 SELECT N'Missing migration history: schema review required' AS Diagnosis;
END
ELSE
BEGIN
 EXEC(N'SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;');
 DECLARE @actual TABLE (Ordinal int PRIMARY KEY, MigrationId nvarchar(150));
 INSERT @actual EXEC(N'SELECT CONVERT(int,ROW_NUMBER() OVER(ORDER BY MigrationId)),MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;');
 SELECT e.Ordinal,e.MigrationId AS ExpectedMigration,a.MigrationId AS AppliedMigration,
 CASE WHEN e.MigrationId=a.MigrationId THEN N'Applied'
 WHEN a.MigrationId IS NULL THEN N'Pending'
 WHEN e.MigrationId IS NULL THEN N'Unexpected'
 ELSE N'Mismatch' END AS Status
 FROM @expected e FULL JOIN @actual a ON a.Ordinal=e.Ordinal ORDER BY COALESCE(e.Ordinal,a.Ordinal);
 SELECT MigrationId AS UnknownMigration FROM @actual WHERE MigrationId NOT IN(SELECT MigrationId FROM @expected);
END;
SELECT t.name AS TableName,SUM(CASE WHEN p.index_id IN(0,1) THEN p.rows ELSE 0 END) AS ApproxRows
FROM sys.tables t LEFT JOIN sys.partitions p ON p.object_id=t.object_id
WHERE t.is_ms_shipped=0 GROUP BY t.name ORDER BY t.name;
SELECT t.name AS TableName,c.name AS ColumnName,TYPE_NAME(c.user_type_id) AS DataType,c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
WHERE t.name IN(N'Users',N'Roles',N'AspNetUsers',N'AspNetRoles',N'UserBranches',N'StockBalances',N'StockVouchers',N'StockMovements',N'ModuleSettings',N'SupplierPayments')
ORDER BY t.name,c.column_id;
SELECT name AS ProcedureName FROM sys.procedures WHERE is_ms_shipped=0 ORDER BY name;
SELECT name AS ProjectDatabase FROM sys.databases WHERE name LIKE N'Garage[_]spare[_]parts%' ORDER BY name;

-- Reversal constraints and procedure dependencies for the deployed schema.
SELECT t.name AS TableName, c.name AS ColumnName, TYPE_NAME(c.user_type_id) AS DataType,
       c.is_nullable, i.name AS IndexName, i.is_unique, i.is_disabled, i.filter_definition
FROM (VALUES (N'StockVouchers',N'IX_StockVouchers_Original'),
             (N'SupplierPayments',N'UX_SupplierPayments_Original'),
             (N'Expenses',N'UX_Expenses_Original')) expected(TableName,IndexName)
LEFT JOIN sys.tables t ON t.name=expected.TableName AND t.schema_id=SCHEMA_ID(N'dbo')
LEFT JOIN sys.columns c ON c.object_id=t.object_id AND c.name=N'OriginalId'
LEFT JOIN sys.indexes i ON i.object_id=t.object_id AND i.name=expected.IndexName
  AND EXISTS (
    SELECT 1 FROM sys.index_columns ic
    WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.column_id=c.column_id AND ic.key_ordinal=1
  );

SELECT OBJECT_NAME(d.referencing_id) AS ModuleName, d.referenced_entity_name AS UnresolvedDependency
FROM sys.sql_expression_dependencies d
JOIN sys.objects o ON o.object_id=d.referencing_id
WHERE o.schema_id=SCHEMA_ID(N'dbo') AND o.type IN(N'P',N'IF',N'FN',N'TF')
  AND d.referenced_schema_name=N'dbo' AND d.referenced_id IS NULL
ORDER BY ModuleName,UnresolvedDependency;

-- Read-only quotation upgrade diagnostics: do not add columns manually or edit migration history.
SELECT expected.TableName,expected.ColumnName,CASE WHEN c.column_id IS NULL THEN N'Missing' ELSE N'Present' END AS ColumnStatus,
       TYPE_NAME(c.user_type_id) AS DataType,c.is_nullable
FROM (VALUES (N'SalesQuotations',N'InvoiceId'),(N'SalesQuotations',N'CustomerApproved'),(N'GeneralPreferences',N'QuotationValidityDays'),(N'GeneralPreferences',N'RequireCustomer'),(N'GeneralPreferences',N'RequireCustomerMobile')) expected(TableName,ColumnName)
LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'dbo.'+expected.TableName,N'U') AND c.name=expected.ColumnName;
