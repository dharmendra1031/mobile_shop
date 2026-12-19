// Optional source regression test: node Tools/Test-SalesPayments.cjs
// Executes the production JS with a minimal DOM double; no SQL, browser or npm dependencies.
function run(source) {
    function setup(split, a, b, quantity = "2", options = {}) {
        const handlers = {};
        const product = { value: "" };
        const qty = { value: quantity };
        const rate = { value: options.rate ?? "5" };
        const discount = { value: options.discount ?? "1" };
        const tax = { selectedOptions: [{ dataset: { rate: options.tax ?? "5" } }] };
        const rowTotal = {};
        const row = { dataset: {loading:String(options.loading ?? false)}, querySelector: key => ({
            '[name$=".ProductId"]': product, "[data-qty]": qty,
            "[data-rate]": rate, "[data-discount]": discount,
            "[data-tax]": tax, "[data-line-total]": rowTotal
        })[key] };
        const tenders = [{value:a}, {value:b}];
        const submit = {};
        const error = {hidden:true};
        const form = {
            dataset: {split:String(split), credit:String(options.credit ?? false), error:"Invalid", invalid:"Invalid"},
            querySelectorAll: key => key === "[data-tender]" ? tenders : [submit],
            querySelector: key => key === '[name="CustomerId"]' && options.customer ? {value:"1"} : null,
            addEventListener: (name, handler) => { handlers[name] = handler; }
        };
        const total = {}, paid = {}, due = {};
        const elements = {
            "sales-form":form, "sale-lines":{children:options.duplicate ? [row,row] : [row],querySelectorAll:()=>[],addEventListener:()=>{}},
            "sale-template":{}, "sale-add":{addEventListener:()=>{}}, "sale-error":error,
            "sale-total":total, "sale-status":{}, "sale-paid":paid, "sale-due":due,
            "pay-0":tenders[0], "pay-1":tenders[1]
        };
        const document = {getElementById:id=>elements[id]??null};
        const window = {jQuery:()=>({on:()=>{}})};
        new Function("document","window",source)(document,window);
        product.value=options.missingProduct ? "" : "1";
        handlers.input();
        return {tenders,submit,error,total,paid,due,fill:i=>handlers.click({
            target:{closest:key=>key==="[data-fill-tender]"?{dataset:{fillTender:String(i)}}:null}
        })};
    }
    const equal = (actual, expected) => {
        if(actual!==expected) throw Error("Expected "+expected+"; got "+actual);
    };
    const cases = {
        "split blank clicked tender":()=>{
            const s=setup(true,"2.123","");
            s.fill(1); equal(s.tenders[0].value,"2.123"); equal(s.tenders[1].value,"7.327");
            equal(s.total.value,"9.450"); equal(s.due.textContent,"0.000"); equal(s.submit.disabled,false);
        },
        "split existing tender":()=>{
            const s=setup(true,"2.123","1.000");
            s.fill(1); equal(s.tenders[1].value,"7.327"); equal(s.submit.disabled,false);
        },
        "non-split replaces other tender":()=>{
            const s=setup(false,"2.123","");
            s.fill(1); equal(s.tenders[0].value,"0.000"); equal(s.tenders[1].value,"9.450");
            equal(s.submit.disabled,false);
        },
        "invalid other tender blocks fill":()=>{
            const s=setup(true,"0.0001","1.000");
            s.fill(1); equal(s.tenders[1].value,"1.000"); equal(s.error.hidden,false); equal(s.submit.disabled,true);
        },
        "invalid clicked tender blocks fill":()=>{
            const s=setup(true,"2.123","0.0001");
            s.fill(1); equal(s.tenders[1].value,"0.0001"); equal(s.error.hidden,false); equal(s.submit.disabled,true);
        },
        "invalid quantity blocks fill":()=>{
            const s=setup(true,"0","0","2.0001");
            s.fill(1); equal(s.tenders[1].value,"0"); equal(s.error.hidden,false); equal(s.submit.disabled,true);
        },
        "overpayment is not changed or enabled":()=>{
            const s=setup(true,"10","0");
            s.fill(1); equal(s.tenders[1].value,"0"); equal(s.submit.disabled,true);
        },
        "fractional quantity gross midpoint":()=>{
            const s=setup(false,"0.001","0","0.005",{rate:"0.100",discount:"0",tax:"0"});
            equal(s.total.value,"0.001");equal(s.submit.disabled,false);
        },
        "VAT midpoint after discount":()=>{
            const s=setup(false,"0.011","0","1",{rate:"0.012",discount:"0.002",tax:"5"});
            equal(s.total.value,"0.011");equal(s.submit.disabled,false);
        },
        "VAT off":()=>{
            const s=setup(false,"9","0","2",{tax:"0"});equal(s.total.value,"9.000");equal(s.submit.disabled,false);
        },
        "discount exceeds line amount":()=>{
            const s=setup(false,"0","0","1",{rate:"1",discount:"1.001"});equal(s.submit.disabled,true);
        },
        "credit requires customer":()=>{
            const s=setup(false,"3.549","0","2",{credit:true});equal(s.due.textContent,"5.901");equal(s.submit.disabled,true);
        },
        "customer credit due":()=>{
            const s=setup(false,"3.549","0","2",{credit:true,customer:true});equal(s.due.textContent,"5.901");equal(s.submit.disabled,false);
        },
        "credit disabled":()=>{
            const s=setup(false,"3.549","0","2",{credit:false,customer:true});equal(s.submit.disabled,true);
        },
        "split disabled with two tenders":()=>{
            const s=setup(false,"2.123","7.327");equal(s.due.textContent,"0.000");equal(s.submit.disabled,true);
        },
        "duplicate product rejected":()=>{
            const s=setup(false,"18.900","0","2",{duplicate:true});equal(s.total.value,"18.900");equal(s.submit.disabled,true);
        },
        "duplicate products cannot fill payment":()=>{
            const s=setup(true,"2.123","0","2",{duplicate:true});
            s.fill(1);equal(s.tenders[1].value,"0");equal(s.error.hidden,false);equal(s.submit.disabled,true);
        },
        "unselected product cannot fill payment":()=>{
            const s=setup(true,"2.123","0","2",{missingProduct:true});
            s.fill(1);equal(s.tenders[1].value,"0");equal(s.error.hidden,false);equal(s.submit.disabled,true);
        },
        "loading item cannot fill payment":()=>{
            const s=setup(true,"2.123","0","2",{loading:true});
            s.fill(1);equal(s.tenders[1].value,"0");equal(s.error.hidden,false);equal(s.submit.disabled,true);
        },
        "invalid line preserves non-split tender":()=>{
            const s=setup(false,"2.123","0","2",{duplicate:true});
            s.fill(1);equal(s.tenders[0].value,"2.123");equal(s.tenders[1].value,"0");
            equal(s.error.hidden,false);equal(s.submit.disabled,true);
        },
        "blank required discount rejected":()=>{
            const s=setup(true,"10.500","0","2",{discount:""});
            equal(s.submit.disabled,true);
        },
        "invalid quantity preserves non-split tender":()=>{
            const s=setup(false,"2.123","0","2.0001");
            s.fill(1);equal(s.tenders[0].value,"2.123");equal(s.tenders[1].value,"0");equal(s.error.hidden,false);
        },
        "zero total cannot fill payment":()=>{
            const s=setup(false,"2.123","0","1",{rate:"1",discount:"1"});
            s.fill(1);equal(s.tenders[0].value,"2.123");equal(s.tenders[1].value,"0");equal(s.error.hidden,false);
        }
    };
    return Object.entries(cases).map(([name,test])=>{
        try { test(); return {name,pass:true}; }
        catch(e) { return {name,pass:false,error:e.message}; }
    });
}
const fs = require("node:fs");
const path = require("node:path");
const source = fs.readFileSync(path.join(__dirname,"..","wwwroot","js","sales.js"),"utf8");
const results = run(source);
for (const result of results)
    console.log((result.pass?"PASS ":"FAIL ")+result.name+(result.error?": "+result.error:""));
if (results.some(result=>!result.pass)) process.exitCode=1;
