# Responsive UI review candidate

Inventory filter follow-up: 30 live Chrome layout checks passed for Ledger, History and Current Stock, in English and Arabic across five viewport sizes ranging from 320×480 to 1280×800. Browser print emulation confirmed preview controls are hidden in print output. A physical printer was not used.

## Actual Chrome run, 6 December 2026

700 viewport/layout checks passed across 98 authorized page visits in English and Arabic, plus both login directions. Tested 320–1600 CSS pixels wide and 480–900 high at seven viewport sizes. No page-level overflow, off-screen tested actions, or uncaught browser errors were found in this sweep. The approved WebP returned HTTP 200 and displayed on the actual login page. Verified Enter-to-password, password visibility, Select2 branch search and Enter selection, and actual login. Tested module changes with the admin and confirmed the expected direct-route access for Products, Garage Services and Inventory in all three configurations. Native touch, zoom, mobile keyboards and exhaustive validation translation remain unverified.

Shared CSS, login CSS, navigation drawer and Select2 sizing updated. The approved navy/orange automotive identity and existing dynamic login fields are retained. No database, authentication, permission, posting or controller changes.

Source changes are not equivalent to a live browser acceptance result. Run a Release build and test actual MVC routes using an isolated SQL database, both languages, long text, keyboard/touch, browser zoom and continuous viewport resizing. The future business transaction pages do not yet exist.

The approved photographic asset is not yet tracked in Git. Place the supplied automotive-login-hero.webp in wwwroot/images; the existing SVG is the intentional fallback. Test the final asset in the running login screen before accepting visual equivalence.

Login refinement: the supplied photo is intended to meet the left panel edges with a navy blend and orange lower accent; centered company identity and input icons match the approved visual direction while preserving dynamic data, real Select2 and existing login fields. No unsupported password-reset link is added. Exact visual match requires the actual WebP asset and local browser verification.

## Follow-up: responsive browser fixture checks
- Actual Chromium/Playwright layout fixture test using reproduced shared/login rules, long unbroken company/master values, a wide table, transaction action buttons, and both LTR/RTL. Swept 300–1900 CSS px width at 80 px intervals and three heights (400, 650, 900), on login and workspace fixtures: 252 cases before and 252 after.
- Before: 99 cases failed at least one of page overflow, action horizontal reachability, narrow login form placement or RTL username icon padding. After the targeted rules: 0 failures on those checks. These are synthetic HTML layout fixtures, not rendered Razor routes or real Select2 integration tests.
- Changes: narrow login form appears first; artwork remains available below it; matched hero negative margins to actual fluid padding; wrap long brand/navigation labels; correct RTL username icon padding; compact short-height forms; bound controls; responsive Select2 result height using visual viewport; native dialog dropdown parent; restore navigation focus when resized.
- Actual application route smoke helper: Tools/check_responsive.py (optional dev-only Playwright; no application packages). It measures page-level overflow and action horizontal reachability across configurable viewport sweeps after manual sign-in. It skips inaccessible routes and does not claim manual touch, real keyboard, print, data validation, or full Select2 acceptance.
- Live MVC Release/SQL and browser route tests remain pending: this environment has Chromium but no .NET SDK or access to the user's local Windows SQL Server or private repository via direct git checkout. Future transaction screens still require implementation and their own acceptance. No new SQL migrations or business logic changes.

Inventory uses shared responsive-grid, form-grid, table-scroll, transaction-actions and Select2. Added inventory routes to smoke helper. Actual Razor rendering, dynamic row interaction, RTL, short-height and mobile acceptance pending; no new fixture or live browser pass claimed.

Purchase screens reuse the existing form-grid, responsive-grid, table-scroll, transaction-actions and shared Select2 initialization; added purchase paths to the optional smoke helper. Actual Razor/browser resize, mobile keyboard, RTL and accessibility tests for these new routes remain pending.

New receipt editor uses existing responsive form grid and local table scroll, both directions, with receipt history added to smoke routes. Actual receipt rendering and touch/keyboard validation pending.
Billing screens reuse shared form/grid/table-scroll/pager and Select2. Added invoice history, payables and ledger routes to optional responsive helper. Actual posted invoice/payment forms and both-language layout tests pending.
Purchase return confirmation and payment-reversal controls use existing form and table components; actual narrow-width, RTL and keyboard acceptance pending.
Expense forms reuse shared form-grid, table-scroll, pager and Select2. Actual English/Arabic render, touch, keyboard and resize acceptance pending.