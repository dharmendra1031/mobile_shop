(() => {
    const main=document.getElementById("main-content");
    if(!main)return;
    const pager=main.querySelector(":scope > .list-pager");
    if(pager){
        const existing=[...main.querySelectorAll(".pager:not(.list-pager)")].find(x=>!x.closest("dialog"));
        if(existing)existing.replaceWith(pager);
    }
})();
