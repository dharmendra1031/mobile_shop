# SRS requirement status

## 6 December 2026 branch verification

The new branch was tested on isolated SQL Server databases. After successful backup and restore rehearsal, the authorized development database was replaced and its fresh schema and sign-in were verified. The temporary Garage databases were deleted at the user's request. Production is outside these acceptance results.

### Current conservative section-weighted progress

Each original SRS section weighs one unit. V means the section's scoped baseline is implemented and verified, I means some required functionality exists, and P means pending. For source coverage, award 1 for V, 0.5 for I and 0 for P. For strict functional acceptance award 1 for V and 0 otherwise. These are conservative section-level scores, independent of estimates based on code size.

- Source coverage: 41.1% (2 previously verified, 33 partial, 10 pending). This is a section-weighted source estimate, not an end-to-end completion percentage.
- Historical strict functional acceptance: 4.4% (2/45 sections); latest whole application acceptance not performed.
- Database acceptance: 100% (7/7) for the foundation checks: isolated fresh creation, clean restart, numeric Identity, deployment SQL rerun, trusted FK/constraints, stock reconciliation and the named database replacement. Future transaction subsystems are outside this denominator.
- Responsive acceptance: 100% (700/700) of scripted live layout checks on existing routes. Touch/rotation, system zoom and transaction screens not yet present are outside this denominator.
- Deployment readiness: 0% for full production release under the pass/fail gate. The remaining mandatory business flows, financial reconciliation, load testing and supported production runtime are open.

| SRS section | PDF page | Status | Evidence or gap |
| --- | --- | --- | --- |
| 1. Purpose | 1 | I | Implemented as a shared MVC application. |
| 2. Core product concept | 1 | V | Three configurations and direct screen gating verified in Chrome. |
| 3. Objectives | 1 | I | Shared shell and masters present; transaction outcomes pending. |
| 4. User roles | 1 | I | Eight seeded roles; full role-specific workflows pending. |
| 5. Module activation | 2 | I | Ten switches, SQL persistence and three-mode gating; future operation gates pending. |
| 6. Feature-level settings | 2 | I | All 14 flags have source configuration; workflow enforcement and fresh/upgrade testing remain. |
| 7. Common masters | 3 | I | Existing routes pass rendering; current-commit CRUD acceptance is incomplete. |
| 8. Auto spare parts | 3 | I | Prior stock/purchase SQL suites passed; counter POS, barcode selection, sales invoice, split/credit, full return/refund and receipt source added. Sales runtime acceptance, quotation, partial returns and valuation remain. |
| 9. Workshop | 4 | I | Vehicle, technician and service masters exist; workshop transactions pending. |
| 10. Job status workflow | 5 | P | Job records and transitions pending. |
| 11. Vehicle inspection | 5 | P | Inspection and photos pending. |
| 12. Estimate / quotation | 5 | P | Estimate and approval flow pending. |
| 13. Garage integration | 6 | P | Job parts issue and combined posting pending. |
| 14. Inventory rules | 6 | I | Manual stock and prior purchase/GRN SQL verified; sales decrease and full return increase now share atomic stock core. Actual new postings and garage issue/valuation remain. |
| 15. Billing and payment | 6 | I | Counter invoice, credit/split payments, actual customer receipts, full return/refund and invoice PDF source exist. Garage/combined billing, partial corrections and configured mandatory customer fields remain; runtime not tested. |
| 16. Customer management | 6 | I | Customer master plus sales invoice/payment history, outstanding and running ledger source. Quotation/service history, statement PDF and current runtime acceptance pending. |
| 17. Purchase and supplier management | 7 | I | Prior SQL suite passed GRN, invoice, payment and full return; partial returns, opening balances, complete reports and current DB/browser acceptance pending. |
| 18. Expenses | 7 | I | Expense posting and linked reversal SQL suite passed on prior isolated data; current DB/browser acceptance pending. |
| 19. Permissions | 7 | I | Access policy and role pages exist; full action matrix pending. |
| 20. Dynamic menu and security | 7 | I | Module direct-route tests pass for existing screens; later endpoints pending. |
| 21. Dashboard | 8 | I | Purchase, expenses, stock alerts, supplier payable, net parts sales, net collection and customer outstanding source. Garage KPI and verified costing/runtime remain. |
| 22. Reports | 8 | I | Stock/ledger MVC reports, purchase/expense RDLC (prior renderer tested), product sales amounts, daily sales and collection RDLC modes added. Quantities, costing, profit, VAT, statements, day close, garage and authorized populated exports remain. |
| 23. Complete workflows | 9 | P | No end-to-end transactional workflow accepted. |
| 24. Multi-branch | 9 | I | Branch login and transfer exist; branch-wide invoice/report acceptance pending. |
| 25. Audit and control | 9 | I | Login, settings, access and manual stock evidence; financial audits pending. |
| 26. Optional notifications | 10 | P | Delivery integrations pending. |
| 27. Non-functional requirements | 10 | I | Local build, backup, timing and viewport evidence; load and deployment acceptance pending. |
| 28. Architecture | 10 | V | Single MVC project, SQL Server, Identity and migrations verified. |
| 29. Acceptance criteria | 10 | I | Mode and stock subset passed; end-to-end criteria pending. |
| 30. Product structure | 11 | I | Shared modular shell; missing business modules. |
| 31. Quotation and supplier accounts | 12–14 | I | Supplier quote/PO/GRN/invoice/payment/full-return and ledger; customer receipts, reversal, invoice history/outstanding and ledger source. Opening balances, adjustments, aging, customer quotation conversion, statements, partial returns and runtime remain. |
| 32. Garage service modules | 15–18 | I | Ten service categories in settings and master; workflows pending. |
| 33. Job Card module selection | 18 | P | Pending Job Card interface and validation. |
| 34. Service packages | 18 | P | Pending. |
| 35. Service/parts integration | 19 | P | Pending. |
| 36. Garage module dependencies | 19 | I | Service masters respect garage flags; job and billing dependencies pending. |
| 37. Module hierarchy | 19 | I | Existing master/menu grouping; future modules pending. |
| 38. Configuration examples | 20 | I | Three configurations render; example transactions pending. |
| 39. Additional service acceptance | 20 | I | Category switches and filtering present; job-service outcomes pending. |
| 40. Barcode and document printing | 21–22 | I | Code128/EAN13 label preparation, save-and-print, reprint permission, quantity, size, profile and audit source added; encoder checks PASS, physical printer/scanner and MVC acceptance pending. |
| 41. Invoice and receipt layouts | 21–22 | I | A4 portrait/landscape and 58/80mm invoice RDLC with one XSD and posted data. Only counter invoices; physical rendering/printer tests, common garage billing, payment vouchers, full settings and terms/warranty remain. |
| 42. Printing architecture | 23 | I | Existing profile master, barcode rendering, counter invoice RDLC, authorized PDF audit and retry source. Workstation defaults, auto print/copies integration, actual render and print acceptance remain. |
| 43. Usability | 23 | I | Previously verified responsive shell; Touch POS shared Select2, scan/Enter, live totals, actions and validation source. New browser/touch/keyboard testing remains. |
| 44. Printing acceptance | 23 | P | No new invoice template has actual rendering or physical printing acceptance. Prior barcode encoder and prior financial-summary renderer results do not satisfy this section. |
| 45. Final design principle | 23 | I | Single configurable foundation; full business scope pending. |

