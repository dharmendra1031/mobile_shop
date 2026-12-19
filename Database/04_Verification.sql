USE [Garage_spare_parts];
GO
SET NOCOUNT ON;
SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT t.name AS TableName,
       (SELECT COUNT(*) FROM sys.columns c WHERE c.object_id = t.object_id) AS ColumnCount,
       (SELECT COUNT(*) FROM sys.indexes i WHERE i.object_id = t.object_id AND i.is_primary_key = 1) AS PrimaryKeys,
       (SELECT COUNT(*) FROM sys.indexes i WHERE i.object_id = t.object_id AND i.is_unique = 1) AS UniqueIndexes
FROM sys.tables t ORDER BY t.name;
SELECT OBJECT_NAME(parent_object_id) AS ChildTable, name AS ForeignKey,
       OBJECT_NAME(referenced_object_id) AS ParentTable, is_disabled, is_not_trusted
FROM sys.foreign_keys ORDER BY ChildTable, ForeignKey;
SELECT OBJECT_NAME(parent_object_id) AS TableName, name AS CheckConstraint, definition
FROM sys.check_constraints ORDER BY TableName, CheckConstraint;

-- Numeric Identity acceptance metadata (no credential data returned).
SELECT t.name AS TableName,c.name AS ColumnName,TYPE_NAME(c.user_type_id) AS DataType,c.is_identity
FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id
WHERE (t.name='Users' AND c.name IN('UserId','RoleId')) OR (t.name='Roles' AND c.name='RoleId')
   OR (t.name IN('UserBranches','RolePermissions') AND c.name IN('UserId','RoleId'))
ORDER BY t.name,c.name;
