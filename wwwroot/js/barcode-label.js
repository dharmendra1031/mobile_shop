(() => {
    const widths=["212222","222122","222221","121223","121322","131222","122213","122312","132212","221213","221312","231212","112232","122132","122231","113222","123122","123221","223211","221132","221231","213212","223112","312131","311222","321122","321221","312212","322112","322211","212123","212321","232121","111323","131123","131321","112313","132113","132311","211313","231113","231311","112133","112331","132131","113123","113321","133121","313121","211331","231131","213113","213311","213131","311123","311321","331121","312113","312311","332111","314111","221411","431111","111224","111422","121124","121421","141122","141221","112214","112412","122114","122411","142112","142211","241211","221114","413111","241112","134111","111242","121142","121241","114212","124112","124211","411212","421112","421211","212141","214121","412121","111143","111341","131141","114113","114311","411113","411311","113141","114131","311141","411131","211412","211214","211232","2331112"];
    function barcodeBits(value,format) {
    if (format===2) {
        if(!/^[0-9]{13}$/.test(value)) throw Error("Invalid EAN-13");
        const sum=[...value.slice(0,12)].reduce((n,c,i)=>n+Number(c)*(i%2?3:1),0);
        if((10-sum%10)%10!==Number(value[12]))throw Error("Invalid EAN-13 checksum");
        const left=["0001101","0011001","0010011","0111101","0100011","0110001","0101111","0111011","0110111","0001011"];
        const parity=["LLLLLL","LLGLGG","LLGGLG","LLGGGL","LGLLGG","LGGLLG","LGGGLL","LGLGLG","LGLGGL","LGGLGL"];
        const invert=s=>[...s].map(c=>c==="0"?"1":"0").join("");
        const l=[...value.slice(1,7)].map((c,i)=>parity[Number(value[0])][i]==="L"?left[Number(c)]:[...invert(left[Number(c)])].reverse().join("")).join("");
        const r=[...value.slice(7)].map(c=>invert(left[Number(c)])).join("");
        return "0".repeat(11)+"101"+l+"01010"+r+"101"+"0".repeat(11);
    }
    if(format!==1||!/^[ -~]{1,64}$/.test(value))throw Error("Invalid Code 128");
    const numeric=/^(?:[0-9]{2})+$/.test(value);
    const data=numeric?value.match(/../g).map(Number):[...value].map(c=>c.charCodeAt(0)-32);
    const start=numeric?105:104;
    const checksum=(start+data.reduce((s,c,i)=>s+c*(i+1),0))%103;
    const bits=[start,...data,checksum,106].map(code=>[...widths[code]].map((w,i)=>(i%2?"0":"1").repeat(Number(w))).join("")).join("");
    return "0".repeat(10)+bits+"0".repeat(10);
}
    const labels=[...document.querySelectorAll("[data-label-bars]")];
    if(!labels.length) return;
    const print=document.querySelector("[data-print-page]");
    try {
        const bits=barcodeBits(labels[0].dataset.barcode,Number(labels[0].dataset.format));
        let path="";
        for(let i=0;i<bits.length;){
            if(bits[i]==="0"){i++;continue;}
            let end=i+1;
            while(bits[end]==="1")end++;
            path+="M"+i+" 0h"+(end-i)+"v100h-"+(end-i)+"Z";
            i=end;
        }
        labels.forEach(svg=>{
            svg.setAttribute("viewBox","0 0 "+bits.length+" 100");
            svg.querySelector("path").setAttribute("d",path);
        });
        print.disabled=false;
    } catch {
        document.getElementById("barcode-error").hidden=false;
    }
})();