## Earlier branch checkpoints

| Area | Status | Evidence or remaining acceptance |
| --- | --- | --- |
| MVC and SQL baseline | Completed and verified | Release build, actual SQL migration and database metadata check. |
| Development fixtures | Completed and verified | Repeated initialization retained one user and branch assignment. |
| Login | Partially completed | Dashboard protection, real sign-in, inactive-user rejection, login history and password change verified. Full localization and custom logo administration remain. |
| Administration and settings | Partially completed | Existing-session role revocation, user deactivation, cross-branch settings enforcement, branch general/numbering/POS/printer configuration, and login language switching verified. Number consumption, receipt printing, branch assignment revocation and complete localization remain. |
| Common, product and garage masters | Implemented but not fully verified | Authenticated product listing passed. Create/edit/search persistence and all module combinations remain. |
| Inventory, purchases, quotations, POS and sales | Pending | Transaction models and posting, reversals, stock concurrency and reconciliation. |
| Job Cards, garage integration and accounts | Pending | Status history, inspection, approvals, issues, billing, payments and ledgers. |
| Printing, reports, localization and notifications | Pending | Financial equivalence, printer tests, Arabic/RTL, aggregate reports and optional integrations. |
| Performance and deployment readiness | Partially completed | Local Products round-trip baseline only. Load and production acceptance remain. |

| Numeric Identity and simple names (latest user requirement) | Pending | Legacy string keys remain; mapping and backup/rehearsal gate documented in Database/07_NumericIdentityMigration.md. |
| Automatic first-start database initialization (latest user requirement) | Pending | Current startup uses an explicit connection and manual migrations; missing/compatible/incompatible database acceptance required. |
| Complete English/Arabic across all screens (latest user requirement) | Partially completed | Culture cookie and RTL plus some login/settings strings exist. Existing master labels and validation remain untranslated. |

## Review candidate (not yet accepted)
| Area | Status | Evidence required |
| --- | --- | --- |
| Numeric Identity and simple naming | Implemented but not verified | Fourth migration on fresh and restored database, preserved hashes and relationships, new login and permissions. |
| Automatic database initialization | Implemented but not verified | Missing database startup, restart, seed counts, incompatible schema rejection. |
| English/Arabic UI | Partial | Shared resources for existing masters/admin; full browser and validation coverage, all future transaction labels remain. |

| Shared configurable branding and three-mode login (latest requirement) | Implemented but not verified | Common Branding service, localized mode descriptions and company logo. Test all modes and RTL in browser. |
| Fresh-install acceptance | Pending execution | Test-FreshSetup.ps1 and 09_FreshDatabaseAcceptance.sql added; no old database reset performed. |

| Inventory manual quantity transactions (SRS 8.4, 14, 24, 25) | Candidate / partial | Opening, in/out, adjustment, damage, transfer, reversal, balance, low/out flags, history, ledger and access code added. Release, SQL, concurrency and responsive runtime acceptance pending. Valuation, automatic integration, drafts, print and formal reports pending. |


Latest continuation: sections 6, 8, 17 and 31 remain I under the existing section-weighted method. No new section earns V before runtime acceptance; historical source score 37.8% and strict acceptance 4.4% therefore remain the last calculated values. Two additive migrations are source-only candidates; earlier database and responsive pass counts do not apply to new purchase screens.


