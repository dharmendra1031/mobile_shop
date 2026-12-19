#requires -Version 5.1
<#
Run in Windows PowerShell 5.1 against the approved SQL Server.
Without -Apply: read-only preflight. Add -Apply only after reviewing the target.
The normal app/site must remain stopped until this first-install step succeeds.
Requires a published Garage_spare_parts.dll, the .NET runtime, and a SQL login
that can see all databases and create the new database.
No credentials are written to disk. No existing database is migrated or dropped.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$SqlServer,
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$ExpectedInstance,
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$PublishFolder,
    [pscredential]$SqlCredential,
    [switch]$Apply
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$db = 'DBGSP_AnwaarBabjee' # Required by the development build reviewed for this script.
$folder = (Resolve-Path -LiteralPath $PublishFolder).ProviderPath
$dll = Join-Path $folder 'Garage_spare_parts.dll'
if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw "Published DLL not found: $dll" }
$dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop).Source
Add-Type -AssemblyName System.Data

$cs = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$cs.DataSource = $SqlServer
$cs.InitialCatalog = 'master'
$cs.ConnectTimeout = 15
$cs.Pooling = $false
$cs.Encrypt = $true
$cs.TrustServerCertificate = $false
if ($null -eq $SqlCredential) {
    $cs.IntegratedSecurity = $true
} else {
    $cs.UserID = $SqlCredential.UserName
    $cs.Password = $SqlCredential.GetNetworkCredential().Password
}
$master = New-Object System.Data.SqlClient.SqlConnection
$master.ConnectionString = $cs.ConnectionString
$command = $null
$created = $false
$envName = 'ConnectionStrings__DefaultConnection'
$original = [Environment]::GetEnvironmentVariable($envName, 'Process')
try {
    $master.Open()
    $command = $master.CreateCommand()
    $command.CommandTimeout = 65
    $command.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName'));"
    $actual = [string]$command.ExecuteScalar()
    if (-not [string]::Equals($actual, $ExpectedInstance, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Wrong SQL instance. Expected '$ExpectedInstance', connected to '$actual'. Nothing changed."
    }
    if ($Apply) {
        # Same lock the app uses for database creation. Released when this session closes.
        $command.CommandText = @'
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource=N'GarageERP:CreateDatabase',
    @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=50000;
SELECT @result;
'@
        if ([int]$command.ExecuteScalar() -lt 0) { throw 'Could not lock database creation. Nothing changed.' }
    }

    $command.CommandText = @'
SELECT CASE
    WHEN DB_ID(N'DBGSP_AnwaarBabjee') IS NOT NULL THEN 1
    WHEN HAS_PERMS_BY_NAME(NULL,NULL,'VIEW ANY DATABASE')=1 THEN 0
    ELSE -1
END;
'@
    $state = [int]$command.ExecuteScalar()
    if ($state -eq 1) { throw "Database '$db' already exists. Nothing changed." }
    if ($state -ne 0) { throw 'Cannot verify database absence with this SQL login. Nothing changed.' }
    Write-Host "Verified SQL instance: $actual | Fresh database: $db"
    if (-not $Apply) {
        Write-Host 'Dry run only. No database created. Use -Apply to create it.'
        return
    }

    # CREATE fails if the name appears meanwhile. Never run the app upgrade in that case.
    $command.CommandText = 'CREATE DATABASE [DBGSP_AnwaarBabjee];'
    [void]$command.ExecuteNonQuery()
    $created = $true
    $cs.InitialCatalog = $db
    [Environment]::SetEnvironmentVariable($envName, $cs.ConnectionString, 'Process')
    Push-Location -LiteralPath $folder
    try {
        & $dotnet $dll --upgrade-database --environment Production
        if ($LASTEXITCODE -ne 0) { throw "App migration exited with code $LASTEXITCODE." }
    } finally { Pop-Location }

    $verify = New-Object System.Data.SqlClient.SqlConnection
    $verify.ConnectionString = $cs.ConnectionString
    try {
        $verify.Open()
        $check = $verify.CreateCommand()
        try {
            $check.CommandText = @'
SELECT (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory) AS MigrationCount,
       (SELECT COUNT_BIG(*) FROM dbo.SalesInvoices) AS SalesInvoices,
       (SELECT COUNT_BIG(*) FROM dbo.StockBalances) AS StockBalances;
'@
            $reader = $check.ExecuteReader()
            try {
                if (-not $reader.Read() -or $reader.GetInt32(0) -lt 1 -or
                    $reader.GetInt64(1) -ne 0 -or $reader.GetInt64(2) -ne 0) {
                    throw 'Fresh schema or empty bills/stock verification failed.'
                }
                Write-Host "Fresh database ready. Migrations: $($reader.GetInt32(0)); sales bills: 0; stock balances: 0."
                Write-Host 'Configure the app separately, create the first admin separately, then start the site.'
            } finally { $reader.Dispose() }
        } finally { $check.Dispose() }
    } finally { $verify.Dispose() }
} catch {
    if ($created) {
        Write-Warning "The new database '$db' was created but setup did not complete. Do not drop it or start billing; review the migration error first."
    }
    throw
} finally {
    [Environment]::SetEnvironmentVariable($envName, $original, 'Process')
    if ($null -ne $command) { $command.Dispose() }
    $master.Dispose()
}
