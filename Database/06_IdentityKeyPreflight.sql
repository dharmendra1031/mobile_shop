-- READ-ONLY. Run against the intended Garage_spare_parts database in SSMS.
-- This is a migration inventory, not a migration or a backup.
USE [Garage_spare_parts];
GO
SET NOCOUNT ON;

SELECT DB_NAME() AS DatabaseName, @@SERVERNAME AS ServerName;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
    SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
ELSE
    SELECT N'Missing migration history: do not migrate until reviewed.' AS Warning;

-- Inventory physical key and audit reference types without returning account data.
SELECT s.name AS SchemaName, t.name AS TableName, c.name AS ColumnName,
       TYPE_NAME(c.user_type_id) AS DataType, c.max_length AS MaxLengthBytes,
       c.is_nullable AS IsNullable, c.is_identity AS IsIdentity
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
WHERE t.name IN (N'AspNetUsers',N'AspNetRoles',N'AspNetUserRoles',
    N'AspNetUserClaims',N'AspNetRoleClaims',N'AspNetUserLogins',N'AspNetUserTokens',
    N'Users',N'Roles',N'UserRoles',N'UserClaims',N'RolePermissions',N'UserLogins',N'UserTokens',
    N'UserBranches',N'AccessAudits',N'AccessLog',N'LoginAudits',N'LoginLog',
    N'ModuleChanges',N'SettingsLog')
   OR c.name IN (N'UserId',N'RoleId',N'ActorId',N'TargetId',N'CreatedBy',N'ModifiedBy',
                 N'UpdatedBy',N'ApprovedBy',N'PostedBy',N'CancelledBy')
ORDER BY s.name,t.name,c.column_id;

SELECT OBJECT_SCHEMA_NAME(f.parent_object_id) AS ChildSchema,
       OBJECT_NAME(f.parent_object_id) AS ChildTable, f.name AS ForeignKey,
       COL_NAME(fc.parent_object_id,fc.parent_column_id) AS ChildColumn,
       OBJECT_NAME(f.referenced_object_id) AS ParentTable,
       COL_NAME(fc.referenced_object_id,fc.referenced_column_id) AS ParentColumn,
       f.is_disabled, f.is_not_trusted
FROM sys.foreign_keys f
JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id
WHERE OBJECT_NAME(f.referenced_object_id) IN (N'AspNetUsers',N'AspNetRoles',N'Users',N'Roles')
   OR OBJECT_NAME(f.parent_object_id) IN (N'UserBranches',N'AccessAudits',N'AccessLog',N'LoginAudits',N'LoginLog',N'ModuleChanges',N'SettingsLog')
ORDER BY ChildSchema,ChildTable,ForeignKey,fc.constraint_column_id;

-- Metadata row counts are a quick inventory; use exact COUNT_BIG during rehearsal.
SELECT s.name AS SchemaName,t.name AS TableName,SUM(p.rows) AS ApproxRows
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1)
GROUP BY s.name,t.name
ORDER BY s.name,t.name;

-- Find constraints and indexes requiring recreation during a key-type migration.
SELECT OBJECT_SCHEMA_NAME(i.object_id) AS SchemaName,
       OBJECT_NAME(i.object_id) AS TableName,i.name AS IndexName,
       i.is_unique,i.is_primary_key,i.is_disabled,
       c.name AS ColumnName,ic.key_ordinal,ic.is_included_column
FROM sys.indexes i
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE OBJECT_NAME(i.object_id) IN (N'AspNetUsers',N'AspNetRoles',N'AspNetUserRoles',
    N'AspNetUserClaims',N'AspNetRoleClaims',N'AspNetUserLogins',N'AspNetUserTokens',
    N'UserBranches',N'Users',N'Roles',N'UserRoles',N'RolePermissions')
ORDER BY SchemaName,TableName,IndexName,ic.index_column_id;
