# Database design

The verified release baseline contains 29 user tables and one application procedure. The six migrations install integer Identity keys and the `StockVouchers`, `StockBalances`, `StockMovements`, and `dbo.PostStockVoucher` quantity-ledger design. Historical `StockQuantityLedger` used a different balance and movement schema and is not part of this branch's migration chain.

The SQL Server schema is managed by the EF Core migrations in `Migrations/`. The generated `Database/02_CreateSchema.sql` is the column-level dictionary for types, nullability, defaults, keys and indexes. The baseline models company-wide masters, branch assignments and security. No transaction schema has been applied.

| Tables | Purpose and principal keys |
| --- | --- |
| `Companies`, `ModuleSettings` | Single-record company and global configuration, keyed by application-assigned integer ID, with rowversion. |
| `Branches` | Active company branches with integer ID, unique code and rowversion. |
| `Customers`, `Suppliers` | Company-wide parties with unique codes and indexed mobile numbers. Supplier credit limit uses decimal(18,3). |
| `Lookups` | Shared master dictionary, unique by kind and code. The self-reference supports related subcategories and vehicle models. |
| `Products` | Company-wide SKU/barcode uniqueness, indexed OEM/name and lookups for classification, unit and supplier. Prices use decimal(18,3). |
| `Vehicles` | Unique registration and optional unique VIN, linked to customer and vehicle make/model. |
| `Technicians`, `GarageServices` | Company-wide workshop masters keyed by unique code. Services are grouped by configurable category. |
| `Users`, `Roles`, `UserRoles`, `UserClaims`, `RolePermissions`, `UserLogins`, `UserTokens` | Identity accounts, roles, assignments, permission claims and authentication data. Identity manages account and role keys. |
| `UserBranches` | Many-to-many active branch access, unique by user and branch. |
| `AccessLog`, `SettingsLog` | Append-oriented administration history with bigint ID and UTC timestamps. Actor IDs are retained as history values. |
| `__EFMigrationsHistory` | Applied migration identifiers and EF versions. |

```mermaid
erDiagram
    Users ||--o{ UserRoles : assigned
    Roles ||--o{ UserRoles : grants
    Roles ||--o{ RolePermissions : permissions
    Users ||--o{ UserBranches : assigned
    Branches ||--o{ UserBranches : authorizes
    Lookups o|--o{ Lookups : parent
    Lookups o|--o{ Products : classifies
    Suppliers o|--o{ Products : supplies
    Customers o|--o{ Vehicles : owns
    Lookups ||--o{ Vehicles : classifies
```

## Transaction model boundaries

Branch IDs belong on branch-specific documents, balances and ledgers. Scope document uniqueness by branch and document type. Use bigint IDs for high-volume records, UTC instants for audit fields and decimal(18,3) for KWD totals. Use check constraints for nonnegative quantities and amounts where applicable, foreign keys for source documents, and transaction-scoped uniqueness for posting and reversal references. Preserve immutable posted stock and account entries and use correcting entries for reversal.

## Review schema (not yet accepted)
Users.UserId and Roles.RoleId are INT IDENTITY; related keys are INT. The fourth migration preserves legacy audit references in dedicated textual columns. LoginLog records login outcomes. The fifth migration adds nullable Companies.LogoPng (varbinary(max), application upload limited to 256 KiB and 1024×1024). GeneralPreferences, DocumentSeries, PosTerminals and PrintProfiles are branch-scoped. Physical master key names other than the security tables are still subject to final naming review.

Source-only continuation: two additional migrations add 13 feature flags to ModuleSettings and SQL-managed PurchaseDocuments/PurchaseLines (INT PK/FK), unique branch/kind number, request token, quote conversion reference, rowversion and SavePurchaseDocument. Expected fresh schema: 31 tables including migration history, eight migrations, two application procedures. Actual current named SQL database not inspected or modified by this session.

