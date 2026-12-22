"""Actual app/browser acceptance against a disposable GitHub SQL database only."""
import os, re, time
from urllib.parse import urljoin, urlparse, parse_qs
from playwright.sync_api import sync_playwright, expect

BASE="http://127.0.0.1:5099"
assert os.environ.get("GITHUB_ACTIONS")=="true"
def token(form):
    return form.locator('input[name="__RequestVerificationToken"]').first.input_value()
def post(page, form, payload, expected=302):
    payload={**payload,"__RequestVerificationToken":token(form)}
    response=page.request.post(urljoin(page.url,form.get_attribute("action")),form=payload,max_redirects=0)
    if response.status!=expected:
        snippet=re.sub("<[^>]*>"," ",response.text())
        raise AssertionError(f"Unexpected HTTP {response.status} from {response.url}: {snippet[:1600]}")
    return response
def open_page(page,path,selector=None):
    response=page.goto(BASE+path,wait_until="domcontentloaded",timeout=45000)
    assert response and response.ok and "/Account/Login" not in page.url,(path,page.url,response.status if response else None)
    if selector: expect(page.locator(selector).first).to_be_visible(timeout=12000)
def ref(page, source, query):
    r=page.request.get(BASE+"/References/Search",params={"source":source,"q":query})
    assert r.ok,(source,r.status,r.text()[:300])
    rows=r.json()
    assert len(rows)>=1,(source,query,rows)
    return rows[0]["id"],rows[0]["text"]
def choose(page, selector, item):
    page.locator(selector).evaluate("(el,arg)=>{el.add(new Option(arg[1],String(arg[0]),true,true)); el.dispatchEvent(new Event('change',{bubbles:true}));}",list(item))
def check_width(page,label):
    assert page.evaluate("document.documentElement.scrollWidth<=window.innerWidth+2"),f"Page overflow: {label}"
