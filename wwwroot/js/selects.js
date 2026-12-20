/* Shared local Select2, with existing server-side reference queries. */
(() => {
    const $ = window.jQuery;
    if (!$?.fn?.select2) return;
    const rtl = document.documentElement.dir === "rtl";
    const words = rtl ? { empty:"لا توجد نتائج", searching:"جارٍ البحث…", error:"تعذر تحميل النتائج", placeholder:"ابحث بالرمز أو الاسم" } :
        { empty:"No matching records.", searching:"Searching…", error:"Unable to load records. Try again.", placeholder:"Search code or name" };
    const viewport = window.visualViewport;
    function updateDropdownViewport() {
        if (viewport && document.querySelector(".select2-container--open"))
            document.documentElement.style.setProperty("--select2-viewport-height", viewport.height + "px");
    }
    viewport?.addEventListener("resize", updateDropdownViewport, { passive:true });
    window.initializeSearchSelects = (root = document) => {
    const controls = [...root.querySelectorAll("select:not([multiple]):not([data-native-select]):not(.select2-hidden-accessible),select[data-search-multiple]:not(.select2-hidden-accessible)")];
    controls.forEach(select => {
        const $select = $(select);
        const box = select.closest("[data-reference]");
        const parent = box?.dataset.parent ? document.getElementById(box.dataset.parent) : null;
        const message = box?.querySelector(".reference-message");
        const options = {
            width:"100%", dir:rtl ? "rtl" : "ltr", minimumResultsForSearch:0,
            language:{ noResults:() => words.empty, searching:() => words.searching, errorLoading:() => words.error }
        };
        const dialog = select.closest("dialog");
        if (dialog) options.dropdownParent = $(dialog);
        if (select.options[0]?.value === "") options.placeholder = select.options[0].text;
        if (select.matches("[data-search-clear]")) options.allowClear = true;
        if (select.matches("[data-branch-select]")) {
            // Search the branch code and both language names without changing the displayed label.
            options.matcher = (params, data) => {
                const term = (params.term || "").trim().toLocaleLowerCase();
                if (!term) return data;
                const names = [data.text, data.element?.dataset.english, data.element?.dataset.arabic];
                return names.some(name => (name || "").toLocaleLowerCase().includes(term)) ? data : null;
            };
        }
        let searchRequest;
        if (box) {
            const url = box.dataset.url;
            options.ajax = {
                url, dataType:"json", delay:250, cache:false,
                data: params => ({source:box.dataset.reference, q:(params.term || "").trim().slice(0,150), parentId:parent?.value || box.dataset.module || undefined}),
                transport: (params, success, failure) => {
                    if (parent && String(params.data.parentId || "") !== parent.value) {
                        success([]);
                        return { abort() {} };
                    }
                    searchRequest = $.ajax(params).done(success).fail(failure);
                    return searchRequest;
                },
                processResults: rows => ({results:rows.map(row => ({...row,id:String(row.id),text:row.text}))})
            };
            if (!select.required) options.allowClear = true;
        }
        const retainCustomer = (option,record) => {
            if(box?.dataset.reference!=="SalesCustomer" || !option || !record) return;
            option.dataset.customerName=record.customerName??"";
            option.dataset.customerMobile=record.customerMobile??"";
            $select.trigger("poscustomerlabel");
        };
        $select.select2(options);
        $select.on("select2:open", () => {
            updateDropdownViewport();
            const input = document.querySelector(".select2-container--open .select2-search__field");
            if (input) { input.placeholder = select.dataset.searchPlaceholder || words.placeholder; input.maxLength = 150; input.focus(); }
        });
        // Advance only after an actual user selection, not AJAX label hydration or parent resets.
        $select.on("select2:select", event => {
            retainCustomer(select.selectedOptions[0],event?.params?.data);
            if (select.multiple || !select.form?.matches("[data-enter-next], main form[method=post]") || select.form.matches("[data-keyboard-native]") || select.matches("[data-enter-native]")) return;
            requestAnimationFrame(() => {
                if (!select.isConnected || select.disabled || !select.value || typeof focusNext !== "function") return;
                focusNext(select, false);
            });
        });
        let initialRequest;
        if (box && select.value && !select.multiple) {
            const chosen = select.value;
            const parentAtStart = parent?.value;
            initialRequest = $.getJSON(box.dataset.url, {source:box.dataset.reference, q:"", selectedId:chosen, parentId:parentAtStart || undefined})
                .done(rows => {
                    if (select.value !== chosen || parent?.value !== parentAtStart) return;
                    const match = rows.find(r => String(r.id) === chosen);
                    if (match) {
                        const previous = select.selectedOptions[0];
                        previous.replaceWith(new Option(match.text, chosen, true, true));
                        $select.trigger("change.select2");
                        retainCustomer(select.selectedOptions[0],match);
                    } else if (message) message.textContent = box.dataset.error;
                })
                .fail((_,status) => { if (status !== "abort" && message) message.textContent = box.dataset.error; });
        }
        if (parent) $(parent).on("change", () => {
            initialRequest?.abort();
            searchRequest?.abort();
            $select.select2("close");
            [...select.options].filter(o => o.value !== "").forEach(o => o.remove());
            $select.val("").trigger("change");
            if (message) message.textContent = "";
        });
        select.addEventListener("invalid", () => {
            const selection = $select.next(".select2").find(".select2-selection")[0];
            selection?.focus();
        });
    });
    };
    window.initializeSearchSelects();
})();
