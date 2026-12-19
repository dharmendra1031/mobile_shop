# Verification report

## Inventory reporting and voucher preview

Release build passed. The isolated startup and SQL stock suite passed again. Actual Chrome validated running balance 12.000, invalid date range HTTP 400, unassigned/nonexistent branch HTTP 403, filter and print preview rendering, and print CSS. SQL showed ten vouchers, twelve movements and one print-request audit, with zero reconciliation mismatches. No schema or business records were changed in the original development database.

## 6 December 2026 — actual fresh installation

- Release build passed, 0 warnings and 0 errors. Two isolated automatic installs passed numeric metadata, user sign-in, RTL/LTR and restart seed comparison. The legacy-history guard was exercised against a restored test copy.
- Idempotent deployment SQL completed twice on a fresh isolated database. SQL Server reported 29 tables, one procedure, six migrations and zero untrusted or disabled foreign keys.
- Isolated SQL verified stock in/out, opening, adjustments, damage, transfers, reversals, duplicate and module rejection, and the negative-stock flag. Two concurrent withdrawals against the same balance produced one commit and one rejection; reconciliation returned zero mismatches.
- The pre-reset backup was checksum-verified and restored. The authorized named database was recreated through normal startup and real user 2830 reached the dashboard. No QA business records were inserted in the fresh named database.

## Administration phase 2

29 assertions passed on the isolated SQL Server database. Verified SQL round trips for barcode dimensions, default language, invoice numbering, terminal create/edit/deactivate and Thermal80 copy settings. Negative tests covered duplicate terminal keys, stale rowversions, decreasing next numbers, invalid printer copies, unsupported culture and a direct cross-branch terminal update. Arabic login text and RTL, English LTR, and second-branch settings isolation passed. Printer hardware and browser keyboard interaction were not exercised.

Against the local SQL Server and the .NET 8 Release build:

| Check | Result |
| --- | --- |
| Baseline and revised Release build | Passed, zero warnings and errors |
| Initial SQL migration and metadata verification | Passed, migration recorded |
| Development initializer run twice | Passed, no duplicate user or assignments |
| Login view and branch dropdown | HTTP 200, development branch present |
| Anonymous Products request | HTTP 302 to login |
| Login without anti-forgery token | HTTP 400 |
| Invalid password and nonexistent branch | Login redisplayed, HTTP 200 |
| Valid username, password and branch | HTTP 302 to workspace |
| Products with authenticated branch session | HTTP 200, branch shown in header |

HTTP checks used a local client and real Identity cookies.

## Administration phase 1

25 assertions passed on isolated SQL Server. Covered anonymous root and direct dashboard redirects, accepted and rejected login, MVC role and staff creation, authorized and unauthorized reads, live permission revocation, password validation and rotation, session invalidation, staff deactivation and administrator-only audit access. SQL contained exactly one password-change audit for the tested user; credential values were absent from the audit view. Browser interaction, full CRUD and transaction tests remain.

## Numeric IDs / branding review — not a runtime test report

Read-only inspection of the GitHub review source found a malformed nested Razor expression in the previous dashboard; corrected by the new shared business-summary view. Reviewed startup configuration, numeric Identity source, migration definitions, resource files, company permission and logo route. No new .NET compilation or SQL/browser test was executed; earlier passed test counts above belong to the old baseline only.

Local acceptance: run Database/Test-FreshSetup.ps1 on the Windows development machine with the actual SQL Server instance. Supply the existing development password privately. The script is a test candidate, not an executed result. Perform remaining CRUD, denied URL/POST, permission revocation, logo upload/invalid-image, all three module modes, English/Arabic browser layout and load tests before merging. Do not reset the old database until an isolated fresh-install test and verified backup/restore succeed.

## Approved login and Select2 candidate

Source updated to the approved navy/orange automotive login without country text or flags. The selected company and product name remain dynamic; the password eye remains inside the field. Local pinned Select2 4.0.13 and jQuery 3.7.1 are included with upstream licenses. Branch and single-select controls have search within the opened dropdown; reference fields retain the existing authorized, bounded server queries. Dependent parent changes clear the selected child and cancel outstanding requests. No schema or authentication changes. Workshop photo is an optional separately supplied WebP at wwwroot/images/automotive-login-hero.webp; without it the existing SVG displays. Release/browser acceptance of this revision is pending. Test English/Arabic, keyboard focus, empty/invalid selection, existing selected labels, and parent-child changes before merging.

## Dropdown keyboard refinement

Added actual user-selection focus advancement on forms marked data-enter-next, while preserving programmatic changes and dependent resets. Source comparison of the accessible Misk Laundry main and FramePhotoStudio original branch login/layout and selected master/report views did not establish a Select2 implementation. Elite ERP repository returned 404 for the connected account. No exact legacy code match is claimed. Local browser testing remains required.

## Inventory candidate
Source changes on review branch. References checked against existing Branch/Product/Lookup/Identity/DocumentSeries schema; JavaScript syntax parsed. Authoring environment has no .NET SDK or SQL Server CLI. Release build, actual SQL migration, stock acceptance, concurrency, cross-branch permissions, MVC forms and browser tests not executed. See Database/10_StockFoundation.md and optional -TestInventory switch. No database modified from this chat. No performance claim.

FeatureSettings candidate: source reviewed for 13 matched model, migration, audit and checkbox fields. Build, fresh/upgrade migration, setting persistence and bilingual browser acceptance pending. No existing database modified.

Purchase quote/PO candidate: inspected migration SQL, numeric references, permission routing, global anti-forgery and dependency registration; JavaScript parsed. New isolated acceptance script added but not run. Local .NET SDK, SQL Server and Windows workspace are unavailable to this authoring session. Do not represent the previous Codex tests as tests of the new commit. Release, fresh and restored-upgrade migrations, SQL cases and actual browser acceptance remain pending.

User-supplied Windows output at commit 35cd6b3: Release build succeeded 1.7s; isolated DB Garage_spare_parts_Acceptance_20261206_122628_20c681c9 created with 31 tables and 8 migrations, login/RTL/LTR/restart passed. Purchase SQL explicitly passed calculation, editing, approval, conversion, duplicate/stale/branch/module/VAT rejection and no stock posting. Inventory script did not throw, but formatted final result was blank; verify counts/reconciliation separately. Earlier SqlException not identified from truncated log. These results do not apply to the new GRN migration.

