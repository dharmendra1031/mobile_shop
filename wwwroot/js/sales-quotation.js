// Preview in integer fils; SQL remains authoritative for persisted amounts.
function quotationTotals(items, headerDiscount) {
    const mills = value => {
        const m = /^(\d+)(?:\.(\d{1,3}))?$/.exec(String(value));
        return m ? BigInt(m[1])*1000n+BigInt((m[2]||'').padEnd(3,'0')) : null;
    };
    const discount = mills(headerDiscount);
    if(discount===null || discount>999999999999000n || items.length<1 || items.length>100) return null;
    const rows=[];const ids=new Set();let gross=0n, lineDiscount=0n, base=0n;
    for(const item of items){
        const id=Number(item.id),q=mills(item.qty),r=mills(item.rate),d=mills(item.discount),tax=mills(item.tax);
        if(!Number.isSafeInteger(id)||id<=0||ids.has(id)||q===null||r===null||d===null||tax===null||
           q<=0n||q>999999999000n||r>999999999000n||d>999999999999000n||tax>100000n) return null;
        ids.add(id);
        const g=(q*r+500n)/1000n;
        if(d>g)return null;
        gross+=g;lineDiscount+=d;base+=g-d;
        rows.push({id,base:g-d,tax});
    }
    if(base<=0n||base>999999999999999n||discount>=base)return null;
    rows.sort((a,b)=>a.id-b.id);
    const mixed=new Set(rows.map(x=>x.tax)).size>1;
    let remaining=discount,vat=0n,cumulative=0n;
    const totals=new Map();
    for(const row of rows){
        const prior=cumulative;cumulative+=row.base;
        const allocated=mixed?(discount*cumulative/base-discount*prior/base):(remaining<row.base?remaining:row.base);
        remaining-=allocated;
        const net=row.base-allocated,tax=(net*row.tax+50000n)/100000n;
        vat+=tax;totals.set(row.id,net+tax);
    }
    const net=base-discount;
    return {gross,discount:lineDiscount+discount,net,tax:vat,total:net+vat,lines:totals};
}
if(typeof module!=='undefined' && module.exports) module.exports=quotationTotals;
if(typeof document!=='undefined') (() => {
    const lines=document.getElementById('purchase-lines'),form=document.getElementById('quotation-form');
    if(!lines||!form||!window.jQuery)return;
    const pending=new WeakMap(), format=x=>(x/1000n)+'.'+String(x%1000n).padStart(3,'0');
    function preview(){
        const rows=[...lines.querySelectorAll('[data-purchase-line]')];
        const items=rows.map(row=>{
            const tax=row.querySelector('[data-quote-tax]');
            return {id:row.querySelector('[data-reference="QuoteProduct"] select').value,
              qty:row.querySelector('[data-quote-qty]').value,rate:row.querySelector('[data-quote-rate]').value,
              discount:row.querySelector('[data-quote-discount]').value,
              tax:tax?(tax.selectedOptions[0]?.dataset.rate??''):'0'};
        });
        const result=quotationTotals(items,form.querySelector('[name="QuoteDiscount"]').value);
        for(const el of form.querySelectorAll('[data-quote-total]'))el.textContent=result?format(result[el.dataset.quoteTotal]):'—';
        rows.forEach((row,i)=>row.querySelector('[data-quote-line-total]').textContent=result?format(result.lines.get(Number(items[i].id))):'—');
        document.getElementById('quote-preview-message').hidden=!!result;
    }
    form.addEventListener('input',preview);
    form.addEventListener('change',preview);
    window.jQuery(lines).on('select2:select select2:clear','[data-quote-tax]',preview);
    window.jQuery(lines).on('select2:select select2:clear','[data-reference="QuoteProduct"] select',async function(){
        const row=this.closest('[data-purchase-line]'),rate=row?.querySelector('[data-quote-rate]');
        if(!rate)return;
        pending.get(this)?.abort();
        const id=this.value;rate.value='';preview();
        if(!id)return;
        const request=new AbortController();pending.set(this,request);
        try{
            const url=new URL(lines.dataset.priceUrl,window.location.href);url.searchParams.set('id',id);
            const response=await fetch(url,{signal:request.signal,credentials:'same-origin'});
            if(!response.ok)return;
            const result=await response.json();
            if(!request.signal.aborted&&this.value===id&&row.isConnected){rate.value=result.rate;preview();}
        }catch(error){if(!request.signal.aborted&&this.value===id&&row.isConnected){rate.value='';preview();}}
    });
    new MutationObserver(preview).observe(lines,{childList:true});
    preview();
})();