GRN checkpoint: Section 8, 14, 17 and 31 remain partial under the 45-section scoring method; no inflated source or acceptance percentage. Prior 35cd6b3 SQL purchase results are user-reported. New migration and receipt UI require verification; prior 700 browser checks do not cover them.
Purchase billing source candidate extends existing partial sections 8, 17 and 31: invoice matching, allocated payments and partial supplier ledger/outstanding now exist in source. Returns, reversals, opening balances, advances and full reports/printing remain. No section promoted to verified; earlier weighted scores remain historical 37.8% source / 4.4% strict acceptance, not a new measurement.
Purchase corrections candidate adds limited full purchase returns and linked payment reversal for sections 14,17,31. Partial returns, actual financial refund allocation, opening balances, advances and complete reporting remain. Existing sections remain partial pending local runtime acceptance; no new percentages asserted.
SRS section 18 expense entry source now implemented with history and reversal; runtime acceptance and reporting pending. No new completion percentage asserted without recomputing the 45-section matrix.

SRS sections 21/22/24: dashboard current-branch purchase/expense/stock alerts, estimated stock cost and purchase-invoice payable cards; supplier purchase and expense category summaries implemented at source level. Reporting module and underlying module grants enforced; global active customers/suppliers counts match global masters. True inventory valuation, sales/collection/profit/VAT reports, garage revenue, job/technician reports, daily close, centralized reports and export remain pending. Sections 5/19/20/36/39: garage service switches now disabled in browser while parent Garage OFF; roles display module OFF, backend enforcement preserved. No unimplemented module advertised as complete.
Latest master-prompt checkpoint: normal startup no longer migrates/seeds, sole database upgrade explicit, standard connection in root appsettings.json, legacy fixture database workflow retired. Barcode label source and five actual encoder checks added; no new business tables or migrations. Current named DB upgrade, MVC build/browser/print and performance remain NOT TESTED from this environment. Do not confuse previous isolated suite results with current named DB acceptance. No section promoted to fully verified.

## Current SQL Server and RDLC evidence, 6 December 2026

The page column uses the available 23-page SRS v1.0 PDF. The separately named (2) copy was unavailable for comparison. The 45-section source estimate remains 38.9% using the definitions above. Historical strict acceptance remains 4.4% (2/45). This pass did not rerun every section, so a new whole-application runtime percentage is unavailable. The three renderer checks were 3/3 and apply only to the scenarios listed here.

| SRS | SQL Server | UI and business logic | Permission evidence | RDLC | Remaining runtime evidence |
| --- | --- | --- | --- | --- | --- |
| 8, 14, 17, 24, 25, 31 | Purchase and correction migrations deployed. Reversal columns and foreign keys verified. | Existing supplier quote, PO, GRN, invoice, allocated payment, full return and stock linkage. | Current branch and source module gating retained. | Supplier purchase summary available. | Positive invoice, return and payment flows with data, partial returns, multi-receipt matching, full supplier accounts and purchase document reports. |
| 18 | Expense migration deployed. No expense rows. | Existing date/category filtering, paid expense entry and linked reversal. | Expense PDF obeyed the live module denial. | Expense category summary rendered in Arabic. | Positive posting, reversal, and route-to-PDF acceptance with data. |
| 19, 20, 22, 42 | Export uses existing SQL aggregates. No new schema. | Report filter submits a bounded A4 PDF request. | Both anonymous routes challenged. Source checks require Reports.View, Reports.Print and the source module View. | One shared RDLC and XSD, three output cases passed. | Authorized export, role-specific Print denial, branch isolation with populated data, remaining report designs and workstation printing. |
| 10–13, 15, 23, 33–35, 41, 44 | Relevant sales, job and billing schemas remain pending. | Corresponding workflows remain pending. | Action and branch acceptance pending. | Invoice, job and thermal layouts pending. | End-to-end business and physical printer tests. |

Supplemental evidence for sections 14, 17, 18 and 28: database metadata confirmed all three filtered reversal indexes and 12 expected migration IDs, with no unresolved dbo dependencies in the stored module metadata and no EF model drift. Section grades are unchanged.


## Sales continuation checkpoint (6 December 2026)
Reopened the supplied 23-page SRS v1.0 (including the supplied `(2)` copy). Counter sales, customer receipts/full return and invoice RDLC source extend sections 15 and 41 from pending to partial. Section-weighted estimate 41.1% (2 V + 33 half-credit I /45); historical strict acceptance remains 2/45, not new runtime coverage. Source-only candidate: no .NET SDK/SQL Server/physical printer in the editing environment. Actual 04e099a local DB evidence remains 12 migrations/38 tables/8 procedures/1 function. The 2 additive migrations now expect 14/42/11/1 after reviewed upgrade. No additional database or fixture data. Garage Job Card, service workflows and customer quotation conversion remain pending. The two new sales migrations are not verified or applied by this session.

## POS payment-fill regression (6 December 2026)
Sections 8, 15 and 43: fixed the client-side Pay remaining handler so an empty selected tender is treated as zero when filling it and a failed amount calculation prevents automatic filling from partial totals. Existing server-side validation, stock posting, payment posting and schema are unchanged. Seven targeted JavaScript cases ran against the prior and corrected production source using a minimal DOM double: 3/7 passed before, 7/7 passed after. The optional reproducible test is `node Tools/Test-SalesPayments.cjs` (no npm packages or database). Full MVC Release build, real browser and SQL acceptance were unavailable in the editing environment; no SRS section is promoted to verified. The 14/42/11/1 database counts remain expected, not observed, and no database writes were performed. The original 23-page SRS PDF was unavailable in this session; no new business rules were inferred.

## Current Sales deployment evidence

