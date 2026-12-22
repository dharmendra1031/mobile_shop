// Save once, retain the cart on failure, and open the confirmed invoice in a separate tab.
(() => {
    const form=document.getElementById("sales-form");
    if(!form||!window.fetch||!window.FormData)return;
    const error=document.getElementById("sale-error");
    const show=message=>{error.textContent=message;error.hidden=false;};
    form.addEventListener("submit",async event=>{
        if(event.defaultPrevented)return;
        event.preventDefault();
        if(form.dataset.submitting||form.dataset.historyBound==="true")return;
        const submitter=event.submitter;
        if(submitter?.disabled)return;
        const payload=new FormData(form);
        if(submitter?.name)payload.set(submitter.name,submitter.value);
        const buttons=[...form.querySelectorAll("[data-sale-submit]")], prior=buttons.map(b=>b.disabled);
        let popup=null;
        const printRequested=submitter?.name==="print" && submitter.value==="true";
        if(printRequested){
            try{popup=window.open("about:blank","_blank");if(popup)popup.opener=null;}catch{}
        }
        form.dataset.submitting="true";form.inert=true;
        buttons.forEach(b=>b.disabled=true);error.hidden=true;
        let saved=false;
        try{
            const response=await fetch(form.action,{method:"POST",body:payload,headers:{"X-Pos-Submit":"1",Accept:"application/json"},cache:"no-store"});
            if(response.redirected||!response.headers.get("content-type")?.includes("application/json"))throw Error("unexpected response");
            const result=await response.json();
            if(!response.ok){show(Array.isArray(result.errors)&&result.errors.length?result.errors.join(" "):form.dataset.saveError);return;}
            if(!Number.isInteger(result.id)||result.id<=0||!result.invoiceUrl||!result.nextUrl)throw Error("missing invoice");
            const invoice=new URL(result.invoiceUrl,location.href),next=new URL(result.nextUrl,location.href);
            if(invoice.origin!==location.origin||next.origin!==location.origin)throw Error("invalid destination");
            saved=true;
            if(printRequested && popup && !popup.closed){
                try{
                    // Submit the existing protected print POST directly in the reserved tab.
                    // Never navigate through invoice Details on the successful Save & Print path.
                    const url=new URL(result.printUrl,location.href);
                    const token=payload.get("__RequestVerificationToken");
                    if(!result.printUrl || url.origin!==location.origin || typeof token!=="string" || !token)
                        throw Error("print destination unavailable");
                    const printForm=popup.document.createElement("form");
                    printForm.method="POST";printForm.action=url.href;printForm.target="_self";
                    for(const [name,value] of [["id",String(result.id)],["__RequestVerificationToken",token]]){
                        const field=popup.document.createElement("input");
                        field.type="hidden";field.name=name;field.value=value;printForm.appendChild(field);
                    }
                    popup.document.body.appendChild(printForm);
                    printForm.submit();
                }catch{
                    // Invoice is already committed; the original saved-bill link remains available on the next POS page.
                    try{popup.close();}catch{}
                }
            }
            location.replace(next.href);
        }catch{show(form.dataset.saveError);}
        finally{
            if(!saved){
                try{if(popup&&!popup.closed)popup.close();}catch{}
                delete form.dataset.submitting;form.inert=false;
                buttons.forEach((b,i)=>b.disabled=prior[i]);
            }
        }
    });
})();
