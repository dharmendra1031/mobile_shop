# Explicit development deployment. Stop Visual Studio debugging and other writers first.
# No Git reset, database deletion, new test database, or automatic seed.
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    dotnet build Garage_spare_parts.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed. Database unchanged.' }

    dotnet run --project Garage_spare_parts.csproj -c Release --no-build -- --upgrade-database
    if ($LASTEXITCODE -ne 0) { throw 'Database upgrade failed. Application not started. Review the error above.' }

    dotnet run --project Garage_spare_parts.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Application stopped with an error.' }
}
finally {
    Pop-Location
}
