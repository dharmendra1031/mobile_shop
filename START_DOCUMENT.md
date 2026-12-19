# Garage & Auto Spare Parts — Start document v1.5

## Current checkpoint

The local SQL Server baseline and database-backed development login have been verified. Use `DATABASE_SETUP.md` for current installation instructions, `DEVELOPMENT_PROGRESS.md` for implementation status, `TEST_REPORT.md` for evidence and `SRS_REQUIREMENT_MATRIX.md` for remaining acceptance. The sections below retain the branch's earlier implementation history.

## Purpose and architecture
One Kuwait automotive ERP, configurable as Garage Only, Spare Parts Only or Combined. Functional reference: Auto Spare Parts & Garage / Workshop Management System SRS v1.0, 04 October 2026 (provided separately). Single ASP.NET Core MVC project, .NET 8 (user-selected), C#, Razor, minimal JavaScript/CSS; SQL Server and EF Core/optimized SQL when needed. No extra architecture layers. Follow AGENTS.md.

**Runtime support:** .NET 8 reached end of support on 10 November 2026. Use it for the requested development compatibility; upgrade to a supported runtime before production deployment.

## Business boundaries
Central module and feature YES/NO settings; block disabled features in UI, endpoints and business rules. Common company/branch, customers, suppliers, users/roles, payments, expenses and reports. Parts: item/OEM/compatibility/barcode, quotation, purchase/GRN/invoice, POS, returns and stock. Garage: vehicle, service, technician, Job Card, inspection, estimate, approval, parts issue, QC, delivery and service history. Independently configurable garage service categories: general, mechanical, electrical, diagnosis, AC, tyre, battery, body/paint, wash/detailing and emergency/mobile. Combined invoices share one billing flow. Support customer/supplier ledgers, barcode labels, A4 and 58/80 mm receipts; printing must not post stock or payments. Prevent duplicate inventory movements at GRN/invoice and Job Card issue/invoice boundaries. Finalize exact posting and reversal rules before implementation.

## Performance and UX
10 ms universal server-side optimization objective, not a guaranteed ceiling. Measure actual latency and distinguish cold/warm server, network and browser time. Future load test: 500k products, 200k customers, 1m invoices, 10m stock movements, 500k Job Cards, 100 concurrent active users. Central Enter navigation, client/server validation, duplicate submit prevention, EN/AR RTL and three-decimal KWD. Keep every line necessary and readable.

## Roadmap
01 MVC foundation; 02 common UI; 03 Enter navigation/validation; 04 database; 05 company/branch; 06 module settings; 07 login/roles; 08 common masters; 09 product/barcode; 10 inventory; 11 purchase; 12 sales/POS/quotation; 13 garage masters; 14 Job Card; 15 garage/inventory integration; 16 customer/supplier accounts; 17 printing; 18 reports/dashboard; 19 additional garage/notifications; 20 load/security/deployment testing.

## Step 1 status
Minimal MVC source prepared; no database, authentication, business API, custom NuGet dependency or business transaction implemented. Home page and production error handling only. Release build, HTTP smoke test and latency baseline are **pending**: the current editing environment has no .NET SDK and cannot reach the SDK download host. No measured performance is claimed.

### Verify locally
```powershell
dotnet --list-sdks
dotnet build -c Release
dotnet run -c Release --no-build --launch-profile http
```
Open http://localhost:5085/. In another PowerShell window, measure local HTTP round trips (not isolated server processing):
```powershell
$url = 'http://localhost:5085/'
1..10 | ForEach-Object { curl.exe -fsS -o NUL $url; if ($LASTEXITCODE) { throw 'Warm-up failed' } }
$times = @(1..100 | ForEach-Object {
    $t = curl.exe -fsS -o NUL -w '%{time_total}' $url
    if ($LASTEXITCODE) { throw 'Request failed' }
    1000 * [double]::Parse($t, [Globalization.CultureInfo]::InvariantCulture)
} | Sort-Object)
"Min: $($times[0]) ms"
"Mean: $(($times | Measure-Object -Average).Average) ms"
"P50: $($times[49]) ms; P95: $($times[94]) ms; Max: $($times[-1]) ms"
```
Record real results, then stop the server with Ctrl+C.

## Pending decisions
Database deployment model, company/branch settings scope, inventory valuation and posting points, full accounting scope, printer integration and production infrastructure. Step 1 build/runtime verification remains pending; the user authorized Step 2 UI implementation. User requested the next implementation batch. Build, UI and performance checks remain pending.

## Step 2 — common UI
Implemented the shared graphite/steel/amber automotive layout, responsive navigation, header, footer, overview and local SVG workshop artwork. The sidebar toggle is client-side only. Planned modules are explicitly non-interactive; real settings, permissions, data and localization remain future steps. CSS uses logical properties for future RTL. No Bootstrap/CDN or extra dependencies are needed for this shell. Static assets use versioned local URLs. No database or controller changes. Release build, actual Razor rendering, responsive browser check and timing still require verification; no results are claimed.

