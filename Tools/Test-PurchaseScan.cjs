// Node-only regression checks for the real purchase scripts with simulated DOM and HTTP.
const assert=require('node:assert/strict');let n=0;function eq(a,b){assert.equal(a,b);n++}
class El{
 constructor(){this.children=[];this.dataset={};this.value='';this.dict={};this.isConnected=true}
 querySelector(k){return this.dict[k]??=new El}
 querySelectorAll(k){return k==='[data-purchase-line]'?this.children:[]}
 addEventListener(k,fn){this[k]=fn}
 insertAdjacentHTML(){this.lastElementChild=new El;this.children.push(this.lastElementChild);this.lastElementChild.querySelector('input[name$=".Discount"]').value='0'}
 replaceChildren(o){this.value=o.value}
 setCustomValidity(){} dispatchEvent(){} focus(){} select(){} matches(){return false}
}
let root=new El,id=k=>root.querySelector(k),lines=id('purchase-lines'),form=new El,entry=id('purchase-entry').querySelector('[data-entry-barcode]'),error=form.querySelector('[data-product-grid-error]');
id('purchase-entry').dataset.limit='100 products maximum';
lines.closest=()=>form;lines.dataset={url:'/lookup',source:'PurchaseProduct',barcodeEnabled:'true',duplicate:'duplicate',error:'error',required:'required'};
id('purchase-template').innerHTML='__index__';
global.document={getElementById:k=>k==='purchase-add'?null:id(k),querySelector:()=>lines};
global.location={href:'https://test.invalid'};global.MutationObserver=class{observe(){}};global.Option=class{constructor(t,v){this.value=v}};
global.window={};
const failures=[];
document.createElement=()=>new El();
El.prototype.setAttribute=function(){};
El.prototype.append=function(el){this.children.push(el)};
El.prototype.after=function(el){failures.push(el)};
El.prototype.remove=function(){failures.splice(failures.indexOf(this),1)};
require('../wwwroot/js/purchase.js');
require('../wwwroot/js/transaction-products.js');
const calls=[];
let fail='';
global.fetch=async url=>{
  const code=url.searchParams.get('q');
  calls.push(code);
  if(code===fail)throw Error('Offline');
  return {ok:true,json:async()=>({items:[{id:Number(code),barcode:code,name:'Battery',unit:'PCS',rate:'33.125'}]})};
};
function scan(code){
  entry.value=code;
  return entry.keydown({key:'Enter',preventDefault(){},stopPropagation(){}});
}
function blocked(){
  let stopped=false;
  form.submit({preventDefault(){stopped=true},stopImmediatePropagation(){}});
  return stopped;
}
const codes=()=>lines.children.map(row=>row.querySelector('[data-item-barcode]').value);
async function test(){
  const first=scan('111');
  scan('222');
  eq(blocked(),true);
  await first;
  assert.deepEqual(calls,['111','222']);
  assert.deepEqual(codes(),calls);
  eq(blocked(),false);
  fail='2222';
  const pair=scan('777');
  scan('2222');
  await pair;
  eq(failures.length,1);
  await scan('888');
  eq(blocked(),true);
  failures[0].children[1].click();
  eq(blocked(),false);
  const next=scan('333');
  entry.value='44';
  await next;
  eq(entry.value,'44');
  eq(blocked(),true);
  fail='444';
  const offline=scan('444');
  scan('555');
  await offline;
  eq(codes().at(-1),'555');
  eq(failures.length,1);
  eq(blocked(),true);
  fail='';
  failures[0].children[0].click();
  eq(blocked(),true);
  await new Promise(resolve=>setImmediate(resolve));
  eq(codes().at(-1),'444');
  eq(blocked(),false);
  const duplicate=scan('111');
  scan('666');
  await duplicate;
  eq(codes().length,8);
  eq(blocked(),true);
  failures[0].children[1].click();
  eq(blocked(),false);
  const batch=scan('1000');
  for(let i=1;i<=92;i++)scan(String(1000+i));
  await batch;
  eq(codes().length,100);
  eq(codes().at(-1),'1091');
  eq(blocked(),true);
  failures[0].children[1].click();
  eq(blocked(),false);
  console.log('Purchase scan checks passed:',n+2);
}
test().catch(e=>{console.error(e);process.exitCode=1});