GRN candidate added SQL acceptance (Database/15_ReceiptAcceptance.sql). Tests cover partial/full receipt, atomic failure rollback, duplicate token and over-receipt, rejection of manual linked reversal, inventory-off receipt, and reconciliation. Run -TestInventory -TestPurchase -TestReceipt on a new isolated database. No .NET/SQL runtime available in this authoring session; no new pass claimed.
Before first GRN runtime acceptance, corrected receipt remaining-quantity arithmetic to cast the bounded SUM before subtraction; test uses 0.751 + 1.249 and rejects 1.250 remaining. The ninth migration is an unaccepted candidate, not a previously verified deployment. Verify its final revision on fresh and backed-up upgrade databases.

Purchase billing candidate: source wiring, permission gates, numeric keys, unique receipt/reference/token, parameterized posting and allocation inspected. Added Database/17_PurchaseBillingAcceptance.sql checks reverse invoice order, three-decimal allocation 3.549+5.901=9.450, mismatched totals, duplicate receipt/reference, accounting-disabled payment, partial/final payment, duplicate and overpayment rejection, 5.901 outstanding and no stock repost. Not executed in this environment; GRN acceptance, Release build, fresh/upgrade SQL, non-admin authorization and actual browser tests still pending.
Purchase corrections candidate: Database/19_PurchaseCorrectionsAcceptance.sql exercises paid return rejection, linked payment reversals and duplicate rejection, disabled inventory, forced stock-number failure rollback, full stock return, duplicate return, rejection of payment after return, original inventory-off return, net zero payment and source reconciliation. Shared PurchasePosting execution code refactored with matching parameter names, types and sizes. Authored tests not executed. Run -TestInventory -TestPurchase -TestReceipt -TestBilling -TestReturn in isolated local DB; do not infer pass from older 8-migration test.
Expense candidate: Database/21_ExpenseAcceptance.sql added for isolated module/branch/master validation, duplicate request, numbering rollback, garage-only and spare-parts-only use, linked reversal, duplicate reversal and zero net expense/no stock change. Run -TestExpense, optionally alongside existing suites. No new runtime build, SQL, browser or performance measurement in this session.
User-reported acceptance at 97550d9: Release build passed (1.8s); fresh application startup failed applying 20261206130000_PurchaseCorrections, SQL error 207 on OriginalId, because the filtered index was compiled in the same batch as ALTER TABLE ADD. Corrected only the execution boundary by deferring index compilation with EXEC(N'...') in the pending migration and matching deployment SQL. Migration ID, schema, index and business rules unchanged. No database drop or migration history edit. Added read-only unique filtered index check. Rerun isolated acceptance; fix not yet executed on SQL Server by this session.

User-reported acceptance at 2bda44f: receipt SQL assertions and zero stock mismatches; invoice allocation and matching, duplicate prevention, partial/final payments and 5.901 outstanding; full return, actual payment correction, atomic rollback, stock reversal, no later payment, zero payable; expense reversal and zero net expense all PASS. Isolated database Garage_spare_parts_Acceptance_20261206_134103_9b989b1b was retained by the old script. Browser/CRUD/security/performance acceptance still outstanding. User has reiterated single-database requirement: automatic new acceptance DB creation now blocked by default; do not rerun legacy write-test script without explicit authorization. No DB deletions performed.

Single-database compatibility: user reported "Existing database migration history is incompatible" on existing Garage_spare_parts, after isolated suites had passed. Actual applied migration IDs/schema have not been provided. Startup guard kept, now reports exact applied/unknown/missing prefix IDs. Added read-only migration comparison script generated from the 12 actual migration files; development AutoCreate switched off. No DB writes or history repair attempted. Runtime acceptance pending.

Read-only dashboard/report source change: test on existing Garage_spare_parts after compatible migration review. Verify Reports OFF blocks /Reports and hides KPI cards/links; non-admin requires Reports.View and underlying module View; branch isolation, original and reversal posting dates, paged supplier/category amounts, zero-record behavior, English/Arabic and 320px/tablet/desktop focus. No extra test databases or QA records. Source reviewed; local build, SQL execution, browser/security and timing not available in this session.
Static report precision review: cast intermediate aggregate operands to DECIMAL(28,3) before subtraction to prevent SQL Server reducing DECIMAL(38,3) subtraction to scale 2. Retain three-decimal KWD precision. Runtime checks pending.
User-provided sole-DB history shows six matching migrations plus 20261206062409_FeatureSettings; corrected source migration identity from 20261206120000_FeatureSettings to the recorded ID and added required feature-column shape preflight (14 non-null BIT fields). Historical local migration source could not be retrieved; compatibility checked from actual DB on startup, not assumed. Static expected-prefix verification: 7 applied / 12 known, 5 pending. No history rows edited, no database created or dropped, no feature values overwritten. Build and SQL upgrade of existing Garage_spare_parts remain unexecuted here. Earlier isolated SQL suite PASS applies to prior source, not this upgrade.


Master prompt stabilization: moved the existing safe Windows-auth default connection to appsettings.json, removed four automatic startup switches and automatic seed path, added explicit --upgrade-database for the existing DB, preserved applied history, feature/stock collision checks and an upgrade lock, retired all automatic timestamped acceptance creation. No migration, table, column or procedure changed. Source inspection only: local SQL Server, Windows checkout and dotnet SDK unavailable; actual upgrade/build/browser tests NOT TESTED here. Last known 7 applied IDs / 29 tables, 5 pending; current local state unverified.

Barcode label source implementation: existing Product, GeneralPreferences, PrintProfiles and AccessLog reused; no schema changes or dependencies. Actual encoder unit checks executed in JavaScript: EAN13 standard sample PASS; Code128 B checksum and stop PASS; Code128 C checksum and stop PASS; 12 character code fits 50 mm with 1 mm margin PASS; Invalid values rejected PASS. Source-only MVC integration and print preview; physical scanner, printer, browser, local build and audit persistence NOT TESTED. Print preparation audit does not claim physical print success. Long legacy barcodes may require wider labels; existing numbers preserved. New generated Code128 values are 12 hexadecimal characters; database uniqueness remains enforced.
Final source audit: obsolete automatic creation/reset instructions replaced in AGENTS.md. Read-only schema acceptance now targets Garage_spare_parts, checks an authorized active administrator without a fixed username and reports project database count. Operations & printing settings link added under Settings permission. No new schema. Actual named DB upgrade, build, browser and physical printing remain NOT TESTED here.

## 6 December 2026 — named database and RDLC verification

