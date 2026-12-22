# Browser layout fixture using the production CSS and Counter POS structure. No DB or live sale.
import os
from pathlib import Path
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parent.parent
css=(root/'wwwroot/css/site.css').read_text(encoding='utf-8')+(root/'wwwroot/css/battery-counter.css').read_text(encoding='utf-8')
out=Path(os.environ.get('RUNNER_TEMP','.'))/'counter-layout'
out.mkdir(parents=True,exist_ok=True)
h="""<!doctype html><html><head><meta name="viewport" content="width=device-width,initial-scale=1"><style>CSS</style></head><body><div class="app"><div class="workspace"><header class="topbar"><button class="menu-toggle">☰</button><strong>Workspace / Counter POS</strong><div class="topbar-account"><button class="button">Previous invoices</button><button class="button">ENG</button><button class="button">عربي</button><span>2830 Anwaar Babjee</span><button class="button">Account &amp; settings</button><button class="button">Sign out</button></div></header><main id="main-content" class="content"><form id="sales-form" class="form-panel transaction-workspace pos-simple-counter"><div class="pos-workspace pos-with-catalog">
<div class="pos-counter-meta" data-pos-utc-ms="1797886800000"><div><span>Expected invoice</span><strong>SI000012</strong></div><div><span>Branch No.</span><strong id="pos-branch-code">2</strong></div><div><span>POS No.</span><strong id="pos-terminal-code">201</strong></div><div class="pos-date-time-card"><span>Kuwait date / time</span><strong class="pos-date-time" dir="ltr"><time id="pos-kuwait-date">22-12-2026</time><time id="pos-kuwait-time">00:00:00</time></strong></div><div><span>Cashier</span><strong>2830</strong></div></div>
<section class="pos-catalog" id="sale-catalog"><div class="pos-panel-heading"><h2>Item Search</h2></div><div class="pos-catalog-toolbar"><input id="sale-catalog-search" type="search" placeholder="Scan barcode or enter Part No."><button type="button" class="button secondary pos-icon-btn" id="sale-catalog-retry">⌕</button><button type="button" class="button secondary" id="pos-open-product-search">Search products (F2)</button></div><div class="pos-search-filters"><div class="field"><label>Brand</label><select><option>All brands</option></select></div><div class="field"><label>Category</label><select><option>All categories</option></select></div></div></section>
<div class="pos-order-area"><section class="pos-customer" id="pos-customer-sale"><div class="pos-panel-heading"><h2>Customer Information</h2></div><div class="form-grid pos-customer-fields"><div class="pos-customer-readout" id="counter-contact"><div class="field"><label>Mobile Number</label><input type="tel"></div><div class="field"><label>Customer name</label><input></div></div></div></section>
<section class="pos-items"><div class="pos-panel-heading"><h2>Invoice Items 1</h2></div><section class="pos-exchange"><h2>Old Battery Exchange · 1 per invoice</h2><label class="check-field"><input type="checkbox" id="pos-exchange-enabled"> Old battery received</label><fieldset class="form-grid" hidden id="pos-exchange-fields"><div class="field"><label>New battery on this bill</label><select><option>Bosch S4008</option></select></div><div class="field"><label>Old battery brand (optional)</label><input id="pos-exchange-brand"></div><div class="field"><label>Old battery model (optional)</label><input id="pos-exchange-model"></div><div class="field"><label>Exchange price</label><input type="number" id="pos-exchange-rate" value="5.000"></div></fieldset></section>
<div class="pos-cart-scroll with-discount"><div class="pos-cart-head"><span>Part No.</span><span>Qty</span><span>Rate</span><span>Discount</span><span>Total</span><span></span></div><div id="sale-lines"><div class="stock-line" data-sale-line><div class="pos-cart-product">Bosch S4008 SLI Battery 12V 74Ah (Piece)</div><div class="field"><label>Qty</label><div class="pos-qty-control"><button>-</button><input value="1"><button>+</button></div></div><div class="field"><label>Rate</label><input value="22.200"></div><div class="field"><label>Discount</label><input value="0"></div><div class="pos-line-total"><strong>Total</strong>22.200</div><button class="button secondary">×</button><details open class="pos-battery-line"><summary>New battery details (optional)</summary><div class="form-grid" data-unit><div class="field"><label>Battery serial no.</label><input value="12345565655"></div><div class="field"><label>Installation date</label><input type="date" value="2026-12-21"></div><div class="field"><label>Warranty months</label><input value="12"></div><div class="field"><label>Warranty expiry</label><output>2027-12-21</output></div></div></details></div></div></div></section>
<section class="pos-checkout"><div class="pos-panel-heading"><h2>Invoice Summary</h2></div><div class="form-grid pos-summary pos-summary-primary"><div class="field pos-grand-total"><label>Net Payable (KD)</label><input id="sale-total" readonly value="22.200"></div><div><strong>Paid</strong><p>0.000</p></div><div><strong>Due</strong><p>22.200</p></div></div><h3 class="pos-payment-heading">Payment Information</h3><div id="counter-payment-hint">Select a payment method.</div><div class="pos-payment-options"><button class="button secondary pos-payment-choice" aria-pressed="true">Cash</button><button class="button secondary pos-payment-choice">KNET</button><button class="button secondary pos-payment-choice">Link</button><button class="button secondary pos-payment-choice">WAMD</button><button class="button secondary pos-credit" hidden>Credit Sale</button><button class="button secondary pos-split-choice" hidden>Split Payment</button><button class="button secondary pos-split-choice" hidden>Partial payment</button></div><div class="field" id="counter-cash-field" hidden><label>Received (KD)</label><input value="22.200"></div><div class="form-grid pos-summary pos-summary-details"><div><strong>Subtotal</strong><p>22.200</p></div><div><strong>Discount</strong><p>0.000</p></div><div><strong>Taxable amount</strong><p>22.200</p></div><div><strong>VAT</strong><p>0.000</p></div><div id="pos-exchange-summary" hidden><strong>Exchange discount (KD)</strong><p>5.000</p></div><div id="sale-received-summary" hidden><strong>Cash received (KD)</strong><p>22.200</p></div><div id="sale-change-summary" hidden><strong>Change return (KD)</strong><p>5.000</p></div></div><div class="form-actions transaction-actions"><button class="button secondary" id="sale-save">Save invoice</button><button class="button primary" id="sale-save-print">Save &amp; print A4</button><a class="button secondary">Cancel</a></div></section></div></div></form></main><footer class="footer">© Copyright 2026</footer></div></div></body></html>""".replace("CSS",css)
with sync_playwright() as p:
 b=p.chromium.launch(channel='msedge',headless=True)
 clock=b.new_page(timezone_id='America/New_York')
 clock.set_content(h)
 clock.evaluate("()=>document.querySelector('.pos-counter-meta').dataset.posUtcMs=String(Date.UTC(2026,11,21,20,59,59))")
 clock.add_script_tag(content=(root/'wwwroot/js/pos-clock.js').read_text(encoding='utf-8'))
 assert clock.locator('#pos-kuwait-date').inner_text()=='21-12-2026'
 assert clock.locator('#pos-kuwait-time').inner_text()=='23:59:59'
 clock.wait_for_timeout(1250)
 assert clock.locator('#pos-kuwait-date').inner_text()=='22-12-2026'
 assert clock.locator('#pos-kuwait-time').inner_text().startswith('00:00:')
 clock.close()
 for width,height in [(1920,1080),(1366,768),(1366,600),(1280,540),(1008,561),(768,1024),(390,844),(360,640)]:
  for rtl in [False,True]:
   for count,exchange,cash in [(1,False,False),(1,True,False),(5,True,True)]:
    page=b.new_page(viewport={'width':width,'height':height})
    page.set_content(h)
    if rtl:page.evaluate("document.documentElement.dir='rtl'")
    if exchange:page.evaluate("document.getElementById('pos-exchange-fields').hidden=false;document.getElementById('pos-exchange-enabled').checked=true;document.getElementById('pos-exchange-summary').hidden=false")
    if cash:page.evaluate("document.querySelectorAll('.pos-credit,.pos-split-choice,#counter-cash-field,#sale-received-summary,#sale-change-summary').forEach(e=>e.hidden=false);document.getElementById('counter-payment-hint').hidden=true")
    page.evaluate("(count)=>{const lines=document.getElementById('sale-lines');for(let i=1;i<count;i++)lines.append(lines.firstElementChild.cloneNode(true));}",count)
    state=(width,height,rtl,count,exchange,cash)
    result=page.evaluate("""() => {const q=s=>document.querySelector(s).getBoundingClientRect();const m=document.querySelector('#main-content'), c=document.querySelector('.pos-cart-scroll');return {scroll:document.documentElement.scrollWidth,viewport:document.documentElement.clientWidth,gap:q('.pos-items').top-q('.pos-customer').bottom,summaryGap:q('.pos-checkout').top-q('.pos-catalog').bottom,summaryTop:q('.pos-checkout').top-q('.pos-catalog').top,stackGap:q('.pos-checkout').top-q('.pos-items').bottom,footer:q('.transaction-actions').top,position:getComputedStyle(document.querySelector('.transaction-actions')).position,mainBottom:q('#main-content').bottom,footerBottom:q('.transaction-actions').bottom,checkoutBottom:q('.pos-checkout').bottom,cartHeight:c.clientHeight,cartOverflow:c.scrollHeight>c.clientHeight,mainOverflow:m.scrollHeight-m.clientHeight,footerButtons:[...document.querySelectorAll('.transaction-actions .button')].map(x=>x.getBoundingClientRect().toJSON())}}""")
    header=page.locator('.pos-counter-meta')
    for selector in ['#pos-branch-code','#pos-terminal-code','#pos-kuwait-date','#pos-kuwait-time']:
     r=page.locator(selector).bounding_box()
     assert r and r['width']>0 and r['height']>0 and r['x']>=-1 and r['x']+r['width']<=width+1,(state,selector,r)
    assert header.locator('#pos-branch-code').inner_text()=='2' and header.locator('#pos-terminal-code').inner_text()=='201',(state,'identity')
    assert result['scroll']<=result['viewport']+1,(state,result)
    assert result['gap']>=-1,(state,result)
    assert result['position']=='fixed' and result['mainBottom']<=result['footer']+1 and abs(result['footerBottom']-height)<=1,(state,result)
    assert all(x['top']>=result['footer'] and x['bottom']<=height+1 and x['left']>=-1 and x['right']<=width+1 for x in result['footerButtons']),(state,result)
    # Color contract: pure white work area and strong contrast accents.
    colors=page.evaluate("""()=>{const q=s=>getComputedStyle(document.querySelector(s));return {white:['body','.app','.workspace','#main-content','#sales-form','.pos-items','.pos-checkout'].map(s=>q(s).backgroundColor),customer:q('.pos-customer').backgroundColor,search:q('.pos-catalog').backgroundColor,row:q('.stock-line').backgroundColor,newBattery:q('.pos-battery-line').backgroundColor,oldBattery:q('.pos-exchange').backgroundColor,oldFields:q('#pos-exchange-fields').backgroundColor,newHeader:q('.pos-battery-line summary').backgroundColor,unselected:q('.pos-payment-choice:not([aria-pressed=true])').borderTopColor,batteryText:q('.pos-battery-line summary').color,warrantyText:q('.pos-battery-line output').color,oldText:q('.pos-exchange h2').color,oldCheck:q('.pos-exchange .check-field').color,newInput:q('.pos-battery-line input').backgroundColor,oldInput:q('#pos-exchange-brand').backgroundColor,meta:q('.pos-counter-meta>div').backgroundColor,metaText:q('.pos-counter-meta span').color,cart:q('.pos-cart-head').backgroundColor,cartText:q('.pos-cart-head').color,payable:q('.pos-grand-total').backgroundColor,amount:q('#sale-total').color,payHeading:q('.pos-payment-heading').backgroundColor,selected:q('.pos-payment-choice[aria-pressed=true]').backgroundColor,selectedText:q('.pos-payment-choice[aria-pressed=true]').color,print:q('#sale-save-print').backgroundColor,printText:q('#sale-save-print').color}}""")
    assert all(c=='rgb(255, 255, 255)' for c in colors['white']),(state,colors)
    assert colors['newBattery']=='rgb(221, 238, 231)' and colors['oldBattery']=='rgb(138, 75, 8)' and colors['oldFields']=='rgb(243, 229, 210)',(state,colors)
    assert colors['newHeader']=='rgb(7, 94, 80)' and colors['warrantyText']=='rgb(16, 42, 67)',(state,colors)
    assert all(colors[k]=='rgb(255, 255, 255)' for k in ['batteryText','oldText','oldCheck','newInput','oldInput']),(state,colors)
    assert colors['meta']=='rgb(231, 238, 244)' and colors['customer']==colors['search']=='rgb(220, 233, 242)' and colors['row']=='rgb(241, 246, 250)',(state,colors)
    assert colors['cart']==colors['payHeading']==colors['unselected']=='rgb(18, 54, 83)',(state,colors)
    assert colors['metaText']=='rgb(16, 42, 67)' and colors['cartText']==colors['amount']==colors['selectedText']==colors['printText']=='rgb(255, 255, 255)',(state,colors)
    assert colors['payable']=='rgb(7, 86, 62)' and colors['selected']=='rgb(7, 94, 80)' and colors['print']=='rgb(6, 82, 47)',(state,colors)
    # Real barcode input autofocus/keyboard traversal must not draw over adjacent buttons.
    page.locator('#sale-catalog-search').evaluate("el=>el.focus({preventScroll:true})")
    for selector in ['#sale-catalog-search','#sale-catalog-retry','#pos-open-product-search']:
     focus=page.locator(selector).evaluate("""el=>{const s=getComputedStyle(el);return {active:document.activeElement===el,style:s.outlineStyle,width:parseFloat(s.outlineWidth),offset:parseFloat(s.outlineOffset),rect:el.getBoundingClientRect().toJSON()}}""")
     assert focus['active'] and focus['style']!='none' and focus['width']>=2 and focus['width']+focus['offset']<=0,(state,selector,focus)
     if selector!='#pos-open-product-search':page.keyboard.press('Tab')
    toolbar=page.locator('.pos-catalog-toolbar').evaluate("""el=>[...el.children].map(x=>x.getBoundingClientRect().toJSON())""")
    for i,a in enumerate(toolbar):
     for brect in toolbar[i+1:]:
      assert min(a['right'],brect['right'])-max(a['left'],brect['left'])<=1 or min(a['bottom'],brect['bottom'])-max(a['top'],brect['top'])<=1,(state,toolbar)
    page.locator('#pos-open-product-search').blur()
    if width>=768:
     assert result['summaryGap']>=-1 and result['summaryGap']<36,(state,result)
     layout=page.evaluate("""()=>{const q=s=>document.querySelector(s).getBoundingClientRect();return {toolbarAligned:Math.abs(q('.pos-customer').top-q('.pos-catalog').top),itemsAligned:Math.abs(q('.pos-items').top-q('.pos-checkout').top),exchangeBottom:q('.pos-exchange').top-q('.pos-cart-scroll').bottom}}""")
     assert layout['toolbarAligned']<=1 and layout['itemsAligned']<=1 and layout['exchangeBottom']>=-1,(state,layout)
     assert result['checkoutBottom']<=result['mainBottom']+1 and result['mainOverflow']<=1,(state,result)
     assert result['cartHeight']>=45,(state,result)
     if count==5:assert result['cartOverflow'],(state,result)
     # All fixed controls must be on screen without first scrolling.
     fixed=page.locator('.pos-customer input:visible,.pos-catalog input:visible,.pos-catalog select:visible,.pos-catalog button:visible,.pos-exchange input:visible,.pos-exchange select:visible,.pos-checkout input:visible,.pos-checkout .pos-payment-options .button:visible')
     for i in range(fixed.count()):
      item=fixed.nth(i)
      hit=item.evaluate("""el=>{const r=el.getBoundingClientRect();const x=r.left+r.width/2,y=r.top+r.height/2;return r.bottom<=document.querySelector('#main-content').getBoundingClientRect().bottom+1&&x>=0&&x<innerWidth&&y>=0&&y<innerHeight&&el.contains(document.elementFromPoint(x,y));}""")
      assert hit,(state,'fixed',i,item.evaluate("el=>el.outerHTML"))
     initial=page.evaluate("()=>['.pos-customer','.pos-catalog','.pos-checkout','.pos-exchange','.transaction-actions'].map(s=>document.querySelector(s).getBoundingClientRect().top)")
    else:assert result['stackGap']>=-1,(state,result)
    controls=page.locator('.pos-cart-scroll input:visible,.pos-cart-scroll select:visible,.pos-cart-scroll button:visible' if width>=768 else '.pos-items input:visible,.pos-items select:visible,.pos-items button:visible,.pos-payment-options .button:visible,.transaction-actions .button')
    for i in range(controls.count()):
     item=controls.nth(i)
     item.evaluate("el=>el.scrollIntoView({block:'center',inline:'center',behavior:'instant'})")
     hit=item.evaluate("""el=>{const r=el.getBoundingClientRect();const x=r.left+r.width/2,y=r.top+r.height/2;return x>=0&&x<innerWidth&&y>=0&&y<innerHeight&&el.contains(document.elementFromPoint(x,y));}""")
     assert hit,(state,i,item.evaluate("el=>{const r=el.getBoundingClientRect();const n=document.elementFromPoint(r.left+r.width/2,r.top+r.height/2);return {element:el.outerHTML,rect:r.toJSON(),cover:n?.outerHTML?.slice(0,250)}}"))
    if width>=768:
     after=page.evaluate("()=>['.pos-customer','.pos-catalog','.pos-checkout','.pos-exchange','.transaction-actions'].map(s=>document.querySelector(s).getBoundingClientRect().top)")
     assert all(abs(x-y)<=1 for x,y in zip(initial,after)),(state,initial,after,page.evaluate("()=>({win:scrollY,scrolls:[...document.querySelectorAll('html,body,.app,.workspace,#main-content,#sales-form,.pos-with-catalog,.pos-items,.pos-cart-scroll')].map(x=>({node:x.className||x.id||x.tagName,top:x.scrollTop,height:x.clientHeight,full:x.scrollHeight,overflow:getComputedStyle(x).overflowY}))})"))
    if not rtl and exchange and count==1 and width==1366 and height==600:
     page.evaluate("document.querySelector('.pos-cart-scroll').scrollTop=0")
     page.screenshot(path=str(out/'counter_short_laptop.png'))
    if not rtl and exchange and count==5 and width==1008:
     page.evaluate("document.querySelector('.pos-cart-scroll').scrollTop=0")
     page.screenshot(path=str(out/'counter_small_laptop.png'))
    print(*state,'all controls reachable, fixed panels stable' if width>=768 else 'mobile fallback reachable')
    page.close()
 b.close()
