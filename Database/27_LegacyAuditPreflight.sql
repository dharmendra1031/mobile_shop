-- Read-only. Run before applying 20261207103000_RemoveUnusedLegacyAuditIds.
USE [Garage_spare_parts];
GO
SET NOCOUNT ON;
IF COL_LENGTH(N'dbo.AccessLog',N'LegacyActorId') IS NOT NULL
 EXEC(N'SELECT N''AccessLog.LegacyActorId'' AS ColumnName, COUNT_BIG(*) AS NonNullRecords FROM dbo.AccessLog WHERE LegacyActorId IS NOT NULL;');
ELSE SELECT N'AccessLog.LegacyActorId' AS ColumnName, N'Already absent' AS Status;
IF COL_LENGTH(N'dbo.AccessLog',N'LegacyTargetId') IS NOT NULL
 EXEC(N'SELECT N''AccessLog.LegacyTargetId'' AS ColumnName, COUNT_BIG(*) AS NonNullRecords FROM dbo.AccessLog WHERE LegacyTargetId IS NOT NULL;');
ELSE SELECT N'AccessLog.LegacyTargetId' AS ColumnName, N'Already absent' AS Status;
IF COL_LENGTH(N'dbo.LoginLog',N'LegacyUserId') IS NOT NULL
 EXEC(N'SELECT N''LoginLog.LegacyUserId'' AS ColumnName, COUNT_BIG(*) AS NonNullRecords FROM dbo.LoginLog WHERE LegacyUserId IS NOT NULL;');
ELSE SELECT N'LoginLog.LegacyUserId' AS ColumnName, N'Already absent' AS Status;
IF COL_LENGTH(N'dbo.SettingsLog',N'LegacyUserId') IS NOT NULL
 EXEC(N'SELECT N''SettingsLog.LegacyUserId'' AS ColumnName, COUNT_BIG(*) AS NonNullRecords FROM dbo.SettingsLog WHERE LegacyUserId IS NOT NULL;');
ELSE SELECT N'SettingsLog.LegacyUserId' AS ColumnName, N'Already absent' AS Status;
-- All present columns must report zero before upgrade. Nonzero = stop and review history.
