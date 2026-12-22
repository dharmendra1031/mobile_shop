-- Run 02_CreateSchema.sql first. Development fixtures use --initialize-development.
USE [mobile_shop];
GO
IF DB_NAME() <> N'mobile_shop' THROW 50001,'Select mobile_shop before seeding.',1;
SET XACT_ABORT ON;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM dbo.ModuleSettings WHERE Id = 1)
    INSERT dbo.ModuleSettings
        (Id, SpareParts, Garage, Inventory, Purchase, Sales, Customer, Vehicle, Accounting,
         Reports, Notifications, GeneralService, Mechanical, Electrical, ComputerDiagnosis,
         AirConditioning, TyreWheel, Battery, BodyPaint, WashDetailing, MobileGarage)
    VALUES (1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
COMMIT;
