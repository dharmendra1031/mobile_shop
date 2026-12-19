(() => {
    const lines=document.getElementById("purchase-lines");
    const template=document.getElementById("purchase-template");
    const add=document.getElementById("purchase-add");
    const entry=document.getElementById("purchase-entry");
    if(!lines || !template || (!add&&!entry)) return;
    let index=lines.children.length;
    const sync=()=>{
        if(add)add.disabled=lines.children.length>=100;
        if(entry){
            entry.querySelector("[data-entry-seq]").textContent=String(lines.children.length+1);
            entry.querySelector("[data-entry-barcode]").disabled=lines.children.length>=100;
            entry.querySelector("[data-entry-search]").disabled=lines.children.length>=100;
        }
        lines.querySelectorAll("[data-purchase-remove]").forEach(button=>button.disabled=!entry&&lines.children.length<=1);
    };
    function append(){
        if(lines.children.length>=100) return null;
        lines.insertAdjacentHTML("beforeend",template.innerHTML.replaceAll("__index__",String(index++)));
        const row=lines.lastElementChild;
        window.initializeSearchSelects?.(row);
        sync();
        return row;
    }
    if(entry)lines.appendPurchaseRow=append;
    if(add)add.addEventListener("click",append);
    lines.addEventListener("click",event=>{
        const button=event.target.closest("[data-purchase-remove]");
        if(!button || (!entry&&lines.children.length<=1)) return;
        const row=button.closest("[data-purchase-line]");
        row.querySelectorAll(".select2-hidden-accessible").forEach(select=>window.jQuery(select).select2("destroy"));
        row.remove();
        sync();
    });
    sync();
})();
