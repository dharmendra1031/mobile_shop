(() => {
  const max=999999999999999999n;
  const milli=s=>{const m=String(s).match(/^(\d{1,15})(?:\.(\d{1,3}))?$/);return m?BigInt(m[1])*1000n+BigInt((m[2]||"").padEnd(3,"0")):null;};
  const fmt=n=>String(n/1000n)+"."+String(n%1000n).padStart(3,"0");
  function estimate(quantity,available,costValue){
    const q=milli(quantity),balance=milli(available),value=milli(costValue);
    let cost=null;
    if(q!==null&&q>0n&&q<=max&&balance!==null&&balance>0n&&q<=balance&&value!==null){
      const r=(value*q+balance/2n)/balance;if(r<=max)cost=r;
    }
    const rate=balance!==null&&balance>0n&&value!==null?(value*1000n+balance/2n)/balance:null;
    return {cost,rate:rate!==null&&rate<=max?rate:null};
  }
  function sellingTotal(quantity,price){
    const q=milli(quantity),p=milli(price);
    if(q===null||q<=0n||q>max||p===null)return null;
    const total=(q*p+500n)/1000n;
    return total<=max?total:null;
  }
  function stockState(quantity,available){
    const q=milli(quantity),balance=milli(available);
    const valid=q!==null&&q>0n&&q<=max;
    return {valid,insufficient:valid&&(balance===null||balance<q)};
  }
  const canAdd=available=>!stockState("0.001",available).insufficient;
  if(typeof module!=="undefined"&&module.exports)module.exports={estimate,milli,fmt,sellingTotal,stockState,canAdd};
  if(typeof document==="undefined")return;
  const form=document.getElementById("transfer-voucher");
  if(!form)return;
  const get=id=>document.getElementById(id), lines=get("transfer-lines"), error=get("transfer-error");
  const storeDialog=get("transfer-store-dialog"),productDialog=get("transfer-product-dialog"), scan=get("transfer-scan");
  const query=get("transfer-product-query"), results=get("transfer-results"), status=get("transfer-search-status");
  const rows=new Map();let idx=0,searchTimer,request,version=0,page=1,hasMore=false,scanning=false;
  const showCost=form.dataset.showCost==="true",brand=get("transfer-brand");
  const stockWarning=get("transfer-stock-warning");
  function say(message=""){error.textContent=message;error.hidden=!message;}
  function cell(tr,text,number=false){const td=document.createElement("td");if(number)td.dataset.number="";td.textContent=text??"";tr.append(td);return td;}
  function update(){
    let sum=0n,saleSum=0n,known=true,saleKnown=true,seq=1,insufficient=false,valid=true;
    for(const {item,tr,qty,unit,total,saleTotal,serial,warning} of rows.values()){
      serial.textContent=String(seq++);
      const state=stockState(qty.value,item.balance);
      tr.classList.toggle("transfer-insufficient",state.insufficient);
      qty.setAttribute("aria-invalid",String(state.insufficient||!state.valid));
      warning.hidden=!state.insufficient;
      insufficient ||= state.insufficient;valid &&= state.valid;
      if(showCost){
        const {cost,rate}=estimate(qty.value,item.balance,item.costValue);
        unit.textContent=rate===null?"—":fmt(rate);
        total.textContent=cost===null?"—":fmt(cost);
        if(cost===null)known=false;else sum+=cost;
      }
      const sale=sellingTotal(qty.value,item.sellingPrice);
      saleTotal.textContent=sale===null?"—":fmt(sale);
      if(sale===null)saleKnown=false;else saleSum+=sale;
    }
    if(showCost)form.querySelectorAll("[data-transfer-total]").forEach(el=>{const v=known?fmt(sum):form.dataset.unknown;if(el.tagName==="INPUT")el.value=v;else el.textContent=v;});
    form.querySelectorAll("[data-transfer-sale-total]").forEach(el=>{const v=saleKnown?fmt(saleSum):form.dataset.unknown;if(el.tagName==="INPUT")el.value=v;else el.textContent=v;});
    stockWarning.hidden=!insufficient;stockWarning.textContent=insufficient?form.dataset.insufficient:"";
    const ready=rows.size>0&&!scanning&&!insufficient&&valid&&!!get("transfer-destination").value;
    get("transfer-save").disabled=!ready;
    get("transfer-entry-seq").textContent=String(rows.size+1);
    return ready;
  }
  function add(item,quantity="1",focus=true,restore=false){
    const id=String(item.id); if(!/^\d+$/.test(id)||Number(id)<=0)return false;
    if(!restore&&!canAdd(item.balance)){say(form.dataset.out);return false;}
    const old=rows.get(id);
    if(old){const q=milli(old.qty.value);if(q!==null&&q+1000n<=max)old.qty.value=fmt(q+1000n);update();if(focus)old.qty.focus();return true;}
    if(rows.size>=100){say(form.dataset.limit);return false;}
    const tr=document.createElement("tr"), serial=cell(tr,"");
    const index=idx++;
    const bind=document.createElement("input");bind.type="hidden";bind.name="Lines.Index";bind.value=String(index);serial.append(bind);
    const hidden=document.createElement("input");hidden.type="hidden";hidden.name="Lines["+index+"].ProductId";hidden.value=id;serial.append(hidden);
    const sn=document.createElement("span");serial.prepend(sn);
    cell(tr,item.barcode||"—");cell(tr,item.brand);cell(tr,item.partNumber);cell(tr,item.unit);cell(tr,item.balance??"—",true);
    const qty=document.createElement("input");qty.type="number";qty.required=true;qty.min="0.001";qty.max="999999999999999.999";qty.step="0.001";qty.name="Lines["+index+"].Quantity";qty.value=quantity;qty.setAttribute("aria-label","Quantity "+item.code);const qtyCell=cell(tr,"",true);qtyCell.append(qty);
    const warning=document.createElement("span");warning.className="transfer-stock-message";warning.textContent=form.dataset.short;warning.hidden=true;qtyCell.append(warning);
    const unit=showCost?cell(tr,"—",true):null;
    cell(tr,item.sellingPrice??"—",true);const total=showCost?cell(tr,"—",true):null;
    const saleTotal=cell(tr,"—",true);
    const remove=document.createElement("button");remove.type="button";remove.className="button secondary";remove.textContent="×";remove.setAttribute("aria-label",form.dataset.remove);cell(tr,"").append(remove);
    remove.addEventListener("click",()=>{rows.delete(id);tr.remove();update();});
    qty.addEventListener("input",update);
    rows.set(id,{item,tr,qty,unit,total,saleTotal,serial:sn,warning});lines.append(tr);update();if(focus){qty.focus();qty.select();}return true;
  }
  const storeQuery=get("transfer-store-query");
  get("transfer-store-open").addEventListener("click",()=>{storeQuery.value="";storeQuery.dispatchEvent(new Event("input"));storeDialog.showModal();storeQuery.focus();});
  storeQuery.addEventListener("input",()=>{const q=storeQuery.value.toLowerCase();storeDialog.querySelectorAll("[data-store-id]").forEach(tr=>tr.hidden=!(tr.dataset.storeCode+" "+tr.dataset.storeName).toLowerCase().includes(q));});
  storeDialog.addEventListener("click",e=>{const row=e.target.closest("[data-store-id]");if(!row)return;get("transfer-destination").value=row.dataset.storeId;get("transfer-to-code").value=row.dataset.storeCode;get("transfer-to-name").value=row.dataset.storeName;storeDialog.close();say();update();});
  for(const btn of document.querySelectorAll("[data-transfer-close]"))btn.addEventListener("click",()=>btn.closest("dialog").close());
  async function load(p){
    clearTimeout(searchTimer);request?.abort();request=new AbortController();const seq=++version;
    results.replaceChildren();status.textContent="…";get("transfer-prev").disabled=get("transfer-next").disabled=true;
    try{
      const url=new URL(form.dataset.productsUrl,location.origin);url.searchParams.set("q",query.value.trim());url.searchParams.set("page",String(p));if(brand.value)url.searchParams.set("brandId",brand.value);
      const r=await fetch(url,{signal:request.signal,cache:"no-store"});if(!r.ok)throw Error();
      const data=await r.json();if(seq!==version||!productDialog.open)return;
      page=p;hasMore=data.hasMore;get("transfer-page").textContent=String(p);
      for(const item of data.items){
        const row=document.createElement("tr");
        cell(row,item.barcode||"—");cell(row,item.brand);cell(row,item.partNumber);cell(row,item.unit);
        const available=cell(row,item.balance??"—",true);
        if(!canAdd(item.balance)){row.classList.add("transfer-insufficient");row.setAttribute("aria-disabled","true");const badge=document.createElement("span");badge.className="transfer-stock-message";badge.textContent=form.dataset.out;available.append(badge);}
        if(showCost){const rate=estimate("1",item.balance,item.costValue).rate;cell(row,rate===null?"—":fmt(rate),true);}
        cell(row,item.sellingPrice??"—",true);
        if(canAdd(item.balance)){
          row.classList.add("transfer-selectable");row.tabIndex=0;
          const choose=()=>{if(rows.size>=100&&!rows.has(String(item.id))){status.textContent=form.dataset.limit;return;}productDialog.close();if(add(item)){say();scan.value="";}};
          row.addEventListener("click",choose);
          row.addEventListener("keydown",e=>{if(e.key==="Enter"||e.key===" "){e.preventDefault();choose();}});
        }
        results.append(row);
      }
      status.textContent=data.items.length?"":form.dataset.none;
    }catch(e){if(seq===version&&e.name!=="AbortError")status.textContent=form.dataset.error;}
    finally{if(seq===version&&productDialog.open){get("transfer-prev").disabled=page<=1;get("transfer-next").disabled=!hasMore;}}
  }
  function open(q=""){if(productDialog.open)return;query.value=q;page=1;hasMore=false;productDialog.showModal();query.focus();load(1);}
  get("transfer-product-open").addEventListener("click",()=>open(scan.value.trim()));
  query.addEventListener("input",()=>{clearTimeout(searchTimer);request?.abort();++version;results.replaceChildren();searchTimer=setTimeout(()=>load(1),200);});
  query.addEventListener("keydown",e=>{if(e.key==="Enter"){e.preventDefault();load(1);}});
  brand.addEventListener("change",()=>load(1));get("transfer-search-button").addEventListener("click",()=>load(1));
  get("transfer-prev").addEventListener("click",()=>{if(page>1)load(page-1);});get("transfer-next").addEventListener("click",()=>{if(hasMore)load(page+1);});
  productDialog.addEventListener("close",()=>{request?.abort();clearTimeout(searchTimer);++version;});
  scan.addEventListener("keydown",async e=>{
    if(e.key!=="Enter"||e.isComposing)return;e.preventDefault();e.stopPropagation();
    const text=scan.value.trim();if(scanning)return;
    if(form.dataset.barcode!=="true"||!text||text.length>64){open(text);return;}
    scanning=true;update();
    try{const url=new URL(form.dataset.productsUrl,location.origin);url.searchParams.set("barcode",text);const r=await fetch(url,{cache:"no-store"});if(!r.ok)throw Error();const data=await r.json();if(data.items.length===1&&!data.hasMore){if(add(data.items[0],"1",false)){scan.value="";say();}else if(!canAdd(data.items[0].balance))open(text);}else open(text);}
    catch{say(form.dataset.error);}
    finally{scanning=false;update();}
  });
  form.addEventListener("submit",e=>{if(!update()){e.preventDefault();if(!stockWarning.hidden)return;say(rows.size===0?form.dataset.empty:form.dataset.error);if(!get("transfer-destination").value)get("transfer-store-open").focus();}});
  for(const row of JSON.parse(get("transfer-initial").textContent))add(row,row.quantity,false,true);
  update();
})();