| Test | Result |
| --- | --- |
| Release build | PASS. Zero warnings and errors. |
| Backup | PASS. Copy-only checksum backup and RESTORE VERIFYONLY on Garage_spare_parts. No test restore or other database. |
| Explicit upgrade and rerun | PASS. Five pending migrations applied, 12 total. Rerun reported up to date. |
| Named DB integrity | PASS. 38 dbo tables, 8 procedures, 1 function, no disabled or untrusted foreign keys, DBCC CHECKCONSTRAINTS returned no violations. Both reversal OriginalId columns are nullable INT. Exactly one Garage application database. |
| Stock reconciliation | Zero mismatches. Stock movements, purchase invoices, returns, supplier payments and expenses each had zero rows, so populated-data reconciliation remains open. |
| Live access | PASS. Anonymous dashboard and both PDF endpoints redirected to login, the existing development account reached the dashboard, and both exports followed the configured module denials to HTTP 403. Sign-in recorded normal login audit. |
| RDLC and XSD renderer | PASS, 3/3 in memory. English purchase 10.122 KD, Arabic expense 2.099 KD with RTL, and empty purchase PDF. Each was one A4 page. Rendered pages were visually inspected. Poppler reported missing display fonts Symbol and ArialUnicode, but the checked text and totals rendered. |
| Authorized end-to-end PDF, role-specific Print denial, and physical print | Open. The current module configuration blocks positive export requests. Renderer tests used synthetic in-memory data. No feature settings or transactions were written to enable acceptance. |

Supplemental schema checks passed on Garage_spare_parts. StockVouchers, SupplierPayments and Expenses each had a nullable INT OriginalId and an enabled unique index filtered to non-null values. SQL Server recorded no unresolved dbo dependencies in the stored module metadata. EF Core migrations has-pending-model-changes reported no model changes. The E: Release build passed with zero warnings and errors.


Sales source candidate: one additive migration 20261206163000_SalesInvoices, 3 tables, 1 new posting procedure and narrowly extended stock core. Expected 13 migrations/41 tables/9 procedures/1 function after reviewed upgrade, not actual local counts. Price and tax master checks, discount permission, branch terminal, credit/split gates, exact 3-decimal confirmed total, unique token, inventory off/no posting and atomic stock link. SQL execution, Release build, MVC/browser and performance NOT TESTED here. Existing 12 applied migrations unchanged. No DB or fixture data created. Read-only 24_SalesReconciliation.sql added. Do not treat the incomplete sales foundation as full SRS completion.


Invoice reporting candidate: shared posted data, XSD InvoiceLines/InvoiceHeader, four separate RDLC layouts (A4 portrait/landscape, 58/80mm) using the existing ReportViewerCore.NETCore dependency. Print profile and Sales.Print authorization, current branch, PDF preparation audit, no financial/stock write. Static field/parameter and width review performed in generation, actual RDLC rendering, pagination/RTL and physical printing NOT TESTED. Browser print dialog selects actual printer/copies; thermal PDF fixed page height, long receipts need physical/page-break acceptance. No claim of automatic printer success.

Sales correction candidate: one additional table SalesReturns (full return only), nullable receipt/refund/correction references on existing SalesPayments, two new procedures. No new stock ledger, no duplicate return lines for full returns. Receipts require current-branch customer invoice, Accounting and CustomerAccounts.Post, no overpayment; linked payment corrections require actual correction and reason, no post-return changes. Return refunds all actual net collected by original payment type, requires confirmation and reason, atomically restocks only if the original posted stock. Existing applied migrations unchanged. Expected after both new migrations: 14 migrations, 42 tables, 11 procedures, 1 function. SQL/build/runtime NOT TESTED. Partial returns and other refund allocation policies remain open.

Sales source hardening: SRS brake part 25.000 PASS; Quantity midpoint rounding PASS; Tax after discount PASS; Fractional quantity PASS; Split 2.123 + 7.327 PASS; Credit due PASS; Signed return formatting PASS; Invalid precision/text rejected PASS (in-memory JS arithmetic using the browser formula, not live MVC). All full returns require physical receipt/refund confirmation. Print retries preserve original invoice and log errors. Invoice data reads share one short serializable transaction so receipt/return changes cannot produce mixed totals. Blank report parameters allowed for credit/no contact. Existing verified 12 migrations unchanged; two new pending sales migrations are source candidates. Live SQL, Release build, browser and RDLC render NOT TESTED.
Sales dashboard and three financial summary reports (product sales amounts, daily sales and collection) source added using existing RDLC/XSD. Signed return/refund/reversal amounts on posting dates; current branch and source module permissions. Product amount summary does not yet include quantities/cost/profit. SQL, dashboard/browser, report renderer regression and populated reconciliation NOT TESTED. No new schema or database.
Final source checkpoint: all 45 SRS rows reviewed at scope level, 2 previously verified / 33 partial / 10 pending (41.1% weighted source, 4.4% historical strict). Tools/Test-InvoiceReports.ps1 contains 24 reproducible synthetic data-contract/PDF signature cases (EN/AR × paid/credit/returned × A4 portrait/landscape/58/80). It is authored but NOT EXECUTED: editing container has Node but no dotnet or sqlcmd, and no access to Windows SQL Server. Database/25_SalesAcceptance.md defines safe local gates; no actual database or configuration change in this session. The previous 04e099a SQL, login, build and 3/3 report results are historical, not proof for the new commits.
## Current Sales regression results

| Check | Result |
| --- | --- |
| Local/remote base and Release build | ccc76ba matched GitHub. Release passed, 0 warnings and errors. Runtime reached SQL Server with the saved Development configuration. |
| SQL migration and integrity | PASS. Verified checksum copy-only backup. SalesInvoices and SalesCorrections applied, then a no-op rerun. Existing 12 IDs preserved. 14 migrations, 42 tables, 11 procedures, 1 function. No model drift, disabled/untrusted foreign keys, constraint violations, or unresolved dbo procedure/function dependencies were reported. |
| SQL validation and reconciliation | Three malformed invoice/receipt/return calls rejected before posting, with no transaction rows added. Stock and sales reconciliation returned zero differences. Sales invoices, payments, returns and stock movements were empty, so populated-data reconciliation is blocked. |
| Focused JS | 7/7 POS tender-fill cases in Tools/Test-SalesPayments.cjs. |
| Chrome and actual SQL | PASS. 126 English/Arabic route and PDF results, including 16 expected disabled vehicle/service responses, and 408 responsive overflow checks. Also passed sign-in/logout, anonymous POS challenge, Enter focus, Select2 branch search, invalid invoice and anti-forgery rejection, and direct accounting/expense and barcode denials. Four live reports returned PDF in both languages. No JavaScript page errors. |
| Synthetic invoice RDLC | PASS 24/24 signature and data-contract checks. All 24 had one page at the expected A4 portrait/landscape or 58/80 mm width. One case from each format visually inspected. Poppler emitted Symbol/ArialUnicode font warnings; inspected outputs rendered. Long multi-page receipts and physical printers remain blocked. |
| Positive transaction and role acceptance | Blocked. No operational fixtures, only one user/branch, and Accounting off. Master writes, positive stock/purchase/sales/refund/receipt postings, duplicate-post and concurrent rollback checks, cross-branch/non-admin enforcement, data-backed invoice printing and financial ledgers remain unverified. |

