const assert=require('node:assert/strict');
const totals=require('../wwwroot/js/sales-quotation.js');
const row=(id,qty,rate,discount='0',tax='0')=>({id,qty,rate,discount,tax});
const cases=[
['round half up',()=>assert.equal(totals([row(1,'1.005','1.100')],'0').total,1106n)],
['line discount and VAT',()=>assert.equal(totals([row(1,'2','10','1','5')],'0').total,19950n)],
['header allocation sorted by product',()=>{const x=totals([row(2,'1','2','0','5'),row(1,'1','1','0','5')],'1.500');assert.equal(x.total,1575n);assert.equal(x.lines.get(1),0n);assert.equal(x.lines.get(2),1575n)}],
['mixed VAT proportional header discount',()=>{const x=totals([row(1,'1','1','0','5'),row(2,'1','2')],'0.100');assert.equal(x.total,2948n);assert.equal(x.lines.get(1),1015n);assert.equal(x.lines.get(2),1933n)}],
['mixed VAT residual and zero-value line',()=>{const x=totals([row(3,'1','0.001','0','10'),row(1,'1','0.001'),row(2,'1','0','0','5')],'0.001');assert.equal(x.net,1n);assert.equal(x.lines.get(2),0n);assert.equal(x.lines.get(3),0n)}],
['mixed VAT order invariant',()=>{const a=row(1,'1','10','0','5'),b=row(2,'1','20','0','10');assert.deepEqual(totals([a,b],'3'),totals([b,a],'3'))}],
['mixed VAT without header allowed',()=>assert.equal(totals([row(1,'1','1','0','5'),row(2,'1','2')],'0').total,3050n)],
['duplicate product',()=>assert.equal(totals([row(1,'1','1'),row(1,'1','1')],'0'),null)],
['discount greater than gross',()=>assert.equal(totals([row(1,'1','1','1.001')],'0'),null)],
['stale price',()=>assert.equal(totals([row(1,'1','')],'0'),null)],
['three decimal validation',()=>assert.equal(totals([row(1,'1.0001','1')],'0'),null)],
['zero total',()=>assert.equal(totals([row(1,'1','1')],'1'),null)]
];for(const [name,check] of cases){check();console.log('PASS '+name)}console.log(cases.length+'/'+cases.length+' quote preview cases passed');
