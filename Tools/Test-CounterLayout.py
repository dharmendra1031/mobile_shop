# Browser layout fixture using the production CSS and Counter POS structure. No DB or live sale.
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parent.parent
css=(root/'wwwroot/css/site.css').read_text(encoding='utf-8')+(root/'wwwroot/css/battery-counter.css').read_text(encoding='utf-8')
out=Path(os.environ.get('RUNNER_TEMP','.'))/'counter-layout'
out.mkdir(parents=True,exist_ok=True)
h="""<!doctype html><html><head><meta name="viewport" content="width=device-width,initial-scale=1"><style>CSS</style></head><body><div class="app"><div class="workspace"><header class="topbar">Workspace / Counter POS</header><main id="main-content" class="content"><form id="sales-form" class="form-panel transaction-workspace pos-simple-counter"><div class="pos-workspace pos-with-catalog">
<div class="pos-counter-meta"><div><span>Expected invoice</span><strong>SI000012</strong></div><div><span>Invoice date</span><strong>21-12-2026</strong></div><div><span>Cashier</span><strong>2830</strong></div></div>
<section class="pos-catalog" id="sale-catalog"><div class="pos-panel-heading"><h2>Item Search</h2></div><div class="pos-catalog-toolbar"><input id="sale-catalog-search" placeholder="Scan barcode or enter Part No."><button class="button secondary">⌕</button><button class="button secondary" id="pos-open-product-search">Search products (F2)</button></div><div class="pos-search-filters"><div class="field"><label>Brand</label><select><option>All brands</option></select></div><div class="field"><label>Category</label><select><option>All categories</option></select></div></div></section>
<div class="pos-order-area"><section class="pos-customer" id="pos-customer-sale"><div class="pos-panel-heading"><h2>Customer Information</h2><a class="button secondary">Sales history</a></div><div class="form-grid pos-customer-fields"><div class="pos-customer-readout" id="counter-contact"><div class="field"><label>Mobile Number</label><input type="tel"></div><div class="field"><label>Customer name</label><input></div></div></div></section>
<section class="pos-items"><div class="pos-panel-heading"><h2>Invoice Items 1</h2></div><section class="pos-exchange"><h2>Old Battery Exchange · 1 per invoice</h2><label class="check-field"><input type="checkbox" id="pos-exchange-enabled"> Old battery received</label><fieldset class="form-grid" hidden id="pos-exchange-fields"><div class="field"><label>New battery on this bill</label><select><option>Bosch S4008</option></select></div><div class="field"><label>Old battery brand (optional)</label><input id="pos-exchange-brand"></div><div class="field"><label>Old battery model (optional)</label><input id="pos-exchange-model"></div><div class="field"><label>Exchange price</label><input type="number" id="pos-exchange-rate" value="5.000"></div></fieldset></section>
<div class="pos-cart-scroll with-discount"><div class="pos-cart-head"><span>Part No.</span><span>Qty</span><span>Rate</span><span>Discount</span><span>Total</span><span></span></div><div id="sale-lines"><div class="stock-line" data-sale-line><div class="pos-cart-product">Bosch S4008 SLI Battery 12V 74Ah (Piece)</div><div class="field"><label>Qty</label><div class="pos-qty-control"><button>-</button><input value="1"><button>+</button></div></div><div class="field"><label>Rate</label><input value="22.200"></div><div class="field"><label>Discount</label><input value="0"></div><div class="pos-line-total"><strong>Total</strong>22.200</div><button class="button secondary">×</button><details open class="pos-battery-line"><summary>New battery details (optional)</summary><div class="form-grid" data-unit><div class="field"><label>Battery serial no.</label><input value="12345565655"></div><div class="field"><label>Installation date</label><input type="date" value="2026-12-21"></div><div class="field"><label>Warranty months</label><input value="12"></div><div class="field"><label>Warranty expiry</label><output>2027-12-21</output></div></div></details></div></div></div></section>
<section class="pos-checkout"><div class="pos-panel-heading"><h2>Invoice Summary</h2></div><div class="form-grid pos-summary pos-summary-primary"><div class="field pos-grand-total"><label>Net Payable (KD)</label><input readonly value="22.200"></div><div><strong>Paid</strong><p>0.000</p></div><div><strong>Due</strong><p>22.200</p></div></div><h3 class="pos-payment-heading">Payment Information</h3><div class="pos-payment-options"><button class="button secondary pos-payment-choice">Cash</button><button class="button secondary pos-payment-choice">KNET</button><button class="button secondary pos-payment-choice">Link</button><button class="button secondary pos-payment-choice">WAMD</button></div><div class="form-grid pos-summary pos-summary-details"><div><strong>Subtotal</strong><p>22.200</p></div><div><strong>Discount</strong><p>0.000</p></div><div><strong>Taxable amount</strong><p>22.200</p></div><div><strong>VAT</strong><p>0.000</p></div></div><div class="form-actions transaction-actions"><button class="button secondary" id="sale-save">Save invoice</button><button class="button primary" id="sale-save-print">Save &amp; print A4</button><a class="button secondary">Cancel</a></div></section></div></div></form></main></div></div></body></html>""".replace("CSS",css)
with sync_playwright() as p:
 b=p.chromium.launch(channel='msedge',headless=True)
 for width,height in [(1920,1080),(1366,768),(1366,600),(1280,540),(1008,561),(768,1024),(390,844),(360,640)]:
  for rtl in [False,True]:
   for count,exchange in [(1,False),(1,True),(5,True)]:
    page=b.new_page(viewport={'width':width,'height':height})
    page.set_content(h)
    if rtl:page.evaluate("document.documentElement.dir='rtl'")
    if exchange:page.evaluate("document.getElementById('pos-exchange-fields').hidden=false;document.getElementById('pos-exchange-enabled').checked=true")
    page.evaluate("(count)=>{const lines=document.getElementById('sale-lines');for(let i=1;i<count;i++)lines.append(lines.firstElementChild.cloneNode(true));}",count)
    result=page.evaluate("""() => {const q=s=>document.querySelector(s).getBoundingClientRect();return {scroll:document.documentElement.scrollWidth,viewport:document.documentElement.clientWidth,buttons:[...document.querySelectorAll('.pos-payment-choice')].map(x=>({height:x.offsetHeight,left:x.getBoundingClientRect().left,right:x.getBoundingClientRect().right,bottom:x.getBoundingClientRect().bottom})),gap:q('.pos-items').top-q('.pos-customer').bottom,stackGap:q('.pos-checkout').top-q('.pos-items').bottom, footer:q('.transaction-actions').top,position:getComputedStyle(document.querySelector('.transaction-actions')).position,mainBottom:q('#main-content').bottom,footerBottom:q('.transaction-actions').bottom,footerButtons:[...document.querySelectorAll('.transaction-actions .button')].map(x=>x.getBoundingClientRect().toJSON())}}""")
    state=(width,height,rtl,count,exchange)
    assert result['scroll']<=result['viewport']+1,(state,result)
    assert all(x['height']>=42 and x['left']>=-1 and x['right']<=width+1 for x in result['buttons']),(state,result)
    assert result['gap']>=-1,(state,result)
    if width<=1024:assert result['stackGap']>=-1,(state,result)
    assert result['position']=='fixed' and result['mainBottom']<=result['footer']+1 and abs(result['footerBottom']-height)<=1,(state,result)
    assert all(x['top']>=result['footer'] and x['bottom']<=height+1 and x['left']>=-1 and x['right']<=width+1 for x in result['footerButtons']),(state,result)
    # Reach every visible cart/exchange input and checkout button using normal
    # scroll. Hit-testing catches ancestor clipping and overlaying footers.
    controls=page.locator('.pos-items input:visible, .pos-items select:visible, .pos-items button:visible, .pos-payment-choice, .transaction-actions .button')
    for i in range(controls.count()):
     item=controls.nth(i)
     item.evaluate("el=>el.scrollIntoView({block:'center',inline:'center',behavior:'instant'})")
     hit=item.evaluate("""el=>{const r=el.getBoundingClientRect();const x=r.left+r.width/2,y=r.top+r.height/2;return x>=0&&x<innerWidth&&y>=0&&y<innerHeight&&el.contains(document.elementFromPoint(x,y));}""")
     assert hit,(state,i,item.evaluate("el=>{const r=el.getBoundingClientRect();const n=document.elementFromPoint(r.left+r.width/2,r.top+r.height/2);return {element:el.outerHTML,rect:r.toJSON(),cover:n?.outerHTML?.slice(0,250)}}"))
    if not rtl and exchange and count==1 and width==1366 and height==600:
     page.evaluate("document.getElementById('main-content').scrollTop=0")
     page.screenshot(path=str(out/'counter_short_laptop.png'),full_page=False)
    if not rtl and exchange and count==1 and width==390:
     page.evaluate("document.getElementById('main-content').scrollTop=0")
     page.screenshot(path=str(out/'counter_mobile.png'),full_page=True)
    print(*state,'all',controls.count(),'visible controls reachable')
    page.close()
 b.close()
