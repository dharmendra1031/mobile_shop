-- Read-only: do not expose contact details or password hashes.
USE [Garage_spare_parts];
GO
IF COL_LENGTH(N'dbo.Users',N'Email') IS NOT NULL
 EXEC(N'SELECT COUNT_BIG(*) AS AccountsWithContactOrTwoFactorData FROM dbo.Users WHERE Email IS NOT NULL OR NormalizedEmail IS NOT NULL OR PhoneNumber IS NOT NULL OR EmailConfirmed=1 OR PhoneNumberConfirmed=1 OR TwoFactorEnabled=1;');
ELSE SELECT N'Contact columns already absent' AS Status;