with sync_playwright() as pw:
    browser=pw.chromium.launch(headless=True,args=["--no-sandbox"])
    page=browser.new_page(viewport={"width":1366,"height":768},locale="en-US")
    errors=[]
    page.on("pageerror",lambda e:errors.append(str(e)))
    page.goto(BASE+"/Account/Login",wait_until="domcontentloaded")
    login_folder=os.path.join(os.environ.get("RUNNER_TEMP","/tmp"),"mobile-search-preview")
    os.makedirs(login_folder,exist_ok=True)
    expect(page.locator("body")).to_have_class(re.compile(r"\bmobile-shop-login\b"))
    expect(page.locator(".login-product")).to_contain_text("Mobile Shop")
    assert "Anwaar Babjee" not in page.locator(".login-brand").inner_text()
    assert "Workshop service" not in page.locator(".login-brand").inner_text()
    for width,height in [(1366,768),(1008,561),(390,844)]:
        page.set_viewport_size({"width":width,"height":height})
        check_width(page,f"Login {width}x{height}")
        for selector in ("#UserName","#Password",".login-submit"):
            expect(page.locator(selector)).to_be_visible()
            rect=page.locator(selector).bounding_box()
            assert rect["y"]+rect["height"]<=height+2,(width,height,selector,rect)
        if width>900:
            expect(page.locator(".login-hero-photo img")).to_be_visible()
            assert page.locator(".login-hero-photo img").evaluate("(img)=>img.complete&&img.naturalWidth>0")
        page.screenshot(path=os.path.join(login_folder,f"login-{width}x{height}.png"))
    page.locator('.language-chooser button[value="ar-KW"]').click()
    expect(page.locator("html")).to_have_attribute("dir","rtl")
    check_width(page,"Arabic mobile login")
    expect(page.locator(".login-submit")).to_be_visible()
    page.screenshot(path=os.path.join(login_folder,"login-arabic-mobile.png"))
    page.locator('.language-chooser button[value="en-KW"]').click()
    expect(page.locator("html")).to_have_attribute("dir","ltr")
    page.set_viewport_size({"width":1366,"height":768})
    print("PASS mobile retail login branding, short laptop and mobile layout, English and Arabic")
    page.locator("#UserName").fill("2830")
    page.locator("#Password").fill(os.environ["DevelopmentAdmin__Password"])
    page.locator("form").filter(has=page.locator("#Password")).locator("button[type=submit]").click()
    expect(page.locator("#dashboard-branch")).to_be_visible()
    assert page.locator("#dashboard-branch").input_value()=="0"
    for path in ["/Users","/Users/Edit","/Roles","/Roles/Edit","/Branches","/Branches/Edit","/Company/Edit","/Settings/Modules","/Masters","/Audit"]:
        open_page(page,path,"#main-content")
        assert urlparse(page.url).path.lower().startswith(path.lower()),(path,page.url)
    open_page(page,"/Settings/Modules","#module-config")
    page.locator("#BarcodeScanning").check()
    page.locator("#module-config button[type=submit]").click()
    expect(page.locator("#module-config")).to_be_visible()
    assert page.locator("#BarcodeScanning").is_checked()
    for path in ["/Sales/Create","/Inventory/Create?kind=Opening","/Operations","/Purchase/Direct","/CashBook"]:
        response=page.goto(BASE+path,wait_until="domcontentloaded")
        assert response and response.ok and page.locator("#dashboard-branch").count()==1,(path,page.url)
        assert page.locator("#dashboard-branch").input_value()=="0"
    open_page(page,"/Home/Index","#dashboard-branch")
    print("PASS real global Administration in All; transactions and branch settings still blocked")
    options=page.locator("#dashboard-branch option").evaluate_all("xs=>xs.map(x=>x.value).filter(x=>x!='0')")
    assert options
    branch=options[0]
    page.locator("#dashboard-branch").select_option(branch)
    page.locator(".dashboard-branch-switch button[type=submit]").click()
    expect(page.locator("#dashboard-branch")).to_have_value(branch)
    print("PASS real login, All dashboard and branch switch")
    open_page(page,"/Settings/Modules","#module-config")
    for field in ["Inventory","Purchase","Sales","Customer","Accounting","Reports","BarcodeScanning","Warranty"]:
        page.locator(f"#{field}").check()
    page.locator("#module-config button[type=submit]").click()
    expect(page.locator("#module-config")).to_be_visible()
    assert page.locator("#module-config #BarcodeScanning").is_checked()
    assert page.locator("#module-config input[name=Garage]").count()==0
    for kind,name in [("Brand","FixtureBrand"),("ProductCategory","FixtureCategory")]:
        open_page(page,"/Lookups/Edit?kind="+kind,"#Name")
        f=page.locator("#main-content form").first
        f.locator("#Name").fill(name)
        f.locator("#Active").check()
        f.locator("button[type=submit]").click()
        page.wait_for_url(re.compile(r".*/Lookups(?:/Index)?(?:\?.*)?$"))
    brand=ref(page,"Brand","FixtureBrand")
    category=ref(page,"ProductCategory","FixtureCategory")
    unit=ref(page,"Unit","PCS")
    def product(kind,barcode):
        open_page(page,"/Products/Edit","#mobile-product-form")
        page.locator("#product-type").select_option(str(kind))
        if kind==1:
            expect(page.locator("#ModelName")).to_be_visible()
            expect(page.locator("#Name")).not_to_be_visible()
            page.locator("#ModelName").fill("Fixture Phone")
            page.locator("#RamGb").fill("8")
            page.locator("#StorageGb").fill("128")
            page.locator("#Color").fill("Black")
        else:
            expect(page.locator("#ModelName")).not_to_be_visible()
            expect(page.locator("#Name")).to_be_visible()
            page.locator("#Name").fill("Fixture Cable")
        choose(page,"#BrandId",brand)
        choose(page,"#CategoryId",category)
        choose(page,"#UnitId",unit)
        page.locator("#PurchasePrice").fill("40" if kind else "2")
        page.locator("#SellingPrice").fill("100" if kind else "5")
        page.locator("#Barcode").fill(barcode)
        page.locator("#WarrantyDays").fill("365")
        page.locator("#Active").check()
        page.locator("#mobile-product-form button[type=submit]").first.click()
        page.wait_for_url(re.compile(r".*/Products(?:/Index)?(?:\?.*)?$"))
        return ref(page,"StockProduct",barcode)[0]
    phone=product(1,"987654321001")
    accessory=product(0,"987654321002")
    assert phone!=accessory
    print("PASS actual browser product create and type-specific fields")
    open_page(page,"/Inventory/Create?kind=Opening","#stock-form")
    f=page.locator("#stock-form")
    payload={"Kind":"Opening","Token":f.locator("#Token").input_value(),"Note":"Fixture opening","Lines.Index":"0","Lines[0].ProductId":str(phone),"Lines[0].Quantity":"1.5","Lines[0].UnitCost":"40"}
    invalid=post(page,f,payload,200)
    assert "whole quantities" in invalid.text().lower()
    open_page(page,"/Inventory/Create?kind=Opening","#stock-form")
    f=page.locator("#stock-form");payload["Token"]=f.locator("#Token").input_value();payload["Lines[0].Quantity"]="10"
    saved=post(page,f,payload)
    assert "Details" in saved.headers.get("location","")
    print("PASS fractional opening rejected; valid whole opening posted")
    open_page(page,"/Inventory/Create?kind=Opening","#stock-form")
    f=page.locator("#stock-form");payload.update({"Token":f.locator("#Token").input_value(),"Lines[0].ProductId":str(accessory),"Lines[0].Quantity":"2","Lines[0].UnitCost":"2"})
    assert "Details" in post(page,f,payload).headers.get("location","")
    open_page(page,"/Suppliers/Edit","#Name")
    f=page.locator("#main-content form").first
    f.locator("#Name").fill("Fixture Supplier")
    f.locator("#CreditLimit").fill("10000")
    f.locator("#Active").check()
    f.locator("button[type=submit]").click()
    page.wait_for_url(re.compile(r".*/Suppliers(?:/Index)?(?:\?.*)?$"))
    supplier=ref(page,"PurchaseSupplier","Fixture Supplier")[0]
    open_page(page,"/Purchase/Direct","#purchase-form")
    f=page.locator("#purchase-form")
    payload={"Id":"0","Kind":f.locator("#Kind").input_value(),"Token":f.locator("#Token").input_value(),"DirectStoreId":branch,"SupplierId":str(supplier),
        "PaymentTerms":"Credit","SupplierReference":"FIXTURE-PUR-001","DocumentDate":f.locator("#DocumentDate").input_value(),
        "DirectTotal":"80","Lines.Index":"0","Lines[0].ProductId":str(phone),"Lines[0].Quantity":"2","Lines[0].Rate":"40","Lines[0].Discount":"0"}
    saved=post(page,f,payload)
    assert "PurchaseBilling" in saved.headers.get("location","")
    print("PASS actual direct purchase post")
    open_page(page,"/Sales/Create","#sales-form")
    expect(page.locator("#sale-catalog-search")).to_be_visible()
    params={"q":"Fixture","page":1,"brandId":brand[0],"categoryId":category[0]}
    for kind,expected_id in [("1",phone),("0",accessory)]:
        response=page.request.get(BASE+"/Sales/Catalog",params={**params,"productType":kind})
        assert response.ok and [x["id"] for x in response.json()["items"]]==[expected_id],response.text()
    invalid=page.request.get(BASE+"/Sales/Catalog",params={**params,"productType":"2"})
    assert invalid.status==400
    page.locator("#pos-open-product-search").click()
    expect(page.locator("#pos-product-search-dialog")).to_be_visible()
    page.locator("#pos-product-query").fill("Fixture")
    page.locator("#pos-dialog-type").select_option("1")
    expect(page.locator(f'#sale-catalog-grid [data-product-id="{phone}"]')).to_be_visible()
    expect(page.locator(f'#sale-catalog-grid [data-product-id="{accessory}"]')).to_have_count(0)
    page.locator("#pos-dialog-type").select_option("0")
    expect(page.locator(f'#sale-catalog-grid [data-product-id="{accessory}"]')).to_be_visible()
    expect(page.locator(f'#sale-catalog-grid [data-product-id="{phone}"]')).to_have_count(0)
    expect(page.locator("#pos-filter-type")).to_have_value("0")
    # Select2's actual change event must refresh results, including type + brand + category.
    with page.expect_response(lambda r:"/Sales/Catalog" in r.url and "categoryId=" in r.url):
        page.locator("#pos-dialog-category").evaluate("(el,id)=>window.jQuery(el).val(String(id)).trigger('change')",category[0])
    expect(page.locator("#pos-filter-category")).to_have_value(str(category[0]))
    expect(page.locator(f'#sale-catalog-grid [data-product-id="{accessory}"]')).to_be_visible()
    dialog=page.locator("#pos-product-search-dialog")
    grid=page.locator("#sale-catalog-grid")
    folder=os.path.join(os.environ.get("RUNNER_TEMP","/tmp"),"mobile-search-preview")
    os.makedirs(folder,exist_ok=True)
    for width,height in [(1366,768),(1008,561),(390,844)]:
        page.set_viewport_size({"width":width,"height":height})
        check_width(page,f"Product picker {width}x{height}")
        for mode in ("grid","list"):
            dialog.locator(f'[data-catalog-view="{mode}"]').click()
            expect(grid.locator(f'[data-product-id="{accessory}"]')).to_be_visible()
            if mode == "grid":
                card=grid.locator(f'[data-product-id="{accessory}"]')
                for selector in (".pos-product-name",".pos-product-meta",".pos-product-barcode",".pos-product-price",".pos-product-stock",".pos-product-add"):
                    expect(card.locator(selector)).to_have_css("text-align","center")
            layout=dialog.evaluate("(d)=>{const g=d.querySelector('#sale-catalog-grid'),p=d.querySelector('.pos-catalog-pages'),r=d.getBoundingClientRect(),a=g.getBoundingClientRect(),b=p.getBoundingClientRect();return {scroll:d.scrollHeight-d.clientHeight,grid:a.height,footer:b.bottom,limit:r.bottom,wide:d.scrollWidth-d.clientWidth,gridWide:g.scrollWidth-g.clientWidth}}")
            assert layout["scroll"]<=2 and layout["wide"]<=2 and layout["gridWide"]<=2 and layout["grid"]>60 and layout["footer"]<=layout["limit"]+2,layout
            page.screenshot(path=os.path.join(folder,f"{width}x{height}-{mode}.png"))
    page.set_viewport_size({"width":1366,"height":768})
    dialog.locator('[data-catalog-view="grid"]').click()
    page.locator("#pos-close-product-search").click()
    print("PASS actual compact product picker, scroll only results, fixed filters/pagination, grid and list at three sizes")
    print("PASS actual product type filter, combined search and modal selection; barcode remains independent")
    page.locator("#sale-catalog-search").fill("987654321001")
    page.locator("#sale-catalog-search").press("Enter")
    expect(page.locator('[data-sale-line] input[name$=".ProductId"]').first).to_have_value(str(phone),timeout=12000)
    expect(page.locator("#sale-total")).to_have_value("100.000")
    units=page.locator('[data-mobile-units]:visible')
    expect(units).to_be_visible()
    expect(units.locator('input[name$=".WarrantyDays"]')).to_have_value("365")
    expect(page.locator("#sale-save")).to_be_disabled()
    units.locator('input[name$=".Imei1"]').fill("012345678901234")
    units.locator('input[name$=".Imei2"]').fill("112345678901234")
    units.locator('input[name$=".WarrantyDays"]').fill("180")
    page.locator('[data-qty-change="1"]').first.click()
    expect(units.locator('input[name$=".Imei1"]')).to_have_count(2)
    expect(units.locator('input[name$=".WarrantyDays"]').nth(1)).to_have_value("365")
    expect(units.locator('input[name$=".Imei1"]').first).to_have_value("012345678901234")
    units.locator('input[name$=".Imei1"]').nth(1).fill("112345678901234")
    expect(page.locator("#sale-save")).to_be_disabled()
    units.locator('input[name$=".Imei1"]').nth(1).fill("212345678901234")
    expect(page.locator("#sale-total")).to_have_value("200.000")
    expect(page.locator("#sale-save")).to_be_enabled()
    # Server must reject forged missing details before posting.
    f=page.locator("#sales-form")
    forged=f.evaluate("(f)=>Object.fromEntries(new FormData(f).entries())")
    forged={k:v for k,v in forged.items() if ".MobileUnits[" not in k}
    response=page.request.post(urljoin(page.url,f.get_attribute("action")),form=forged,headers={"X-Pos-Submit":"1"})
    assert response.status==400,response.status
    page.locator("#sale-catalog-search").fill("987654321002")
    page.locator("#sale-catalog-search").press("Enter")
    expect(page.locator('[data-sale-line] input[name$=".ProductId"]').nth(1)).to_have_value(str(accessory),timeout=12000)
    expect(page.locator("[data-mobile-units]:visible")).to_have_count(1)
    expect(page.locator("#sale-total")).to_have_value("205.000")
    expect(page.locator("#sale-save")).to_be_enabled()
    for width,height in [(1366,768),(1008,561),(390,844)]:
        page.set_viewport_size({"width":width,"height":height})
        check_width(page,f"two handset cart {width}x{height}")
        expect(page.locator("#sale-save")).to_be_visible()
        panel=page.locator("[data-mobile-units]:visible")
        expect(panel).to_be_visible()
        geom=panel.evaluate("(p)=>{const r=p.getBoundingClientRect(),parent=p.closest('[data-sale-line]').getBoundingClientRect(),fields=[...p.querySelectorAll('input')].map(i=>({width:i.getBoundingClientRect().width,left:i.getBoundingClientRect().left,right:i.getBoundingClientRect().right,border:getComputedStyle(i).borderTopWidth,radius:getComputedStyle(i).borderRadius}));return {width:r.width,overflow:r.right-parent.right,contained:fields.every(f=>f.left>=r.left-1&&f.right<=r.right+1&&f.width>90&&f.border==='1px'&&f.radius!=='0px'),max:Math.max(...fields.map(f=>f.width))}}")
        assert geom["overflow"]<=2 and geom["contained"],geom
        if width>=1008: assert geom["width"]<=610 and geom["max"]<=190,geom
        page.screenshot(path=os.path.join(folder,f"{width}x{height}-handset-cart.png"))
    print("PASS compact styled handset input fields fit desktop and mobile cart")
    page.set_viewport_size({"width":1366,"height":768})
    print("PASS mandatory, dual/optional, per-phone default/editable warranty and duplicate/missing IMEI")
    with page.expect_response(lambda r:r.request.method=="POST" and "/Sales/Create" in r.url) as posted:
        page.locator("#sale-save").click()
    response=posted.value
    assert response.ok, response.status
    # The POS immediately navigates on commit, so Chromium may release the old response body.
    page.wait_for_url(re.compile(r".*/Sales/Create\?[^#]*savedId="))
    sale_id=int(parse_qs(urlparse(page.url).query)["savedId"][0])
    assert sale_id>0
    open_page(page,f"/Sales/Details/{sale_id}","#main-content")
    expect(page.locator("#main-content")).to_contain_text("Fixture Phone")
    for text in ["012345678901234","112345678901234","212345678901234","180 days","365 days"]:
        expect(page.locator("#main-content")).to_contain_text(text)
    print("PASS actual two-handset sale commit and saved IMEI/warranty in details")
    open_page(page,"/Sales/Create","#sales-form")
    page.locator("#sale-catalog-search").fill("987654321001")
    page.locator("#sale-catalog-search").press("Enter")
    units=page.locator('[data-mobile-units]:visible')
    expect(units).to_be_visible()
    units.locator('input[name$=".Imei1"]').fill("012345678901234")
    expect(page.locator("#sale-save")).to_be_enabled()
    with page.expect_response(lambda r:r.request.method=="POST" and "/Sales/Create" in r.url) as dup:
        page.locator("#sale-save").click()
    assert dup.value.status==400,dup.value.status
    assert "IMEI already sold" in dup.value.text()
    print("PASS previously issued IMEI rejected atomically")
    open_page(page,"/Inventory?q=Fixture%20Phone","#main-content")
    row=page.locator("tr").filter(has_text="Fixture Phone").first
    expect(row).to_contain_text("10.000")
    print("PASS actual quantity reconciliation 10 opening + 2 purchase - 2 sale = 10")
    open_page(page,f"/Sales/PartialReturn?id={sale_id}","#main-content")
    print("PASS return screen for actual sale")
    routes=[("/Products","Product list"),("/Products/Edit","Product master"),("/ProductTools/Bulk","Product Excel"),
            ("/Inventory","Current stock"),("/Inventory/OpeningStockExcel","Opening stock Excel"),("/Inventory/Create?kind=Transfer","Transfer"),
            ("/Purchase/Direct","Direct purchase"),("/Purchase/Index?kind=Order","Purchase orders"),("/PurchaseBilling","Purchase invoices"),
            ("/Sales/Create","Counter POS"),("/Sales","Sale invoices"),("/CashBook","Cash book"),("/Reports/Index?kind=daily-sales","Daily sales")]
    for width,height in [(1366,768),(1008,561),(390,844)]:
        page.set_viewport_size({"width":width,"height":height})
        for path,label in routes:
            open_page(page,path,"#main-content")
            check_width(page,f"{label} {width}x{height}")
            if path=="/Sales/Create":
                expect(page.locator("#sale-save")).to_be_visible()
                page.locator("#sale-save").scroll_into_view_if_needed()
        print(f"PASS actual screen smoke {width}x{height}: {len(routes)} routes")
    browser.close()
    assert not errors,errors[:10]