## 6 December 2026 — independent client regression checkpoint

Base `e1aa41bd61e50ead902a4543ce63361fec2ccc04` (development-06-12-2026). Read AGENTS.md, DEVELOPMENT_PROGRESS.md, SRS_REQUIREMENT_MATRIX.md and the current report. The existing local deployment results above are historical evidence for the current sales code; this session independently observed the open authenticated dashboard and ran the remote JavaScript source with DOM doubles, not full browser automation.

| Page | Test case | Expected | Actual | Status | Fix | Retest |
| --- | --- | --- | --- | --- | --- | --- |
| Overview | Authenticated page content | Overview, branch and figures visible without exception | Visible; all eight displayed figures zero; no exception observed | PASS (read only) | None | Browser tab read |
| All client scripts | JavaScript syntax | Parse successfully | 8/8 parsed | PASS | None | 8/8 |
| Touch POS | Existing tender-fill regression | Seven valid/invalid payment cases match expectations | 7/7 | PASS (DOM double) | None | 7/7 |
| Product barcode print | EAN13 and Code128 B/C patterns, invalid inputs | Correct bit pattern, invalid print blocked | 9/9; corrected erroneous expected Code128 C fixture from first test attempt | PASS (DOM double) | Test expectation only; no production change | 9/9 |
| Business modules | Garage child toggle | OFF clears/disables; ON enables without selecting | 2/2 | PASS (DOM double) | None | 2/2 |
| Stock voucher editor | Add/remove rows, 100-row cap, transfer destination | Last row protected, unique indices, limit, destination reset | 4/4 | PASS (DOM double) | None | 4/4 |
| Purchase quotation/order editor | Add/remove rows and limit | Last row protected, unique indices, cap | 3/3 | PASS (DOM double) | None | 3/3 |
| Users, roles, company, operations, login history and password | Interactive forms/search/access | Correct browser behavior and persistence | Navigation links visible on Overview; pages not opened in this session | BLOCKED | None | Pending |
| Masters, including customer/supplier/product and vehicle/service | CRUD, filters, duplicate/invalid inputs | Correct persistence and configuration enforcement | No interactive browser or authorized test writes | BLOCKED | None | Pending |
| Sales, inventory, purchase, GRN, accounts, expenses | Positive posting, returns, refunds, reversals, ledger and concurrency | Atomic posting and reconciled amounts | No SQL connection or authorized fixture records; current report also records Accounting disabled | BLOCKED | None | Pending |
| Reports and invoice printing | Data-backed export, 24 synthetic renders, physical print | Correct data and layout | Prior 24/24 recorded; no new renderer execution, printer or .NET SDK here | BLOCKED for new run | None | Pending |
| All pages | EN/AR, responsive, Enter, Select2, non-admin and cross-branch access, performance | Live acceptance | Only open Overview can be read; no browser control or local runtime available | BLOCKED for new run | None | Pending |
| SQL Server and Release build | Read-only verification, migrations, reconciliation and compile | Current schema consistent and build clean | Prior 14/42/11/1 and clean build documented above; not independently rerun here | BLOCKED for new run | None | Pending |

New repeatable client checks: `node Tools/Test-ClientRegression.cjs` (26/26) and existing `node Tools/Test-SalesPayments.cjs` (7/7). Both suites executed against the pinned production source in a JavaScript runtime with minimal DOM doubles, 33/33 total including eight syntax checks. The added Node entry point was syntax-checked; full browser/SQL/.NET acceptance was not possible in this session. No production source, database schema, module settings, or business records changed. Do not promote any SRS section or start dependent quotation work until the pending acceptance is resolved with authorized business data and an interactive local environment.

## POS payment-fill validation — expanded regression
| Page | Test case | Expected | Actual | Status | Fix | Retest |
| --- | --- | --- | --- | --- | --- | --- |
| Touch POS | Invalid/unselected/duplicate/loading lines, zero totals, blank discount, preserve existing tender | No automatic fill or reset until valid line total; blank required discount blocks submit | 7 cases failed on prior source | PASS after fix (DOM double) | Client guard only | 23/23 |
| Touch POS | Fractional gross/VAT rounding, discount, credit and split settings | Existing invoice calculations and validation unchanged | Expanded regression suite passed | PASS (DOM double) | None | Included above |
| Shared client scripts | Existing independent client regression | All checks pass | 26/26 | PASS | None | 26/26 |
| Release/SQL/browser/RDLC | Actual local acceptance | Build and live data-backed results | No local .NET SDK, SQL connection or interactive browser | BLOCKED | None | Pending |

Total 49/49 source-level checks (including syntax and DOM doubles); no new business postings or database migrations. Historical evidence retained.

## Quotation print asset tests
| Page | Test case | Expected | Actual | Status | Fix | Retest |
| --- | --- | --- | --- | --- | --- | --- |
| Quotation A4 (offline asset) | Parameter/field bindings, required metadata, discounts/VAT, tag nesting, A4 width, repeat headings and RTL | All static contract checks pass | 15/15 | PASS (static only) | Separate RDLC/XSD | 15/15 |
| Quotation PDF | English/Arabic synthetic rendering | Valid A4 PDFs | .NET SDK unavailable | BLOCKED | Renderer harness supplied | Pending |
| Quotation CRUD/approval/conversion | Branch numbering, access, financial and stock integrity | Live acceptance | No SQL access or authorized business records; module not implemented | BLOCKED | None | Pending |

No production runtime changes or database writes in this batch. Static tag checks are not full XML schema validation or report rendering.

## Touch POS layout correction
Reproduced the reported two-column section misalignment using a synthetic Chromium fixture of the Razor form structure and relevant shared CSS. Scoped the outer grid to one track; item rows, payment cards, totals and action buttons now adapt within the full width. Barcode controls share a flex row; all existing bindings, permissions and JavaScript hooks are unchanged. Tested 54 synthetic layout configurations (9 widths from 300 to 1900 px, English/Arabic directions, 3 field/row configurations) with no horizontal overflow, offscreen controls or split sections. At 1194 px the fixture changed from two 551.844 px tracks to one 1115.62 px track. Existing POS source regression 23/23 passed. Actual MVC/Select2 browser acceptance and Release build remain blocked in this environment; no database or financial code change. Quotation and other pending SRS work unchanged.

