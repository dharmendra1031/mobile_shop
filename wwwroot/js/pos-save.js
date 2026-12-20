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
        if(submitter?.name==="print" && submitter.value==="true"){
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
            if(submitter?.name==="saveDraft"){
                if(!Number.isInteger(result.draftId)||result.draftId<=0||!result.nextUrl)throw Error("missing draft");
                const draft=new URL(result.nextUrl,location.href);
                if(draft.origin!==location.origin)throw Error("invalid destination");
                saved=true;location.replace(draft.href);return;
            }
            if(!Number.isInteger(result.id)||result.id<=0||!result.invoiceUrl||!result.nextUrl)throw Error("missing invoice");
            const invoice=new URL(result.invoiceUrl,location.href),next=new URL(result.nextUrl,location.href);
            if(invoice.origin!==location.origin||next.origin!==location.origin)throw Error("invalid destination");
            saved=true;
            if(popup&&!popup.closed){try{popup.location.replace(invoice.href);}catch{}}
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
