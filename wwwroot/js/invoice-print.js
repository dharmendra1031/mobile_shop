(() => {
 const status=document.getElementById("invoice-print-status");
 const forms=document.querySelectorAll("[data-invoice-print]");
 for(const form of forms){
  form.addEventListener("submit",()=>{
   if(status){status.textContent=status.dataset.requested;status.hidden=false;}
  });
 }
 const auto=[...forms].find(form=>form.dataset.autoPrepare==="true");
 if(auto){
  auto.dataset.autoPrepare="false";
  if(auto.querySelector("[name=profileId]")?.value && auto.checkValidity()){
   const target=auto.target;
   try{auto.target="_self";auto.requestSubmit();}
   finally{auto.target=target;}
  }
 }
})();