## Touch POS layout — Laundry reference and SRS sections 15, 43–45
Reviewed Misk Clean Laundry sales view, item partial and stylesheet at `419b6944` (read-only reference), and original SRS pages 6, 21–23. Applied its separated item/cart and checkout principle without importing Laundry-specific delivery, plan or payment logic. Existing terminal, customer, barcode feature gate, product selection, discount/VAT permissions, quantity/price bindings, totals, payment types and Save/Print actions are preserved. Scoped CSS only, replacing the previous POS-specific block; no change to shared Inventory/Purchase styles, sales.js, controllers or DB. Synthetic Chromium layout fixture: 108/108 configurations (9 widths 300–1900 px, heights 500/788 px, LTR/RTL, 3 feature/row combinations), no horizontal page overflow, offscreen horizontal controls or panel overlap; desktop 1194×788 fixture actions end at about 709 px. Mobile stacks sections without nested item scrolling. Source DOM regression: 23/23. Actual authenticated MVC/Select2/browser and Release build not run here; no SRS status promoted. The fixture is not a live application screenshot. Product cards, new APIs and other pending SRS functions were intentionally not added.

## 7 December — POS barcode lookup regression
Cloud baseline run 47758937637: Release build 0 errors/0 compiler warnings; 90/90 existing source/static/synthetic renderer checks passed. Reproduced overlapping lookup and stale-response input loss using an asynchronous production JS DOM double. New barcode suite: 4/8 before, 8/8 after. Existing payment suite 23/23 after. One lookup at a time, button disabled while pending, newer barcode input retained, failed input restored only if no newer value, and a subsequent intentional repeat increments quantity once. During a lookup a second Enter retains the new barcode and asks the cashier to retry after completion; no automatic scan queue. No posting, amount calculation, SQL or schema changes. Actual scanner, Select2 and browser acceptance pending; CI extended with the new suite. No SRS section promoted.

## 7 December — customer payment receipt printing
Prior cloud run 47761152547 completed successfully (98 checks). Added separately permission-controlled CustomerAccounts.Print, branch/customer-scoped posted numbered receipt/reversal PDF action from customer ledger, A4 RDLC and typed XSD, bilingual labels, original invoice/receipt reference, amount, posting user, reversal/return status and print audit. No new payment or stock posting, migration or database changes. Initial invoice tenders and aggregated sales refunds are not standalone numbered receipts and continue through invoice printing. Existing receipt posting and redirect unchanged. Added eight synthetic PDF rendering and two invalid-record checks to CI. New Release/render execution pending; authorized SQL/browser and physical printing remain blocked. No SRS grade promotion.

## 7 December — quotation production renderer foundation
Prior receipt workflow 47763125994 completed successfully (108 automated checks). Added typed immutable quotation print snapshot and production QuotationPdf renderer using embedded existing A4 RDLC/XSD. Validates line/header KD amounts, date range, status and customer metadata and prints supplied persisted snapshot values without allocating discounts or changing prices. Upgraded synthetic test from raw template rendering (2 cases) to production renderer (12 bilingual/status PDFs and 20 valid/invalid snapshot checks). No database migration, route, menu, quotation save/approval/conversion or financial posting implemented. No discount allocation, approval policy or expiry default chosen. SQL metadata and authorized positive posting remain unavailable. New cloud run pending. No SRS grade change.


## 7 December — VAT operational summary candidate
Source review: existing purchase and daily sales query patterns reused, posted TaxAmount only, positive return VAT subtracted on its own posting date, current branch and existing access gates retained. Added VAT-specific EN/AR titles and amount labels, plus 12 synthetic renderer cases (both languages, both summaries, posted/return-only/empty). CI execution pending at authoring time. Live SQL verification must compare posted and return amounts against original invoice lines in the selected period; test cross-branch, VAT OFF, Reports OFF, source module OFF, print denial, empty results and fractional/negative net values. No live SQL/browser/physical tests executed or database writes performed.


## 7 December — Role permission bulk selection
Added five reproducible production JavaScript DOM-double checks in Tools/Test-ClientRegression.cjs: initial empty, select/clear all, saved full state, partial/individual changes, browser restore and no applicable inputs (grouped in five cases). Source test and Release CI results to be verified; no local SQL or real browser test executed during editing. Verify as authorized administrator: select all, Save role, reopen, clear all, Save role, reopen; ensure existing module OFF and branch access restrictions still apply. No database changes.


## 7 December — database simplification batch 1
Source candidate: four unused legacy audit ID properties removed, new migration and model snapshot aligned, guarded SQL mirror and read-only preflight added. Existing audit rows/IDs retained. Before migration: verify checksum backup, stop writers, run Database/27_LegacyAuditPreflight.sql; every present legacy column must report zero non-null values. After upgrade: 15 expected migrations, 42 tables, run 09/22 verification, login and audit history, permissions, stock/sales reconciliation; repeat upgrade should be no-op. Nonzero legacy data must block migration atomically. Local SQL execution and latest CI build not executed in authoring session; no SRS acceptance promoted.


## 7 December — user contact simplification and database startup candidate
Verify SQL preflight 27 and 28 counts zero, backup, explicit upgrade, then 16 migrations, 9 Users columns, unchanged user IDs, password hashes, assignments and active/locked state. Normal existing current startup: no DDL or seed; pending or incompatible schema: stop; unavailable server or access denied: no create; confirmed missing intended DB: create once, apply complete migrations, restart without duplicates. First-install verification may be performed only on an authorized genuinely missing target, never delete the existing DB for testing. Explicit credential setup remains separate. Actual login, password reset, permissions and SQL deployment tests pending.


## 7 December — simplification batch 3 acceptance
Previous commit d5be5e3 Release and all cloud checks passed (run 47804686711). Current batch adds model/migration contract assertions and offline Identity password hashing/reset-token checks without SQL. Verify fresh or upgraded final schema: UserLogins/UserTokens absent, 40 tables including history, 17 migrations, nine mapped Users properties. Existing upgrade only after backup and zero counts in 27/28/29 preflights. Live login, user edit/reset, roles, permissions, and all posting checks still pending; no local SQL or database creation executed here.


## 7 December — simplification batch 4 acceptance
New tests cover absence of UserClaims from EF schema, guarded drop SQL, production factory registration in offline DI, and cookie ID/name/role/security stamp behavior with an in-memory role manager double. Existing password and reset-token tests retained. Live sign-in, user creation/edit, role edit, access revocation and branch restrictions must be tested after verified backup and zero-count preflights 27/28/29. Current batch not executed against SQL Server here. No test database created.


