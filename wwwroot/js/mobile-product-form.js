(()=> {
    const form=document.getElementById("mobile-product-form"), type=document.getElementById("product-type");
    if(!form || !type)return;
    function toggle(group,visible){
        for(const panel of form.querySelectorAll(group)){
            panel.hidden=!visible;
            for(const input of panel.querySelectorAll("input,select,textarea")){
                input.disabled=!visible;
                if(input.id==="ModelName"||input.id==="Name")input.required=visible;
            }
        }
    }
    function sync(){
        const mobile=type.value==="1";
        toggle("[data-mobile-field]",mobile);
        toggle("[data-accessory-field]",!mobile);
    }
    type.addEventListener("change",sync);
    sync();
})();