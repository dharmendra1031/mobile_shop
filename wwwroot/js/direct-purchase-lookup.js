(() => {
    const dialog=document.getElementById("direct-lookup-dialog"),form=document.getElementById("purchase-form");
    if(!dialog||!form)return;
    const el=key=>dialog.querySelector(key),query=el("[data-direct-query]"),body=el("[data-direct-results]"),
        status=el("[data-direct-status]"),prev=el("[data-direct-prev]"),next=el("[data-direct-next]"),
        mobileHead=el("[data-direct-mobile-head]"),title=document.getElementById("direct-lookup-title");
    let kind="store",page=1,request=null,opener=null;
    const field=id=>document.getElementById(id);
    function choose(row){
        if(!Number.isInteger(row.id)||row.id<=0)return;
        if(kind==="store"){
            field("DirectStoreId").value=String(row.id);
            field("direct-store-code").value=row.code??"";
            field("direct-store-name").value=row.name??"";
            const number=field("direct-transaction-number");
            if(number&&number.dataset.fixedNumber!=="true")number.value=row.nextInvoice??number.dataset.unconfigured;
        }else{
            field("SupplierId").value=String(row.id);
            field("direct-supplier-code").value=row.code??"";
            field("direct-supplier-name").value=row.name??"";
            field("direct-supplier-mobile").value=row.mobile??"";
        }
        dialog.close();
    }
    async function load(){
        request?.abort();
        const controller=new AbortController();request=controller;
        body.replaceChildren();prev.disabled=next.disabled=true;status.hidden=false;status.textContent=dialog.dataset.loading;
        el("[data-direct-page]").textContent=String(page);
        try{
            const url=new URL(dialog.dataset.url,location.href);
            url.searchParams.set("kind",kind);url.searchParams.set("q",query.value.trim());url.searchParams.set("page",String(page));
            const res=await fetch(url,{signal:controller.signal,cache:"no-store",headers:{"Accept":"application/json"}});
            if(!res.ok||res.redirected)throw Error();
            const data=await res.json();
            if(request!==controller||!dialog.open)return;
            if(!Array.isArray(data.items))throw Error();
            for(const item of data.items){
                const tr=document.createElement("tr"),code=document.createElement("td"),button=document.createElement("button"),name=document.createElement("td");
                button.type="button";button.className="button secondary";button.textContent=item.code??"";code.append(button);
                name.textContent=item.name??"";tr.append(code,name);
                if(kind==="supplier"){const mobile=document.createElement("td");mobile.textContent=item.mobile??"";mobile.dir="ltr";tr.append(mobile);}
                tr.addEventListener("click",()=>choose(item));body.append(tr);
            }
            status.hidden=data.items.length>0;status.textContent=dialog.dataset.empty;
            prev.disabled=page<=1;next.disabled=!data.hasMore;
        }catch{
            if(request!==controller||controller.signal.aborted)return;
            status.hidden=false;status.textContent=dialog.dataset.error;prev.disabled=page<=1;
        }
    }
    form.querySelectorAll("[data-direct-lookup]").forEach(button=>button.addEventListener("click",()=>{
        kind=button.dataset.directLookup;opener=button;page=1;query.value="";
        mobileHead.hidden=kind!=="supplier";title.textContent=kind==="supplier"?dialog.dataset.supplierTitle:dialog.dataset.storeTitle;
        dialog.showModal();query.focus();load();
    }));
    el("[data-direct-close]").addEventListener("click",()=>dialog.close());
    el("[data-direct-go]").addEventListener("click",()=>{page=1;load();});
    query.addEventListener("keydown",event=>{if(event.key==="Enter"){event.preventDefault();page=1;load();}});
    prev.addEventListener("click",()=>{if(page>1){page--;load();}});
    next.addEventListener("click",()=>{if(!next.disabled){page++;load();}});
    dialog.addEventListener("close",()=>{request?.abort();opener?.focus();});
    form.addEventListener("submit",event=>{
        if(Number(field("SupplierId").value)>0&&Number(field("DirectStoreId").value)>0)return;
        event.preventDefault();event.stopImmediatePropagation();
        form.querySelector('[data-direct-lookup="'+(Number(field("DirectStoreId").value)>0?"supplier":"store")+'"]').click();
    },true);
})();
