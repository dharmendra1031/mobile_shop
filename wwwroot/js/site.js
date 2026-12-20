const menuToggle = document.getElementById("menu-toggle");
document.querySelector("[data-print-page]")?.addEventListener("click", () => window.print());
const sidebar = document.getElementById("sidebar");
const workspace = document.getElementById("workspace");
const backdrop = document.getElementById("nav-backdrop");
const closeMenu = document.getElementById("sidebar-close");
const mobile = window.matchMedia("(max-width: 56rem)");
const posScreen=!!document.getElementById("sales-form");
const drawerMode=()=>mobile.matches||posScreen;

function setMenu(open, restoreFocus = false) {
    const drawer = drawerMode() && open;
    sidebar.hidden = !open;
    menuToggle.setAttribute("aria-expanded", String(open));
    backdrop.hidden = !drawer;
    workspace.inert = drawer;
    document.body.classList.toggle("drawer-open", drawer);
    if (drawer) {
        sidebar.setAttribute("role", "dialog");
        sidebar.setAttribute("aria-modal", "true");
        closeMenu.focus();
    } else {
        sidebar.removeAttribute("role");
        sidebar.removeAttribute("aria-modal");
        if (restoreFocus) menuToggle.focus();
    }
}
if (menuToggle && sidebar && workspace && backdrop && closeMenu) {
    setMenu(!drawerMode());
    document.body.classList.add("app-ready");
    menuToggle.addEventListener("click", () => setMenu(sidebar.hidden, !sidebar.hidden));
    closeMenu.addEventListener("click", () => setMenu(false, true));
    backdrop.addEventListener("click", () => setMenu(false, true));
    mobile.addEventListener("change", event => {
        const restoreFocus = event.matches && sidebar.contains(document.activeElement);
        setMenu(!drawerMode(), restoreFocus);
    });
    sidebar.addEventListener("keydown", event => {
        if (!drawerMode() || sidebar.hidden) return;
        if (event.key === "Escape") { event.preventDefault(); setMenu(false, true); }
        if (event.key !== "Tab") return;
        const items = [...sidebar.querySelectorAll("a[href],button:not([disabled]),input:not([disabled])")].filter(x => x.getClientRects().length);
        const first = items[0], last = items.at(-1);
        if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
        else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
    });
}
const accountSettings=document.getElementById("topbar-settings");
if(accountSettings){
    document.addEventListener("click",event=>{
        if(accountSettings.open&&!accountSettings.contains(event.target))accountSettings.open=false;
    });
    accountSettings.addEventListener("keydown",event=>{
        if(event.key==="Escape"&&accountSettings.open){
            event.preventDefault();accountSettings.open=false;accountSettings.querySelector("summary")?.focus();
        }
    });
}
// Tables retain their contents and can be horizontally scrolled by keyboard.
document.querySelectorAll(".table-scroll").forEach(el => { el.tabIndex = 0; });

const passwordToggle = document.querySelector("[data-password-toggle]");
passwordToggle?.addEventListener("click", () => {
    const password = document.getElementById(passwordToggle.getAttribute("aria-controls"));
    if (!password) return;
    const show = password.type === "password";
    password.type = show ? "text" : "password";
    const label = show ? passwordToggle.dataset.hide : passwordToggle.dataset.show;
    passwordToggle.setAttribute("aria-label", label);
    passwordToggle.setAttribute("title", label);
    passwordToggle.classList.toggle("is-visible", show);
    if (!passwordToggle.querySelector("svg")) passwordToggle.textContent = label;
});

function entryControlVisible(field) {
    return !field.disabled && !field.readOnly && (field.classList.contains("select2-hidden-accessible")
        ? !!field.nextElementSibling?.getClientRects().length
        : field.tabIndex >= 0 && !!field.getClientRects().length);
}
function focusNext(field, openDropdown = true, direction = 1) {
    if (field.form?.matches("[data-master-keyboard]") && window.masterMove) return window.masterMove(field, direction, openDropdown);
    if (direction > 0 && !["checkbox","radio","submit"].includes(field.type) && !field.reportValidity()) return;
    const fields = [...field.form.querySelectorAll("input, select, textarea, button[type=submit]")]
        .filter(x => !["hidden","button","reset"].includes(x.type) && entryControlVisible(x));
    const index = fields.indexOf(field);
    if (index >= 0) {
        const next = fields[index + direction];
        if (next?.classList.contains("select2-hidden-accessible")) {
            next.nextElementSibling?.querySelector(".select2-selection")?.focus();
            if (openDropdown) window.jQuery(next).select2("open");
        } else next?.focus();
    }
}