GRN candidate: two additive SQL-managed tables (PurchaseReceipts, PurchaseReceiptLines), receipt links to immutable approved PO line and optional unique stock voucher. PostPurchaseReceipt owns one serializable transaction, uses PostStockVoucherCore without nested commit; existing manual wrapper retained. Expected 33 tables including history, 9 migrations, 4 application procedures. No named database modified by this session.
Purchase billing source candidate: PurchaseInvoices (one per GRN), PurchaseInvoiceLines (approved net/tax amounts by source order line), SupplierPayments (positive allocated invoice payment). No balance table or duplicate product/quantity/rate fields. PurchaseInvoiceAmounts inline function shares preview and posting calculation. Expected fresh schema: 36 tables including migration history, ten migrations, six application procedures, one inline TVF. Actual local named DB not modified or inspected.
Purchase correction source candidate: one PurchaseReturns header (all quantities/amounts derived from original invoice and receipt) and SupplierPayments.OriginalId nullable self-reference for one reversal. No duplicate line or balance columns. Expected fresh database 37 tables including history, 11 migrations, 7 application procedures, 1 inline TVF. Existing SQL objects changed by new migration, not by rewriting deployed history.
Expense candidate: Expenses (INT key, branch/category/payment/user FKs, amount, date, note, request token, original reversal reference) and PostExpense. Existing lookup and document series reused. Expected 38 tables including history, 12 migrations, 8 application procedures and 1 inline TVF. No extra category, payment master, balance or reversal table. Actual named DB not inspected or modified.
Master-prompt stabilization and barcode label implementation add zero tables, columns, indexes, or migrations. The existing 38-table expected schema after the 12 known migrations is unchanged; the sole named DB was last reported at 29 tables / seven applied migrations, actual upgrade not verified. The barcode label request uses Products, GeneralPreferences, PrintProfiles and AccessLog, not a separate print-history table.


## Counter sales source candidate
Keep the sole Garage_spare_parts database and the previously verified 12 migrations unchanged. Two pending SQL-managed migrations add SalesInvoices (header; customer and terminal, branch, source stock and immutable document identity), SalesLines (product/unit/price/tax snapshots and amounts for a posted line), SalesPayments (actual tender amounts), and SalesReturns (one full return per invoice; uses original lines, no duplicate return detail). Five nullable receipt/refund/correction fields on SalesPayments preserve actual receipt numbers, request token, reference and source links. Three new procedures: PostSalesInvoice, PostCustomerReceipt, PostSalesReturn. Shared PostStockVoucherCore extended for source-validated sale/return links; no new stock ledger. Current expected post-upgrade counts 14 migrations, 42 tables, 11 procedures, 1 function. Actual named DB remains last verified at 12/38/8/1; this session did not apply schema. All new business IDs INT, money and quantities DECIMAL(18,3).

### Job inspection (migration 22)
JobInspections: composite numeric (JobCardId, Item) PK, thirteen fixed SRS inspection categories, numeric result and optional notes; save all in one transaction with job rowversion, current branch and access checks. JobPhotos: numeric identity, JobCardId FK, Stage 1/2, bounded PNG content, UserId and CreatedUtc; index (JobCardId, Stage, Id). No file paths or duplicate master rows. SaveJobInspection uses validated JSON input to atomically replace checklist and preserve job findings/audit. Existing JobCards and JobEstimateLines remain SQL-managed tables; EF migration history records their DDL. Photo download is branch scoped and feature controlled. Existing database rows preserved.

Phase 02 supplier statement reuses PurchaseInvoices, PurchaseInvoiceLines, SupplierPayments, PurchaseReturns and Suppliers through the existing ledger union; no new tables, columns, migrations or stored procedures.

Supplier balance and stock purchase reports reuse existing supplier ledger union and PurchaseReceipts/PurchaseReceiptLines/PurchaseDocuments/PurchaseLines/PurchaseReturns/PurchaseInvoices/Products; no schema change.

Master schema review: CompanyProfile, Branch, Customer and Supplier each contain one nullable Address field (250 chars) for their own entity. Supplier.Name and ContactPerson represent distinct business/individual names (SRS 31.3); Phone/Mobile and WhatsApp can differ. MasterRow.Detail is a UI projection, not a physical database column. Numeric keys, Code, RowVersion, active flags and historical document snapshots serve distinct identity/concurrency/audit functions. No destructive schema change. Live all-table column usage review remains pending; no claim that every SQL-managed field is necessary without evidence.

