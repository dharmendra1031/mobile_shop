// Popup wiring only. Uses synthetic responses and no database.
const assert=require("node:assert/strict"),fs=require("node:fs");
const source=fs.readFileSync("wwwroot/js/pos-quick-customer.js","utf8");
function setup(){
    const element=()=>({hidden:false,disabled:false,dataset:{},handlers:{},classList:{toggle(){}},
        addEventListener(name,fn){this.handlers[name]=fn;},focus(){this.focused=true;}});
    const ids=["pos-new-customer","pos-new-customer-dialog","pos-new-customer-form","CustomerId","pos-quick-name","pos-quick-mobile","pos-new-customer-cancel",
        "pos-quick-save","pos-quick-use-existing","pos-quick-existing","pos-quick-message","sales-form"];
    const e=Object.fromEntries(ids.map(x=>[x,element()]));
    const cart=[{part:"A",quantity:2}],requests=[];
    const sale=e["sales-form"],dialog=e["pos-new-customer-dialog"],form=e["pos-new-customer-form"],customer=e.CustomerId;
    dialog.showModal=()=>{dialog.open=true;};
    dialog.close=()=>{dialog.open=false;};
    form.action="/Customers/QuickCreate";form.dataset={saving:"Saving",error:"Retry"};form.reset=()=>{};
    customer.options=[{value:"3",text:"Existing selected customer",selected:true}],customer.add=o=>customer.options.push(o);
    sale.cart=cart;
    const window={jQuery:node=>({trigger:event=>{node.change=event;}})};
    const fetch=(url,options)=>new Promise(resolve=>requests.push({url,options,resolve}));
    const Option=function(text,value,def,selected){Object.assign(this,{text,value,selected,dataset:{}});};
    const FormData=function(node){this.form=node;};
    new Function("document","window","fetch","FormData","Option",source)({getElementById:id=>e[id]},window,fetch,FormData,Option);
    const fire=(id,event)=>{const signal={prevented:false,preventDefault(){this.prevented=true;}};const work=e[id].handlers[event](signal);return {signal,work};};
    const respond=(i,status,data,redirected=false)=>requests[i].resolve({ok:status===200,status,redirected,headers:{get:()=>"application/json"},json:async()=>data});
    return {e,fire,respond,requests,customer,dialog,cart,sale};
}
(async()=>{
    let n=0;
    {
        const t=setup();t.fire("pos-new-customer","click");
        assert.equal(t.dialog.open,true);assert.equal(t.e["pos-quick-name"].focused,true);n++;
        const submit=t.fire("pos-new-customer-form","submit");
        assert.equal(submit.signal.prevented,true);assert.equal(t.requests[0].url,"/Customers/QuickCreate");
        assert.equal(t.requests[0].options.body.form,t.e["pos-new-customer-form"]);
        t.fire("pos-new-customer-form","submit");assert.equal(t.requests.length,1);
        assert.equal(t.fire("pos-new-customer-dialog","cancel").signal.prevented,true);n++;
        t.respond(0,200,{customer:{id:9,text:"Customer Nine",customerName:"Customer Nine",customerMobile:"12345678"}});await submit.work;
        assert.equal(t.customer.options.find(x=>x.value==="9").selected,true);
        assert.deepEqual(t.customer.options[1].dataset,{customerName:"Customer Nine",customerMobile:"12345678"});
        assert.equal(t.customer.change,"change");assert.equal(t.dialog.open,false);
        assert.deepEqual(t.sale.cart,[{part:"A",quantity:2}]);n++;
    }
    {
        const t=setup();t.fire("pos-new-customer","click");
        const submit=t.fire("pos-new-customer-form","submit");
        t.respond(0,409,{message:"Found",customer:{id:17,text:"Existing"}});await submit.work;
        assert.equal(t.dialog.open,true);assert.equal(t.customer.options.length,1);
        assert.equal(t.e["pos-quick-use-existing"].hidden,false);
        t.fire("pos-quick-use-existing","click");
        assert.equal(t.customer.options[1].value,"17");assert.equal(t.dialog.open,false);n++;
    }
    {
        const t=setup();t.fire("pos-new-customer","click");
        const submit=t.fire("pos-new-customer-form","submit");
        t.respond(0,409,{message:"Inactive or ambiguous"});await submit.work;
        assert.equal(t.e["pos-quick-use-existing"].hidden,true);
        assert.equal(t.dialog.open,true);assert.equal(t.customer.options.length,1);
        assert.equal(t.e["pos-quick-message"].textContent,"Inactive or ambiguous");n++;
    }
    {
        const t=setup();t.fire("pos-new-customer","click");
        const submit=t.fire("pos-new-customer-form","submit");
        t.respond(0,403,{},true);await submit.work;
        assert.equal(t.e["pos-quick-message"].textContent,"Retry");
        assert.equal(t.e["pos-quick-save"].disabled,false);assert.equal(t.customer.options.length,1);
        assert.deepEqual(t.sale.cart,[{part:"A",quantity:2}]);n++;
    }
    console.log(`PASS ${n} quick customer popup checks (synthetic responses, no database).`);
})().catch(e=>{console.error(e);process.exitCode=1;});