// Generic navigation on ordinary entry forms. Explicit POS handlers and native search controls keep their behavior.
document.addEventListener("keydown", event => {
    if (!["Enter","ArrowUp","ArrowDown"].includes(event.key) || event.isComposing || event.defaultPrevented ||
        event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return;
    const target = event.target;
    const container = target.closest?.(".select2-selection")?.closest(".select2-container");
    if (container?.classList.contains("select2-container--open") || target.closest?.(".select2-dropdown")) return;
    const field = container?.previousElementSibling || target;
    const form = field.form;
    if (!form || form.matches("[data-master-keyboard], #sales-form, [data-keyboard-native]") ||
        !form.matches("[data-enter-next], main form[method=post]") ||
        !field.matches("input,select,textarea,button[type=submit]") || field.disabled || field.readOnly ||
        field.matches("[data-enter-native]") || ["hidden","button","reset","search","file"].includes(field.type)) return;
    if (event.key === "Enter" && field.type === "submit") return;
    if (event.key === "Enter" && container) return;
    if (event.key === "Enter" && field.tagName === "SELECT" && !container) return;
    if (event.key !== "Enter" && field.tagName === "TEXTAREA" && field.matches("[data-keyboard-native]")) return;
    event.preventDefault();
    if (!event.repeat) {
        document.documentElement.dataset.keyboardFocus="true";
        focusNext(field, event.key === "Enter", event.key === "ArrowUp" ? -1 : 1);
    }
}, true);

document.addEventListener("submit", event => {
    const form = event.target;
    if (event.defaultPrevented || !form.matches("form[method=post]")) return;
    if (form.target === "_blank" && form.matches("[data-document-preview]")) return;
    if (form.dataset.submitting) { event.preventDefault(); return; }
    form.dataset.submitting = "true";
    const busy = form.querySelector("[data-busy-text]");
    if (busy) { const text = busy.querySelector("span") || busy; busy.dataset.originalText = text.textContent; text.textContent = busy.dataset.busyText; busy.disabled = true; }
});
window.addEventListener("pageshow", () => {
    document.querySelectorAll("form[data-submitting]").forEach(form => {
        delete form.dataset.submitting;
        const busy = form.querySelector("[data-busy-text]");
        if (busy) { busy.disabled = false; if (busy.dataset.originalText) (busy.querySelector("span") || busy).textContent = busy.dataset.originalText; }
    });
});

// Initial focus on desktop transaction forms; preserve explicit focus and mobile keyboard behavior.
window.addEventListener("DOMContentLoaded", () => {
    if (!window.matchMedia("(pointer: fine)").matches || location.hash || document.querySelector("[autofocus]")) return;
    const form = [...document.querySelectorAll("main form[data-enter-next], main form[method=post], main form[method=get]")].find(f => !f.matches("[data-keyboard-native]") && [...f.querySelectorAll("input:not([type=hidden]), select, textarea")].some(entryControlVisible));
    if (!form || (document.activeElement && document.activeElement !== document.body)) return;
    const fields = [...form.querySelectorAll("input:not([type=hidden]):not([type=checkbox]):not([type=radio]):not([type=file]):not([type=submit]):not([type=button]):not([type=reset]),select,textarea")].filter(entryControlVisible);
    const field = fields.find(x => x.classList.contains("input-validation-error") || x.getAttribute("aria-invalid")==="true") || fields[0] || [...form.querySelectorAll("input[type=checkbox]:not(:disabled), input[type=radio]:not(:disabled)")].find(x => x.getClientRects().length);
    if (field?.classList.contains("select2-hidden-accessible")) field.nextElementSibling?.querySelector(".select2-selection")?.focus();
    else field?.focus({preventScroll:true});
});

// Select the full existing value when entering an editable ERP field.
(() => {
    const eligible = field => !!field?.matches?.("input,textarea") &&
        !!field.closest("#main-content") && !field.disabled && !field.readOnly &&
        !field.matches("[data-enter-native],[data-select-native],.select2-search__field") &&
        !field.closest("[data-keyboard-native],[data-select-native]") &&
        ["text","tel","email","url","search","number","textarea"].includes(field.type) &&
        typeof field.select === "function";
    const selectValue = field => { if (eligible(field) && field.value !== "") field.select(); };
    let firstPointer = null;
    document.addEventListener("focusin", event => {
        selectValue(event.target);
    });
    // Browsers can collapse a selection during the first mouse click after focus.
    // Restore it once; later clicks in the same field keep normal caret/drag editing.
    document.addEventListener("pointerdown", event => {
        firstPointer = null;
        const field = event.target;
        if (event.button === 0 && event.pointerType === "mouse" && !event.shiftKey &&
            !event.ctrlKey && !event.altKey && !event.metaKey && eligible(field) &&
            document.activeElement !== field)
            firstPointer = { field, x: event.clientX, y: event.clientY };
    }, true);
    document.addEventListener("pointercancel", () => { firstPointer = null; }, true);
    document.addEventListener("click", event => {
        const pending = firstPointer;
        firstPointer = null;
        if (pending && event.target === pending.field && document.activeElement === pending.field &&
            Math.abs(event.clientX - pending.x) <= 4 && Math.abs(event.clientY - pending.y) <= 4)
            selectValue(pending.field);
    }, true);
})();

// Shared editable English-to-Arabic name default for forms with both name fields.
function suggestArabicName(value) {
    // Common spellings that cannot be inferred from individual letters.
    const names = {
        ahmed:"أحمد", ahmad:"أحمد", ali:"علي", anwaar:"أنوار", anwar:"أنور", babjee:"بابجي",
        mohammed:"محمد", mohammad:"محمد", muhammad:"محمد", mohamed:"محمد", mahmoud:"محمود",
        abdullah:"عبد الله", abdul:"عبد", rahman:"رحمن", omar:"عمر", omer:"عمر", khalid:"خالد",
        hassan:"حسن", hasan:"حسن", hussain:"حسين", hussein:"حسين", yusuf:"يوسف", yousef:"يوسف",
        fatima:"فاطمة", aisha:"عائشة", maryam:"مريم", sara:"سارة", sarah:"سارة", noor:"نور",
        john:"جون", smith:"سميث", george:"جورج", david:"ديفيد", michael:"مايكل", joseph:"جوزيف"
    };
    const sounds = {
        kh:"خ", sh:"ش", ch:"تش", th:"ث", gh:"غ", ph:"ف", dh:"ذ", aa:"ا", ee:"ي", oo:"و", ai:"ي",
        a:"ا", b:"ب", c:"ك", d:"د", e:"ي", f:"ف", g:"ج", h:"ه", i:"ي", j:"ج", k:"ك", l:"ل",
        m:"م", n:"ن", o:"و", p:"ب", q:"ق", r:"ر", s:"س", t:"ت", u:"و", v:"ف", w:"و", x:"كس", y:"ي", z:"ز"
    };
    return value.trim().normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/[a-z]+/gi, word => {
        const key = word.toLowerCase();
        if (Object.hasOwn(names, key)) return names[key];
        return key.replace(/([bcdfghjklmnpqrstvwxyz])\1/g, "$1")
            .replace(/kh|sh|ch|th|gh|ph|dh|aa|ee|oo|ai|[a-z]/g, sound => sounds[sound]);
    });
}