Sections 8, 15, 21, 22, 41–44 retain their partial grades. Sales schema and two migrations are now verified on the existing Garage_spare_parts SQL Server database. The current browser passed enabled dashboard/POS/history/report routes, configuration denials and responsive checks. The 24 synthetic invoice render cases passed across both languages and four paper formats. Positive business postings, cross-branch and non-admin acceptance, populated ledgers and physical printing remain blocked. Phase 1 quotation/conversion and partial sales returns remain pending. No whole-application score changed.

## SRS completion continuation — POS validation gate
Base `1aa5c24`. Corrected client-only Pay remaining behavior: invalid, duplicate, unselected or loading item rows and zero totals block automatic payment filling before existing tender fields are cleared. Empty required line discount is rejected rather than treated as zero. Existing SQL calculations, posting, schema and permissions unchanged. Expanded production-source POS suite to 23 cases: 16/23 before, 23/23 after; shared client suite 26/26. Tests use DOM doubles and actual production JavaScript; no live .NET, SQL, printer or interactive browser acceptance. No database writes. Keep all SRS section grades unchanged. Customer quotation conversion, partial returns, workshop and remaining mandatory SRS work are still pending; first obtain positive sales posting acceptance using authorized business data and the existing named DB. Do not infer acceptance from empty-table reconciliation.

## Customer quotation — independent print asset batch
Base `48c8437`. Original SRS sections 31.1–31.2 reviewed. Added a separate quotation A4 RDLC and typed XSD based on the existing invoice layout, with SKU/barcode, validity, status, vehicle, approval, notes, terms and separate line/quotation discount and VAT totals. No invoice/payment-specific data source; no posting logic or calculations in the template. Static source contract checks: 15/15 (reproduce with `node Tools/Test-QuotationReport.cjs`). Added `Tools/Test-QuotationReport.ps1` for EN/AR in-memory PDF rendering; not executed because local .NET SDK is unavailable. Report assets intentionally not embedded or routed yet; no user-facing release, no schema migration or financial code change. No SRS grade promoted. Next: verify local migration history/backup, implement quotation persistence and atomic approved snapshot conversion with existing invoice posting, connect report to authorized quotation snapshot, run Release, SQL/browser and renderer tests. Full quotation and partial sales return remain pending.

## 7 December — Cloud and barcode evidence
Cloud run 47758937637 passed Release (0 errors, 0 compiler warnings), 64 source/static checks and 26 synthetic PDF renders. Section 31 quotation template now renders in both languages; section 44 synthetic invoice rendering available, but physical printing and end-to-end acceptance still outstanding. Barcode lookup regression corrected with 8/8 async DOM-double cases; actual scanner and live browser remain unverified. No section grades changed; 41.1% source estimate and historical 4.4% strict acceptance unchanged.

## 7 December — customer payment receipt printing
Prior cloud run 47761152547 completed successfully (98 checks). Added separately permission-controlled CustomerAccounts.Print, branch/customer-scoped posted numbered receipt/reversal PDF action from customer ledger, A4 RDLC and typed XSD, bilingual labels, original invoice/receipt reference, amount, posting user, reversal/return status and print audit. No new payment or stock posting, migration or database changes. Initial invoice tenders and aggregated sales refunds are not standalone numbered receipts and continue through invoice printing. Existing receipt posting and redirect unchanged. Added eight synthetic PDF rendering and two invalid-record checks to CI. New Release/render execution pending; authorized SQL/browser and physical printing remain blocked. No SRS grade promotion.

## 7 December — quotation production renderer foundation
Prior receipt workflow 47763125994 completed successfully (108 automated checks). Added typed immutable quotation print snapshot and production QuotationPdf renderer using embedded existing A4 RDLC/XSD. Validates line/header KD amounts, date range, status and customer metadata and prints supplied persisted snapshot values without allocating discounts or changing prices. Upgraded synthetic test from raw template rendering (2 cases) to production renderer (12 bilingual/status PDFs and 20 valid/invalid snapshot checks). No database migration, route, menu, quotation save/approval/conversion or financial posting implemented. No discount allocation, approval policy or expiry default chosen. SQL metadata and authorized positive posting remain unavailable. New cloud run pending. No SRS grade change.


## 7 December — Job workflow and inspection source checkpoint
Sections 9,10,11,12,33 now partial: intake, estimate, approval, technician, controlled transitions and detailed inspection plus bounded PNG photos are implemented in source. Section 13/35 parts issue and combined billing remain pending. Prior strict 2/45 acceptance is historical; no current full-system percentage certified. Section 7 initial development setup defaults username 2830 and fills missing print profiles without changing existing data; true configurable currency and additional invoice/printing rules remain partial. Live SQL, all three mode workflows and physical printing not yet verified.

8 December Phase 02 increment: SRS 31.7 supplier statement now has source implementation for recorded transactions only (A4 landscape and date range); 31.5–31.6 remain partial because master opening balances, approved adjustments, advances and partial returns are absent. No new strict acceptance count.

SRS 31.7 supplier payment history source added as a filtered statement using existing posted payment/reversal rows and same report renderer. Runtime acceptance pending.

SRS 31.6–31.7: supplier posted balance summary and supplier-wise physical stock purchase report source added; master opening/settlement and partial return rules still missing. No full supplier module completion asserted.

SRS 8.3/15/43 — POS subtotal, discount, taxable and VAT preview and frequent keyboard shortcuts added to current source. No change to sales posting or return allocation; partial returns, configurable customer/mobile, printer acceptance and whole-module live verification remain incomplete.

