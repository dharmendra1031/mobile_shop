# Local performance baseline

Filtered product running ledger, isolated SQL Server fixtures, one authenticated Chrome client, 10 warm-ups and 100 measured requests. HTTP average 12.034 ms, P50 11.082 ms, P95 18.035 ms, max 40.210 ms. Paired server average 8.955 ms, P50 8.079 ms, P95 12.495 ms, max 37.252 ms. The server P95 was above 10 ms. No large-volume acceptance claimed.

## 6 December 2026 isolated QA baseline

Local SQL Server, Release build, authenticated pages, one client, ten warm-ups and 100 sequential measured requests per route. Values are milliseconds.

| Route | Measurement | Min | Average | P50 | P95 | Max |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Products | HTTP | 6.659 | 9.247 | 8.359 | 11.455 | 26.803 |
| Products | Server | 5.825 | 8.231 | 7.432 | 10.477 | 25.840 |
| Inventory ledger | HTTP | 6.662 | 10.056 | 8.615 | 21.173 | 41.198 |
| Inventory ledger | Server | 6.112 | 8.665 | 7.757 | 14.175 | 29.645 |

Both server P95 results exceeded 10 ms. These are single-client results on QA fixtures, not a large-dataset load test.

Administration phase 2 measured the authenticated Operations Settings page against the isolated SQL database over localhost with 10 warm-ups and 100 measured HTTP requests. Min 7.352 ms, average 11.858 ms, P50 10.432 ms, P95 21.749 ms, max 31.823 ms. This is HTTP round-trip timing. Server-only duration for this route was not captured.

Administration phase 1 measured the authenticated Login History screen over localhost on the isolated SQL instance. After 10 warm-ups, 100 HTTP requests had min 5.583 ms, average 8.711 ms, P50 7.498 ms, P95 15.481 ms and max 41.975 ms. Server-only duration was not recorded for this route.

Authenticated Products list with an empty product table, SQL Server on the same Windows machine, Release build, 10 warm-ups and 100 sequential HTTP requests. The following measurements include the complete response and localhost client overhead.

| Measurement | Min | Average | P50 | P95 | Max |
| --- | ---: | ---: | ---: | ---: | ---: |
| HTTP round trip | 5.212 ms | 8.362 ms | 6.392 ms | 16.841 ms | 89.234 ms |
| ASP.NET Core request pipeline | 4.575 ms | 7.590 ms | 5.759 ms | 15.884 ms | 88.197 ms |

These are paired results from one run with built-in request-duration logging. Server P95 exceeded the 10 ms objective. A separate HTTP-only run recorded a P95 of 8.948 ms. SQL durations and the cause of the higher-latency requests were not isolated. High-volume datasets, concurrent users and transactional actions have not been benchmarked.

## Branding and numeric-ID candidate

No new timings were measured. The request-scoped Branding service loads a small projection of company fields and module flags; it does not fetch image bytes during ordinary layout queries. The logo endpoint fetches bounded PNG bytes separately. Verify the additional queries and real browser/HTTP latency with populated test data; prior measurements do not certify this revision.

Current master-prompt update: removed normal-startup DB DDL/seed/migration queries. No new per-request startup guard. Barcode generation and rendering use local JavaScript, no network calls for bars and no extra dependency. New warm latency/P95, browser and SQL results NOT MEASURED; previous measurements remain historical.

## 6 December 2026 — RDLC renderer

Windows Release build, one synthetic purchase group, sequential in-process rendering with 10 warm-ups and 100 measured PDF renders.

| Scope | Min | Average | P50 | P95 | Max |
| --- | ---: | ---: | ---: | ---: | ---: |
| RDLC PDF rendering (ms) | 129.551 | 204.225 | 204.245 | 258.463 | 286.723 |

This measures template and dataset loading and PDF creation. The 10 ms objective was missed. HTTP and SQL response timings, concurrent rendering, and the 500-group maximum were not measured. The live configured module flags blocked successful end-to-end report requests.

The supplemental schema audit runs only when an operator invokes the SQL verification script. It added no application-request work. No new latency samples were collected.

Sales source candidate uses existing indexed product lookup, bounded 20-row references, 50-row invoice/ledger pages, one transaction posting and one combined sales/collection dashboard query. No measured new timings; prior P95 258.463 ms applies only to the previous FinancialSummary synthetic renderer. New invoice rendering, populated queries, concurrent posts and hot-path P50/P95 NOT MEASURED.
## Sales history — localhost Release

The authenticated /Sales prefix-search page ran on the current database with zero invoices. Chrome Playwright HTTP client and ASP.NET Core request logs measured the same 100 sequential requests after 10 warm-ups.

| Timing (ms) | Min | Mean | P50 | P95 | Max |
| --- | ---: | ---: | ---: | ---: | ---: |
| Server request pipeline | 5.285 | 6.941 | 6.631 | 9.223 | 16.653 |
| HTTP round trip | 7.593 | 9.883 | 9.523 | 12.358 | 19.463 |

Server P95 met the 10 ms objective in this empty-data run. Populated, write and concurrent performance were unavailable under the existing single-database acceptance constraints.