## 7 December — direct role conversion acceptance
Run preflights 27–30 after verified backup; reject missing/multiple roles and unknown UserRoles SQL dependencies. After upgrade verify Users.RoleId required INT FK, UserRoles absent, 19 migrations, 38 tables. Reopen and edit existing users, create authorized user with selected role, login/logout, password reset, Admin protection, disabled user, permissions/branch enforcement, SQL posting/return behavior and repeat upgrade. Offline tests cover mapping, migration generation, DI store, principal and password/reset token; no live SQL tested during authoring.


## 7 December — missing-database regression
Observed local 4060 was wrapped by EF's SQL Server execution strategy. Source correction opens the underlying SqlConnection for the startup probe, so raw SqlException 4060 reaches the guarded creation branch. Acceptance: confirmed missing database creates once and completes 19 migrations; existing accessible database is preserved; inaccessible existing database or invalid credentials fail without creation; repeat startup succeeds without duplicates. Current SQL instance inaccessible from authoring session; local test required. Explicit mapping-then-ignore EF model warnings are separate nonfatal warnings, not the cause of 4060.


## 7 December — database-file collision and compiler warning correction
The local run now reaches CREATE DATABASE, proving that the previous EF-wrapped 4060 blocker no longer prevents the creation branch. SQL Server returned 5170 because Garage_spare_parts.mdf already exists. Added a targeted diagnostic that preserves the original SQL exception and never deletes or overwrites files. DirectRoleUserStore now uses the inherited Context rather than capturing its constructor parameter, addressing CS9107 without changing role queries. Database file ownership must be verified locally before retry. No local SQL changes made by this patch; new build/CI and actual creation still need verification. EF mapping-then-ignore warnings remain a separate issue.


## 7 December — first-install connection pool correction
User's second local run reached UpgradeAsync after successful execution of CREATE DATABASE, then SQL 4060 was reported from SqlClient's connection pool. A cached pre-creation failure is a plausible cause, not yet confirmed by live SQL verification. Startup probe and migration contexts now disable pooling locally to eliminate this failure mode. Normal request pooling, existence check, file collision safety, migration history and data preservation unchanged. Verify actual DB state, schema and 19 migrations on the intended server; retry existing empty DB only after confirming it is the newly created target. No SQL execution or database reset in this authoring session.


## Job Card intake acceptance pending
Migration 20 adds one table and SaveJobCard procedure. Offline schema-contract script checks migration and unique token. Local acceptance must verify enabled/disabled module access, branch isolation, permissions, customer/vehicle mismatch, decreasing KM, duplicate request, concurrent inspection, numbering and existing stock/sales/purchase regression; no QA business data inserted by this commit.


Job estimate migration 21 offline contract extended. Live acceptance required for enabled modules, line amounts and tax, approval rejection/resubmit, technician assignment, branch isolation, duplicate source, stale rowversion, audit, forbidden transitions, parts completion block and no changes to financial or inventory balances. Prior intake batch cf8f58e CI 47820876480 passed; this batch is not yet live-tested.


## Job inspection batch
Previous estimate batch df27b72 CI 47822441729 passed. New migration 22 adds two job-dependent tables and one inspection procedure. Offline contract asserts migration generation and valid 13 unique inspection items. Live tests must cover no missing/duplicate items, stale job version, disabled flags, cross-branch/role denial, attachment stage/size/count/format, authorized download, audit and regression of prior postings. SQL and browser acceptance not yet performed.


## Development startup helper
Verify script fails before upgrade on compilation error, does not start on upgrade error, no backup/DDL when current, and same Release configuration for upgrade/run. For a compatible existing DB with reviewed pending migrations, verify backup file, checksum validation, migration history and preservation of rows. Failure of SQL backup permissions/path/disk or verification must prevent migration. Normal F5 must report pending migration IDs or incompatible history, without changing data. Live SQL backup/restore and Windows launch not executed in this authoring session. No additional database created.


## Development auto-upgrade acceptance
Verify F5 with current schema performs no backup/DDL; with reviewed pending compatible migrations performs one verified backup and only pending migrations, then starts; repeat start is no-op. Verify non-Development startup still refuses pending migrations, unknown history fails without DDL, backup failure blocks migration, and first installation creates only the authorized missing database. Test concurrent starts and no duplicate migration records. Local SQL/Visual Studio unavailable during authoring.

## 8 December — payable aging source batch
Static source review: authorization registered, branch-scoped existing invoice query reused, returned and settled invoices excluded, six mutually exclusive buckets, bounded pagination, no writes/migrations. Verify Release build, EF SQL translation, due-today and 1/30/31/60/61/90/91-day boundaries, null due date, partial payment/reversal, full return, branch denial, module OFF, page totals and both languages on actual authorized read-only records. No local SQL or browser test performed.

## 8 December — operational reports source batch
Added 16 synthetic bilingual PDF cases to the existing VAT test runner. Source review verifies branch/date predicates, enabled module permissions, full-return joins and refund-only tender filtering. CI and live SQL execution must be verified separately; reconcile each report to original posted records, refund vs credit reduction, payment reversal dates, module OFF and branch denial. No live transaction data inserted or altered.

## 8 December — overdue dashboard source check
Source review: uses same current branch, outstanding and return predicates as aging; due today and null due date excluded from overdue; existing permission gate retained. Release/CI and read-only SQL reconciliation to payable aging pending; no business data changed.

## 8 December — spare parts quotation increment
Static source review and JavaScript syntax check completed; offline migration script generation and permission contract added to Test-SimpleDatabase.ps1. Cloud build and automated tests must be checked for this commit. Runtime migration/SQL execution, authorization, concurrent edit/token, draft amounts, print from persisted rows and browser behavior not verified here. Use the sole database with verified backup and explicitly authorized real transactions only; no QA fixture database. No invoice conversion implemented.

## 8 December — quotation conversion source review
Added offline generated migration script checks and converted/expired status precedence. Source checks: preserved normal POS path; approved stored quote lines only; same transaction for posting, invoice FK and audit; unique invoice reference and row lock; branch and role gates. CI build and actual SQL migration, duplicate concurrent conversion, price-change, tax-change, insufficient stock rollback, split/credit and invoice/ledger reconciliation remain separate acceptance requirements. No real transaction posted here.

## 8 December — quotation UI increment
Ten synthetic integer-fils preview tests executed; same cases included in GitHub CI. Actual browser interactions, server reconciliation and performance remain unverified. No SQL connection or mutation.

## 8 December — quotation settings and approval
Added generated migration and EF model contract checks. CI pending; live SQL migration, approval toggles, concurrency, stale tax and quotation conversion remain unverified. No SQL connection or data mutation performed.

