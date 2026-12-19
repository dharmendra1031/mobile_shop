using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Garage_spare_parts.Data;

internal static class DatabaseInitialization
{
    private const string ExistingDatabaseName = "DBGSP_AnwaarBabjee";
    private const string FreshDatabaseName = "DBGSP_AnwaarBabjee_Fresh";

    private static SqlConnectionStringBuilder ConnectionSettings(AppDbContext db)
    {
        var settings = new SqlConnectionStringBuilder(db.Database.GetConnectionString() ?? throw new InvalidOperationException("Configure DefaultConnection."));
        var databaseName = string.Equals(settings.InitialCatalog, ExistingDatabaseName, StringComparison.OrdinalIgnoreCase)
            ? ExistingDatabaseName
            : string.Equals(settings.InitialCatalog, FreshDatabaseName, StringComparison.OrdinalIgnoreCase)
                ? FreshDatabaseName
                : null;
        if (databaseName is null || settings.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(settings.AttachDBFilename))
            throw new InvalidOperationException($"Select {ExistingDatabaseName} or {FreshDatabaseName} on SQL Server.");
        settings.InitialCatalog = databaseName;
        return settings;
    }

    // Only a confirmed missing database may be created on startup.
    public static async Task EnsureDatabaseAsync(IServiceProvider services, bool requireCurrentSchema, CancellationToken ct, bool autoUpgrade = false)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = ConnectionSettings(db);
        // This identifier comes only from the two allow-listed constants.
        var databaseName = settings.InitialCatalog;
        // Startup probes must not cache the expected missing-database login failure.
        // This setting is scoped to this DbContext, not ordinary application requests.
        settings.Pooling = false;
        db.Database.SetConnectionString(settings.ConnectionString);
        // Open the underlying SqlConnection here: EF's execution strategy wraps SQL error 4060
        // in InvalidOperationException, which prevents a SqlException catch from running.
        var connection = db.Database.GetDbConnection();
        try
        {
            await connection.OpenAsync(ct);
        }
        catch (SqlException ex) when (ex.Number == 4060)
        {
            // 4060 alone does not prove absence: a database may be inaccessible.
            settings.InitialCatalog = "master";
            await using var master = new SqlConnection(settings.ConnectionString);
            await master.OpenAsync(ct);
            await using var command = master.CreateCommand();
            command.CommandTimeout = 60;
            command.CommandText = """
                DECLARE @result int;
                EXEC @result=sys.sp_getapplock @Resource=N'GarageERP:CreateDatabase',
                    @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=50000;
                SELECT @result;
                """;
            if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) < 0)
                throw new InvalidOperationException("Another database creation is running.");
            command.CommandText = $"""
                SELECT CASE WHEN DB_ID(N'{databaseName}') IS NOT NULL THEN 1
                WHEN HAS_PERMS_BY_NAME(NULL,NULL,'VIEW ANY DATABASE')=1 THEN 0 ELSE -1 END;
                """;
            var state = Convert.ToInt32(await command.ExecuteScalarAsync(ct));
            if (state < 0)
                throw new InvalidOperationException("Cannot verify database absence. Check SQL Server permissions.");
            if (state == 0)
            {
                command.CommandText = $"CREATE DATABASE [{databaseName}];";
                try
                {
                    await command.ExecuteNonQueryAsync(ct);
                }
                catch (SqlException fileError) when (fileError.Errors.Cast<SqlError>().Any(error => error.Number == 5170))
                {
                    throw new InvalidOperationException(
                        $"{databaseName} is not accessible as a registered database, but a physical SQL database file already exists. " +
                        "Check sys.databases and sys.master_files on the same SQL Server instance. " +
                        "Preserve the MDF/LDF files and resolve their ownership before retrying. No files will be deleted or overwritten.", fileError);
                }
                await UpgradeAsync(services, ct);
            }
            // Non-pooled master session releases the creation lock on disposal.
            await connection.OpenAsync(ct);
        }
        var upgradeRequired = false;
        try
        {
            if (requireCurrentSchema)
            {
                var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
                var known = db.Database.GetMigrations().ToArray();
                if (!applied.SequenceEqual(known.Take(applied.Length)))
                    throw new InvalidOperationException("Database migration history is incompatible. Review Database/22_MigrationHistoryCheck.sql. Do not reset or edit history.");
                if (applied.Length < known.Length)
                {
                    if (!autoUpgrade)
                        throw new InvalidOperationException("Pending database migrations: " +
                            string.Join(", ", known.Skip(applied.Length)) +
                            ". Verify backup and run --upgrade-database.");
                    upgradeRequired = true;
                }
            }
        }
        finally { await connection.CloseAsync(); }
        if (upgradeRequired)
        {
            await UpgradeAsync(services, ct);
            // Recheck the final history before accepting requests. Never retry DDL blindly.
            await EnsureDatabaseAsync(services, true, ct);
        }
    }

    // Existing database upgrades share the same guards, backup and history checks.
    public static async Task UpgradeAsync(IServiceProvider services, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = ConnectionSettings(db);
        var databaseName = settings.InitialCatalog;
        // First-install migration must open a fresh connection, not reuse a cached
        // 4060 login failure from before CREATE DATABASE completed.
        settings.Pooling = false;
        db.Database.SetConnectionString(settings.ConnectionString);

        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = """
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource=N'GarageERP:DatabaseUpgrade',
                    @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=30000;
                SELECT @result;
                """;
            command.CommandTimeout = 40;
            if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) < 0)
                throw new InvalidOperationException("Another database upgrade is running.");
            try
            {
                var known = db.Database.GetMigrations().ToArray();
                var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
                command.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0 AND name<>N'__EFMigrationsHistory';";
                var hasTables = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) > 0;
                if (known.Length == 0 || !applied.SequenceEqual(known.Take(applied.Length)) || (hasTables && applied.Length == 0))
                    throw new InvalidOperationException("Existing database migration history is incompatible. Applied: " +
                        string.Join(", ", applied) + ". Run Database/22_MigrationHistoryCheck.sql; do not edit history.");

                var pending = known.Skip(applied.Length).ToArray();
                if (hasTables && pending.Any(x => x.EndsWith("_NumericIdentity", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Numeric Identity conversion requires a reviewed offline upgrade.");
                if (pending.Any(x => x.EndsWith("_StockFoundation", StringComparison.Ordinal)))
                {
                    command.CommandText = """
                        SELECT TOP (1) name FROM sys.objects WHERE schema_id=SCHEMA_ID(N'dbo')
                        AND name IN(N'StockBalances',N'StockVouchers',N'StockMovements',N'PostStockVoucher');
                        """;
                    if (await command.ExecuteScalarAsync(ct) is string objectName)
                        throw new InvalidOperationException("Pending StockFoundation conflicts with dbo." + objectName + ". Review actual schema.");
                }
                if (applied.Contains("20261205130000_StockFoundation", StringComparer.Ordinal))
                {
                    command.CommandText = """
                        SELECT COUNT(*) FROM sys.columns
                        WHERE object_id=OBJECT_ID(N'dbo.StockVouchers',N'U') AND name=N'OriginalId'
                        AND system_type_id=56 AND is_nullable=1 AND is_computed=0;
                        """;
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 1)
                        throw new InvalidOperationException("StockFoundation is recorded, but dbo.StockVouchers.OriginalId is not nullable INT. Review the stock schema before upgrading.");
                }
                var pendingObjects = new (string Migration, string[] Objects)[]
                {
                    ("20261206121500_PurchaseDocuments", ["PurchaseDocuments", "PurchaseLines", "SavePurchaseDocument"]),
                    ("20261206123000_PurchaseReceipts", ["PurchaseReceipts", "PurchaseReceiptLines", "PostStockVoucherCore", "PostPurchaseReceipt"]),
                    ("20261206124500_PurchaseBilling", ["PurchaseInvoices", "PurchaseInvoiceLines", "SupplierPayments", "PurchaseInvoiceAmounts", "PostPurchaseInvoice", "PostSupplierPayment"]),
                    ("20261206130000_PurchaseCorrections", ["PurchaseReturns", "PostPurchaseReturn"]),
                    ("20261206133000_ExpenseEntries", ["Expenses", "PostExpense"]),
                    ("20261206163000_SalesInvoices", ["SalesInvoices", "SalesLines", "SalesPayments", "PostSalesInvoice"]),
                    ("20261206164500_SalesCorrections", ["SalesReturns", "PostCustomerReceipt", "PostSalesReturn"]),
                    ("20261207123000_JobCardIntake", ["JobCards", "SaveJobCard"]),
                    ("20261207131000_JobCardEstimate", ["JobEstimateLines", "UpdateJobEstimate"]),
                    ("20261207135000_JobInspection", ["JobInspections", "JobPhotos", "SaveJobInspection"]),
                    ("20261208120000_SparePartsQuotations", ["SalesQuotations", "SalesQuotationLines", "SaveSalesQuotation"]),
                    ("20261208190000_PartialSalesReturns", ["SalesReturnLines", "SalesReturnAllocation"]),
                    ("20261208193000_JobPartsIssue", ["JobPartsIssues"]),
                    ("20261209123000_PartialPurchaseReturns", ["PurchaseReturnLines"]),
                    ("20261209133000_CashDayClosing", ["CashDays","CashClosures","CashDayTotals","PostCashDay"]),
                    ("20261209143000_SupplierCreditControl", ["SupplierCreditExposure"]),
                    ("20261209153000_InventoryCosting", ["SetStockCostBaseline"]),
                    ("20261209163000_PartyAccountEntries", ["PartyAccountEntries","PostPartyAccountEntry"]),
                    ("20261209173000_AdvanceAllocations", ["AdvanceAllocations","AdvanceInvoiceBalances","PostAdvanceAllocation"]),
                    ("20261209213000_SalesDeliveries", ["SalesDeliveries","PostSalesDelivery"]),
                    ("20261209223000_CashMovementReports", ["CustomerCashMovements","SupplierCashMovements"]),
                    ("20261209233000_JobQualityChecks", ["JobQualityChecks","RecordJobQuality"]),
                    ("20261209234000_WorkshopServiceRecords", ["MobileDispatches","JobDiagnosticRecords","UpdateMobileDispatch","RecordJobDiagnostic"]),
                    ("20261210000000_TechnicianWorkSessions", ["TechnicianWorkSessions","RecordTechnicianWork","CloseTechnicianWorkOnJobTransition"]),
                    ("20261210001000_ServicePackages", ["ServicePackages","ServicePackageLines","AddJobPackage"]),
                    ("20261210002000_WorkshopWarranty", ["JobWarrantyTerms","JobWarrantyClaims","CaptureJobWarranty","ProtectClaimedWarrantyReturn","RecordWarrantyClaim"]),
                    ("20261210003000_MultipleJobPartsMovements", ["JobPartReturns","JobPartMovements","PostJobPartMovement"]),
                    ("20261210004000_WarrantyClaimCancellation", ["CK_JobWarrantyClaims_StatusRange"]),
                    ("20261210005000_TechnicianAccounts", ["FK_Technicians_User"]),
                    ("20261210006000_SpecializedServiceChecks", ["JobServiceChecks","RecordJobServiceCheck","DF_JobCards_RequireServiceChecks"]),
                    ("20261210007000_ServiceBookings", ["ServiceBookings","RecordServiceBooking"]),
                    ("20261210008000_TechnicianHourlyCost", ["CK_Technicians_HourlyCost","CK_TechnicianWorkSessions_HourlyCost"]),
                    ("20261210009000_MaintenancePlans", ["MaintenancePlans","RecordMaintenancePlan"]),
                    ("20261210010000_PartWarrantyCommission", ["CK_Products_WarrantyDays","CK_Technicians_CommissionBasis","PartWarrantyTerms","JobCommissionTerms","CapturePartWarranty","CaptureJobCommission"]),
                    ("20261210011000_PartWarrantyReplacement", ["PartWarrantyClaims","RecordPartWarrantyClaim","ProtectWarrantyStockReversal","ProtectPartWarrantySalesReturn"]),
                    ("20261210012000_CommissionPayments", ["CommissionApprovals","CommissionCandidates","RecordCommissionApproval","ProtectCommissionSalesReturn"]),
                    ("20261210013000_BatteryCoreCustody", ["BatteryCores","RecordBatteryCore","BatteryCoreWarrantyReversal"]),
                    ("20261210014000_FreeWarrantyService", ["FreeWarrantyJobs","ProtectFreeWarrantyEstimate","ProtectFreeWarrantyInvoice","DeliverFreeWarrantyJob"]),
                    ("20261210015000_OptionalJobVehicle", ["CK_JobCards_VehicleFields"]),
                    ("20261210016000_DeliveredPartReturns", ["DeliveredPartReturns","RecordDeliveredPartReturn","ProtectDeliveredPartHandover"]),
                    ("20261210017000_WorkshopExpenseAttribution", ["WorkshopExpenseAttributions","RecordWorkshopExpenseAttribution"]),
                    ("20261210018000_StructuredServiceChecks", ["CK_JobServiceChecks_Structured"]),
                    ("20261210019000_NotificationQueue", ["NotificationChannels","NotificationConsents","NotificationQueue","NotificationEvents","NotificationRecipients","EnqueueNotifications","ClaimNotification","FinishNotification"]),
                    ("20261210020000_MobileChargeClassification", ["MobileServiceChargeTypes","JobMobileChargeTypes","CaptureMobileChargeType"]),
                    ("20261210021000_SupplementalWorkshopJobs", ["JobSupplementLinks","ProtectSupplementSourceDelivery"]),
                    ("20261210022000_JobIntakePlanning", ["JobRequestedServices","DF_ModuleSettings_ComplaintRequired","DF_ModuleSettings_CompletionTimeEnabled"]),
                    ("20261210023000_NotificationDeliveryReceipts", ["CK_NotificationQueue_DeliveryStatus"]),
                    ("20261212010000_RetailBatteryCore", ["RecordRetailBatteryCore"]),
                    ("20261212014000_RolePermissionMatrix", ["PermissionModules","RolePermissionClaims","RolePermissionMatrixMigration","RolePermissions_LegacyMigration"])
                };
                command.CommandText = """
                    SELECT name FROM sys.objects WHERE schema_id=SCHEMA_ID(N'dbo');
                    """;
                var installedObjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                await using (var reader = await command.ExecuteReaderAsync(ct))
                    while (await reader.ReadAsync(ct)) installedObjects.Add(reader.GetString(0));
                foreach (var (migration, objects) in pendingObjects.Where(x => pending.Contains(x.Migration)))
                {
                    var conflict = objects.FirstOrDefault(installedObjects.Contains);
                    if (conflict != null)
                        throw new InvalidOperationException($"Pending {migration} conflicts with existing dbo.{conflict}. Review actual schema; do not edit migration history.");
                }
                if(pending.Contains("20261210010000_PartWarrantyCommission",StringComparer.Ordinal))
                {
                    command.CommandText="SELECT CASE WHEN COL_LENGTH(N'dbo.Products',N'WarrantyDays') IS NOT NULL OR COL_LENGTH(N'dbo.Technicians',N'CommissionBasis') IS NOT NULL THEN 1 ELSE 0 END;";
                    if(Convert.ToInt32(await command.ExecuteScalarAsync(ct))!=0)throw new InvalidOperationException("PartWarrantyCommission pending but new columns exist. Review schema.");
                }
                if(pending.Contains("20261210008000_TechnicianHourlyCost",StringComparer.Ordinal))
                {
                    command.CommandText="SELECT CASE WHEN COL_LENGTH(N'dbo.Technicians',N'HourlyCost') IS NOT NULL OR COL_LENGTH(N'dbo.TechnicianWorkSessions',N'HourlyCost') IS NOT NULL THEN 1 ELSE 0 END;";
                    if(Convert.ToInt32(await command.ExecuteScalarAsync(ct))!=0)throw new InvalidOperationException("TechnicianHourlyCost pending but cost columns exist. Review schema.");
                }
                if(pending.Contains("20261210006000_SpecializedServiceChecks",StringComparer.Ordinal))
                {
                    command.CommandText="SELECT COL_LENGTH(N'dbo.JobCards',N'RequireServiceChecks');";
                    if(await command.ExecuteScalarAsync(ct) is short or int)throw new InvalidOperationException("SpecializedServiceChecks pending but RequireServiceChecks exists. Review schema.");
                }
                if(pending.Contains("20261210005000_TechnicianAccounts",StringComparer.Ordinal))
                {
                    command.CommandText="SELECT COL_LENGTH(N'dbo.Technicians',N'UserId');";
                    if(await command.ExecuteScalarAsync(ct) is short or int)
                        throw new InvalidOperationException("TechnicianAccounts pending but UserId exists. Review schema.");
                }
                if (pending.Contains("20261209235000_WorkshopBilling", StringComparer.Ordinal))
                {
                    command.CommandText="SELECT CASE WHEN COL_LENGTH(N'dbo.SalesInvoices',N'JobCardId') IS NOT NULL OR COL_LENGTH(N'dbo.SalesLines',N'Id') IS NOT NULL OR COL_LENGTH(N'dbo.SalesReturnLines',N'LineId') IS NOT NULL THEN 1 ELSE 0 END;";
                    if(Convert.ToInt32(await command.ExecuteScalarAsync(ct))!=0) throw new InvalidOperationException("WorkshopBilling pending but shared invoice columns exist. Review schema.");
                }
                if (pending.Contains("20261209203000_OpeningSettlements", StringComparer.Ordinal))
                {
                    command.CommandText="SELECT COL_LENGTH(N'dbo.PartyAccountEntries',N'OpeningId');";
                    if(await command.ExecuteScalarAsync(ct) is short or int) throw new InvalidOperationException("OpeningSettlements pending but OpeningId exists. Review schema.");
                }
                if (pending.Contains("20261209183000_OperationalPrintSettings", StringComparer.Ordinal))
                {
                    command.CommandText="SELECT CASE WHEN COL_LENGTH(N'dbo.GeneralPreferences',N'CurrencyLabel') IS NOT NULL OR COL_LENGTH(N'dbo.PosTerminals',N'A4ProfileId') IS NOT NULL OR COL_LENGTH(N'dbo.PrintProfiles',N'DeviceName') IS NOT NULL THEN 1 ELSE 0 END;";
                    if(Convert.ToInt32(await command.ExecuteScalarAsync(ct))!=0) throw new InvalidOperationException("OperationalPrintSettings pending but configuration columns exist. Review schema.");
                }
                if (pending.Contains("20261209153000_InventoryCosting", StringComparer.Ordinal))
                {
                    command.CommandText="SELECT CASE WHEN COL_LENGTH(N'dbo.StockBalances',N'CostValue') IS NOT NULL OR COL_LENGTH(N'dbo.StockMovements',N'CostAmount') IS NOT NULL THEN 1 ELSE 0 END;";
                    if(Convert.ToInt32(await command.ExecuteScalarAsync(ct))!=0) throw new InvalidOperationException("InventoryCosting pending, but cost columns already exist. Review schema.");
                }
                if (pending.Contains("20261209143000_SupplierCreditControl", StringComparer.Ordinal))
                {
                    command.CommandText="SELECT COL_LENGTH(N'dbo.Suppliers',N'CreditDays');";
                    if(await command.ExecuteScalarAsync(ct) is short or int) throw new InvalidOperationException("SupplierCreditControl pending, but credit days already exists. Review schema.");
                }
                if (pending.Contains("20261209113000_QuotationRevisionDiscount", StringComparer.Ordinal))
                {
                    command.CommandText = "SELECT COL_LENGTH(N'dbo.SalesQuotations',N'RevisionOfId');";
                    if(await command.ExecuteScalarAsync(ct) is short or int)
                        throw new InvalidOperationException("QuotationRevisionDiscount pending, but revision column exists. Review actual schema.");
                }
                if (pending.Contains("20261208183000_SalesCustomerRequirements", StringComparer.Ordinal))
                {
                    command.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.GeneralPreferences', N'RequireCustomer') IS NOT NULL OR COL_LENGTH(N'dbo.GeneralPreferences', N'RequireCustomerMobile') IS NOT NULL THEN 1 ELSE 0 END;";
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 0)
                        throw new InvalidOperationException("SalesCustomerRequirements pending, but its columns already exist. Review actual schema.");
                }
                if (pending.Contains("20261208133000_QuotationRemainingFixes", StringComparer.Ordinal))
                {
                    command.CommandText = "SELECT CASE WHEN COL_LENGTH(N'dbo.GeneralPreferences', N'QuotationValidityDays') IS NOT NULL OR COL_LENGTH(N'dbo.SalesQuotations', N'CustomerApproved') IS NOT NULL THEN 1 ELSE 0 END;";
                    if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) != 0)
                        throw new InvalidOperationException("QuotationRemainingFixes is pending, but new columns already exist. Review actual schema.");
                }
                if (pending.Contains("20261208124500_QuotationConversion", StringComparer.Ordinal))
                {
                    command.CommandText = "SELECT COL_LENGTH(N'dbo.SalesQuotations', N'InvoiceId');";
                    if (await command.ExecuteScalarAsync(ct) is short or int)
                        throw new InvalidOperationException("QuotationConversion is pending, but dbo.SalesQuotations.InvoiceId already exists. Review actual schema.");
                }
                if (pending.Contains("20261206130000_PurchaseCorrections", StringComparer.Ordinal))
                {
                    command.CommandText = "SELECT COL_LENGTH(N'dbo.SupplierPayments', N'OriginalId');";
                    if (await command.ExecuteScalarAsync(ct) is short or int)
                        throw new InvalidOperationException("PurchaseCorrections is pending, but dbo.SupplierPayments.OriginalId already exists. Review actual schema.");
                }
                if (pending.Contains("20261206164500_SalesCorrections", StringComparer.Ordinal))
                {
                    command.CommandText = """
                        SELECT TOP (1) name FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.SalesPayments',N'U')
                        AND name IN(N'ReceiptNumber',N'RequestToken',N'Reference',N'OriginalId',N'ReturnId');
                        """;
                    if (await command.ExecuteScalarAsync(ct) is string column)
                        throw new InvalidOperationException("Pending SalesCorrections conflicts with SalesPayments." + column + ". Review actual schema.");
                }
                if (applied.Contains("20261206062409_FeatureSettings", StringComparer.Ordinal))
                {
                    command.CommandText = """
                        SELECT expected.Name FROM (VALUES (N'NegativeStock'),(N'JobCard'),(N'VehicleInspection'),
                        (N'EstimateQuotation'),(N'CustomerApproval'),(N'TechnicianAssignment'),(N'ServiceHistory'),
                        (N'PhotoUpload'),(N'Warranty'),(N'BarcodeScanning'),(N'AutoDeductParts'),(N'CreditSales'),
                        (N'SplitPayment'),(N'Vat')) expected(Name)
                        WHERE NOT EXISTS(SELECT 1 FROM sys.columns c WHERE c.object_id=OBJECT_ID(N'dbo.ModuleSettings',N'U')
                        AND c.name=expected.Name AND c.system_type_id=104 AND c.is_nullable=0 AND c.is_computed=0);
                        """;
                    var missing = new List<string>();
                    await using (var reader = await command.ExecuteReaderAsync(ct))
                        while (await reader.ReadAsync(ct)) missing.Add(reader.GetString(0));
                    if (missing.Count != 0)
                        throw new InvalidOperationException("Existing FeatureSettings columns are incompatible: " + string.Join(", ", missing));
                }
                if (pending.Length == 0)
                {
                    Console.WriteLine($"{databaseName} is already up to date.");
                    return;
                }

                // Protect the existing database before changing it;
                // a freshly created empty database has no business data to back up.
                if (hasTables)
                {
                    command.CommandText = "SELECT CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultBackupPath'));";
                    var directory = (await command.ExecuteScalarAsync(ct)) as string;
                    if (string.IsNullOrWhiteSpace(directory))
                        throw new InvalidOperationException("SQL Server default backup directory is unavailable. Configure a valid server-side backup path before upgrading.");
                    var separator = directory.Contains('\\') ? '\\' : '/';
                    var backup = directory.TrimEnd('\\', '/') + separator +
                        $"{databaseName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.bak";
                    command.CommandTimeout = 1800;
                    var path = command.CreateParameter();
                    path.ParameterName = "@path";
                    path.Value = backup;
                    command.Parameters.Add(path);
                    try
                    {
                        command.CommandText = $"BACKUP DATABASE [{databaseName}] TO DISK=@path WITH COPY_ONLY, CHECKSUM, STOP_ON_ERROR;";
                        await command.ExecuteNonQueryAsync(ct);
                        command.CommandText = "RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM, STOP_ON_ERROR;";
                        await command.ExecuteNonQueryAsync(ct);
                        Console.WriteLine("Verified SQL backup: " + backup);
                    }
                    finally
                    {
                        command.Parameters.Clear();
                        command.CommandTimeout = 40;
                    }
                }
                Console.WriteLine("Applying reviewed migrations: " + string.Join(", ", pending));
                await db.Database.MigrateAsync(ct);
                Console.WriteLine($"{databaseName} upgrade completed.");
            }
            finally
            {
                command.CommandText = "EXEC sys.sp_releaseapplock @Resource=N'GarageERP:DatabaseUpgrade', @LockOwner='Session';";
                await command.ExecuteNonQueryAsync(CancellationToken.None);
            }
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
