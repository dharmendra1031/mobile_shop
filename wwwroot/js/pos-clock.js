// Server UTC plus elapsed monotonic time. Never use the workstation's time zone.
(() => {
    const header=document.querySelector(".pos-counter-meta[data-pos-utc-ms]");
    const date=document.getElementById("pos-kuwait-date"),time=document.getElementById("pos-kuwait-time");
    if(!header||!date||!time)return;
    const raw=header.dataset.posUtcMs,server=Number(raw);
    if(!raw||!Number.isSafeInteger(server))return;
    const started=performance.now();
    function tick(){
        const local=new Date(server+Math.max(0,performance.now()-started)+3*60*60*1000);
        const iso=local.toISOString();
        date.textContent=iso.slice(8,10)+"-"+iso.slice(5,7)+"-"+iso.slice(0,4);
        time.textContent=iso.slice(11,19);
    }
    tick();
    window.setInterval(tick,1000);
})();
