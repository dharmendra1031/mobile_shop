// Shared purchase/quotation item picker. Only original Lines[...] fields are posted.
(() => {
 const lines=document.querySelector("[data-product-grid]"), dialog=document.getElementById("transaction-product-dialog");
 if(!lines||!dialog)return;
 const form=lines.closest("form"), error=form.querySelector("[data-product-grid-error]");
 const query=dialog.querySelector("[data-picker-query]"), results=dialog.querySelector("[data-picker-results]"), status=dialog.querySelector("[data-picker-status]");
 const prev=dialog.querySelector("[data-picker-prev]"), next=dialog.querySelector("[data-picker-next]"), pageLabel=dialog.querySelector("[data-picker-page]");
 const rows=()=>[...lines.querySelectorAll("[data-purchase-line]")];
 const fields=row=>({id:row.querySelector(".item-picker select"), barcode:row.querySelector("[data-item-barcode]"), rate:row.querySelector('input[name$=".Rate"]'), qty:row.querySelector('input[name$=".Quantity"]')});
 const state=new WeakMap();
 const entry=document.getElementById("purchase-entry"), entryBarcode=entry?.querySelector("[data-entry-barcode]");
 let entryBusy=false;
 let target=null, page=1, more=false, timer, request, version=0;
 const message=(el,value)=>{el.textContent=value||"";el.hidden=!value;};
 function searchUrl(params){
   const url=new URL(lines.dataset.url,location.href);
   url.searchParams.set("source",lines.dataset.source);
   for(const [key,value] of Object.entries(params))url.searchParams.set(key,String(value));
   return url;
 }
 async function get(params,signal){
   const response=await fetch(searchUrl(params),{signal,headers:{Accept:"application/json"},cache:"no-store"});
   if(!response.ok)throw Error("lookup");
   return response.json();
 }
 function show(row,item,hydrate=false){
   const f=fields(row), s=state.get(row);
   if(!hydrate&&rows().some(x=>x!==row&&fields(x).id.value===String(item.id)))return false;
   f.id.replaceChildren(new Option(item.name,String(item.id),true,true));
   f.barcode.value=item.barcode||"";
   s.barcode=f.barcode.value;s.selected=String(item.id);s.dirty=false;
   f.barcode.setCustomValidity("");
   for(const [key,value] of [["code",lines.dataset.showBrand==="true"?item.brand:item.code],["name",item.name],["unit",item.unit]])row.querySelector("[data-item-"+key+"]").textContent=value||"";
   const salePrice=row.querySelector("[data-item-sale-price]");
   if(salePrice)salePrice.textContent=item.salePrice??"—";
   if(!hydrate){f.rate.value=item.rate;if(!f.qty.value||Number(f.qty.value)<=0)f.qty.value="1";}
   f.id.dispatchEvent(new Event("change",{bubbles:true}));
   return true;
 }
 // The blank purchase search row is not a bound Lines[] row. Only a confirmed item is appended.
 function selectItem(row,item){
   if(row!==entry)return show(row,item)?{row}: {error:lines.dataset.duplicate};
   if(rows().some(x=>fields(x).id.value===String(item.id)))return {error:lines.dataset.duplicate};
   const added=lines.appendPurchaseRow?.();
   if(!added)return {error:entry.dataset.limit};
   init(added);
   show(added,item);
   // A lookup may finish while the next barcode is being typed.
   sync();
   return {row:added};
 }
 function init(row){
   if(state.has(row))return;
   const f=fields(row), s={barcode:"",selected:f.id.value,dirty:false,busy:false};state.set(row,s);
   f.barcode.setCustomValidity(lines.dataset.required);
   if(f.id.value){
      const selected=f.id.value;
      get({selectedId:selected}).then(data=>{
        if(!row.isConnected||s.dirty||f.id.value!==selected)return;
        const item=data.items.find(x=>String(x.id)===selected);
        if(item)show(row,item,true);
        else message(error,lines.dataset.required);
      }).catch(()=>{if(row.isConnected&&!s.dirty)message(error,lines.dataset.error);});
   }
 }
 // Purchase preview is net before VAT; persisted tax/discount calculations stay in SQL.
 const milli=v=>{const m=/^(\d+)(?:\.(\d{1,3}))?$/.exec(String(v));return m?BigInt(m[1])*1000n+BigInt((m[2]||"").padEnd(3,"0")):null;};
 function net(row){
   const cell=row.querySelector("[data-purchase-net]");if(!cell)return;
   const f=fields(row), q=milli(f.qty.value), r=milli(f.rate.value), d=milli(row.querySelector('input[name$=".Discount"]').value);
   const value=q!==null&&r!==null&&d!==null?(q*r+500n)/1000n-d:null;
   cell.textContent=f.id.value&&q>0n&&value!==null&&value>=0n?String(value/1000n)+"."+String(value%1000n).padStart(3,"0"):"—";
 }
 function sync(){rows().forEach((row,i)=>{row.querySelector("[data-item-seq]").textContent=String(i+1);init(row);net(row);});}
 async function load(p){
   clearTimeout(timer);request?.abort();const ctrl=new AbortController();request=ctrl;const seq=++version;
   results.replaceChildren();prev.disabled=next.disabled=true;message(status,dialog.dataset.loading);
   try{
      const data=await get({q:query.value.trim(),page:p},ctrl.signal);
      if(seq!==version||!dialog.open)return;
      page=p;more=data.hasMore===true;pageLabel.textContent=String(page);
      data.items.forEach((item,i)=>{
        const tr=document.createElement("tr");
        for(const [j,value] of [(p-1)*40+i+1,item.barcode,lines.dataset.showBrand==="true"?item.brand:item.code,item.name,item.unit,item.rate].entries()){
          const td=document.createElement("td");
          if(j===3){const button=document.createElement("button");button.type="button";button.className="stock-result-select";button.textContent=value||"";td.append(button);}
          else td.textContent=value??"";
          tr.append(td);
        }
        tr.addEventListener("click",()=>{
          if(!target?.isConnected)return;
          if(form.dataset.submitting)return;
          const selected=selectItem(target,item);
          if(selected.error){message(status,selected.error);return;}
          if(target===entry)entryBarcode.value="";
          const row=selected.row;dialog.close();message(error,"");fields(row).qty.focus();fields(row).qty.select();net(row);
        });
        results.append(tr);
      });
      message(status,data.items.length?"":dialog.dataset.empty);
   }catch(e){if(seq===version&&e.name!=="AbortError"){more=false;message(status,lines.dataset.error);}}
   finally{if(seq===version&&dialog.open){prev.disabled=page<=1;next.disabled=!more;}}
 }
 function open(row,term=""){
   if(dialog.open||!row.isConnected||form.dataset.submitting)return;
   target=row;query.value=term;page=1;more=false;dialog.showModal();query.focus();query.select();load(1);
 }
 lines.addEventListener("click",e=>{const b=e.target.closest("[data-item-search]");if(b){const row=b.closest("[data-purchase-line]");open(row,state.get(row)?.dirty?fields(row).barcode.value.trim():"");}});
 lines.addEventListener("input",e=>{
   const row=e.target.closest("[data-purchase-line]");if(!row)return;
   if(e.target.matches("[data-item-barcode]")){
      const s=state.get(row);s.dirty=e.target.value!==s.barcode||!s.selected;
      e.target.setCustomValidity(s.dirty?lines.dataset.required:"");message(error,"");
   }
   net(row);
 });
 lines.addEventListener("keydown",async e=>{
   if(e.key!=="Enter"||e.isComposing||!e.target.matches("[data-item-barcode]"))return;
   e.preventDefault();e.stopPropagation();if(e.repeat||form.dataset.submitting)return;
   const row=e.target.closest("[data-purchase-line]"),f=fields(row),s=state.get(row),term=f.barcode.value.trim();
   if(s.busy)return;
   if(!s.dirty&&s.selected&&term){f.qty.focus();f.qty.select();return;}
   if(!term||term.length>64||lines.dataset.barcodeEnabled!=="true"){open(row,term);return;}
   s.busy=true;message(error,"");
   try{
      const data=await get({q:term,exactBarcode:true});
      if(!row.isConnected||f.barcode.value.trim()!==term)return;
      if(data.items.length!==1){open(row,term);return;}
      if(!show(row,data.items[0])){message(error,lines.dataset.duplicate);return;}
      f.qty.focus();f.qty.select();net(row);
   }catch{if(row.isConnected&&f.barcode.value.trim()===term)message(error,lines.dataset.error);}
   finally{s.busy=false;}
 });
 if(entry){
   entry.querySelector("[data-entry-search]").addEventListener("click",()=>{
      if(!entryBusy)open(entry,entryBarcode.value.trim());
   });
   entryBarcode.addEventListener("input",()=>message(error,""));
   const queue=[];
   let unresolved=0;
   function failed(term,reason,keepSeparate){
      if(!keepSeparate&&!queue.length&&!entryBarcode.value&&!entryBarcode.disabled&&!dialog.open){
         entryBarcode.value=term;
         if(document.activeElement===entryBarcode)entryBarcode.select();
         message(error,reason);
         return;
      }
      // Keep failures separate so neither a queued scan nor partial input is overwritten.
      const line=document.createElement("div");
      line.className="validation";
      line.setAttribute("role","alert");
      line.textContent=term+" — "+reason+" ";
      unresolved++;
      for(const retry of [true,false]){
         const button=document.createElement("button");
         button.type="button";
         button.className="button secondary";
         button.textContent=retry?entry.dataset.retry:entry.dataset.dismiss;
         button.addEventListener("click",()=>{
            line.remove();
            unresolved--;
            if(retry)enqueue(term,true);
            if(!entryBarcode.disabled)entryBarcode.focus();
         },{once:true});
         line.append(button);
      }
      error.after(line);
   }
   async function enqueue(term,keepSeparate=false){
      queue.push(term);
      if(entryBusy)return;
      entryBusy=true;
      message(error,"");
      try{
         for(;queue.length;keepSeparate=true){
            const code=queue.shift();
            let data;
            try{data=await get({q:code,exactBarcode:true});}
            catch{failed(code,lines.dataset.error,keepSeparate);continue;}
            if(data.items?.length!==1){
               failed(code,lines.dataset.required,keepSeparate);
               if(!keepSeparate&&entryBarcode.value===code&&!queue.length&&!entryBarcode.disabled&&!dialog.open)open(entry,code);
               continue;
            }
            const selected=selectItem(entry,data.items[0]);
            if(selected.error)failed(code,selected.error,keepSeparate);
         }
      }finally{entryBusy=false;}
   }
   entryBarcode.addEventListener("keydown",e=>{
      if(e.key!=="Enter"||e.isComposing)return;
      e.preventDefault();e.stopPropagation();
      if(e.repeat||form.dataset.submitting||entryBarcode.disabled)return;
      const term=entryBarcode.value.trim();
      if(!term||term.length>64||lines.dataset.barcodeEnabled!=="true"){
         if(!entryBusy)open(entry,term);
         return;
      }
      entryBarcode.value="";
      return enqueue(term);
   });
   form.addEventListener("submit",e=>{
      if(entryBusy||unresolved||rows().some(r=>state.get(r)?.busy)||dialog.open||entryBarcode.value.trim()||!rows().length){
        e.preventDefault();e.stopImmediatePropagation();message(error,entryBusy?entry.dataset.pending:lines.dataset.required);
        if(!entryBarcode.disabled)entryBarcode.focus();
      }
   },true);
 }
 dialog.querySelector("[data-picker-close]").addEventListener("click",()=>dialog.close());
 dialog.querySelector("[data-picker-go]").addEventListener("click",()=>load(1));
 query.addEventListener("input",()=>{clearTimeout(timer);request?.abort();++version;results.replaceChildren();prev.disabled=next.disabled=true;timer=setTimeout(()=>load(1),200);});
 query.addEventListener("keydown",e=>{if(e.key==="Enter"&&!e.isComposing){e.preventDefault();load(1);}});
 prev.addEventListener("click",()=>{if(page>1)load(page-1);});
 next.addEventListener("click",()=>{if(more)load(page+1);});
 dialog.addEventListener("close",()=>{clearTimeout(timer);request?.abort();++version;});
 // The original add-row handler runs first; focus the new row's barcode.
 document.getElementById("purchase-add")?.addEventListener("click",()=>{
   sync();const row=rows().at(-1);if(row)fields(row).barcode.focus();
 });
 new MutationObserver(sync).observe(lines,{childList:true});
 sync();
})();