document.querySelectorAll("form").forEach(form => {
    const name = form.querySelector('input[name="Name"]');
    const arabic = form.querySelector('input[name="ArabicName"]');
    if (!name || !arabic) return;

    let automatic = !arabic.value.trim() || arabic.value === name.value;
    arabic.addEventListener("input", () => { automatic = !arabic.value.trim(); });
    name.addEventListener("blur", () => {
        if (!automatic || arabic.disabled || arabic.readOnly) return;
        const suggestion = name.dataset.nameKind === "part-number" ? name.value.trim() : suggestArabicName(name.value);
        arabic.value = arabic.maxLength < 0 || suggestion.length <= arabic.maxLength ? suggestion : "";
    });
});

// Filter only links rendered by the server after its existing permission checks.
const menuSearch = document.getElementById("sidebar-search");
const menuNav = document.getElementById("sidebar-navigation");
const masterResults = document.getElementById("sidebar-master-results");
const menuEmpty = document.getElementById("sidebar-search-empty");
if (menuSearch && menuNav && menuEmpty) {
    menuSearch.parentElement.hidden = false;
    const normalize = value => value.toLowerCase().normalize("NFKD")
        .replace(/[\u064b-\u065f\u0670\u0300-\u036f]/g, "").replace(/[أإآ]/g, "ا").replace(/ـ/g, "");
    // Enhance the server-rendered links into disclosure groups without changing authorization.
    const groups = [], standalone = [];
    let current = null;
    for (const item of [...menuNav.children]) {
        if (item === masterResults) continue;
        if (item.matches("[data-nav-group]")) {
            const key = item.dataset.navGroup;
            const section = document.createElement("section");
            section.className = "nav-section";
            const button = document.createElement("button");
            button.type = "button";
            button.className = "nav-section-toggle";
            button.setAttribute("aria-expanded", "false");
            button.setAttribute("aria-controls", "nav-panel-" + key);
            const title = document.createElement("span");
            const fullTitle=item.textContent.trim();
            title.textContent = item.dataset.shortLabel || fullTitle;
            button.title=fullTitle;
            const chevron = document.createElement("span");
            chevron.className = "nav-section-chevron";
            chevron.setAttribute("aria-hidden", "true");
            button.append(title, chevron);
            const panel = document.createElement("div");
            panel.className = "nav-section-links";
            panel.id = "nav-panel-" + key;
            panel.hidden = true;
            section.append(button, panel);
            item.replaceWith(section);
            current = {key, section, button, panel, title: fullTitle + " " + title.textContent, links: []};
            groups.push(current);
        } else if (item.matches("a.nav-link")) {
            if (item.hasAttribute("data-nav-standalone")) {
                current = null;
                standalone.push(item);
            } else if (current) { current.links.push(item); current.panel.append(item); }
            else standalone.push(item);
        }
    }
    // A non-admin without company/settings permissions may have no administration links.
    for (const group of groups) if (!group.links.length) group.section.hidden = true;
    const masters = masterResults ? [...masterResults.querySelectorAll("a.nav-link")] : [];
    const url = new URL(location.href);
    const pathOf = value => value.pathname.replace(/\\/g, "/").replace(/\/+$/, "").toLowerCase() || "/";
    const routeOf = value => pathOf(value).replace(/\/index$/, "") || "/";
    function matchScore(link) {
        const target = new URL(link.href, url);
        if (target.origin !== url.origin || routeOf(target) !== routeOf(url)) return -1;
        for (const [key, value] of target.searchParams) if (url.searchParams.get(key) !== value) return -1;
        return 100 + [...target.searchParams].length;
    }
    function sectionOf(link) {
        return groups.find(g => g.links.includes(link))?.key || (masters.includes(link) ? "masters" : null);
    }
    let preferredGroup=null;
    try{preferredGroup=sessionStorage.getItem("erp.sidebar.group");}catch{}
    let best = null, score = -1;
    for (const link of [...standalone, ...groups.flatMap(g => g.links), ...masters]) {
        const n = matchScore(link);
        if (n > score || n >= 0 && n === score && sectionOf(link)===preferredGroup && sectionOf(best)!==preferredGroup) { best = link; score = n; }
    }
    let opened = best ? sectionOf(best) : null;
    if (!best) {
        // Keep the parent section open when visiting an edit/detail screen.
        const controller = pathOf(url).split("/")[1];
        if (controller) {
            const candidates = [...groups.flatMap(g => g.links), ...masters].filter(link =>
                pathOf(new URL(link.href, url)).split("/")[1] === controller);
            const keys = [...new Set(candidates.map(sectionOf).filter(Boolean))];
            if (keys.length === 1) opened = keys[0];
        }
    }
    if (best) {
        best.classList.add("active");
        best.setAttribute("aria-current", "page");
        if (masters.includes(best)) {
            const parent = groups.find(g => g.key === "masters");
            parent?.button.classList.add("contains-active");
        }
    }
    for (const group of groups) {
        for(const link of group.links)link.addEventListener("click",()=>{try{sessionStorage.setItem("erp.sidebar.group",group.key);}catch{}});
        if (group.key === opened) group.button.classList.add("contains-active");
        group.button.addEventListener("click", () => {
            if (menuSearch.value.trim()) {
                // Clearing search returns to normal accordion navigation.
                menuSearch.value = "";
                opened = group.key;
            } else opened = opened === group.key ? null : group.key;
            filterMenu();
        });
    }
    const matchesLink = (link, heading, terms) => {
        const text = normalize(link.textContent + " " + (link.dataset.searchKeywords || "") + " " + heading);
        return terms.every(term => text.includes(term));
    };
    function filterMenu() {
        const terms = normalize(menuSearch.value.trim()).split(/\s+/).filter(Boolean);
        const searching = terms.length > 0;
        const matches = [];
        for (const link of standalone) {
            link.hidden = !matchesLink(link, "", terms);
            if (!link.hidden) matches.push(link);
        }
        for (const group of groups) {
            const found = group.links.filter(link => {
                link.hidden = !matchesLink(link, group.title, terms);
                return !link.hidden;
            });
            group.section.hidden = !found.length;
            const expanded = !!found.length && (searching || opened === group.key);
            group.panel.hidden = !expanded;
            group.button.setAttribute("aria-expanded", String(expanded));
            if (expanded) matches.push(...found);
        }
        if (masterResults) {
            const heading = masterResults.querySelector(".nav-label")?.textContent || "";
            const found = masters.filter(link => {
                link.hidden = !matchesLink(link, heading, terms);
                return !link.hidden;
            });
            masterResults.hidden = !searching || !found.length;
            if (!masterResults.hidden) matches.push(...found);
        }
        menuEmpty.hidden = !searching || matches.length > 0;
        return matches;
    }
    menuSearch.addEventListener("input", () => { filterMenu(); sidebar.scrollTop = 0; });
    menuSearch.addEventListener("keydown", event => {
        if (event.isComposing || event.defaultPrevented) return;
        if (event.key === "Escape" && menuSearch.value) {
            event.preventDefault(); event.stopPropagation(); menuSearch.value = ""; filterMenu(); sidebar.scrollTop = 0;
        } else if (event.key === "Enter") {
            event.preventDefault(); filterMenu()[0]?.click();
        }
    });
    window.addEventListener("pageshow", filterMenu);
    filterMenu();
}


