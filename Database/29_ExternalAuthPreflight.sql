-- Read-only: no credential or token values returned.
USE [Garage_spare_parts];
GO
IF OBJECT_ID(N'dbo.UserLogins',N'U') IS NOT NULL
 EXEC(N'SELECT N''UserLogins'' AS TableName,COUNT_BIG(*) AS RecordCount FROM dbo.UserLogins;');
ELSE SELECT N'UserLogins already absent' AS Status;
IF OBJECT_ID(N'dbo.UserTokens',N'U') IS NOT NULL
 EXEC(N'SELECT N''UserTokens'' AS TableName,COUNT_BIG(*) AS RecordCount FROM dbo.UserTokens;');
ELSE SELECT N'UserTokens already absent' AS Status;

IF OBJECT_ID(N'dbo.UserClaims',N'U') IS NOT NULL
 EXEC(N'SELECT N''UserClaims'' AS TableName,COUNT_BIG(*) AS RecordCount FROM dbo.UserClaims;');
ELSE SELECT N'UserClaims already absent' AS Status;