20261208183000_SalesCustomerRequirements adds only two bit columns to GeneralPreferences (RequireCustomer, RequireCustomerMobile), both default 0. Rebinds PostSalesInvoice after ADD to enforce branch settings in its existing transaction. No new tables, no history deletion or modification of applied migration files.

20261208190000_PartialSalesReturns: SalesReturnLines (ReturnId,InvoiceId,ProductId,Quantity,Discount,NetAmount,TaxAmount) uses composite source and return FKs, primary key ReturnId/ProductId, invoice/product covering index. Historical full return lines backfilled atomically. Replaces one-return-per-invoice unique index with nonunique invoice/id index; all token/number/stock uniqueness preserved. SQL scalar SalesReturnAllocation and three updated posting procedures; no old migration edits. Expected migration count 27, not live verified.

## 9 December 2026 — read-only documents and reports

No migration, new physical table, column, stored procedure or applied-history change in 465d9a4, 9c85e90, e54210e or 1a004f4. The current source chain remains 28 migrations (including prior partial sales returns and job parts issue). Actual deployment migration state is not established by CI.

Purchase PDFs and quote comparison reuse saved PurchaseDocuments/PurchaseLines, PurchaseReceipts/PurchaseReceiptLines, PurchaseInvoices/PurchaseInvoiceLines and PurchaseReturns. Supplier payment and expense PDF uses persisted ledger/expense entries. Document requests use AccessLog. Movement ranking reads SalesInvoices/SalesLines and SalesReturns/SalesReturnLines, grouped by product and historical unit code; no quantity or value posting. Cashier collection uses SalesPayments.UserId and PaymentCode, current branch from linked SalesInvoices, with Users.UserId for the display name. ReturnId and OriginalId distinguish refunds/corrections from receipts. No new posting path.

Future costing, partial purchase returns, settlement and opening/advance allocations require an explicit transactional design, forward-only migrations where necessary and reconciliation; do not infer financial value from current master purchase prices. Existing database and transactions preserved.


## Phase 2 — quality and job history checkpoint

Migration 41 (`20261209233000_JobQualityChecks`) records immutable four-item quality checks, inspector, notes and timestamp. Failed check returns job to Under service; only a saved pass permits Ready for delivery. Existing status-9 jobs require a structured recheck; no historical pass is fabricated. Existing status-10/11 records are not changed. Permission: JobCards.View + Approve for recording, Reports.Print for bilingual PDF. Job Details shows latest 50 checks and 100 audit events, branch scoped. Duplicate approved product lines are aggregated for availability and stock issue. No new financial posting or stock issue type. Live SQL/browser and renderer verification pending. Billing/delivery, partial issue/reversal, specialized service flows, technician time/commission, packages, warranty and remaining reports/notifications remain development gaps; not Part 3 acceptance.


## Phase 2 — specialized service records

Migration 42 (`20261209234000_WorkshopServiceRecords`) adds mobile request locations/contact/team, dispatch and arrival event timestamps and job-linked service start/completion timestamps; approved mobile work cannot start before recorded arrival. Shared estimate service lines are the source of travel/labour/parts prices; no additional stock or financial posting. Diagnostic records capture before/after stage, ECU/ABS/airbag/transmission/sensor/system, DTC, findings, live-data notes, externally cleared code records, reset/programming notes and actor/time. Both panels and PDF actions are permission/branch/module controlled. Existing historical mobile jobs already in service have no invented dispatch times. GPS/OBD hardware integration is not implemented. Dedicated dispatch overview/report and emergency invoice/combined billing still pending. Local SQL/browser and new renderer acceptance pending.