## Phase 02 supplier statement source checkpoint
Added six synthetic PDF cases (English/Arabic, empty, two rows, 120 rows) and balance assertions to existing report suite. Source uses shared ledger query, serializable consistent read, Kuwait dates, bounded complete results, module/branch/print gates. Release and PDF execution require CI confirmation; real SQL query plan, reconciliation, browser, rendering visual inspection, and printer acceptance unverified. No live SQL connection or transaction fixtures.

Supplier payment history: added two synthetic bilingual PDF and net-paid tests; actual period and branch reconciliation, MVC and printer acceptance remain unverified. No database writes.

Supplier activity reports: source reviewed for branch filters, module/print gates, ledger union partitioned by supplier, physical GRN/return separation and bounded export. Added 12 synthetic bilingual empty/short/multipage PDF cases; CI execution and live SQL/browser/visual/physical print checks not yet verified in this increment.

8 December — quotation upgrade error 207: corrected SQL command boundaries and deferred compilation of new-column CHECK/index/update statements for the existing migration IDs 24/25. Added normal/idempotent generated-script order contracts. No schema or business-rule change. Already-applied migrations remain skipped by EF; actual user SQL migration/history not observed in this session. CI and live upgrade require verification.

Master UI cleanup: reviewed eight MasterIndex projections and four Address forms. Shared Razor editor uses original field prefix; Release/Razor compilation and actual browser binding need verification. Earlier CI 48030327459 Release and PDF/regression steps passed but offline contract C# compilation failed CS0136 because the new script loops shadowed an existing local; renamed the two loop variables, keeping assertions. No live database access or writes.

Expanded page label review: inspected 48+ Razor views/partials; updated 23 existing views for field labels and empty action headings. Shared address editor and prior migration contract CI 48038190485 passed; new labels require Release/Razor CI and browser visual confirmation. Physical database audit and RDLC template redesign not part of this UI-only change.

Master validation and keyboard increment: added seven source-level DOM-double test cases and server DataAnnotations property cases (all seven contact fields and decimal precision). Previous UI label CI 48038932227 passed. New CI and real browser keyboard/paste/IME behavior need confirmation. No real database mutation or schema change; legacy non-8-digit contact values require manual correction on edit.

Batch 01 POS incremental tests: extended actual sales.js DOM-double barcode regression with summary arithmetic (including midpoint VAT), invalid summary, focus-only shortcuts and arrow navigation. Browser/SQL/physical printer and performance acceptance not performed; latest baseline CI 48042480864 passed. New CI result must be checked separately.

Batch 02 inventory report source: 12 bilingual empty/short/multipage PDF cases added, including optional maximum and running quantities. CI pending at authoring; no actual SQL, browser or printer access. Validate selected branch, filters, running balances, bounds and rendered layout on authorized real records. No new database or migration.

Garage read-only increment: six synthetic bilingual estimate PDF cases added (empty, two lines, multipage). Source review checked branch query, status/date bounds, permission gates, estimate snapshots and bounded output. CI and live SQL/browser/printer validation not yet verified. No transaction data written.

Part 1: 13/13 actual sales.js DOM-double regression checks passed, including fully paid walk-in blocked when customer required and accepted when optional. New migration script contract added for normal/idempotent generation. Release/SQL execution and quotation conversion acceptance pending CI/local access.

Part 1 customer statements: 18 synthetic bilingual empty/short/multipage PDF cases added; ledger arithmetic verified in test code, SQL/browser acceptance and new CI execution pending.

Partial sales return candidate: added offline cumulative allocation and balance assertions, normal/idempotent migration contracts, 32 invoice renderer cases including partial, six return document cases, and read-only SQL allocation and reconciliation scripts. CI and live SQL not yet verified at authoring. Source candidate does not constitute acceptance. Customer statement commit dca2241 CI 48066764350 succeeded.

## 9 December 2026 — Part 1 checkpoint

Actual GitHub Actions run 48236801030 (e54210e, job 148073850487) completed successfully. Release build 0 warnings / 0 errors. Simplified database model contract, POS source regression, barcode concurrency regression, shared client regression, quotation preview and report contracts, invoice/quotation/customer receipt and VAT/report renderer steps succeeded. Job log explicitly reports:
- PASS 12/12 purchase document renderer cases.
- PASS 8/8 supplier payment and expense renderer cases.
- PASS 18/18 comparison and movement report renderer cases (including empty and multi-page data, both languages).

Prior batch runs may be cancelled by branch workflow concurrency; combined e54210e run verifies their cumulative code. These 38 cases verify synthetic PDF generation and selected arithmetic/status assertions, not real SQL data, posting or physical print layout acceptance. Cashier report 1a004f4 adds four synthetic bilingual empty/populated report cases; combined CI execution not yet verified at authoring. No Windows/SQL Server instance, live browser or physical printer was accessed in this increment. No new migration or test business transaction. Part 1 remains incomplete; further transaction, permission, branch isolation, UI and reconciliation tests are mandatory.


## Phase 2 — quality and job history checkpoint

Migration 41 (`20261209233000_JobQualityChecks`) records immutable four-item quality checks, inspector, notes and timestamp. Failed check returns job to Under service; only a saved pass permits Ready for delivery. Existing status-9 jobs require a structured recheck; no historical pass is fabricated. Existing status-10/11 records are not changed. Permission: JobCards.View + Approve for recording, Reports.Print for bilingual PDF. Job Details shows latest 50 checks and 100 audit events, branch scoped. Duplicate approved product lines are aggregated for availability and stock issue. No new financial posting or stock issue type. Live SQL/browser and renderer verification pending. Billing/delivery, partial issue/reversal, specialized service flows, technician time/commission, packages, warranty and remaining reports/notifications remain development gaps; not Part 3 acceptance.


### Phase 2 workshop reports and dashboard

Branch-scoped `JobCards/WorkshopReport` supports job status groups, date/customer/vehicle/technician/service/module filters, 50-row paging, bounded bilingual RDLC PDF and CSV export with separate permissions; history links from customer and vehicle master require ServiceHistory. Dashboard shows actual job counts, not estimated or fabricated revenue. All ten enabled service categories are selectable as report filters, not separate specialized workflow implementations. Report reflects job creation dates and links to saved job lines; financial revenue/profit, technician measured time and full warranty remain pending. No SQL migration in this increment. Live acceptance pending.


## Phase 2 — specialized service records

Migration 42 (`20261209234000_WorkshopServiceRecords`) adds mobile request locations/contact/team, dispatch and arrival event timestamps and job-linked service start/completion timestamps; approved mobile work cannot start before recorded arrival. Shared estimate service lines are the source of travel/labour/parts prices; no additional stock or financial posting. Diagnostic records capture before/after stage, ECU/ABS/airbag/transmission/sensor/system, DTC, findings, live-data notes, externally cleared code records, reset/programming notes and actor/time. Both panels and PDF actions are permission/branch/module controlled. Existing historical mobile jobs already in service have no invented dispatch times. GPS/OBD hardware integration is not implemented. Dedicated dispatch overview/report and emergency invoice/combined billing still pending. Local SQL/browser and new renderer acceptance pending.


