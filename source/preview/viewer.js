(async function(){
 'use strict';
 const output=document.getElementById('output'),tabs=document.getElementById('tabs'),note=document.getElementById('note'),strings=window.previewStrings||{};
 const label=(key,fallback)=>strings[key]||fallback;
 const search=document.getElementById('search'),query=document.getElementById('query'),zoom=document.getElementById('zoom');
 search.title=label('search','Find');query.placeholder=label('search','Find');query.setAttribute('aria-label',query.placeholder);
 search.onclick=()=>window.find(query.value,false,false,true);query.onkeydown=e=>{if(e.key==='Enter'){e.preventDefault();search.click();}};
 zoom.onchange=()=>{output.style.zoom=Number(zoom.value)/100;};
 document.addEventListener('keydown',e=>{if(e.ctrlKey&&e.key.toLowerCase()==='f'){e.preventDefault();query.focus();query.select();}});
 document.addEventListener('click',e=>{if(e.target.closest('a'))e.preventDefault();});
 try{
  const filename=location.hash.slice(1);if(!/^document\.(docx|xlsx|xls|xlsm|xlsb|ods)$/.test(filename))throw Error('Unsupported document');
  const response=await fetch(filename);if(!response.ok)throw Error('Document unavailable');const bytes=await response.arrayBuffer();
  if(filename.endsWith('.docx')){
   await docx.renderAsync(bytes,output,null,{inWrapper:true,ignoreWidth:false,ignoreHeight:false,breakPages:true,ignoreLastRenderedPageBreak:false,renderHeaders:true,renderFooters:true,renderFootnotes:true,renderEndnotes:true,renderAltChunks:false,useBase64URL:true});
  }else{
   if(!window.XLSX||XLSX.version!=='0.20.3')throw Error('Spreadsheet dependency version mismatch');
   const book=await CompassSheets.open(bytes,filename.split('.').pop());
   function show(name,button){tabs.querySelectorAll('button').forEach(b=>b.classList.toggle('active',b===button));const result=CompassSheets.render(book,name);output.replaceChildren(result.table);note.textContent=(result.limited?label('limit','Preview limited to 2,000 rows and 100 columns.')+' ':'')+label('cached','Stored values are shown; formulas are not recalculated. Charts and print layout may differ.');}
   const visible=book.data.SheetNames.filter((name,i)=>!book.data.Workbook?.Sheets?.[i]?.Hidden);
   const names=visible.length?visible:book.data.SheetNames;
   names.slice(0,200).forEach((name,i)=>{const b=document.createElement('button');b.textContent=name;b.onclick=()=>show(name,b);tabs.append(b);if(i===0)show(name,b);});
  }
  window.chrome.webview.postMessage('ready');
 }catch(error){output.replaceChildren();window.chrome.webview.postMessage('error: '+String(error));}
})();