### Workshop billing and vehicle release — migration 43
- Shared SalesInvoices/SalesLines/SalesPayments/SalesReturnLines: nullable job and service references, numeric original-line identity, historical retail return backfill, unique job invoice, and a constraint forbidding a second stock posting on a workshop invoice. No existing invoice, payment, stock movement or return amount is deleted or rewritten; only return-line reference backfill is performed.
- Billing uses the locked completed job's saved estimate at status 10 after quality pass. Approved part quantities must match the linked issue voucher; service and labour amounts use approved snapshots. Shared posting handles VAT, discount, payment, credit, split and one existing advance allocation at posting; other allocations use the existing account workflow. No fabricated product rows or separate ledger.
- Sales/account/cash-book permissions enabled for Garage-only; retail posting, quotations, inventory and parts delivery remain gated by SpareParts. Shared authorized historical financial records remain visible. Workshop posting requires JobCards.View plus Sales.View/Add/Post; workshop return additionally requires JobCards.View; delivery requires JobCards.View/Approve plus Sales.View/Post. Branch isolation and transaction locks retained.
- Vehicle delivery uses SalesDeliveries and moves job status 10 → 11 atomically after payment or enabled credit and passed quality check. Delivered jobs cannot be reopened through ordinary delivery reversal. Delivery PDF is bilingual.
- Workshop refunds are **financial corrections only**; physically installed or returned job parts are not automatically credited to stock. Separate job parts return/reversal is still a development gap. The existing one-issue workflow is unchanged. Workshop line values include approved labour; actual cost and profit reporting still require dedicated verification and development.
- New SQL changes must be tested on the user's existing database after a verified backup. CI build/model contracts are not live SQL posting tests.


### Phase 2 — technician work time (migration 44)
Added supervisor-authorized actual work start/pause/resume sessions for the assigned active technician. One concurrent open session per technician and job enforced by filtered unique indexes, rowversion and job locks; leaving Under Service automatically closes active sessions in the same job transaction. No backdated hours or estimated cost fabricated. Job details shows closed hours, current master estimated hours (not a historical estimate snapshot), last 100 sessions and operator names; automatic closures have an explicit reason and no invented operator. Requires JobCards.View/Approve and TechnicianAssignment. Technician account-to-master binding, self-service restrictions, commission posting, performance reports and remaining SRS gaps are still open. Migration is additive, existing data retained; SQL execution and new CI pending.


### Phase 2 — service package master and estimate integration (migration 45)
Added searchable reusable package master (global like service master) with English/Arabic names, active/deactivate, optional fixed pre-tax price, multiple active service/labour lines and optional inventory parts; master rates calculated at application. Fixed price up to current list total is allocated as cumulative integer-fils discount across lines before optional VAT. No stock/payment/ledger changes on application; ordinary saved estimate and approval/issue/billing engine continues. Reject overlapping estimate lines, disabled items, stale versions and over-list fixed price. No preset demo prices or packages inserted. Existing GarageServices master permissions and JobCards.Edit control the actions; branch-scoped job update and audit. No live migration or SQL verification; new CI pending.


### Phase 2 — workshop warranty records (migration 46)
New service-only warranty terms capture the service master days on actual workshop invoice posting when Warranty is ON; coverage starts at the recorded vehicle handover and expires after the saved days. No historical coverage invented. Branch-scoped warranty register, filters, job link and bilingual PDF; supervisor approval/rejection and linked same-customer/vehicle/service repeat job, closure after delivery, unique non-rejected claim and repeat-job constraints. Returned lines are ineligible; non-rejected claims block a financial return on the covered line, even after the flag is disabled, to avoid a second correction. A claim does not post a free invoice, refund or stock replacement: those policies and parts-specific warranty, cancellation of approved claims, service reminders and full specialized workflows remain open. Existing master days are captured at invoice time, not estimate approval. No live SQL/CI acceptance at authoring.


### Phase 2 — multiple linked job parts issues and returns (migration 47)
Preserves existing issue rows, allows multiple vouchers per job and records unused/correction returns against an original issue. Quantity limits, existing stock permissions and transaction locks, original-unit and cumulative original-cost return allocation (unknown remains unknown), manual voucher reversal protection. Job details supports partial issue and original voucher/product return, stock history and existing print. Unused return requires approval/evidence and reduces approved estimate quantity using original rate, proportional remaining discount and recalculated tax; audit retains old/new amounts. Issue correction preserves required quantity. Completion posts remaining quantities only if AutoDeductParts enabled; invoice matches net issued quantities and never reposts stock; cancellation after start requires all net issued stock returned first. Returns restricted to unbilled jobs in service/waiting; no automatic post-delivery physical replacement. No old migration rewritten. Updated read-only reconciliation. New CI and live SQL concurrency/stock/cost reconciliation must pass before database acceptance; explicit policies/approval still required for further amendments or post-delivery corrections.
