// Master forms only. No transaction/POS keyboard or posting changes.
(() => {
    const master = "[data-master-keyboard]";
    const contact = "[data-local-contact]";
    const ar = document.documentElement.dir === "rtl";
    const words = ar ? {digits:"أدخل ٨ أرقام فقط.", required:"هذا الحقل مطلوب.", maximum:"الحد الأقصى لا يقل عن الحد الأدنى."}
        : {digits:"Enter exactly 8 digits.", required:"This field is required.", maximum:"Maximum stock must not be below minimum stock."};
    const partialDigits = value => /^[0-9]{0,8}$/.test(value);
    const contactValid = value => value === "" || /^[0-9]{8}$/.test(value);
    const previous = new WeakMap();
    function proposed(field,text) {
        return field.value.slice(0,field.selectionStart ?? field.value.length)+text+field.value.slice(field.selectionEnd ?? field.value.length);
    }
    function validate(field) {
        if (!field.setCustomValidity || field.type === "file") return;
        let error = "";
        if (field.matches(contact) && !contactValid(field.value)) error = words.digits;
        else if (field.required && (field.type === "text" || field.type === "password" || field.tagName === "TEXTAREA") && !field.value.trim()) error = words.required;
        field.setCustomValidity(error);
    }
    function validateForm(form) {
        for(const field of form.querySelectorAll("input:not([type=hidden]), textarea, select")) validate(field);
        const min=form.elements.namedItem("MinimumStock"), max=form.elements.namedItem("MaximumStock");
        if(min && max && max.value!=="" && min.value!=="" && Number(max.value)<Number(min.value)) max.setCustomValidity(words.maximum);
    }
    function controls(form) {
        return [...form.querySelectorAll("input,select,textarea,button[type=submit]")].filter(x =>
            !x.disabled && !x.readOnly && !["hidden","button","reset"].includes(x.type) &&
            (x.classList.contains("select2-hidden-accessible") ? x.nextElementSibling?.getClientRects().length : x.tabIndex>=0 && x.getClientRects().length));
    }
    function focus(field,open) {
        if(field.classList.contains("select2-hidden-accessible")) {
            field.nextElementSibling?.querySelector(".select2-selection")?.focus();
            if(open) window.jQuery?.(field).select2("open");
        } else field.focus();
    }
    function move(field,direction,open=false) {
        if(!field.form?.matches(master)) return;
        if(direction>0 && field.type!=="checkbox" && field.type!=="radio" && field.type!=="submit") {
            validate(field);
            // Cross-field validation must also prevent forward navigation.
            const min=field.form.elements.namedItem("MinimumStock");
            if(field.name==="MaximumStock" && min && min.value!=="" && field.value!=="" && Number(field.value)<Number(min.value)) field.setCustomValidity(words.maximum);
            if(!field.reportValidity()) return;
        }
        const fields=controls(field.form), index=fields.indexOf(field);
        const next=index<0?null:fields[index+direction];
        if(next) focus(next,open);
    }
    window.masterMove=move;
    document.addEventListener("focusin",event=>{
        const field=event.target;
        if(field.matches?.(contact)) previous.set(field,field.value);
    });
    document.addEventListener("beforeinput",event=>{
        const field=event.target;
        if(!field.matches?.(contact)) return;
        previous.set(field,field.value);
        if(event.inputType?.startsWith("insert") && typeof event.data==="string" &&
            (!/^[0-9]*$/.test(event.data) || proposed(field,event.data).length>8)) event.preventDefault();
    });
    document.addEventListener("paste",event=>{
        const field=event.target;
        if(!field.matches?.(contact)) return;
        const text=event.clipboardData?.getData("text");
        if(typeof text==="string" && (!/^[0-9]+$/.test(text) || proposed(field,text).length>8)) {
            event.preventDefault();
            field.setCustomValidity(words.digits);
            field.reportValidity();
            validate(field);
        }
    });
    document.addEventListener("input",event=>{
        const field=event.target;
        if(!field.form?.matches(master)) return;
        if(field.matches(contact)) {
            // Fallback for input methods without cancellable beforeinput. Never truncate a pasted number.
            const old=previous.get(field);
            if(!partialDigits(field.value) && old!==undefined && partialDigits(old)) field.value=old;
            previous.set(field,field.value);
        }
        validateForm(field.form);
    });
    document.addEventListener("change",event=>{
        const field=event.target;
        if(field.form?.matches(master)) validateForm(field.form);
    });
    // Capture closed Select2 arrow keys before its widget handles them. Open dropdowns retain native search/selection keys.
    document.addEventListener("keydown",event=>{
        if(event.isComposing || event.defaultPrevented || event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return;
        if(!["Enter","ArrowUp","ArrowDown"].includes(event.key)) return;
        const target=event.target;
        const selection=target.closest?.(".select2-selection");
        const container=selection?.closest(".select2-container");
        if(container?.classList.contains("select2-container--open") || target.closest?.(".select2-dropdown")) return;
        const field=container?.previousElementSibling || target;
        if(!field.form?.matches(master) || field.disabled || field.readOnly || !field.matches("input,select,textarea,button[type=submit]") || ["hidden","button","reset","file"].includes(field.type) || field.matches("[data-enter-native]")) return;
        if(field.type==="search") return;
        if(event.key==="Enter" && (field.matches("[data-enter-native]") || field.type==="file" || field.type==="submit" || field.tagName==="SELECT")) return;
        event.preventDefault();
        event.stopPropagation();
        if(!event.repeat) move(field,event.key==="ArrowUp"?-1:1,event.key==="Enter");
    },true);
    document.addEventListener("DOMContentLoaded",()=>document.querySelectorAll("form"+master).forEach(validateForm));
})();
