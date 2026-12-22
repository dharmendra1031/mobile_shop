// Exercise the production POS submit handler without SQL, a live sale, or a printer.
const assert=require("node:assert/strict");
const fs=require("node:fs");
const vm=require("node:vm");
const path=require("node:path");
const source=fs.readFileSync(path.join(__dirname,"../wwwroot/js/pos-save.js"),"utf8");
async function scenario({print=true,blocked=false,responseOk=true,printUrl="/Sales/Print/42",token="csrf-token",failPost=false}={}){
    const error={hidden:true,textContent:""};
    const submitter={name:print?"print":"",value:print?"true":"",disabled:false};
    const buttons=[{disabled:false},{disabled:false}];
    const form={dataset:{saveError:"Save uncertain"},inert:false,action:"https://pos.example/Sales/Create",
        querySelectorAll:()=>buttons,addEventListener:(event,fn)=>{assert.equal(event,"submit");form.submit=fn;}};
    const navigation=[],posts=[],opens=[];
    const popup={closed:false,opener:{},close(){this.closed=true;},location:{replace(){throw Error("Unexpected details navigation");}}};
    popup.document={
        body:{appendChild(element){assert.equal(element.method,"POST");}},
        createElement(tag){
            if(tag==="input")return {};
            assert.equal(tag,"form");
            return {fields:[],appendChild(field){this.fields.push(field);},submit(){
                if(failPost)throw Error("blocked");
                posts.push({action:this.action,target:this.target,method:this.method,fields:this.fields});
            }};
        }
    };
    class FakeFormData {
        constructor(f){assert.equal(f,form);this.fields=new Map([["__RequestVerificationToken",token]]);}
        set(k,v){this.fields.set(k,v);}
        get(k){return this.fields.get(k);}
    }
    let saves=0;
    const fetch=async(url,options)=>{
        saves++;assert.equal(url,form.action);assert.equal(options.method,"POST");
        assert.equal(options.body.get("print"),print?"true":undefined);
        return {ok:responseOk,redirected:false,headers:{get:()=>"application/json"},
            json:async()=>responseOk?{id:42,invoiceUrl:"/Sales/Details/42?print=true",printUrl,nextUrl:"/Sales/Create?savedId=42"}:{errors:["Posting failed"]}};
    };
    const location={href:"https://pos.example/Sales/Create",origin:"https://pos.example",replace:s=>navigation.push(s)};
    const window={fetch,FormData:FakeFormData,open:(url,target)=>{
        opens.push({url,target});return blocked?null:popup;
    }};
    vm.runInNewContext(source,{document:{getElementById:id=>id==="sales-form"?form:error},window,fetch,FormData:FakeFormData,location,URL});
    await form.submit({defaultPrevented:false,preventDefault(){},submitter});
    assert.equal(saves,1);
    return {form,error,buttons,popup,navigation,posts,opens};
}
(async()=>{
    const success=await scenario();
    assert.deepEqual(success.opens,[{url:"about:blank",target:"_blank"}]);
    assert.equal(success.popup.opener,null);
    assert.equal(success.posts.length,1);
    assert.equal(success.posts[0].action,"https://pos.example/Sales/Print/42");
    assert.equal(success.posts[0].target,"_self");
    assert.deepEqual(success.posts[0].fields.map(x=>[x.name,x.value]),[["id","42"],["__RequestVerificationToken","csrf-token"]]);
    assert.deepEqual(success.navigation,["https://pos.example/Sales/Create?savedId=42"]);
    const save=await scenario({print:false});assert.equal(save.opens.length,0);assert.equal(save.posts.length,0);assert.equal(save.navigation.length,1);
    const failure=await scenario({responseOk:false});assert.equal(failure.popup.closed,true);assert.equal(failure.posts.length,0);assert.equal(failure.navigation.length,0);assert.equal(failure.form.inert,false);assert.equal(failure.error.textContent,"Posting failed");
    const blocked=await scenario({blocked:true});assert.equal(blocked.posts.length,0);assert.equal(blocked.navigation.length,1);
    const unsafe=await scenario({printUrl:"https://other.example/Print/42"});assert.equal(unsafe.posts.length,0);assert.equal(unsafe.popup.closed,true);assert.equal(unsafe.navigation.length,1);
    const missingToken=await scenario({token:""});assert.equal(missingToken.posts.length,0);assert.equal(missingToken.popup.closed,true);assert.equal(missingToken.navigation.length,1);
    const failedPrint=await scenario({failPost:true});assert.equal(failedPrint.posts.length,0);assert.equal(failedPrint.popup.closed,true);assert.equal(failedPrint.navigation.length,1);
    console.log("PASS 7 POS Save & Print cases: direct protected POST, Save, failure, popup block, external URL, missing token, print submission failure.");
})().catch(e=>{console.error(e);process.exit(1);});
