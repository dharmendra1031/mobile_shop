(() => {
    const get=id=>document.getElementById(id);
    const open=get("pos-new-customer"), dialog=get("pos-new-customer-dialog"), form=get("pos-new-customer-form"), customer=get("CustomerId");
    if(!open||!dialog||!form||!customer||!window.jQuery) return;
    const name=get("pos-quick-name"), mobile=get("pos-quick-mobile"), cancel=get("pos-new-customer-cancel");
    const save=get("pos-quick-save"), use=get("pos-quick-use-existing"), candidate=get("pos-quick-existing"), message=get("pos-quick-message");
    let pending=false, existing=null;
    const show=(text,error=false)=>{message.textContent=text;message.hidden=!text;message.classList.toggle("validation",error);};
    function clearCandidate(){
        existing=null;use.hidden=true;candidate.hidden=true;candidate.textContent="";
    }
    function select(record){
        const current=[...customer.options].find(option=>option.value===String(record.id));
        const option=current??new Option(record.text,String(record.id),true,true);
        if(current){option.text=record.text;option.selected=true;}
        else customer.add(option);
        if(option.dataset){
            option.dataset.customerName=record.customerName??"";
            option.dataset.customerMobile=record.customerMobile??"";
        }
        window.jQuery(customer).trigger("change");
        dialog.close();
    }
    open.addEventListener("click",()=>{
        if(dialog.open||pending||get("sales-form")?.dataset.submitting) return;
        form.reset();clearCandidate();show("");
        dialog.showModal();name.focus();
    });
    cancel.addEventListener("click",()=>{if(!pending) dialog.close();});
    dialog.addEventListener("cancel",event=>{if(pending) event.preventDefault();});
    name.addEventListener("input",()=>{clearCandidate();show("");});
    mobile.addEventListener("input",()=>{clearCandidate();show("");});
    use.addEventListener("click",()=>{if(existing&&!pending) select(existing);});

    form.addEventListener("submit",async event=>{
        event.preventDefault();
        if(pending) return;
        const body=new FormData(form);
        pending=true;clearCandidate();show(form.dataset.saving);
        name.disabled=mobile.disabled=save.disabled=cancel.disabled=true;
        try{
            const response=await fetch(form.action,{method:"POST",body,headers:{Accept:"application/json"},cache:"no-store"});
            if(response.redirected||!response.headers.get("content-type")?.includes("application/json")) throw Error("Unexpected response");
            const result=await response.json(), record=result.customer;
            const valid=record&&Number.isInteger(record.id)&&record.id>0&&typeof record.text==="string"&&record.text.length>0;
            if(response.ok&&valid){select(record);return;}
            if(response.status===409&&valid){
                existing=record;candidate.textContent=record.text;candidate.hidden=false;use.hidden=false;
            }
            show(typeof result.message==="string"?result.message:form.dataset.error,response.status!==409||!valid);
        }catch{show(form.dataset.error,true);}
        finally{
            pending=false;name.disabled=mobile.disabled=save.disabled=cancel.disabled=false;
            if(dialog.open&&existing) use.focus();
        }
    });
})();
