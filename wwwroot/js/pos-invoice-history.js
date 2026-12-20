(() => {
    const dialog=document.getElementById("pos-invoice-dialog");
    if(!dialog)return;
    const open=document.getElementById("pos-find-invoice"), close=document.getElementById("pos-invoice-close");
    const quick=document.getElementById("pos-previous-query");
    const query=document.getElementById("pos-invoice-query"), search=document.getElementById("pos-invoice-search");
    const customer=document.getElementById("pos-invoice-name"),mobile=document.getElementById("pos-invoice-mobile");
    const results=document.getElementById("pos-invoice-results"),message=document.getElementById("pos-invoice-message");
    const form=document.getElementById("sales-form"),catalog=document.getElementById("sale-catalog");
    const slots=["customer","lines","summary"].map(name=>({name,node:document.getElementById("pos-historical-"+name)}));
    const number=document.getElementById("pos-current-invoice-number"),count=document.getElementById("sale-count");
    if(!form||!number||!count||!open)return;
    let request,sequence=0,page=1,lastQuery={},previousNumber="",previousCount="";
    let hidden=new Map(), priorCatalogInert=false;
    function hide(node){if(!node||hidden.has(node))return;hidden.set(node,{hidden:node.hidden,inert:node.inert});node.hidden=true;node.inert=true;}
    function bindInvoice(fragment){
        if(slots.some(s=>!s.node))return false;
        const templates=slots.map(s=>fragment.querySelector("template[data-history-"+s.name+"]"));
        if(templates.some(t=>!t))return false;
        const invoice=fragment.querySelector("template[data-history-number]"),items=fragment.querySelector("template[data-history-count]");
        if(!invoice||!items)return false;
        if(form.dataset.historyBound!=="true"){
            previousNumber=number.textContent;previousCount=count.textContent;priorCatalogInert=catalog?.inert??false;
            form.dataset.historyBound="true";
            hide(form.querySelector(".pos-customer-fields"));
            hide(form.querySelector(".pos-cart-head"));hide(document.getElementById("sale-lines"));
            for(const node of [...slots[2].node.parentElement.children])if(node!==slots[2].node&&!node.classList.contains("pos-panel-heading"))hide(node);
            if(catalog)catalog.inert=true;
        }
        slots.forEach((s,i)=>{s.node.replaceChildren(templates[i].content.cloneNode(true));s.node.hidden=false;});
        number.textContent=invoice.content.textContent.trim();count.textContent=items.content.textContent.trim();
        dialog.close();slots[0].node.querySelector("[data-history-resume]")?.focus();return true;
    }
    function resume(){
        if(form.dataset.historyBound!=="true")return;
        for(const slot of slots){slot.node.hidden=true;slot.node.replaceChildren();}
        for(const [node,prior] of hidden){node.hidden=prior.hidden;node.inert=prior.inert;}hidden.clear();
        number.textContent=previousNumber;count.textContent=previousCount;
        if(catalog)catalog.inert=priorCatalogInert;
        delete form.dataset.historyBound;
        form.dispatchEvent(new Event("input",{bubbles:true}));
        (quick||open).focus();
    }
    slots[0].node?.addEventListener("click",e=>{
        if(e.target.closest("[data-history-resume]"))resume();
        else if(e.target.closest("[data-history-find]"))openLookup();
    });
    form?.addEventListener("submit",e=>{if(form.dataset.historyBound==="true"){e.preventDefault();e.stopImmediatePropagation();}},true);
    form?.addEventListener("keydown",e=>{if(form.dataset.historyBound==="true" && /^F\d+$/.test(e.key)){e.preventDefault();e.stopImmediatePropagation();}},true);
    function status(text){message.textContent=text;message.hidden=!text;}
    async function load(kind,params,autoOpen=false){
        request?.abort();request=new AbortController();const seq=++sequence;
        results.replaceChildren();status(dialog.dataset.loading);
        try {
            const url=new URL(kind==="list"?dialog.dataset.searchUrl:dialog.dataset.detailUrl,location.origin);
            for(const [key,value] of Object.entries(params))url.searchParams.set(key,String(value));
            const response=await fetch(url,{headers:{Accept:"text/html"},signal:request.signal,cache:"no-store"});
            if(!response.ok || response.redirected)throw Error("invoice");
            const html=await response.text();
            if(seq!==sequence || !dialog.open)return;
            // Razor encodes invoice/customer data. Only accept the expected same-origin partial.
            const template=document.createElement("template");template.innerHTML=html;
            if(!template.content.querySelector(kind==="list"?"[data-pos-history-list]":"[data-pos-history-detail]"))throw Error("invoice");
            if(kind==="list"&&autoOpen&&params.invoiceNo){
                const exact=[...template.content.querySelectorAll("[data-pos-invoice-number]")].filter(b=>b.dataset.posInvoiceNumber.trim().toUpperCase()===params.invoiceNo.trim().toUpperCase());
                if(exact.length===1){await load("detail",{id:exact[0].dataset.posInvoiceId});return;}
            }
            if(kind==="detail"&&bindInvoice(template.content))return;
            results.replaceChildren(template.content);status("");
        }catch(e){if(seq===sequence && e.name!=="AbortError" && dialog.open)status(dialog.dataset.error);}
    }
    function find(wanted=1,autoOpen=false){
        page=wanted;
        lastQuery={invoiceNo:query.value.trim(),customerName:customer.value.trim(),mobileNo:mobile.value.trim()};
        load("list",{...lastQuery,page},autoOpen);
    }
    function restore(wanted){
        query.value=lastQuery.invoiceNo;
        customer.value=lastQuery.customerName;
        mobile.value=lastQuery.mobileNo;
        find(wanted);
    }
    function openLookup(){
        const term=quick?.value.trim()||"";
        const phone=/^[0-9]{8}$/.test(term);
        query.value=phone?"":term;
        mobile.value=phone?term:"";
        customer.value="";
        dialog.showModal();find(1,true);query.focus();
    }
    open.addEventListener("click",openLookup);
    quick?.addEventListener("keydown",e=>{if(e.key==="Enter"){e.preventDefault();e.stopPropagation();if(!e.repeat)openLookup();}});
    close.addEventListener("click",()=>dialog.close());
    dialog.addEventListener("close",()=>{++sequence;request?.abort();results.replaceChildren();status("");if(form?.dataset.historyBound==="true")slots[0].node.querySelector("[data-history-resume]")?.focus();else (quick||open).focus();});
    search.addEventListener("click",()=>find(1,true));
    for(const field of [query,customer,mobile])field.addEventListener("keydown",e=>{if(e.key==="Enter"){e.preventDefault();find(1,true);}});
    results.addEventListener("click",e=>{
        const item=e.target.closest("[data-pos-invoice-id]"),next=e.target.closest("[data-pos-history-page]");
        if(item)load("detail",{id:item.dataset.posInvoiceId});
        else if(next&&!next.disabled){restore(Number(next.dataset.posHistoryPage));}
        else if(e.target.closest("[data-pos-history-back]")){restore(page);}
    });
})();