SRS 8.4/22.2 — filtered current stock/low/out/over and movement PDF source added using shared A4 landscape layout. Existing quantities and movement rules unchanged. Stock valuation, partial returns, garage parts issue and actual report/SQL acceptance still pending.

Garage job card search/status/date filters, read-only part availability and estimate PDF source added. SRS 13/23.3 parts issue, combined billing and delivery remain incomplete; no overall module acceptance claimed.

Part 1 SRS sales customer name/mobile mandatory/optional: implemented branch-level setting and database enforcement with OFF defaults, applicable when Customer enabled. Live SQL/browser acceptance pending; partial return, costing, settlements, closing and other requirements remain open.

SRS 31.8 — customer statement, payment history and refund history page/export implemented for actual posted activity. Not master opening balance, advance or adjustment; live acceptance pending.

SRS 8.3/15: item-wise/quantity-wise/multiple sales returns, original-tender refund allocation, return documents and linked financial/stock reconciliation implemented in source candidate. Actual SQL migration and live transaction tests outstanding; no production acceptance claim. Purchase partial returns, costing and garage billing still pending.

## 8 December 2026 — job parts issue checkpoint

- Commit `d16d879` integrates the approved job estimate parts with one stock issue voucher per job. Manual issue is available in Under service / Waiting for parts; AutoDeductParts enables issue on completion. Existing stock permission and negative-stock settings apply; the job rowversion and unique link protect against double posting.
- Linked vouchers are not independently reversible; issue correction, unused-part return, partial issue and separate requisition are not implemented by this checkpoint. Service/combined invoicing must consume the existing issue link and must not deduct those quantities again.
- SQL acceptance script: `Database/26_JobPartsIssueAcceptance.sql` (disposable acceptance database only). Source contract is included in `Tools/Test-SimpleDatabase.ps1`. Real SQL, role-specific and browser acceptance are not asserted here.
- Service billing, combined billing, payment and vehicle delivery, partial purchase return, valuation, supplier opening/settlement, closing and remaining reports remain open. The original section-weighted score is historical and has not been recalculated.

## 9 December 2026 — Part 1 scoped source update

- SRS purchase workflow / document printing (8.2, 31): purchase quotation, order, GRN, invoice and full return bilingual PDF; supplier price comparison by saved quote line, dates, status, product and optional supplier. Full purchase return is still the existing whole-invoice path; no partial purchase return or settlement implementation in these commits.
- SRS supplier accounts (31.5–31.7): supplier payment and correction PDF from posted ledger entries. Existing ledger/statement/aging remain; master opening balance, advances, allocations and adjustments are not completed.
- SRS expenses: details and posted expense/reversal vouchers with explicit print permission.
- SRS reporting (22): fast/slow ranked movement by net sold quantity per unit snapshot and cashier payment collections by actual posting user/method. Net return quantities and refunds/corrections use their actual posting dates. No arbitrary fast/slow cutoff, financial valuation, or cash drawer reconciliation claim.
- SRS printing and security (40–45): reuse existing RDLC/company/branch rendering and print audit for documents, gated by existing module/branch access and new document-specific print grants; actual devices and full workstation configuration remain pending.

Evidence: e54210e CI 48236801030 succeeded including 38 new renderer checks. Cashier 1a004f4 has four further cases authored, execution pending at authoring. All affected original sections remain partial until their outstanding functions and acceptance are resolved. Historical section-weighted percentages are not recalculated. No Garage-specific development or production database changes.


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


## 10 December — source increment: bulk duplicate feedback and technician performance
SRS 40/43/44: bulk product import identifies an existing item by SKU/name and independently identifies duplicate SKU and barcode row numbers. Invalid required master codes receive explicit row errors; the existing all-or-nothing transaction, text cells, pricing and stock behavior remain unchanged. SRS 21/22: branch-scoped technician performance report uses closed work sessions and the recorded technician, counts distinct worked jobs, clips duration to Kuwait date boundaries, provides bounded paging, technician filter and separately authorized bilingual RDLC/CSV outputs. No new migration or database changes. No estimated hours, payroll, commission or open-session time is fabricated. Local Release/SQL/browser tests are unavailable in this editing environment; GitHub CI and populated acceptance must be checked. Remaining commission, assigned-job access, full profitability, warranty, specialized service flows, notifications and other common SRS gaps are not closed by this increment.


## 10 December — warranty cancellation (migration 48)
Adds distinct audited cancellation of pending claims and approved claims only when the linked repeat job was cancelled without any invoice, stock issue or recorded work. Requires the existing supervisor permission, branch scope, rowversion, serializable transaction and sales application lock. Retains original approval/repeat job references and cancellation actor, time and reason. Cancelled claims do not block another eligible claim or a financial return; closed and active claims still protect the covered line. Existing records and prior migrations are unchanged. Updated read-only migration/reconciliation checks and offline SQL-generation contract, including the technician-hours conversion assertion. Processed warranty correction, free repairs/replacement, parts-specific warranty and warranty accounting remain incomplete. New local migration and SQL concurrency acceptance are not executed here.


## 10 December — category revenue and technician dashboard
SRS 21/22/36/39: separate posted service and labour net revenue by currently enabled service master category, using the same original-rate and cumulative return allocation as the all-workshop report. The report explicitly excludes parts because existing job parts have no unique service-category allocation; historical service reclassification follows current master settings, not an invented historical snapshot. Bilingual PDF/CSV and existing report permissions apply. Today's closed technician hours dashboard uses the same interval-clipped query as the new performance report. No new schema changes. Build, report rendering and populated SQL reconciliation need verification; category profit and historical cost/assignment policy remain open.


