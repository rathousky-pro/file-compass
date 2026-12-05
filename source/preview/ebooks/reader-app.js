import './view.js';
const view=document.querySelector('foliate-view'), $=id=>document.getElementById(id);
try {
 let moving=false;
 const move=async(direction,distance)=>{if(moving)return;moving=true;try{await (direction>0?view.next(distance):view.prev(distance));}finally{moving=false;}};
 const typing=target=>target?.closest?.('input,textarea,select,button,[contenteditable="true"]');
 const keys=event=>{if(typing(event.target)||event.ctrlKey||event.altKey||event.metaKey)return;const direction={ArrowDown:1,ArrowRight:1,PageDown:1,ArrowUp:-1,ArrowLeft:-1,PageUp:-1}[event.key];if(direction){event.preventDefault();move(direction,event.key==='ArrowDown'||event.key==='ArrowUp'?60:undefined);}};
 const wheel=event=>{if(event.ctrlKey||typing(event.target)||!event.deltaY)return;event.preventDefault();move(Math.sign(event.deltaY),Math.max(40,Math.min(400,Math.abs(event.deltaY))));};
 document.addEventListener('keydown',keys);
 view.addEventListener('wheel',wheel,{passive:false});
 view.addEventListener('load',event=>{const doc=event.detail.doc;doc.addEventListener('keydown',keys);doc.addEventListener('wheel',wheel,{passive:false});});
 const name=location.hash.slice(1);
 if(!/^\.\.\/document\.(epub|kepub|fb2|fbz|mobi|azw|azw3|prc|cbz)$/.test(name))throw Error('Unsupported book');
 const response=await fetch(name);if(!response.ok)throw Error('Book unavailable');
 await view.open(new File([await response.blob()],name.split('/').pop()));
 view.renderer.setAttribute('flow','scrolled');
 await view.init({showTextStart:true});
 const toc=$('toc');
 const add=(items,depth=0)=>{for(const item of items??[]){if(item.href){const option=document.createElement('option');option.textContent=' '.repeat(depth*2)+item.label;option.value=item.href;toc.append(option);}add(item.subitems,depth+1);}};
 add(view.book.toc);toc.onchange=()=>view.goTo(toc.value);
 $('prev').onclick=()=>move(-1);$('next').onclick=()=>move(1);
 let size=100;const resize=delta=>{size=Math.max(60,Math.min(250,size+delta));view.renderer.setStyles?.(`body{font-size:${size}% !important}`);};
 $('smaller').onclick=()=>resize(-10);$('larger').onclick=()=>resize(10);
 $('query').addEventListener('keydown',event=>{if(event.key==='Enter')$('search').click();});
 let request=0;$('search').onclick=async()=>{const id=++request,results=$('results');results.replaceChildren();if(!$('query').value)return;let count=0;for await(const group of view.search({query:$('query').value})){if(id!==request)break;for(const hit of group.subitems??[]){const button=document.createElement('button');button.textContent=String(hit.excerpt?.pre??'')+String(hit.excerpt?.match??'')+String(hit.excerpt?.post??'');button.onclick=()=>view.goTo(hit.cfi);results.append(button);if(++count>=200)return;}}};
 window.chrome.webview.postMessage('ready');
}catch(error){window.chrome.webview.postMessage('error: '+String(error));}
