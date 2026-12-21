// Integer fils, matching the SQL purchase line rounding. Sale values are estimates only.
function calculateDirectPurchase(items,allowZero=false){
    const limit=999999999999999999n;
    const mills=value=>{const m=/^(\d+)(?:\.(\d{1,3}))?$/.exec(String(value));return m?BigInt(m[1])*1000n+BigInt((m[2]||"").padEnd(3,"0")):null;};
    const format=value=>String(value/1000n)+"."+String(value%1000n).padStart(3,"0");
    let cost=0n,tax=0n,sale=0n;const rows=[];
    let costValid=items.length>0&&items.length<=100,saleValid=costValid;
    for(const item of items){
        const q=mills(item.qty),r=mills(item.rate),d=mills(item.discount),t=mills(item.tax),s=mills(item.sale);
        let net=null,vat=null,sales=null;
        if(item.id&&q!==null&&q>0n&&q<=999999999000n&&r!==null&&(allowZero?r>=0n:r>0n)&&r<=999999999000n&&d!==null&&t!==null&&t<=100000n){
            const g=(q*r+500n)/1000n;
            if(g>=d&&g<=limit){net=g-d;vat=(net*t+50000n)/100000n;if(net+vat>limit)net=vat=null;}
        }
        if(net===null)costValid=false;else{cost+=net;tax+=vat;}
        if(item.id&&q!==null&&q>0n&&s!==null){sales=(q*s+500n)/1000n;if(sales>limit)sales=null;}
        if(sales===null)saleValid=false;else sale+=sales;
        rows.push({cost:net===null?"—":format(net),sale:sales===null?"—":format(sales)});
    }
    if(cost+tax>limit||(!allowZero&&cost+tax<=0n))costValid=false;
    if(sale>limit)saleValid=false;
    return {valid:costValid,cost:costValid?format(cost):"",tax:costValid?format(tax):"",total:costValid?format(cost+tax):"",sale:saleValid?format(sale):"",rows};
}
if(typeof module!=="undefined"&&module.exports)module.exports=calculateDirectPurchase;
if(typeof document!=="undefined")(()=>{
    const form=document.getElementById("purchase-form"),lines=document.getElementById("purchase-lines");
    if(!form||!lines||lines.dataset.directTotals!=="true")return;
    const total=form.querySelector("[data-direct-invoice-total]"),cost=form.querySelector("[data-direct-net-cost]"),sale=form.querySelector("[data-direct-net-sale]"),error=form.querySelector("[data-direct-total-error]");
    const out=(selector,v)=>{form.querySelector(selector).textContent=v||"—";};
    function sync(){
        const rows=[...lines.querySelectorAll("[data-purchase-line]")];
        const result=calculateDirectPurchase(rows.map(row=>{
            const tax=row.querySelector("[data-direct-tax]"),barcode=row.querySelector("[data-item-barcode]");
            return {id:barcode?.validity?.customError?"":row.querySelector(".item-picker select").value,
                qty:row.querySelector('input[name$=".Quantity"]').value,rate:row.querySelector('input[name$=".Rate"]').value,
                discount:row.querySelector('input[name$=".Discount"]').value,tax:tax?tax.selectedOptions[0]?.dataset.rate??"": "0",
                sale:row.querySelector("[data-item-sale-price]").textContent};
        }),lines.dataset.orderDraft==="true");
        cost.value=result.cost;total.value=result.total;sale.value=result.sale;
        out("[data-direct-footer-cost]",result.cost);out("[data-direct-footer-tax]",result.tax);out("[data-direct-footer-total]",result.total);out("[data-direct-footer-sale]",result.sale);
        rows.forEach((row,i)=>row.querySelector("[data-direct-line-sale]").textContent=result.rows[i].sale);
        if(result.valid)error.hidden=true;
        return result.valid;
    }
    lines.addEventListener("input",sync);lines.addEventListener("change",sync);
    new MutationObserver(sync).observe(lines,{childList:true});
    form.addEventListener("submit",event=>{if(!sync()){event.preventDefault();event.stopImmediatePropagation();error.hidden=false;}},true);
    sync();
})();