### Workshop billing and vehicle release — migration 43
- Shared SalesInvoices/SalesLines/SalesPayments/SalesReturnLines: nullable job and service references, numeric original-line identity, historical retail return backfill, unique job invoice, and a constraint forbidding a second stock posting on a workshop invoice. No existing invoice, payment, stock movement or return amount is deleted or rewritten; only return-line reference backfill is performed.
- Billing uses the locked completed job's saved estimate at status 10 after quality pass. Approved part quantities must match the linked issue voucher; service and labour amounts use approved snapshots. Shared posting handles VAT, discount, payment, credit, split and one existing advance allocation at posting; other allocations use the existing account workflow. No fabricated product rows or separate ledger.
- Sales/account/cash-book permissions enabled for Garage-only; retail posting, quotations, inventory and parts delivery remain gated by SpareParts. Shared authorized historical financial records remain visible. Workshop posting requires JobCards.View plus Sales.View/Add/Post; workshop return additionally requires JobCards.View; delivery requires JobCards.View/Approve plus Sales.View/Post. Branch isolation and transaction locks retained.
- Vehicle delivery uses SalesDeliveries and moves job status 10 → 11 atomically after payment or enabled credit and passed quality check. Delivered jobs cannot be reopened through ordinary delivery reversal. Delivery PDF is bilingual.
- Workshop refunds are **financial corrections only**; physically installed or returned job parts are not automatically credited to stock. Separate job parts return/reversal is still a development gap. The existing one-issue workflow is unchanged. Workshop line values include approved labour; actual cost and profit reporting still require dedicated verification and development.
- New SQL changes must be tested on the user's existing database after a verified backup. CI build/model contracts are not live SQL posting tests.


### Phase 2 — mobile dispatch overview and issued-parts document
Added current-branch recorded mobile request report, request date/stage/search/technician filters, paged results, existing job links, permission-gated and audited bilingual A4 RDLC PDF and CSV exports. Includes actual saved locations, contact, team and timestamps; no invented times or labour hours. Job Details links to the existing posted stock issue voucher and its existing permission-checked A4 print action; no new stock movement. No migration or financial posting change. Release CI, populated SQL and browser acceptance for this increment remain unverified at authoring. Partial issues/returns, packages, warranty, technician time/commission, full revenue/profit and notification workflows remain open.


### Phase 2 — posted workshop revenue
Added a shared branch-scoped posted revenue query for workshop invoice/return lines only, using the actual posting date and saved net amounts excluding VAT. Reports and today's dashboard distinguish parts and combined service/labour; PDF/CSV reuse the existing financial summary pipeline and gates. Return events reduce revenue on their own dates. Service and labour remain combined after line discounts because no split-discount allocation policy is approved. This is not gross profit, collection or cost. Garage-only report controls no longer expose retail-only product reports on the report page. No schema or posting changes. New CI and live SQL reconciliation remain pending.


### Phase 2 — technician work time (migration 44)
Added supervisor-authorized actual work start/pause/resume sessions for the assigned active technician. One concurrent open session per technician and job enforced by filtered unique indexes, rowversion and job locks; leaving Under Service automatically closes active sessions in the same job transaction. No backdated hours or estimated cost fabricated. Job details shows closed hours, current master estimated hours (not a historical estimate snapshot), last 100 sessions and operator names; automatic closures have an explicit reason and no invented operator. Requires JobCards.View/Approve and TechnicianAssignment. Technician account-to-master binding, self-service restrictions, commission posting, performance reports and remaining SRS gaps are still open. Migration is additive, existing data retained; SQL execution and new CI pending.


### Phase 2 — service package master and estimate integration (migration 45)
Added searchable reusable package master (global like service master) with English/Arabic names, active/deactivate, optional fixed pre-tax price, multiple active service/labour lines and optional inventory parts; master rates calculated at application. Fixed price up to current list total is allocated as cumulative integer-fils discount across lines before optional VAT. No stock/payment/ledger changes on application; ordinary saved estimate and approval/issue/billing engine continues. Reject overlapping estimate lines, disabled items, stale versions and over-list fixed price. No preset demo prices or packages inserted. Existing GarageServices master permissions and JobCards.Edit control the actions; branch-scoped job update and audit. No live migration or SQL verification; new CI pending.


### Phase 2 — workshop warranty records (migration 46)
New service-only warranty terms capture the service master days on actual workshop invoice posting when Warranty is ON; coverage starts at the recorded vehicle handover and expires after the saved days. No historical coverage invented. Branch-scoped warranty register, filters, job link and bilingual PDF; supervisor approval/rejection and linked same-customer/vehicle/service repeat job, closure after delivery, unique non-rejected claim and repeat-job constraints. Returned lines are ineligible; non-rejected claims block a financial return on the covered line, even after the flag is disabled, to avoid a second correction. A claim does not post a free invoice, refund or stock replacement: those policies and parts-specific warranty, cancellation of approved claims, service reminders and full specialized workflows remain open. Existing master days are captured at invoice time, not estimate approval. No live SQL/CI acceptance at authoring.


### Phase 2 — multiple linked job parts issues and returns (migration 47)
Preserves existing issue rows, allows multiple vouchers per job and records unused/correction returns against an original issue. Quantity limits, existing stock permissions and transaction locks, original-unit and cumulative original-cost return allocation (unknown remains unknown), manual voucher reversal protection. Job details supports partial issue and original voucher/product return, stock history and existing print. Unused return requires approval/evidence and reduces approved estimate quantity using original rate, proportional remaining discount and recalculated tax; audit retains old/new amounts. Issue correction preserves required quantity. Completion posts remaining quantities only if AutoDeductParts enabled; invoice matches net issued quantities and never reposts stock; cancellation after start requires all net issued stock returned first. Returns restricted to unbilled jobs in service/waiting; no automatic post-delivery physical replacement. No old migration rewritten. Updated read-only reconciliation. New CI and live SQL concurrency/stock/cost reconciliation must pass before database acceptance; explicit policies/approval still required for further amendments or post-delivery corrections.

### Workshop revenue split and parts gross margin
Source implementation only; live SQL tests must reconcile parts + service + labour to posted invoice and refund net totals including several fractional partial refunds, and compare workshop parts margin to original linked net issue costs. No live database or user browser acceptance claimed.