## 10 December — assigned technician login (migration 49)
Adds nullable unique technician-to-user mapping with restrictive FK and administrator-only, audited, rowversion-checked link/unlink UI and bounded account search. Only the current Technician role can use the dedicated branch-scoped My Jobs/My Work area, and only with active mapped technician and explicit JobCards.View/Edit grants. Technician role is denied all generic job, financial, master, report and reference endpoints, even if accidentally granted broader permissions. Own-job service start/wait/resume/complete and work timers reuse the existing locked SQL procedures, which independently check the active mapping and restrict allowed actions. Technician completion cannot auto-post stock; authorized stock users must issue remaining parts first. Existing supervisor workflows and audit history are retained. No fake accounts, data reset or seed. This is a restricted assigned-work workspace, not a new billing system. Actual SQL/browser concurrency, specialized inspection/update features, technician costing, commission and payroll remain open. Added migration and offline contract checks, not live SQL acceptance.


## 10 December — specialized service check records (migration 50)
SRS 32: eight categories (general, mechanical, electrical, AC, tyre, battery, body/paint and detailing) now record immutable initial findings and final test outcomes with category-specific guidance, actual readings/units, operator/time, branch and assigned-technician authorization. Common job workflow requires latest passing final tests for new jobs only, plus before/after diagnostic scan records for diagnosis jobs. Existing mobile dispatch checks retained. No new billing, stock or accounts engine; no historical checks fabricated. Existing jobs are grandfathered to preserve business workflow. This is a shared service-specific inspection/test foundation, not full structured measurement, booking, maintenance reminder, battery core/warranty or every specialized feature. Local SQL/browser and new CI acceptance pending.


## 10 December — service booking (migration 51)
SRS 32.1, 32.2 and 32.10: branch-scoped General Service and Wash/Detailing appointment list, future Kuwait date/time, customer/vehicle/service reference selection, request notes, rescheduling and audited cancellation with rowversion and permissions. One active appointment per vehicle/branch/time. Booking conversion uses ordinary intake form and atomic SaveJobCard procedure with original customer, vehicle and booking version, unique job link and no duplicate conversion. Request service and notes appear on linked job; actual estimate uses ordinary approved service selection, no advance/stock/revenue posting from booking. No fake appointments. Periodic scheduling and external reminders remain separate gaps. Build, live booking and migration acceptance pending.


## 10 December — direct labour cost and common dashboard correction (migration 52)
SRS 9.3/21/22: admin-only audited hourly rate (nullable, explicit zero permitted), snapshot at actual session start, old/unknown rates never backfilled. Branch/date technician direct labour cost report with known subtotal, unknown session count, nullable full cost, separately gated PDF/CSV. Operational recognition on session closure; no payroll, commission accrual or cash/expense posting and no claim of total garage profit. Common dashboard now labels all posted net sales correctly and shows separate actual part-line sales only when Spare Parts is enabled. Booking compiler fix included in preceding commit. Build and live SQL/browser acceptance for current head pending.

## 10 December — periodic maintenance and in-app reminders (migration 53)
SRS 32.2: delivered general-service job can record next service date and/or KM, with one open plan per vehicle/branch, notes, rowversion and audit. Due when either Kuwait date or last recorded vehicle KM is reached. Branch reminder list and dashboard count; prefill ordinary booking without treating booking as completed service. Close only against later delivered general-service job for same customer/vehicle/branch, or approved cancellation with reason. Existing records unchanged; no invented historical plans or mileage. No external notification provider delivery; WhatsApp/SMS/email, remaining warranty/commission/profit and other gaps are still open. CI and live migration acceptance pending.

## 10 December — product warranty terms and commission/direct margin (migration 54)
Product administrator sets warranty days; future posted product lines snapshot terms when SpareParts/Sales/Warranty enabled. Register distinguishes retail posting start and workshop handover start, marks returned lines for review and preserves original invoices. No free replacement or claim stock/cost posting. Technician administrator selects net labour or net service+labour commission percentage basis. Future invoice snapshots assigned technician and configured basis/rate only when no other technician has recorded time. Job cohort direct margin uses posted net revenue after returns, actual net parts cost and closed-session rate snapshots; unknown costs remain unknown. Calculated commission displayed separately; no financial payable/payment, overhead or warranty expense allocation. Bilingual screens, PDF/CSV for direct margin, branch/action permissions and source tests. Actual SQL/browser and CI verification pending. Full commission posting, net profit, replacement/core tracking, notifications, vehicle-off, specialized features and final common verification are not complete.


## 10 December — part warranty claims and stock replacement (migration 55)
One active claim per captured invoice line, quantity up to sold amount, no original returns and valid coverage when reported. Authorized approval/rejection/cancellation, rowversion and branch checks. Approved same-product free replacement requires recorded defective/old battery identity, replacement identity and physical receipt/hand-over confirmation, sufficient stock even with negative stock enabled. Existing PostStockVoucherCore posts one stock-out at carrying cost; no new sale, revenue, VAT, payment or refund. Defective part is recorded in claim custody notes, not returned to sellable stock. Linked reversal requires return of sellable replacement and release of defective item; uses existing exact-cost stock reversal, and generic reversal is blocked by trigger. Active claims block refund of original line until cancelled/rejected/reversed. All within the stock-then-sales locks and transaction; duplicate tokens and rowversion protect submissions. Cost display is separately permission gated. Bilingual claim detail and reconciliation/source-contract checks. No separate core inventory valuation/disposition workflow, multiple simultaneous claims per line, cross-product replacement or free-service invoice posting; these remain outside this increment. Actual SQL/browser acceptance pending. Commission accounting, complete net profit, notifications, vehicle-off, specialized service gaps and printing/localization/feature acceptance remain pending.


