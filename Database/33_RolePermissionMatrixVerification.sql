-- Read-only: run on the existing database only after the reviewed migration succeeds.
SET NOCOUNT ON;
IF DB_NAME()<>N'Garage_spare_parts' THROW 52810,'Select the existing Garage_spare_parts database.',1;
IF OBJECT_ID(N'dbo.PermissionModules',N'U') IS NULL OR OBJECT_ID(N'dbo.RolePermissionClaims',N'V') IS NULL
 OR COL_LENGTH(N'dbo.RolePermissions',N'CanView') IS NULL OR COL_LENGTH(N'dbo.RolePermissions',N'ClaimValue') IS NOT NULL
 THROW 52811,'Permission matrix schema is not installed.',1;
IF EXISTS(SELECT 1 FROM dbo.RolePermissions WHERE CanView=0 AND CanAdd=0 AND CanEdit=0 AND CanDelete=0 AND CanApprove=0 AND CanPost=0 AND CanReverse=0 AND CanPrint=0 AND CanReceive=0 AND CanExport=0 AND CanConsolidated=0 AND CanSettings=0)
 THROW 52812,'All-zero permission rows remain.',1;
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID(N'dbo.RolePermissions') AND name=N'CK_RPM_NonEmpty' AND is_disabled=0 AND is_not_trusted=0)
 THROW 52813,'Sparse permission constraint is missing or untrusted.',1;
SELECT r.RoleId,r.Name,m.ModuleId,m.ModuleCode,p.CanView,p.CanAdd,p.CanEdit,p.CanDelete,p.CanApprove,p.CanPost,p.CanReverse,p.CanPrint,p.CanReceive,p.CanExport,p.CanConsolidated,p.CanSettings
FROM dbo.RolePermissions p JOIN dbo.Roles r ON r.RoleId=p.RoleId JOIN dbo.PermissionModules m ON m.ModuleId=p.ModuleId
ORDER BY r.RoleId,m.ModuleId;
SELECT RoleId,ClaimValue FROM dbo.RolePermissionClaims ORDER BY RoleId,ClaimValue;
SELECT s.name AS SchemaName,o.name AS SqlObject,o.type_desc
FROM sys.sql_expression_dependencies d JOIN sys.objects o ON o.object_id=d.referencing_id
JOIN sys.schemas s ON s.schema_id=o.schema_id
WHERE d.referenced_id=OBJECT_ID(N'dbo.RolePermissionClaims') ORDER BY o.name;
SELECT RoleId,ModuleId,COUNT(*) AS DuplicateCount FROM dbo.RolePermissions GROUP BY RoleId,ModuleId HAVING COUNT(*)>1;
