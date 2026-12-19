-- Read only: every existing user must have exactly one role. Do not fix by guessing.
USE [Garage_spare_parts];
GO
IF OBJECT_ID(N'dbo.UserRoles',N'U') IS NOT NULL
 EXEC(N'SELECT u.UserId,COUNT(ur.RoleId) AS RoleCount FROM dbo.Users u LEFT JOIN dbo.UserRoles ur ON ur.UserId=u.UserId GROUP BY u.UserId HAVING COUNT(ur.RoleId)<>1;');
ELSE SELECT N'UserRoles already absent; verify Users.RoleId' AS Status;
