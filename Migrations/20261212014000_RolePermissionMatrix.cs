using Garage_spare_parts.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Garage_spare_parts.Migrations;
[DbContext(typeof(AppDbContext))]
[Migration("20261212014000_RolePermissionMatrix")]
public sealed class RolePermissionMatrix : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
        IF OBJECT_ID(N'dbo.RolePermissions',N'U') IS NULL OR COL_LENGTH(N'dbo.RolePermissions',N'ClaimValue') IS NULL
         OR OBJECT_ID(N'dbo.PermissionModules') IS NOT NULL OR OBJECT_ID(N'dbo.RolePermissionClaims') IS NOT NULL
         OR OBJECT_ID(N'dbo.RolePermissions_LegacyMigration') IS NOT NULL OR OBJECT_ID(N'dbo.RolePermissionMatrixMigration') IS NOT NULL
         THROW 52800,'Unexpected role permission schema. Review before upgrading.',1;
        IF EXISTS(SELECT 1 FROM sys.foreign_keys WHERE referenced_object_id=OBJECT_ID(N'dbo.RolePermissions'))
         OR EXISTS(SELECT 1 FROM sys.triggers WHERE parent_id=OBJECT_ID(N'dbo.RolePermissions'))
         OR EXISTS(SELECT 1 FROM sys.database_permissions WHERE class=1 AND major_id=OBJECT_ID(N'dbo.RolePermissions'))
         OR EXISTS(SELECT 1 FROM sys.security_predicates WHERE target_object_id=OBJECT_ID(N'dbo.RolePermissions'))
         THROW 52801,'Custom dependencies or grants on role permissions require review.',1;
        CREATE TABLE dbo.PermissionModules(
         ModuleId int NOT NULL CONSTRAINT PK_PermissionModules PRIMARY KEY,
         ModuleCode nvarchar(80) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT UQ_PermissionModules_Code UNIQUE,
         CONSTRAINT CK_PermissionModules_FixedCode CHECK((ModuleId=1 AND ModuleCode=N'Company' AND DATALENGTH(ModuleCode)=14) OR (ModuleId=2 AND ModuleCode=N'Branches' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=3 AND ModuleCode=N'Customers' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=4 AND ModuleCode=N'Suppliers' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=5 AND ModuleCode=N'Lookup.PaymentType' AND DATALENGTH(ModuleCode)=36) OR (ModuleId=6 AND ModuleCode=N'Lookup.Tax' AND DATALENGTH(ModuleCode)=20) OR (ModuleId=7 AND ModuleCode=N'Lookup.Discount' AND DATALENGTH(ModuleCode)=30) OR (ModuleId=8 AND ModuleCode=N'Lookup.ExpenseCategory' AND DATALENGTH(ModuleCode)=44) OR (ModuleId=9 AND ModuleCode=N'Lookup.Unit' AND DATALENGTH(ModuleCode)=22) OR (ModuleId=10 AND ModuleCode=N'Lookup.ProductCategory' AND DATALENGTH(ModuleCode)=44) OR (ModuleId=11 AND ModuleCode=N'Lookup.ProductSubcategory' AND DATALENGTH(ModuleCode)=50) OR (ModuleId=12 AND ModuleCode=N'Lookup.Brand' AND DATALENGTH(ModuleCode)=24) OR (ModuleId=13 AND ModuleCode=N'Products' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=14 AND ModuleCode=N'Sales' AND DATALENGTH(ModuleCode)=10) OR (ModuleId=15 AND ModuleCode=N'SalesQuotations' AND DATALENGTH(ModuleCode)=30) OR (ModuleId=16 AND ModuleCode=N'CustomerAccounts' AND DATALENGTH(ModuleCode)=32) OR (ModuleId=17 AND ModuleCode=N'Inventory' AND DATALENGTH(ModuleCode)=18) OR (ModuleId=18 AND ModuleCode=N'Purchase' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=19 AND ModuleCode=N'SupplierAccounts' AND DATALENGTH(ModuleCode)=32) OR (ModuleId=20 AND ModuleCode=N'Expenses' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=21 AND ModuleCode=N'CashBook' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=22 AND ModuleCode=N'Reports' AND DATALENGTH(ModuleCode)=14) OR (ModuleId=23 AND ModuleCode=N'Lookup.VehicleMake' AND DATALENGTH(ModuleCode)=36) OR (ModuleId=24 AND ModuleCode=N'Lookup.VehicleModel' AND DATALENGTH(ModuleCode)=38) OR (ModuleId=25 AND ModuleCode=N'Vehicles' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=26 AND ModuleCode=N'Technicians' AND DATALENGTH(ModuleCode)=22) OR (ModuleId=27 AND ModuleCode=N'GarageServices' AND DATALENGTH(ModuleCode)=28) OR (ModuleId=28 AND ModuleCode=N'JobCards' AND DATALENGTH(ModuleCode)=16) OR (ModuleId=29 AND ModuleCode=N'Settings' AND DATALENGTH(ModuleCode)=16)));
        INSERT dbo.PermissionModules(ModuleId,ModuleCode) VALUES
        (1,N'Company'),
        (2,N'Branches'),
        (3,N'Customers'),
        (4,N'Suppliers'),
        (5,N'Lookup.PaymentType'),
        (6,N'Lookup.Tax'),
        (7,N'Lookup.Discount'),
        (8,N'Lookup.ExpenseCategory'),
        (9,N'Lookup.Unit'),
        (10,N'Lookup.ProductCategory'),
        (11,N'Lookup.ProductSubcategory'),
        (12,N'Lookup.Brand'),
        (13,N'Products'),
        (14,N'Sales'),
        (15,N'SalesQuotations'),
        (16,N'CustomerAccounts'),
        (17,N'Inventory'),
        (18,N'Purchase'),
        (19,N'SupplierAccounts'),
        (20,N'Expenses'),
        (21,N'CashBook'),
        (22,N'Reports'),
        (23,N'Lookup.VehicleMake'),
        (24,N'Lookup.VehicleModel'),
        (25,N'Vehicles'),
        (26,N'Technicians'),
        (27,N'GarageServices'),
        (28,N'JobCards'),
        (29,N'Settings');
        CREATE TABLE dbo.RolePermissionMatrixMigration(
         RoleId int NOT NULL,ModuleId int NOT NULL,
         CanView bit NOT NULL CONSTRAINT DF_RPM_View DEFAULT(0),
         CanAdd bit NOT NULL CONSTRAINT DF_RPM_Add DEFAULT(0),
         CanEdit bit NOT NULL CONSTRAINT DF_RPM_Edit DEFAULT(0),
         CanDelete bit NOT NULL CONSTRAINT DF_RPM_Delete DEFAULT(0),
         CanApprove bit NOT NULL CONSTRAINT DF_RPM_Approve DEFAULT(0),
         CanPost bit NOT NULL CONSTRAINT DF_RPM_Post DEFAULT(0),
         CanReverse bit NOT NULL CONSTRAINT DF_RPM_Reverse DEFAULT(0),
         CanPrint bit NOT NULL CONSTRAINT DF_RPM_Print DEFAULT(0),
         CanReceive bit NOT NULL CONSTRAINT DF_RPM_Receive DEFAULT(0),
         CanExport bit NOT NULL CONSTRAINT DF_RPM_Export DEFAULT(0),
         CanConsolidated bit NOT NULL CONSTRAINT DF_RPM_Consolidated DEFAULT(0),
         CanSettings bit NOT NULL CONSTRAINT DF_RPM_Settings DEFAULT(0),
         CONSTRAINT PK_RolePermissions_Matrix PRIMARY KEY(RoleId,ModuleId),
         CONSTRAINT FK_RPM_Roles FOREIGN KEY(RoleId) REFERENCES dbo.Roles(RoleId) ON DELETE CASCADE,
         CONSTRAINT FK_RPM_Modules FOREIGN KEY(ModuleId) REFERENCES dbo.PermissionModules(ModuleId),
         CONSTRAINT CK_RPM_AllowedActions CHECK((CanView=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28)) AND (CanAdd=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,14,15,17,18,20,21,23,24,25,26,27,28)) AND (CanEdit=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,15,18,23,24,25,26,27,28)) AND (CanDelete=0 OR ModuleId IN(2,3,4,5,6,7,8,9,10,11,12,13,23,24,25,26,27)) AND (CanApprove=0 OR ModuleId IN(14,15,16,17,18,19,21,28)) AND (CanPost=0 OR ModuleId IN(14,16,17,18,19,20,21)) AND (CanReverse=0 OR ModuleId IN(14,16,17,18,19,20)) AND (CanPrint=0 OR ModuleId IN(13,14,15,16,17,18,19,20,21,22)) AND (CanReceive=0 OR ModuleId IN(18)) AND (CanExport=0 OR ModuleId IN(22)) AND (CanConsolidated=0 OR ModuleId IN(22)) AND (CanSettings=0 OR ModuleId IN(1,29))));
        CREATE INDEX IX_RPM_ModuleId ON dbo.RolePermissionMatrixMigration(ModuleId);
        """);
        migrationBuilder.Sql("""
        CREATE TABLE #PermissionCatalog(ModuleId int NOT NULL,ActionName nvarchar(20) NOT NULL,PermissionName nvarchar(161) COLLATE Latin1_General_100_BIN2 NOT NULL PRIMARY KEY);
        INSERT #PermissionCatalog VALUES
        (1,N'Settings',N'Company.Settings'),
        (2,N'View',N'Branches.View'),
        (2,N'Add',N'Branches.Add'),
        (2,N'Edit',N'Branches.Edit'),
        (2,N'Delete',N'Branches.Delete'),
        (3,N'View',N'Customers.View'),
        (3,N'Add',N'Customers.Add'),
        (3,N'Edit',N'Customers.Edit'),
        (3,N'Delete',N'Customers.Delete'),
        (4,N'View',N'Suppliers.View'),
        (4,N'Add',N'Suppliers.Add'),
        (4,N'Edit',N'Suppliers.Edit'),
        (4,N'Delete',N'Suppliers.Delete'),
        (5,N'View',N'Lookup.PaymentType.View'),
        (5,N'Add',N'Lookup.PaymentType.Add'),
        (5,N'Edit',N'Lookup.PaymentType.Edit'),
        (5,N'Delete',N'Lookup.PaymentType.Delete'),
        (6,N'View',N'Lookup.Tax.View'),
        (6,N'Add',N'Lookup.Tax.Add'),
        (6,N'Edit',N'Lookup.Tax.Edit'),
        (6,N'Delete',N'Lookup.Tax.Delete'),
        (7,N'View',N'Lookup.Discount.View'),
        (7,N'Add',N'Lookup.Discount.Add'),
        (7,N'Edit',N'Lookup.Discount.Edit'),
        (7,N'Delete',N'Lookup.Discount.Delete'),
        (8,N'View',N'Lookup.ExpenseCategory.View'),
        (8,N'Add',N'Lookup.ExpenseCategory.Add'),
        (8,N'Edit',N'Lookup.ExpenseCategory.Edit'),
        (8,N'Delete',N'Lookup.ExpenseCategory.Delete'),
        (9,N'View',N'Lookup.Unit.View'),
        (9,N'Add',N'Lookup.Unit.Add'),
        (9,N'Edit',N'Lookup.Unit.Edit'),
        (9,N'Delete',N'Lookup.Unit.Delete'),
        (10,N'View',N'Lookup.ProductCategory.View'),
        (10,N'Add',N'Lookup.ProductCategory.Add'),
        (10,N'Edit',N'Lookup.ProductCategory.Edit'),
        (10,N'Delete',N'Lookup.ProductCategory.Delete'),
        (11,N'View',N'Lookup.ProductSubcategory.View'),
        (11,N'Add',N'Lookup.ProductSubcategory.Add'),
        (11,N'Edit',N'Lookup.ProductSubcategory.Edit'),
        (11,N'Delete',N'Lookup.ProductSubcategory.Delete'),
        (12,N'View',N'Lookup.Brand.View'),
        (12,N'Add',N'Lookup.Brand.Add'),
        (12,N'Edit',N'Lookup.Brand.Edit'),
        (12,N'Delete',N'Lookup.Brand.Delete'),
        (13,N'View',N'Products.View'),
        (13,N'Add',N'Products.Add'),
        (13,N'Edit',N'Products.Edit'),
        (13,N'Delete',N'Products.Delete'),
        (13,N'Print',N'Products.Print'),
        (14,N'View',N'Sales.View'),
        (14,N'Add',N'Sales.Add'),
        (14,N'Post',N'Sales.Post'),
        (14,N'Approve',N'Sales.Approve'),
        (14,N'Reverse',N'Sales.Reverse'),
        (14,N'Print',N'Sales.Print'),
        (15,N'View',N'SalesQuotations.View'),
        (15,N'Add',N'SalesQuotations.Add'),
        (15,N'Edit',N'SalesQuotations.Edit'),
        (15,N'Approve',N'SalesQuotations.Approve'),
        (15,N'Print',N'SalesQuotations.Print'),
        (16,N'View',N'CustomerAccounts.View'),
        (16,N'Post',N'CustomerAccounts.Post'),
        (16,N'Reverse',N'CustomerAccounts.Reverse'),
        (16,N'Print',N'CustomerAccounts.Print'),
        (16,N'Approve',N'CustomerAccounts.Approve'),
        (17,N'View',N'Inventory.View'),
        (17,N'Add',N'Inventory.Add'),
        (17,N'Post',N'Inventory.Post'),
        (17,N'Reverse',N'Inventory.Reverse'),
        (17,N'Print',N'Inventory.Print'),
        (17,N'Approve',N'Inventory.Approve'),
        (18,N'View',N'Purchase.View'),
        (18,N'Add',N'Purchase.Add'),
        (18,N'Edit',N'Purchase.Edit'),
        (18,N'Approve',N'Purchase.Approve'),
        (18,N'Receive',N'Purchase.Receive'),
        (18,N'Post',N'Purchase.Post'),
        (18,N'Reverse',N'Purchase.Reverse'),
        (18,N'Print',N'Purchase.Print'),
        (19,N'View',N'SupplierAccounts.View'),
        (19,N'Post',N'SupplierAccounts.Post'),
        (19,N'Reverse',N'SupplierAccounts.Reverse'),
        (19,N'Print',N'SupplierAccounts.Print'),
        (19,N'Approve',N'SupplierAccounts.Approve'),
        (20,N'View',N'Expenses.View'),
        (20,N'Add',N'Expenses.Add'),
        (20,N'Post',N'Expenses.Post'),
        (20,N'Reverse',N'Expenses.Reverse'),
        (20,N'Print',N'Expenses.Print'),
        (21,N'View',N'CashBook.View'),
        (21,N'Add',N'CashBook.Add'),
        (21,N'Post',N'CashBook.Post'),
        (21,N'Approve',N'CashBook.Approve'),
        (21,N'Print',N'CashBook.Print'),
        (22,N'View',N'Reports.View'),
        (22,N'Print',N'Reports.Print'),
        (22,N'Export',N'Reports.Export'),
        (22,N'Consolidated',N'Reports.Consolidated'),
        (23,N'View',N'Lookup.VehicleMake.View'),
        (23,N'Add',N'Lookup.VehicleMake.Add'),
        (23,N'Edit',N'Lookup.VehicleMake.Edit'),
        (23,N'Delete',N'Lookup.VehicleMake.Delete'),
        (24,N'View',N'Lookup.VehicleModel.View'),
        (24,N'Add',N'Lookup.VehicleModel.Add'),
        (24,N'Edit',N'Lookup.VehicleModel.Edit'),
        (24,N'Delete',N'Lookup.VehicleModel.Delete'),
        (25,N'View',N'Vehicles.View'),
        (25,N'Add',N'Vehicles.Add'),
        (25,N'Edit',N'Vehicles.Edit'),
        (25,N'Delete',N'Vehicles.Delete'),
        (26,N'View',N'Technicians.View'),
        (26,N'Add',N'Technicians.Add'),
        (26,N'Edit',N'Technicians.Edit'),
        (26,N'Delete',N'Technicians.Delete'),
        (27,N'View',N'GarageServices.View'),
        (27,N'Add',N'GarageServices.Add'),
        (27,N'Edit',N'GarageServices.Edit'),
        (27,N'Delete',N'GarageServices.Delete'),
        (28,N'View',N'JobCards.View'),
        (28,N'Add',N'JobCards.Add'),
        (28,N'Edit',N'JobCards.Edit'),
        (28,N'Approve',N'JobCards.Approve'),
        (29,N'Settings',N'Settings.Settings');
        DECLARE @locked bigint;
        SELECT @locked=COUNT_BIG(*) FROM dbo.RolePermissions WITH(TABLOCKX,HOLDLOCK);
        IF EXISTS(SELECT 1 FROM dbo.RolePermissions p WHERE p.ClaimType IS NULL OR p.ClaimValue IS NULL
         OR p.ClaimType COLLATE Latin1_General_100_BIN2<>N'garage.permission' OR DATALENGTH(p.ClaimType)<>DATALENGTH(N'garage.permission')
         OR NOT EXISTS(SELECT 1 FROM #PermissionCatalog c WHERE c.PermissionName=p.ClaimValue COLLATE Latin1_General_100_BIN2 AND DATALENGTH(c.PermissionName)=DATALENGTH(p.ClaimValue)))
         THROW 52802,'Unknown legacy permission claim. Review it; no permissions were converted.',1;
        SELECT DISTINCT p.RoleId,c.PermissionName INTO #PriorPermissionGrants FROM dbo.RolePermissions p JOIN #PermissionCatalog c
         ON c.PermissionName=p.ClaimValue COLLATE Latin1_General_100_BIN2;
        INSERT dbo.RolePermissionMatrixMigration(RoleId,ModuleId,CanView,CanAdd,CanEdit,CanDelete,CanApprove,CanPost,CanReverse,CanPrint,CanReceive,CanExport,CanConsolidated,CanSettings)
        SELECT r.RoleId,m.ModuleId,CONVERT(bit,MAX(CASE WHEN c.ActionName=N'View' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Add' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Edit' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Delete' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Approve' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Post' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Reverse' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Print' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Receive' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Export' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Consolidated' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END)),
         CONVERT(bit,MAX(CASE WHEN c.ActionName=N'Settings' AND p.RoleId IS NOT NULL THEN 1 ELSE 0 END))
        FROM dbo.Roles r CROSS JOIN dbo.PermissionModules m
        LEFT JOIN #PermissionCatalog c ON c.ModuleId=m.ModuleId
        LEFT JOIN #PriorPermissionGrants p ON p.RoleId=r.RoleId AND p.PermissionName=c.PermissionName
        GROUP BY r.RoleId,m.ModuleId;
        SELECT s.object_id,s.definition,
         REPLACE(REPLACE(REPLACE(REPLACE(s.definition COLLATE Latin1_General_100_CI_AS,
         N'[dbo].[RolePermissions]',N'dbo.RolePermissionClaims'),N'dbo.[RolePermissions]',N'dbo.RolePermissionClaims'),
         N'[dbo].RolePermissions',N'dbo.RolePermissionClaims'),N'dbo.RolePermissions',N'dbo.RolePermissionClaims') AS Rewritten
         INTO #PermissionSqlModules
         FROM sys.sql_modules s JOIN sys.objects o ON o.object_id=s.object_id
         WHERE o.is_ms_shipped=0 AND (s.definition COLLATE Latin1_General_100_CI_AS LIKE N'%dbo.RolePermissions%'
         OR s.definition COLLATE Latin1_General_100_CI_AS LIKE N'%[[]dbo[]].[[]RolePermissions[]]%'
         OR s.definition COLLATE Latin1_General_100_CI_AS LIKE N'%dbo.[[]RolePermissions[]]%'
         OR s.definition COLLATE Latin1_General_100_CI_AS LIKE N'%[[]dbo[]].RolePermissions%'
         OR EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d WHERE d.referencing_id=s.object_id
         AND (d.referenced_id=OBJECT_ID(N'dbo.RolePermissions') OR (d.referenced_schema_name=N'dbo' AND d.referenced_entity_name=N'RolePermissions' AND d.referenced_database_name IS NULL))));
        IF EXISTS(SELECT 1 FROM #PermissionSqlModules t JOIN sys.sql_modules s ON s.object_id=t.object_id
         WHERE t.definition IS NULL OR t.Rewritten=t.definition COLLATE Latin1_General_100_CI_AS
         OR s.is_schema_bound=1 OR s.uses_ansi_nulls=0 OR s.uses_quoted_identifier=0
         OR EXISTS(SELECT 1 FROM sys.crypt_properties cp WHERE cp.class=1 AND cp.major_id=t.object_id))
         THROW 52803,'Unsupported permission SQL dependency; migration rolled back for review.',1;
        EXEC sys.sp_rename N'dbo.RolePermissions',N'RolePermissions_LegacyMigration',N'OBJECT';
        EXEC sys.sp_rename N'dbo.RolePermissionMatrixMigration',N'RolePermissions',N'OBJECT';
        """);
        migrationBuilder.Sql("""
        EXEC(N'CREATE VIEW dbo.RolePermissionClaims AS
        SELECT p.RoleId,CONVERT(nvarchar(80),N''garage.permission'') ClaimType,
               CONVERT(nvarchar(161),m.ModuleCode+N''.''+a.ActionName) COLLATE DATABASE_DEFAULT ClaimValue
        FROM dbo.RolePermissions p JOIN dbo.PermissionModules m ON m.ModuleId=p.ModuleId
        CROSS APPLY (VALUES (N''View'',p.CanView),(N''Add'',p.CanAdd),(N''Edit'',p.CanEdit),(N''Delete'',p.CanDelete),(N''Approve'',p.CanApprove),(N''Post'',p.CanPost),(N''Reverse'',p.CanReverse),(N''Print'',p.CanPrint),(N''Receive'',p.CanReceive),(N''Export'',p.CanExport),(N''Consolidated'',p.CanConsolidated),(N''Settings'',p.CanSettings)) a(ActionName,Granted)
        WHERE a.Granted=1;');
        """);
        migrationBuilder.Sql("""
        IF EXISTS(SELECT RoleId,PermissionName FROM #PriorPermissionGrants EXCEPT SELECT RoleId,ClaimValue COLLATE Latin1_General_100_BIN2 FROM dbo.RolePermissionClaims)
         OR EXISTS(SELECT RoleId,ClaimValue COLLATE Latin1_General_100_BIN2 FROM dbo.RolePermissionClaims EXCEPT SELECT RoleId,PermissionName FROM #PriorPermissionGrants)
         THROW 52804,'Permission grant reconciliation failed.',1;
        SET ANSI_NULLS ON;
        SET QUOTED_IDENTIFIER ON;
        DECLARE @definition nvarchar(max);
        DECLARE permission_modules_cursor CURSOR LOCAL FAST_FORWARD FOR SELECT Rewritten FROM #PermissionSqlModules ORDER BY object_id;
        OPEN permission_modules_cursor;
        FETCH NEXT FROM permission_modules_cursor INTO @definition;
        WHILE @@FETCH_STATUS=0
        BEGIN
         WHILE UNICODE(LEFT(@definition,1)) IN(9,10,13,32) SET @definition=SUBSTRING(@definition,2,LEN(@definition));
         IF UPPER(LEFT(@definition,15))=N'CREATE OR ALTER' SET @definition=STUFF(@definition,1,15,N'ALTER');
         ELSE IF UPPER(LEFT(@definition,6))=N'CREATE' SET @definition=STUFF(@definition,1,6,N'ALTER');
         ELSE IF UPPER(LEFT(@definition,5))<>N'ALTER' THROW 52805,'SQL definition requires manual review.',1;
         EXEC sys.sp_executesql @definition;
         FETCH NEXT FROM permission_modules_cursor INTO @definition;
        END;
        CLOSE permission_modules_cursor;
        DEALLOCATE permission_modules_cursor;
        IF EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d JOIN #PermissionSqlModules m ON m.object_id=d.referencing_id
         WHERE d.referenced_id IN(OBJECT_ID(N'dbo.RolePermissions_LegacyMigration'),OBJECT_ID(N'dbo.RolePermissions'))
         OR (d.referenced_schema_name=N'dbo' AND d.referenced_entity_name=N'RolePermissions'))
         THROW 52806,'Old permission reference remains.',1;
        IF EXISTS(SELECT 1 FROM #PermissionSqlModules m WHERE NOT EXISTS(
         SELECT 1 FROM sys.sql_modules s WHERE s.object_id=m.object_id AND s.definition LIKE N'%RolePermissionClaims%'))
         THROW 52807,'SQL dependency conversion verification failed.',1;
        DROP TABLE dbo.RolePermissions_LegacyMigration;
        DROP TABLE #PermissionSqlModules;
        DROP TABLE #PriorPermissionGrants;
        DROP TABLE #PermissionCatalog;
        """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)=>throw new NotSupportedException("Restore the verified database backup with the matching application version.");
}