## 10 December — operational commission payable, payment/reversal and assigned diagnosis (migration 56)
Single-technician snapshotted percentage basis reused; candidate calculation net of actual service returns. Approval records a positive operational payable with audit and unique active invoice; unpaid approval can be cancelled. Payment and actual recovery reversal use extended existing PostExpense transaction, expense numbering, payment/category validation, permissions, duplicate tokens and rowversion; linked payments cannot be reversed from generic expense screen. No funds transferred by software. Cash book uses existing expense records, not duplicate cash postings. Service returns require cancellation of unpaid approval or actual recovered payment reversal before return, followed by new approval of recalculated amount. This is operational commission accounting, not general ledger/payroll or multi-technician/fixed commission. Assigned technician diagnostic records now use existing shared UI with independent SQL assigned-job/active-role guard. No OBD integration. Read-only reconciliation and offline contract checks added. Actual local SQL/browser and latest CI pending. Net profit including overhead allocation, free service, core disposition, vehicle-off, post-delivery correction, remaining specialized fields and common verification still open.


## 10 December — battery core custody and disposition (migration 57)
SRS 32.8: separate physical custody register for old battery returns from approved/delivered battery service jobs or replaced battery warranty claims linked to battery-service jobs. Whole quantities, unique held identity/tagged batch, custody location, actual physical receipt and disposition confirmation, branch authorization, rowversion, duplicate prevention and audit. Recycling/disposal, supplier return and customer release update custody; no sellable stock or financial proceeds created. Warranty reversal releases held linked core automatically and refuses if already disposed or released. Standalone retail battery core receipt without battery job and separately valued salvage/supplier credit still require explicit workflow; not claimed. Read-only reconciliation and source contract added. Live SQL/browser acceptance pending.


## 10 December — no-charge covered warranty service (migration 58)
Approved service-only warranty claim may designate a new draft repeat job containing exactly the original covered service within sold quantity. Approval snapshots full discount to zero net/tax, locks estimate, preserves original sale, and forbids paid invoice. Normal service/assigned technician/specialized checks/quality workflow remains; authorized handover at Ready status requires passed QC, no open work, no parts or original returns, records receiver/time, sets Delivered and closes claim atomically. Bilingual no-charge service handover PDF is not a sales invoice or receipt. No false payment, revenue, VAT, stock or advance allocation. Recorded technician time remains available for cost reporting; separate warranty costs/net profit allocation still needed. Existing paid repeat jobs retain existing behavior. Actual local SQL/browser and CI pending.


### Optional vehicle jobs — 10 December 2026
- Vehicle Management OFF supports customer-only Job Cards without dummy vehicles; vehicle, KM and fuel are nullable together. Existing vehicle-linked records remain intact.
- Vehicle-specific inspection, service history, booking and maintenance are gated by Vehicle Management. Core estimate, work, service checks, quality, billing, handover and warranty procedures support customer-only jobs. Vehicle Management ON requires valid vehicle details for new jobs.
- Migration 59 reviews current procedure definitions and fails atomically on unexpected vehicle gates. Release/static contract and local SQL/browser validation are separate; no live acceptance is claimed.


- Technician workload: current branch active-job counts by assigned technician, specialization, queue, service, waiting parts, finishing and running timers. Uses live records, not estimated capacity or cross-branch workload. Manual assignment remains authorized supervisor action.


- Workshop invoice-cohort contribution now separately includes approved commission (paid or payable once), warranty replacement carrying cost net of linked reversals and delivered free-service recorded labour. Missing/unapproved commission or unknown warranty costs propagate unknown. No arbitrary overhead allocation or double expense posting; unallocated/general overhead remains outside contribution, so full branch net profit is not yet represented.


## 10 December — linked physical return after workshop delivery (migration 60)
Financial return remains the existing SalesReturn workflow; it does not restock workshop parts. An authorized physical correction on its posted return document restores only inspected sellable parts, bounded by both the remaining credited line and original issue quantities. Uses original issue cost allocation, existing stock transaction, separate unique voucher/token, branch permissions and audit. Original invoice, payment, estimate and delivery are unchanged; delivery reversal is blocked after physical correction. Job margin/reconciliation include actual linked return cost. Additional charges/missing issues and incorrect-product substitutions still require linked supplementary workflow. No live SQL execution or acceptance claimed.


## 10 December — garage expense classification and operating cohort net (migration 61)
Authorized accountants classify actual original expenses as specific workshop invoice, general garage overhead, non-garage, or already counted cost. A partial garage amount is permitted; remaining amount explicitly non-garage. One active classification per expense, audit/revoke/reclassify; original expense and payment unchanged, reversed expense offsets attribution and linked commission expenses are excluded. Report includes attributed job expenses, classified overhead, unclassified totals and operating net only when costs/classifications are known. Invoice-date cohort with all later returns/reversals to date; not an accrual-period statutory P&L. No automatic salary/overhead allocation, arbitrary per-service cost splitting or false zero cost. CI and live SQL/browser acceptance must be checked separately.