// Live text search for simple, server-paged read-only lists.
// Do not auto-submit entry forms, report filters, barcode/scanner inputs or POS.
(() => {
    const selector = 'main form[method="get"]';
    function parts(form) {
        const field = form.querySelector('input[name="q"]:not([type="hidden"])');
        const table = form.nextElementSibling;
        const pager = table?.nextElementSibling;
        if (!field || !field.matches('input[type="search"],input[type="text"],input:not([type])') ||
            !table?.matches(".table-scroll") || !pager?.matches(".pager,.form-actions") ||
            !form.matches(".search-bar,[data-live-list-search]") ||
            form.querySelector('select,textarea,input:not([type="hidden"]):not([name="q"])') ||
            (form.target && form.target !== "_self") || field.matches("[data-enter-native]")) return null;
        return { field, table, pager };
    }
    for (const form of document.querySelectorAll(selector)) {
        const initial = parts(form);
        if (!initial) continue;
        const field = initial.field;
        let timer, pending, revision = 0;
        const status = document.createElement("span");
        status.setAttribute("role", "status");
        status.hidden = true;
        // The status is kept inside the form so result siblings remain stable.
        form.append(status);
        const cancel = () => {
            clearTimeout(timer);
            pending?.abort();
            revision++;
            form.removeAttribute("aria-busy");
        };
        const queue = () => {
            cancel();
            status.hidden = true;
            const requestRevision = revision;
            timer = setTimeout(async () => {
                const url = new URL(form.action, location.href);
                if (url.origin !== location.origin) return;
                const params = new URLSearchParams(new FormData(form));
                params.delete("page");
                url.search = params.toString();
                url.hash = "";
                const controller = new AbortController();
                pending = controller;
                form.setAttribute("aria-busy", "true");
                try {
                    const response = await fetch(url, { signal:controller.signal, credentials:"same-origin", headers:{ Accept:"text/html" } });
                    if (!response.ok || response.redirected) throw new Error("Search response unavailable");
                    const doc = new DOMParser().parseFromString(await response.text(), "text/html");
                    const candidates = [...doc.querySelectorAll(selector)].filter(candidate => {
                        const action = new URL(candidate.getAttribute("action") || url.href, url.href);
                        return action.pathname.toLowerCase() === url.pathname.toLowerCase() && parts(candidate);
                    });
                    if (candidates.length !== 1) throw new Error("Search result unavailable");
                    if (requestRevision !== revision) return;
                    const result = parts(candidates[0]), current = parts(form);
                    if (!current || !result) throw new Error("Search layout changed");
                    current.table.replaceChildren(...Array.from(result.table.childNodes, node => document.importNode(node, true)));
                    current.pager.replaceChildren(...Array.from(result.pager.childNodes, node => document.importNode(node, true)));
                    history.replaceState(history.state, "", url);
                } catch (error) {
                    if (controller.signal.aborted || requestRevision !== revision) return;
                    status.textContent = document.documentElement.dir === "rtl"
                        ? "تعذر البحث التلقائي. اضغط بحث للمحاولة مجدداً."
                        : "Live search unavailable. Press Search to retry.";
                    status.hidden = false;
                } finally {
                    if (requestRevision === revision) {
                        form.removeAttribute("aria-busy");
                        pending = null;
                    }
                }
            }, 350);
        };
        field.addEventListener("input", event => { if (!event.isComposing) queue(); });
        field.addEventListener("compositionend", queue);
        form.addEventListener("submit", cancel);
        window.addEventListener("pagehide", cancel);
    }
})();
