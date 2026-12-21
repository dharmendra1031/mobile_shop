const assert=require("node:assert/strict"),fs=require("node:fs"),vm=require("node:vm");
const path=require("node:path"),root=path.resolve(__dirname,"..");
const src=p=>fs.readFileSync(path.join(root,p),"utf8");
class E{
    constructor(){this.events={};this.children=[];this.dataset={};this.value="";this.hidden=false;this.disabled=false;this.open=false;this.textContent="";}
    addEventListener(n,fn){this.events[n]=fn;} append(...x){this.children.push(...x);} replaceChildren(){this.children=[];} focus(){this.focused=true;}
    click(){this.events.click?.({target:this});} showModal(){this.open=true;} close(){this.open=false;this.events.close?.();}
    querySelector(k){return this.map[k];} querySelectorAll(){return this.buttons;}
}
async function run(){
    const ids={};for(const k of ["direct-lookup-dialog","purchase-form","direct-lookup-title","DirectStoreId","SupplierId","direct-store-code","direct-store-name","direct-supplier-code","direct-supplier-name","direct-supplier-mobile","direct-transaction-number"])ids[k]=new E();
    ids.DirectStoreId.value="1";const dialog=ids["direct-lookup-dialog"],form=ids["purchase-form"];
    dialog.dataset={url:"/Purchase/DirectLookup",storeTitle:"Store",supplierTitle:"Supplier",loading:"Loading",empty:"Empty",error:"Error"};
    dialog.map={};for(const k of ["query","results","status","prev","next","mobile-head","page","close","go"])dialog.map["[data-direct-"+k+"]"]=new E();
    const store=new E(),supplier=new E();store.dataset.directLookup="store";supplier.dataset.directLookup="supplier";form.buttons=[store,supplier];
    form.map={'[data-direct-lookup="supplier"]':supplier,'[data-direct-lookup="store"]':store};
    const requests=[],flush=()=>new Promise(r=>setImmediate(r));
    vm.runInNewContext(src("wwwroot/js/direct-purchase-lookup.js"),{document:{getElementById:k=>ids[k],createElement:()=>new E()},URL,location:{href:"http://localhost/Purchase/Direct"},AbortController,
        fetch:(url,opts)=>new Promise(resolve=>requests.push({url:String(url),opts,resolve})),Number,String,Array,Error});
    const res=async(i,items,hasMore=false)=>{requests[i].resolve({ok:true,redirected:false,json:async()=>({items,hasMore})});await flush();};
    const body=dialog.map["[data-direct-results]"],q=dialog.map["[data-direct-query]"];
    store.click();assert.match(requests[0].url,/kind=store/);assert.equal(dialog.map["[data-direct-mobile-head]"].hidden,true);
    await res(0,[{id:2,code:"02",name:"Second store",nextInvoice:"02-05-000004"}]);body.children[0].click();
    assert.equal(ids.DirectStoreId.value,"2");assert.equal(ids["direct-store-name"].value,"Second store");assert.equal(ids["direct-store-code"].value,"02");assert.equal(ids["direct-transaction-number"].value,"02-05-000004");assert.equal(dialog.open,false);
    supplier.click();assert.match(requests[1].url,/kind=supplier/);q.value="0008";q.events.keydown({key:"Enter",preventDefault(){}});assert.match(requests[2].url,/q=0008/);assert.equal(requests[1].opts.signal.aborted,true);
    await res(1,[{id:88,code:"STALE",name:"Wrong"}]);assert.equal(body.children.length,0);
    await res(2,[{id:7,code:"0008",name:"<Supplier>",mobile:"12345678"}],true);assert.equal(body.children[0].children[1].textContent,"<Supplier>");body.children[0].click();
    assert.equal(ids.SupplierId.value,"7");assert.equal(ids["direct-supplier-code"].value,"0008");assert.equal(ids["direct-supplier-name"].value,"<Supplier>");assert.equal(ids["direct-supplier-mobile"].value,"12345678");assert.equal(ids.DirectStoreId.value,"2");
    ids.SupplierId.value="";let prevented=false;form.events.submit({preventDefault(){prevented=true;},stopImmediatePropagation(){}});assert.equal(prevented,true);assert.equal(dialog.open,true);
    const c=src("Controllers/PurchaseController.cs"),p=src("Data/PermissionFilter.cs"),v=src("Views/Purchase/Edit.cshtml");
    assert.match(p,/"Direct" or "DirectLookup" => await CanDirectPurchaseAsync/);
    assert.match(c,/CanUseBranchAsync\(storeId\)/);assert.match(c,/direct\?DocumentKind.PurchaseInvoice:DocumentKind.PurchaseOrder/);assert.match(c,/input.DirectStoreId=BranchId/);assert.match(c,/direct\|\|b.Id==BranchId/);assert.match(p,/"OrderLookup" => await access.CanAsync\("Purchase","Add"\)/);assert.match(v,/order\?"OrderLookup":"DirectLookup"/);assert.match(c,/PurchaseNumberPreview/);assert.match(c,/WHERE BranchId=\{storeId\} AND SupplierId/);
    for(const method of ["SaveAsync(1","SaveAsync(2","ReceiveAsync(","InvoiceAsync("]) assert.ok(c.includes(method.replace(/\($/,"(")+(method.startsWith("Save")?",storeId":"storeId")),method);
    assert.match(c,/Documents\(storeId:storeId\)/);assert.match(c,/OrderLines\(orderId,storeId\)/);
    assert.doesNotMatch(c,/Session\.SetInt32/);assert.match(v,/name="DirectStoreId"/);assert.match(v,/name="SupplierId"/);
    console.log("PASS Direct Purchase: Store/Supplier popup selection, search, stale response, safe autofill, missing supplier and branch posting scope");
}
run().catch(e=>{console.error(e);process.exitCode=1});