## Initial administration and common masters (Steps 3–8)
Added common form styling, Enter-to-next for ordinary input fields, browser/server validation, double-submit UI guard, SQL Server EF Core/Identity, admin sign-in, single company profile, branches, customers, suppliers, payment types, tax/discount rates, expense categories, units, product categories and brands. Customer and product lookup routes enforce module flags; other transaction flags will be enforced when their modules exist. Module updates have a user/time audit and row-version concurrency checks. Lists use selective projections and 50-row pagination. Records may be deactivated, not deleted. Supplier opening balances must be posted by future accounting logic, not stored as an editable total. Branch isolation, general roles/actions, full Arabic UI, dropdown/barcode Enter behavior, transaction modules are pending (automotive masters are covered in the next section). All source is uncompiled in this environment.

### First-time local SQL Server setup (CMD)
This historical procedure predates the committed migration. Follow `DATABASE_SETUP.md` for an explicit connection to SQL Server and for applying the existing migration.
```cmd
dotnet restore
dotnet build -c Release
dotnet tool install --global dotnet-ef --version 8.0.34
set ASPNETCORE_ENVIRONMENT=Development
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=YOURSERVER;Database=Garage_spare_parts;Trusted_Connection=True;TrustServerCertificate=True"
dotnet ef migrations add InitialMasters
dotnet ef database update
dotnet user-secrets set "Admin:UserName" "admin"
dotnet user-secrets set "Admin:Password" "REPLACE_WITH_YOUR_STRONG_UNIQUE_PASSWORD"
dotnet run --launch-profile http -- --create-admin
dotnet user-secrets remove "Admin:Password"
dotnet run --launch-profile http
```
For PowerShell use $env:ASPNETCORE_ENVIRONMENT = "Development". If dotnet-ef is already installed, update to 8.0.34 instead. Review and commit generated migrations after verification. No automatic migration on application startup. For production use supported runtime and validated TLS; do not use development credentials or TrustServerCertificate=True. Do not declare this batch complete until SQL migration, admin creation, CRUD, access control, browser and timing tests pass.

## Product and garage master batch
Added product master (SKU, barcode, Code128/EAN-13 value validation, OEM, alternate part, category/subcategory, brand, unit, supplier, purchase/sale price, stock limits and compatibility notes); vehicle make/model and customer-linked vehicles; technicians; garage services with price, labour, estimated minutes and warranty days. All ten garage service categories are independently stored and audited; turning Garage off resets its submodule flags. Disabled vehicle, spare-parts and garage modules block their master routes. Service records are filtered by enabled service module. Reference lookup requests return at most 20 rows, with search rather than loading full customer/supplier lists. Existing admin authorization and shared list/form CSS are reused. New tables and relationships require a migration. Vehicle compatibility is free-text initially; structured fitment, barcode rendering/printing, technician commission posting, complete permission/branch isolation, localization and transactions remain pending. Barcode numbers generated internally as EAN-13 use a restricted-circulation prefix and are not claimed to be globally assigned GS1 codes.
If InitialMasters migration already exists, create a new migration (AutomotiveMasters) and review/apply it. If no migration exists yet, InitialMasters can cover the full current model. Never delete existing migrations or production data. Build, SQL migration, CRUD, module gating, barcode and performance tests remain unverified here.

## Administration-first correction — mandatory before transactions
The user clarified that Settings, Users, Roles and Permissions must be finished first. Preserve the existing automotive masters but do not begin inventory, purchase, sales, Job Card or accounting until administration is verified. SRS sections 4, 5, 19, 20, 24 and 25 define role responsibilities, module/action permissions, module gating, branch access and audit controls.
- Protected existing Admin role is the Super Admin. Admin creates staff accounts, assigns one custom role and one or more active branches; can deactivate staff or reset passwords. No hardcoded password. Staff cannot change roles or user accounts. Suggested standard role names are displayed; no permissions are assigned automatically.
- Role permissions use built-in Identity role claims. Current implemented masters have View/Add/Edit; Company and module configuration have Settings. Add/Edit require View. Future Delete, Approve, Post/Finalize, Print and Export are reserved until their actual workflows exist.
- Central request-scoped permission filter denies unregistered controllers/actions by default; verifies current DB role membership, active user, module enablement and action rights. Current implemented master menus, actions and reference lookup endpoints respect permission checks. Branch assignments are stored; use AccessControl.CanUseBranchAsync on every future branch-specific operation. Existing masters are company-wide, not branch-scoped, and grants explicitly authorize access to those shared masters. Branch selection and branch-specific transaction/report enforcement are not implemented.
- Role and user changes are logged without password values. Admin role/account cannot be changed from the user/role pages. Role changes take effect on subsequent requests. No transaction features added in this batch.
- Remaining before inventory: verify release compilation/migrations; test role matrix, disabled accounts, direct GET/POST/API access, branch assignment, module hiding, CSRF and concurrent updates. Then finish remaining general settings (language/date and currency conventions, invoice numbering and printer profiles; confirm business rules), change-password UX and security review. Do not claim full role/branch or performance acceptance until tested.
- If previous migrations exist, add a new AdministrationAccess migration; otherwise generate one InitialMasters migration for the current schema. Do not delete or replace applied migrations. Local build and SQL tests remain pending.
