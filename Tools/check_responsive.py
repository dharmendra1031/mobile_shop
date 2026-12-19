"""Read-only browser layout smoke test. Optional developer dependency: playwright.

Run: python -m pip install playwright
     python -m playwright install chromium
     python Tools/check_responsive.py http://localhost:5000
Sign in manually in the opened browser; no credentials are saved by this script.
Use an authorized development account. It never submits business forms or creates a database; only language switching is posted.
"""
import argparse
import json
from pathlib import Path
from urllib.parse import urljoin, urlparse
from playwright.sync_api import sync_playwright

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("base_url")
parser.add_argument("--output", default="responsive-results.json")
parser.add_argument("--strict", action="store_true", help="Fail when any requested route or language is skipped; enable all relevant modules and permissions first.")
parser.add_argument("--min-width", type=int, default=300)
parser.add_argument("--max-width", type=int, default=1900)
parser.add_argument("--step", type=int, default=80)
parser.add_argument("--min-height", type=int, default=400)
parser.add_argument("--max-height", type=int, default=1000)
parser.add_argument("--height-step", type=int, default=200)
args = parser.parse_args()
if min(args.min_width, args.min_height, args.step, args.height_step) <= 0 or args.max_width < args.min_width or args.max_height < args.min_height:
    parser.error("Invalid viewport range.")
base = args.base_url.rstrip("/") + "/"
origin = urlparse(base)
checks = []
routes = ["/Account/Login", "/", "/Masters", "/Products", "/Products/Edit", "/Customers", "/Customers/Edit", "/Suppliers", "/Suppliers/Edit", "/Vehicles", "/Vehicles/Edit", "/Technicians", "/Technicians/Edit", "/GarageServices", "/GarageServices/Edit", "/Users", "/Users/Edit", "/Roles", "/Roles/Edit", "/Branches", "/Branches/Edit", "/Company/Edit", "/Settings/Modules", "/Operations", "/Account/LoginHistory", "/Account/ChangePassword", "/Inventory", "/Inventory/Create", "/Inventory/History", "/Inventory/Ledger", "/Purchase", "/Purchase/Index?kind=Order", "/Purchase/Edit", "/Purchase/Edit?kind=Order", "/Purchase/Receipts", "/PurchaseBilling", "/PurchaseBilling/Payables", "/PurchaseBilling/Ledger", "/Sales", "/Sales/Create", "/Sales/Accounts", "/Sales/Ledger", "/Sales/Statement", "/SalesQuotations", "/SalesQuotations/Edit", "/ProductTools/PriceChecker", "/ProductTools/Bulk", "/Expenses", "/CashBook", "/PartyAccounts", "/Advance", "/JobCards", "/JobCards/Create", "/JobCards/Bookings", "/JobCards/BookingEdit", "/JobCards/Maintenance", "/JobCards/WorkshopReport", "/JobCards/TechnicianPerformance", "/JobCards/TechnicianWorkload", "/JobCards/DispatchReport", "/ServicePackages", "/ServicePackages/Edit", "/Warranty", "/PartWarranty", "/BatteryCores", "/BatteryCores/Retail", "/Commission", "/JobMargin", "/BusinessProfit", "/CostReports/Valuation", "/CostReports/Profit", "/CostReports/TechnicianCost", "/Notifications", "/Reports/Index?kind=daily-sales", "/Reports/ProductMovement?mode=fast"] + [f"/ServiceReports?module={i}" for i in range(1,11)]

def check_page(page, route, language):
    for width in range(args.min_width, args.max_width + 1, args.step):
        for height in range(args.min_height, args.max_height + 1, args.height_step):
            page.set_viewport_size({"width": width, "height": height})
            result = page.evaluate("""() => {
                const root = document.documentElement;
                const controls = [...document.querySelectorAll('.form-actions button,.form-actions a,.transaction-actions button,.login-submit,.menu-toggle')];
                const outside = controls.filter(e => {
                    if (!e.getClientRects().length || e.closest('.table-scroll')) return false;
                    const r = e.getBoundingClientRect();
                    return r.left < -1 || r.right > root.clientWidth + 1;
                }).map(e => e.textContent.trim() || e.id);
                return {overflow:Math.max(0,root.scrollWidth-root.clientWidth),outside};
            }""")
            checks.append({"route":route,"language":language,"width":width,"height":height,**result})

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(headless=False)
    page = browser.new_page()
    page.goto(urljoin(base, "Account/Login"))
    check_page(page, "/Account/Login", page.locator("html").get_attribute("dir"))
    page.set_viewport_size({"width":1200,"height":800})
    input("Sign in with an authorized development account, then press Enter here: ")
    if not page.locator("#workspace").count():
        raise SystemExit("Authenticated workspace not found.")
    skipped = []
    for language in ("en-KW", "ar-KW"):
        page.goto(base)
        chooser = page.locator(f'.language-chooser button[value="{language}"]').first
        if chooser.count():
            chooser.click()
            page.wait_for_load_state("domcontentloaded")
        direction = page.locator("html").get_attribute("dir")
        if direction != ("rtl" if language == "ar-KW" else "ltr"):
            skipped.append({"language":language,"reason":"Culture change not verified"})
            continue
        # Discover additional authorized GET links; never follow action links that may mutate data.
        discovered = page.locator(".sidebar a[href], .master-grid a[href]").evaluate_all("(links)=>links.map(a=>a.href)")
        candidates = list(dict.fromkeys(routes + [urlparse(x).path + ("?" + urlparse(x).query if urlparse(x).query else "") for x in discovered if urlparse(x).netloc == origin.netloc]))
        for route in candidates:
            if route == "/Account/Login":
                continue
            response = page.goto(urljoin(base, route.lstrip("/")))
            if not response or response.status >= 400 or not page.locator("#workspace").count():
                skipped.append({"route":route,"language":language,"status":response.status if response else None})
                continue
            check_page(page, route, language)
    browser.close()
failed = [x for x in checks if x["overflow"] > 1 or x["outside"]]
Path(args.output).write_text(json.dumps({"checks":len(checks),"failed":failed,"skipped":skipped},ensure_ascii=False,indent=2),encoding="utf-8")
print(f"{len(checks)} checks, {len(failed)} failed, {len(skipped)} routes/cultures skipped. See {args.output}.")
raise SystemExit(bool(failed or (args.strict and skipped)))