## 10 December — structured service-line checks (migration 62)
Existing shared job checks now select actual estimate service line and fixed bilingual component/task. General, mechanical, electrical, AC, tyre, battery, body/paint and wash/detailing each expose their relevant structured measurements and units, with typed JSON snapshots validated in MVC and SQL; optional inapplicable readings retain explicit notes. New jobs require initial/final passing checks per line and checked component, diagnosis after-scan for each initially scanned system. No changes to old job records or price/stock posting, no invented hardware integration. Mobile dispatch retains existing workflow; extra charge categories and module-specific print acceptance remain open. Existing jobs keep original completion gate, but new records use actual line/component. Live SQL/browser validation pending.


## 10 December — notification consent, channel configuration and queued HTTPS integration (migration 63)
Admin-only branch channel settings and customer per-channel consent; all supported event candidates derived from actual business records. Automatic new booking/estimate/ready/delivery/invoice/receipt/free-handover notices; maintenance, payment reminder, upcoming warranty expiry and low stock require manual confirmation. Idempotent HTTPS gateway adapter for WhatsApp, SMS and email, bounded worker, retry and current eligibility checks, failure history, accepted state distinct from delivery. No secret, live provider or approved vendor templates supplied. External gateway setup/contract and limitations in NOTIFICATION_SETUP.md. Delivery receipt webhook and live delivery verification are still pending; no message sent. Bilingual forms, source contracts and recipient checks; SQL/browser acceptance remains pending.


## 10 December — mobile call-out/travel/on-site charge classification (migration 64)
Mobile service master requires an explicit charge type on save, and a trigger snapshots type on new estimate lines, including package lines. Existing records are not backfilled; old unclassified mobile charges remain unclassified. Used services cannot move categories via master edit. Mobile-dispatch financial report uses original estimate snapshots and posted invoice / return dates, separates service charge types, other services, labour and parts, excludes VAT, supports existing CSV/PDF export and module/branch permissions. No additional billing, stock or payment posting. Live SQL and browser acceptance remain outstanding.


## 10 December — operational feature dependencies
Central feature normalization and matching settings UI disable incompatible child flags while preserving independent major switches. Settings save is serializable and rejects disabling service categories needed by active jobs/bookings, approval with pending approvals, technician assignment with open sessions, or inventory/parts with open job parts. Entire workshop can be suspended without deleting records; reactivation requires the categories needed by outstanding jobs. All flag changes continue through existing audited settings save. No migration or business-record edits. No live SQL/browser acceptance claimed.


## 10 December — linked supplemental workshop work (migration 65)
Delivered job details allow additional work linked to the original posted invoice. A posted workshop part credit permits one non-cancelled linked replacement job per credited return line. Reuses normal Job Card intake/approval/inspection/parts/billing/delivery; same branch and customer, matching vehicle when enabled, separate reason, original credit and invoice immutable, no duplicate refund/stock receipt. Existing physical sellable return is separately confirmed. Delivery reversal is blocked while linked non-cancelled work exists. New invoice is independently calculated; no automatic zero-price replacement or transfer of old payments. Local SQL/browser tests not yet executed.


## 10 December — remaining development delivery
Job intake captures enabled service requests with duration snapshots and optional expected completion, complaint setting, request-to-estimate integration and actual advance/payment summary. Combined operating-profit report reuses workshop margin and retail actual cost, with authorized branch/mode filters and unknown-cost gating. Shared service reports expose ten enabled category options, actual structured checks, diagnostic records, maintenance, parts, warranty/core and photo/package references, mobile dispatch and financial data, with bounded export. Job-level parts and payments are not assigned to individual modules. Notification acceptance and authenticated optional delivery polling are distinct; credentials and vendor adapter deployment remain external. Historical package-specific prices cannot be reconstructed; shown only recorded codes and service estimate amounts. No Phase 3 testing or live SQL/provider execution performed. Development checks and local database upgrade remain to be verified.

## 12 December — current development delta (not full live acceptance)
| SRS | New source and verification scope |
|---|---|
| 22, 31, 36, 40–44 | RDLC border repair; run 48934849792 passed Release, source contracts and synthetic bilingual PDF suites including job/inspection, customer-only and stock voucher. Additional commission, maintenance, custody, warranty and workload exports are source changes; latest CI and live endpoints require verification. |
| 32.8 | Standalone retail battery core linked to posted eligible PCS sale line (migration 70), independent of Garage activation, physical receipt/disposition and PDF; no financial salvage or supplier credit. |
| 6, 9.2, 32.8 | Sequential same-product partial warranty claims within original quantity and expiry (migration 71). Retains original return/reversal protections and stock cost rules. |
| 32–36 | Saved specialized checks PDF per enabled category for eight structured categories, plus existing diagnosis and mobile documents; 16 new synthetic bilingual rendering cases. |
| 19–20, 27, 43 | Additional branch/action checks for custody, warranty and category reports; compact report information; expanded read-only responsive audit including all ten service reports. |
No full-system completion percentage is certified. Both new migrations and populated end-to-end workflows still require real SQL Server/browser acceptance. External notification gateway, physical printers/scanners and optional diagnostic/GPS hardware require external configuration. Multi-technician/fixed commission and financial battery salvage policy are not defined by the SRS and have not been invented.

## 12 December — explicit specialized service tasks (migration 72)
Added 12 bilingual task choices: periodic maintenance, brake pads, electrical inspection, AC inspection/refrigerant check, tyre repair, damage assessment, full painting/paint matching, polishing and interior/exterior detailing. Forward migration extends only the existing RecordJobServiceCheck component allowlists with guarded replacements; existing component codes, measurements, authorization and workflow remain unchanged. Added offline catalog/migration contract checks; live SQL/browser verification pending.
