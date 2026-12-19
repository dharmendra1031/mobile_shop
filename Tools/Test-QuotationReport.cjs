// Static contract tests only. Run: node Tools/Test-QuotationReport.cjs
function run(report,xsd){
    const checks=[];
    const test=(name,fn)=>{try{if(!fn())throw Error("assertion failed");checks.push({name,pass:true})}catch(e){checks.push({name,pass:false,error:e.message})}};
    const names=(s,re)=>[...s.matchAll(re)].map(m=>m[1]);
    const unique=a=>new Set(a).size===a.length;
    const same=(a,b)=>a.length===b.length&&[...a].sort().join("|")===[...b].sort().join("|");
    const has=(a,values)=>values.every(x=>a.includes(x));
    function balanced(s){
        const stack=[];const tokens=s.match(/<!--[\s\S]*?-->|<\?[\s\S]*?\?>|<[^>]+>/g)||[];
        for(const t of tokens){
            if(t.startsWith("<?")||t.startsWith("<!--"))continue;
            const m=t.match(/^<(\/?)([\w:.-]+)(?=[\s/>])/);if(!m)return false;
            if(m[1]){if(stack.pop()!==m[2])return false;}else if(!t.endsWith("/>"))stack.push(m[2]);
        }
        return stack.length===0&&tokens.length>0;
    }
    const param=names(report,/<ReportParameter Name="([^"]+)">/g);
    const used=[...new Set(names(report,/Parameters!(\w+)\.Value/g))];
    const dataSets=names(report,/<DataSet Name="([^"]+)">/g);
    const allFields=names(report,/<Field Name="([^"]+)">/g);
    const xsdNames=names(xsd,/<xs:element name="([^"]+)"/g);
    test("RDLC tag nesting",()=>balanced(report));
    test("XSD tag nesting",()=>balanced(xsd));
    test("Unique report parameters and all expressions bound",()=>unique(param)&&same(param,used));
    test("Unique report item names",()=>unique(names(report,/<(?:Textbox|Image|Tablix) Name="([^"]+)">/g)));
    test("Separate quotation datasets match XSD tables",()=>same(dataSets,["QuotationLines","QuotationHeader"])&&has(xsdNames,dataSets));
    test("All fields match XSD declarations",()=>same(allFields,xsdNames.filter(n=>!["QuotationDataSet",...dataSets].includes(n))));
    test("All field expressions declared",()=>has(allFields,names(report,/Fields!(\w+)\.Value/g)));
    test("Customer and quotation metadata",()=>has(param,["Title","Company","Branch","Contact","Quotation","Validity","Status","Customer","Vehicle","Approval","Notes","Terms","PrintInfo"]));
    test("SKU/barcode/description and amount fields",()=>has(allFields,["Code","Barcode","Description","Quantity","Rate","Discount","Tax","Total"])&&report.includes("Fields!Barcode.Value"));
    test("Separate line and quotation discount totals",()=>["Subtotal","LineDiscount","QuotationDiscount","Taxable","TaxAmount","GrandTotal"].every(n=>xsd.includes(`name="${n}" type="xs:decimal"`)&&report.includes(`Fields!${n}.Value`)));
    test("Three-decimal monetary format",()=>["Rate","Discount","Tax","Total","GrandTotal"].every(n=>report.includes(`Format(Fields!${n}.Value,"N3")`)||report.includes(`Format(First(Fields!${n}.Value, "QuotationHeader"), "N3")`)));
    test("No invoice or payment-specific fields",()=>!/\b(?:InvoiceLines|InvoiceHeader|Payments|Cashier)\b/.test(report+xsd));
    test("A4 page dimensions and printable width",()=>{
        const number=(tag)=>Number(report.match(new RegExp(`<${tag}>([\\d.]+)in</${tag}>`))?.[1]);
        const width=Number(report.match(/<\/Body>\s*<Width>([\d.]+)in<\/Width>/)?.[1]);
        const columns=names(report,/<TablixColumn><Width>([\d.]+)in<\/Width><\/TablixColumn>/g).map(Number);
        return number("PageHeight")===11.69&&number("PageWidth")===8.27&&width+number("LeftMargin")+number("RightMargin")<=number("PageWidth")&&Math.abs(columns.reduce((a,b)=>a+b,0)-width)<.001;
    });
    test("Table heading repeats",()=>report.includes("<RepeatOnNewPage>true</RepeatOnNewPage>"));
    test("LTR/RTL direction parameter",()=>param.includes("Direction")&&report.includes("<Direction>=Parameters!Direction.Value</Direction>"));
    return checks;
}
const fs=require("node:fs"),path=require("node:path");
const root=path.join(__dirname,"..","Reports");
const checks=run(fs.readFileSync(path.join(root,"QuotationA4.rdlc"),"utf8"),fs.readFileSync(path.join(root,"QuotationDataSet.xsd"),"utf8"));
for(const c of checks)console.log((c.pass?"PASS ":"FAIL ")+c.name+(c.error?": "+c.error:""));
console.log(checks.filter(c=>c.pass).length+"/"+checks.length+" static checks passed");
if(checks.some(c=>!c.pass))process.exitCode=1;
