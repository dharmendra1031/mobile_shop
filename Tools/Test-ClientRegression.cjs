// Run: node Tools/Test-ClientRegression.cjs
// Source-level tests with minimal DOM doubles. No browser, npm packages or database required.
function run(sources){
    const results=[];
    const test=(group,name,fn)=>{try{fn();results.push({group,name,pass:true})}catch(e){results.push({group,name,pass:false,error:e.message})}};
    const eq=(actual,expected)=>{if(actual!==expected)throw Error(`Expected ${expected}; got ${actual}`)};
    for(const [name,src] of Object.entries(sources))test("syntax",name,()=>{new Function(src)});
    // Exercise actual SVG generation rather than reimplementing the production encoder.
    function barcode(value,format){
        const error={hidden:true},print={disabled:true};
        const svg={dataset:{barcode:value,format:String(format)},setAttribute:(k,v)=>{svg[k]=v},querySelector:()=>({setAttribute:(k,v)=>{svg[k]=v}})};
        new Function("document",sources["barcode-label"])({querySelectorAll:()=>[svg],querySelector:()=>print,getElementById:()=>error});
        let bits="";
        if(svg.viewBox){
            const arr=Array(Number(svg.viewBox.split(" ")[2])).fill("0");
            for(const m of svg.d.matchAll(/M(\d+) 0h(\d+)v100h-\d+Z/g))arr.fill("1",+m[1],+m[1]+ +m[2]);
            bits=arr.join("");
        }
        return {error,print,bits};
    }
    const widths=w=>[...w].map((c,i)=>(i%2?"0":"1").repeat(+c)).join("");
    test("barcode","EAN13 known sample",()=>{
        const r=barcode("4006381333931",2);
        eq(r.print.disabled,false);eq(r.error.hidden,true);eq(r.bits.length,117);
        eq(r.bits,"0".repeat(11)+"101"+"0001101"+"0100111"+"0101111"+"0111101"+"0001001"+"0110011"+"01010"+"1000010"+"1000010"+"1000010"+"1110100"+"1000010"+"1100110"+"101"+"0".repeat(11));
    });
    test("barcode","Code128 B A checksum/stop",()=>{
        const r=barcode("A",1);eq(r.print.disabled,false);
        // (104 + 33) mod 103 = 34.
        eq(r.bits,"0".repeat(10)+["211214","111323","131123","2331112"].map(widths).join("")+"0".repeat(10));
    });
    test("barcode","Code128 C 12 checksum/stop",()=>{
        const r=barcode("12",1);eq(r.print.disabled,false);
        // (105 + 12) mod 103 = 14; symbol 14 uses 122231.
        eq(r.bits,"0".repeat(10)+["211232","112232","122231","2331112"].map(widths).join("")+"0".repeat(10));
    });
    for(const [value,format,name] of [["4006381333932",2,"bad EAN checksum"],["123",2,"bad EAN length"],["",1,"empty Code128"],["عربي",1,"unsupported Code128"],["a".repeat(65),1,"overlong Code128"],["123",9,"invalid format"]]){
        test("barcode",name,()=>{const r=barcode(value,format);eq(r.print.disabled,true);eq(r.error.hidden,false)});
    }
    function modules(){
        const handlers={},garage={checked:true},parts={checked:true},services=[{checked:true,disabled:false},{checked:false,disabled:false}];
        const autoSubcategory={checked:false,disabled:false};
        const fields={Garage:garage,SpareParts:parts,AutoCreateProductSubcategory:autoSubcategory};
        const modeButtons=["both","parts","garage","none"].map(mode=>({dataset:{businessMode:mode},addEventListener(k,v){this[k]=v;},setAttribute(k,v){this[k]=v;}}));
        fields["module-config"]={querySelectorAll:()=>modeButtons,querySelector:()=>({querySelectorAll:()=>[]}),addEventListener:(k,v)=>handlers[k]=v,reset(){garage.checked=true;parts.checked=true;}};
        fields["module-reset"]={addEventListener:(k,v)=>handlers.reset=v};
        new Function("document",sources["module-settings"])({getElementById:k=>fields[k],querySelectorAll:()=>services});
        return {garage,parts,services,modeButtons,autoSubcategory,change:()=>handlers.change(),reset:()=>handlers.reset()};
    }
    test("settings","garage OFF clears and disables child services",()=>{
        const s=modules();s.garage.checked=false;s.change();eq(s.services.every(x=>!x.checked&&x.disabled),true);
    });
    test("settings","garage ON re-enables without selecting services",()=>{
        const s=modules();s.garage.checked=false;s.change();s.garage.checked=true;s.change();eq(s.services.every(x=>!x.checked&&!x.disabled),true);
    });
    test("settings","mode buttons and reset update actual switches",()=>{
        const s=modules();s.modeButtons[1].click();eq(s.garage.checked,false);eq(s.parts.checked,true);
        s.modeButtons[2].click();eq(s.garage.checked,true);eq(s.parts.checked,false);
        s.modeButtons[3].click();eq(s.garage.checked,false);eq(s.parts.checked,false);
        s.reset();eq(s.garage.checked,true);eq(s.parts.checked,true);eq(s.modeButtons[0]["aria-pressed"],"true");
    });
    test("settings","auto subcategory depends only on Spare Parts",()=>{
        const s=modules();s.autoSubcategory.checked=true;s.change();eq(s.autoSubcategory.checked,true);eq(s.autoSubcategory.disabled,false);
        s.parts.checked=false;s.change();eq(s.autoSubcategory.checked,false);eq(s.autoSubcategory.disabled,true);
        s.parts.checked=true;s.change();eq(s.autoSubcategory.checked,false);eq(s.autoSubcategory.disabled,false);
    });
    function bilingualNames(english, initial) {
        const field=value=>({value,maxLength:150,dataset:{},handlers:{},matches:()=>false,addEventListener(k,fn){this.handlers[k]=fn;}});
        const name=field(english), arabic=field(initial);
        const form={querySelector:s=>s==='input[name="Name"]'?name:arabic};
        const code=sources.site.slice(sources.site.indexOf("function suggestArabicName"),sources.site.indexOf("// Filter only links"));
        new Function("document",code)({querySelectorAll:()=>[form]});
        return {name,arabic,blur(v){name.value=v;name.handlers.blur();},
            edit(v){arabic.value=v;arabic.handlers.input();}};
    }
    test("masters","suggest only on blur and refresh automatic names",()=>{
        const f=bilingualNames("Ahmed","");
        eq(f.arabic.value,"");f.blur("Ahmed Ali");eq(f.arabic.value,"أحمد علي");
        f.blur("Anwaar Babjee");eq(f.arabic.value,"أنوار بابجي");
        f.blur("");eq(f.arabic.value,"");
    });
    test("masters","Arabic product defaults preserve exact part number instead of transliterating identifiers",()=>{
        const f=bilingualNames("","");
        f.name.dataset.nameKind="part-number";
        f.blur(" MF105D31L ");eq(f.arabic.value,"MF105D31L");
        f.blur("DIN-44/55D23R");eq(f.arabic.value,"DIN-44/55D23R");
        f.edit("رقم خاص");f.blur("N100");eq(f.arabic.value,"رقم خاص");
    });
    test("company","preserve saved and manually edited names until cleared",()=>{
        const f=bilingualNames("Test","شركة");
        f.blur("New");eq(f.arabic.value,"شركة");
        f.edit("");f.blur("Ali");eq(f.arabic.value,"علي");
        f.edit("فرع");f.blur("Changed");eq(f.arabic.value,"فرع");
    });
    test("masters","protect read-only and disabled names and retain product numbers",()=>{
        const f=bilingualNames("Test","Test");
        f.arabic.readOnly=true;f.blur("Ali");eq(f.arabic.value,"Test");
        f.arabic.readOnly=false;f.arabic.disabled=true;f.blur("Ali");eq(f.arabic.value,"Test");
        f.arabic.disabled=false;f.blur("Khan-123");eq(f.arabic.value,"خان-123");
    });
    test("print","document preview leaves current form available; ordinary POST remains guarded",()=>{
        const start=sources["site"].indexOf('document.addEventListener("submit", event => {');
        const end=sources["site"].indexOf('window.addEventListener("pageshow"',start);
        let handler;
        new Function("document",sources["site"].slice(start,end))({addEventListener:(_,fn)=>handler=fn});
        const check=(preview)=>{
            const form={target:preview?"_blank":"",dataset:{},matches:s=>s==="form[method=post]" || (preview&&s==="[data-document-preview]"),querySelector:()=>null};
            const event={target:form,defaultPrevented:false,preventDefault(){this.defaultPrevented=true;}};
            handler(event);handler(event);return {blocked:event.defaultPrevented,submitting:form.dataset.submitting};
        };
        eq(check(true).blocked,false);eq(check(true).submitting,undefined);
        eq(check(false).blocked,true);eq(check(false).submitting,"true");
    });
    test("keyboard","visible controls exclude hidden Select2 and read-only fields",()=>{
        const code=sources.site.slice(sources.site.indexOf("function entryControlVisible"),sources.site.indexOf("function focusNext"));
        const visible=new Function(code+";return entryControlVisible;")();
        const field=(select2,shown,readonly=false)=>({disabled:false,readOnly:readonly,tabIndex:select2?-1:0,classList:{contains:()=>select2},getClientRects:()=>shown?[{}]:[],nextElementSibling:{getClientRects:()=>shown?[{}]:[]}});
        eq(visible(field(true,true)),true);eq(visible(field(true,false)),false);
        eq(visible(field(false,true,true)),false);eq(visible(field(false,true)),true);
    });
    function returnPreviewFixture(data,quantity){
        const qty={value:quantity,validity:{valid:true}},amount={},total={},handlers={};
        const row={dataset:data,querySelector:s=>s==="[data-return-qty]"?qty:amount};
        const form={querySelectorAll:()=>[row],querySelector:()=>total,addEventListener:(k,v)=>handlers[k]=v};
        new Function("document",sources["sales-return"])({querySelector:()=>form});
        return {qty,amount,total,refresh:()=>handlers.input()};
    }
    test("sales return","live refund uses original net and tax with cumulative rounding",()=>{
        const x=returnPreviewFixture({sold:"3.000",prior:"1.000",net:"10.000",tax:"0.500",priorNet:"3.333",priorTax:"0.167"},"1");
        eq(x.total.textContent,"3.500");x.qty.value="2";x.refresh();eq(x.amount.textContent,"7.000");
        x.qty.value="0";x.refresh();eq(x.total.textContent,"0.000");
        x.qty.value="3";x.refresh();eq(x.total.textContent,"—");
    });
    test("sales return","invalid precision and out-of-range quantity suppress estimates",()=>{
        const x=returnPreviewFixture({sold:"1",prior:"0",net:"3.500",tax:"0",priorNet:"0",priorTax:"0"},"1");
        eq(x.amount.textContent,"3.500");x.qty.value="0.0001";x.refresh();eq(x.total.textContent,"—");
        x.qty.value="0.500";x.refresh();eq(x.total.textContent,"1.750");
    });
    function selectionFixture(){
        const handlers={};
        const doc={activeElement:null,addEventListener:(name,fn)=>handlers[name]=fn};
        const src=sources.site.slice(sources.site.indexOf("// Select the full existing value"),sources.site.indexOf("// Shared editable English-to-Arabic name default"));
        new Function("document",src)(doc);
        const field=(type="number",opts={})=>({type,value:"3.500",disabled:false,readOnly:false,selected:0,
            matches(s){return s==="input,textarea" || !!opts.native;},
            closest(s){return s==="#main-content"?(opts.outside?null:{}):(opts.formNative?{}:null);},
            select(){this.selected++;},...opts});
        function dispatch(name,target,more={}){handlers[name]({target,button:0,pointerType:"mouse",clientX:10,clientY:10,...more});}
        return {doc,field,dispatch,focus(f){doc.activeElement=f;dispatch("focusin",f);}};
    }
    test("keyboard","existing numeric, text and textarea values select on focus",()=>{
        const x=selectionFixture();
        for(const type of ["number","text","tel","email","url","search","textarea"]){const f=x.field(type);x.focus(f);eq(f.selected,1);}
    });
    test("keyboard","first mouse click restores full selection; subsequent click preserves caret",()=>{
        const x=selectionFixture(),f=x.field();
        x.dispatch("pointerdown",f);x.focus(f);x.dispatch("click",f);eq(f.selected,2);
        x.dispatch("pointerdown",f);x.dispatch("click",f);eq(f.selected,2);
    });
    test("keyboard","pointer drag and cancelled click do not force a second selection",()=>{
        const x=selectionFixture(),f=x.field();
        x.dispatch("pointerdown",f);x.focus(f);x.dispatch("click",f,{clientX:40});eq(f.selected,1);
        const g=x.field();x.dispatch("pointerdown",g);x.focus(g);x.dispatch("pointercancel",g);x.dispatch("click",g);eq(g.selected,1);
    });
    test("keyboard","empty, readonly, disabled, native scanner and non-text controls remain untouched",()=>{
        const x=selectionFixture();
        for(const f of [x.field("number",{value:""}),x.field("number",{readOnly:true}),x.field("text",{disabled:true}),x.field("text",{native:true}),x.field("text",{formNative:true}),x.field("text",{outside:true}),x.field("date"),x.field("password"),x.field("checkbox"),x.field("hidden")]){x.focus(f);eq(f.selected,0);}
    });
    function printForms(auto,valid,invoiceId="1"){
        const status={hidden:true,dataset:{requested:"PDF requested"}};
        const make=(enabled,id)=>{const listeners={};return {dataset:{autoPrepare:String(enabled)},requests:0,target:"_blank",
            querySelector:selector=>selector==="[name=id]"?({value:id}):null,checkValidity:()=>valid,addEventListener:(k,f)=>listeners[k]=f,
            requestSubmit(){this.requests++;this.requestTarget=this.target;listeners.submit();}};};
        const forms=[make(auto,invoiceId),make(false,"2")];
        new Function("document",sources["invoice-print"])({getElementById:()=>status,querySelectorAll:()=>forms});
        return {forms,status};
    }
    test("print","fixed preview attempts once and does not submit another form",()=>{
        const x=printForms(true,true);eq(x.forms[0].requests,1);eq(x.forms[1].requests,0);
        eq(x.forms[0].dataset.autoPrepare,"false");eq(x.status.hidden,false);eq(x.status.textContent,"PDF requested");
    });
    test("print","fixed A4 uses the reserved tab and leaves manual reprint in a new tab",()=>{
        const fallback=printForms(true,true,"5");eq(fallback.forms[0].requests,1);
        eq(fallback.forms[0].requestTarget,"_self");eq(fallback.forms[0].target,"_blank");eq(fallback.forms[1].target,"_blank");
        const manual=printForms(false,true,"5");eq(manual.forms[0].requests,0);eq(manual.forms[0].target,"_blank");
    });
    test("print","manual preview and missing invoice ID do not auto-submit",()=>{
        const x=printForms(false,true);eq(x.forms[0].requests,0);eq(x.status.hidden,true);
        eq(printForms(true,false).forms[0].requests,0);eq(printForms(true,true,"").forms[0].requests,0);
        x.forms[1].requestSubmit();eq(x.status.hidden,false);
    });
    function rowForm(kind,n=1,initialKind="7",autoEntry=false){
        const handlers={},rows=[];
        const line={children:rows,addEventListener:(k,v)=>handlers["lines."+k]=v,querySelectorAll:selector=>selector==='[data-stock-cost]'?rows.map(r=>r.costField):selector==='[data-stock-total]'?rows.map(r=>r.totalField):rows.map(r=>r.button),
            insertAdjacentHTML:(_,html)=>makeRow(html),get lastElementChild(){return rows.at(-1)}};
        function makeRow(html){
            const row={html,dataset:{beforeQty:"10.000"},button:{},product:{value:""},label:{},querySelectorAll:()=>[],querySelector:s=>({ "[data-stock-product]":row.product,"[data-product-label]":row.label,"[data-stock-qty]":row.qty,"[data-unit-cost]":row.cost,"[data-line-total]":row.total,"[data-cost-message]":row.message,"[data-stock-before]":row.before,"[data-stock-after]":row.after }[s]||null),remove:()=>rows.splice(rows.indexOf(row),1)};
            row.before={textContent:""};row.after={textContent:"",classList:{remove(){},toggle(){}}};row.cost={value:'12.345',disabled:false,setCustomValidity(v){this.invalid=v;}};row.qty={value:'2',focus(){},select(){}};row.total={value:''};row.message={textContent:''};row.totalField={hidden:false};row.costField={hidden:false,querySelector:()=>row.cost};row.button.closest=()=>row;rows.push(row);return row;
        }
        for(let i=0;i<n;i++)makeRow(String(i));
        const add={addEventListener:(k,v)=>handlers["add."+k]=v};
        const picker={value:"",addEventListener:(k,v)=>handlers["picker."+k]=v};
        const branch={value:"2",disabled:false,required:false},destination={querySelector:()=>branch};
        const stockKind={value:initialKind,addEventListener:(k,v)=>handlers.kind=v},form={dataset:{costInvalid:"Invalid cost"},classList:{toggle(){}},querySelectorAll:()=>[],querySelector:()=>stockKind,addEventListener:(k,v)=>handlers["form."+k]=v};
        const els={[kind+"-lines"]:line,[kind+"-template"]:{innerHTML:"<input name='Lines[__index__].Quantity'>"},
            [kind+"-add"]:add,"stock-form":form,"stock-destination":destination,"stock-picker":picker};
        const entryFields={"[data-entry-seq]":{},"[data-entry-barcode]":{},"[data-entry-search]":{}};
        if(autoEntry){delete els["purchase-add"];els["purchase-entry"]={querySelector:k=>entryFields[k]};}
        new Function("document","window",sources[kind])({getElementById:k=>els[k]},{initializeSearchSelects:()=>{}});
        return {rows,add,entryFields,branch,destination,stockKind,change:()=>handlers.kind(),append:()=>autoEntry?line.appendPurchaseRow():handlers["add.click"](),
            remove:i=>handlers["lines.click"]({target:{closest:()=>rows[i].button}}),input:(i,key,value)=>{const target=rows[i][key];target.value=value;target.closest=()=>rows[i];handlers["lines.input"]({target});}};
    }
    for(const kind of ["purchase"]){
        test(kind,"last row protected",()=>{const f=rowForm(kind);eq(f.rows[0].button.disabled,true);f.remove(0);eq(f.rows.length,1)});
        test(kind,"add/remove keeps unique row indices",()=>{
            const f=rowForm(kind);f.append();f.append();f.remove(1);f.append();eq(f.rows.length,3);
            eq(f.rows[2].html.includes("Lines[3]"),true);eq(f.rows[0].button.disabled,false);
        });
        test(kind,"100-row cap",()=>{
            const f=rowForm(kind,99);f.append();f.append();eq(f.rows.length,100);eq(f.add.disabled,true);f.remove(99);eq(f.add.disabled,false);
        });
    }
    test("purchase","automatic picker starts with no bound rows and preserves sequence",()=>{
        const f=rowForm("purchase",0,"7",true);
        eq(f.rows.length,0);eq(f.entryFields["[data-entry-seq]"].textContent,"1");
        f.append();f.append();eq(f.rows.length,2);eq(f.entryFields["[data-entry-seq]"].textContent,"3");
        f.remove(0);f.remove(0);eq(f.rows.length,0);
        f.append();eq(f.rows[0].html.includes("Lines[2]"),true);
    });
    test("purchase","automatic picker respects maximum and reopens on remove",()=>{
        const f=rowForm("purchase",99,"7",true);f.append();eq(f.rows.length,100);
        eq(f.entryFields["[data-entry-barcode]"].disabled,true);eq(f.append(),null);
        f.remove(99);eq(f.entryFields["[data-entry-search]"].disabled,false);
    });
    test("stock","last selected row can be removed",()=>{const f=rowForm("stock");f.remove(0);eq(f.rows.length,0);});
    test("stock","transfer destination required and reset on kind change",()=>{
        const f=rowForm("stock");eq(f.branch.required,true);eq(f.destination.hidden,false);
        f.stockKind.value="2";f.change();eq(f.branch.value,"");eq(f.branch.required,false);eq(f.branch.disabled,true);eq(f.destination.hidden,true);
    });
    test("stock","switch to opening blocked while selected rows remain",()=>{
        const f=rowForm("stock");f.stockKind.value="1";f.change();eq(f.stockKind.value,"7");eq(f.branch.required,true);
        f.remove(0);f.stockKind.value="1";f.change();eq(f.stockKind.value,"1");eq(f.branch.required,false);
    });
    test("stock","cost input available only for inbound movements",()=>{
        const f=rowForm("stock");eq(f.rows[0].cost.disabled,true);eq(f.rows[0].cost.value,"");
        f.stockKind.value="2";f.change();eq(f.rows[0].cost.disabled,false);eq(f.rows[0].costField.hidden,false);
        f.rows[0].cost.value="7.125";
        f.stockKind.value="3";f.change();eq(f.rows[0].cost.value,"");eq(f.rows[0].cost.disabled,true);
    });
    test("stock","unit cost times quantity and decimal rounding",()=>{
        const f=rowForm("stock",1,"1");
        f.input(0,"cost","5.000");f.input(0,"qty","20");eq(f.rows[0].total.value,"100.000");
        f.input(0,"qty","1.125");f.input(0,"cost","2.345");eq(f.rows[0].total.value,"2.638");
        f.input(0,"cost","0");eq(f.rows[0].total.value,"0.000");
        f.input(0,"cost","");eq(f.rows[0].total.value,"");
        f.input(0,"cost","-1");eq(f.rows[0].total.value,"");eq(f.rows[0].cost.invalid,"Invalid cost");
    });
    test("stock","adjustment quantity preview follows direction",()=>{
        const f=rowForm("stock",1,"4");f.input(0,"qty","2.125");
        eq(f.rows[0].before.textContent,"10.000");eq(f.rows[0].after.textContent,"12.125");
        f.stockKind.value="5";f.change();eq(f.rows[0].after.textContent,"7.875");
    });
    test("stock","outbound cost and total hidden",()=>{
        const f=rowForm("stock",1,"1");f.input(0,"cost","5");
        f.stockKind.value="6";f.change();eq(f.rows[0].cost.value,"");eq(f.rows[0].totalField.hidden,true);eq(f.rows[0].total.value,"");
    });
    function rolePermissions(initial){
        const makeBox=checked=>({checked,handlers:{},addEventListener(k,v){this.handlers[k]=v;}});
        const boxes=initial.map(makeBox), master=makeBox(false), page={};
        master.form={querySelectorAll:selector=>{eq(selector,'input[type="checkbox"][name="Permissions"]:not(:disabled)');return boxes;}};
        new Function("document","window",sources["role-permissions"])({getElementById:id=>id==="all-permissions"?master:null},{addEventListener:(k,v)=>page[k]=v});
        return {master,boxes,toggle(value){master.checked=value;master.handlers.change();},change(i,value){boxes[i].checked=value;boxes[i].handlers.change();},restore:()=>page.pageshow()};
    }
    test("roles","empty selection and select all",()=>{const r=rolePermissions([false,false,false]);eq(r.master.checked,false);eq(r.master.indeterminate,false);r.toggle(true);eq(r.boxes.every(x=>x.checked),true);eq(r.master.checked,true);});
    test("roles","saved all and clear all",()=>{const r=rolePermissions([true,true]);eq(r.master.checked,true);r.toggle(false);eq(r.boxes.every(x=>!x.checked),true);eq(r.master.indeterminate,false);});
    test("roles","partial state and individual changes",()=>{const r=rolePermissions([true,false]);eq(r.master.indeterminate,true);r.change(1,true);eq(r.master.checked,true);eq(r.master.indeterminate,false);r.change(0,false);eq(r.master.checked,false);eq(r.master.indeterminate,true);});
    test("roles","restored browser state",()=>{const r=rolePermissions([false,false]);r.boxes[0].checked=true;r.restore();eq(r.master.indeterminate,true);});
    test("roles","no applicable permissions",()=>{const r=rolePermissions([]);eq(r.master.checked,false);eq(r.master.disabled,true);});
    function masterFixture(){
        const listeners={}, state={focused:null,opened:0};
        const form={matches:s=>s==="[data-master-keyboard]",elements:{namedItem:()=>null},querySelectorAll:()=>fields};
        const make=(type,name,value="",required=false,extra={})=>({type,name,value,required,form,tagName:type==="textarea"?"TEXTAREA":type==="select-one"?"SELECT":type==="submit"?"BUTTON":"INPUT",
            selectionStart:value.length,selectionEnd:value.length,tabIndex:0,disabled:false,readOnly:false,custom:"",
            classList:{contains:()=>false},getClientRects:()=>[{}],matches(s){return s==="[data-local-contact]"?this.name==="Mobile":s==="[data-enter-native]"?type==="file":true;},
            closest:()=>null,setCustomValidity(v){this.custom=v;},reportValidity(){return !this.custom && (!this.required || !!this.value);},focus(){state.focused=this.name;},...extra});
        const fields=[make("text","Name","",true),make("tel","Mobile"),make("textarea","Address"),make("checkbox","Active"),make("hidden","Id"),make("text","Disabled","",false,{disabled:true}),make("number","Price","0"),make("submit","Save")];
        const window={jQuery:()=>({select2:()=>state.opened++})};
        new Function("document","window",sources["master-keyboard"])({documentElement:{dir:"ltr"},addEventListener:(n,fn)=>listeners[n]=fn,querySelectorAll:()=>[form]},window);
        const dispatch=(name,target,props={})=>{const e={target,prevented:false,preventDefault(){this.prevented=true;},stopPropagation(){},...props};listeners[name](e);return e;};
        return {fields,state,dispatch,move:window.masterMove};
    }
    test("masters","required field blocks forward, Up works without validation",()=>{
        const f=masterFixture(),[name,mobile]=f.fields;
        eq(f.dispatch("keydown",name,{key:"Enter"}).prevented,true);eq(f.state.focused,null);
        name.value="   ";f.dispatch("keydown",name,{key:"ArrowDown"});eq(f.state.focused,null);
        name.value="Supplier";f.dispatch("keydown",name,{key:"Enter"});eq(f.state.focused,"Mobile");
        mobile.value="123";f.dispatch("keydown",mobile,{key:"ArrowUp"});eq(f.state.focused,"Name");
    });
    test("masters","contact accepts only 8 ASCII digits, no signs or letters",()=>{
        const f=masterFixture(),mobile=f.fields[1];
        for(const data of ["a","+","-"," ","١","123456789"])eq(f.dispatch("beforeinput",mobile,{inputType:"insertText",data}).prevented,true);
        eq(f.dispatch("beforeinput",mobile,{inputType:"insertText",data:"01234567"}).prevented,false);
        mobile.value="1234567";f.dispatch("input",mobile);eq(mobile.custom.length>0,true);
        mobile.value="01234567";f.dispatch("input",mobile);eq(mobile.custom,"");
        mobile.selectionStart=mobile.selectionEnd=8;
        eq(f.dispatch("beforeinput",mobile,{inputType:"insertText",data:"9"}).prevented,true);
        mobile.selectionStart=0;mobile.selectionEnd=8;
        eq(f.dispatch("beforeinput",mobile,{inputType:"insertText",data:"87654321"}).prevented,false);
    });
    test("masters","invalid paste rejected, valid replacement allowed",()=>{
        const f=masterFixture(),mobile=f.fields[1];
        const paste=t=>f.dispatch("paste",mobile,{clipboardData:{getData:()=>t}});
        eq(paste("+96512345678").prevented,true);eq(paste("abc12345").prevented,true);
        eq(paste("123456789").prevented,true);eq(paste("12345678").prevented,false);
        mobile.value="12345678";mobile.selectionStart=0;mobile.selectionEnd=8;eq(paste("87654321").prevented,false);
    });
    test("masters","fallback input restores previous valid value without truncation",()=>{
        const f=masterFixture(),mobile=f.fields[1];
        mobile.value="01234567";f.dispatch("focusin",mobile);mobile.value="012345678";f.dispatch("input",mobile);eq(mobile.value,"01234567");
        mobile.value="";f.dispatch("input",mobile);eq(mobile.custom,"");
    });
    test("masters","Enter textarea and checkbox, hidden and disabled skip, Save native",()=>{
        const f=masterFixture(),address=f.fields[2],active=f.fields[3],price=f.fields[6],save=f.fields[7];
        eq(f.dispatch("keydown",address,{key:"Enter",shiftKey:true}).prevented,false);
        f.dispatch("keydown",address,{key:"Enter"});eq(f.state.focused,"Active");
        f.dispatch("keydown",active,{key:"ArrowDown"});eq(f.state.focused,"Price");
        f.dispatch("keydown",price,{key:"Enter"});eq(f.state.focused,"Save");
        eq(f.dispatch("keydown",save,{key:"Enter"}).prevented,false);
        f.dispatch("keydown",save,{key:"ArrowUp"});eq(f.state.focused,"Price");
        eq(f.dispatch("keydown",price,{key:"Enter",repeat:true}).prevented,true);eq(f.state.focused,"Price");
    });
    test("masters","invalid contact cannot advance; optional blank allowed",()=>{
        const f=masterFixture(),mobile=f.fields[1];
        mobile.value="1234";f.dispatch("keydown",mobile,{key:"Enter"});eq(f.state.focused,null);
        mobile.value="";f.dispatch("keydown",mobile,{key:"ArrowDown"});eq(f.state.focused,"Address");
    });
    test("masters","open Select2 retains native arrows; closed Select2 arrows navigate",()=>{
        const f=masterFixture(),mobile=f.fields[1],address=f.fields[2];
        mobile.type="select-one";mobile.tagName="SELECT";mobile.name="Reference";mobile.value="1";
        const container={classList:{contains:()=>true},previousElementSibling:mobile};
        const selection={closest:()=>container};
        const target={closest:s=>s===".select2-selection"?selection:null};
        eq(f.dispatch("keydown",target,{key:"ArrowDown"}).prevented,false);
        container.classList.contains=()=>false;
        eq(f.dispatch("keydown",target,{key:"ArrowDown"}).prevented,true);eq(f.state.focused,address.name);
        eq(f.dispatch("keydown",target,{key:"Enter"}).prevented,false);
    });
    test("masters","single branch searches both languages and uses standard Select2 selection",()=>{
        let config;
        const select={options:[{value:"",text:"Select branch"}],dataset:{},multiple:false,required:true,
            matches:s=>s==="[data-branch-select]",closest:()=>null,addEventListener:()=>{}};
        const jq=()=>({select2:o=>{config=o;},on:()=>{}});
        jq.fn={select2:()=>{}};
        const document={documentElement:{dir:"ltr"},querySelectorAll:()=>[select],querySelector:()=>null};
        new Function("window","document",sources.selects)({jQuery:jq},document);
        eq(config.closeOnSelect,undefined);
        eq(config.minimumResultsForSearch,0);
        eq(config.placeholder,"Select branch");
        const data={text:"4 — Main Branch",element:{dataset:{english:"Main Branch",arabic:"الفرع الرئيسي"}}};
        eq(config.matcher({term:"4"},data),data);
        eq(config.matcher({term:"MAIN"},data),data);
        eq(config.matcher({term:"الرئيسي"},data),data);
        eq(config.matcher({term:"missing"},data),null);
    });
    return results;
}
const fs = require("node:fs");
const path = require("node:path");
const names = ["sales","barcode-label","module-settings","purchase","stock","site","selects","references","role-permissions","master-keyboard","company-setup","invoice-print","sales-return"];
const sources = Object.fromEntries(names.map(name=>[name,fs.readFileSync(path.join(__dirname,"..","wwwroot","js",name+".js"),"utf8")]));
const results = run(sources);
for(const result of results) console.log((result.pass?"PASS ":"FAIL ")+result.group+": "+result.name+(result.error?": "+result.error:""));
console.log(results.filter(result=>result.pass).length+"/"+results.length+" passed");
if(results.some(result=>!result.pass))process.exitCode=1;
