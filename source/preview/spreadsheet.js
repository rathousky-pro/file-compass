/* File Compass read-only spreadsheet renderer. All cell content is inserted as text. */
(function(global){
 'use strict';
 const MAX_ROWS=2000,MAX_COLS=100,MAX_MERGES=10000;
 const defaults=['FFFFFF','000000','E7E6E6','44546A','4472C4','ED7D31','A5A5A5','FFC000','5B9BD5','70AD47','0563C1','954F72'];
 const indexed=['000000','FFFFFF','FF0000','00FF00','0000FF','FFFF00','FF00FF','00FFFF','000000','FFFFFF','FF0000','00FF00','0000FF','FFFF00','FF00FF','00FFFF','800000','008000','000080','808000','800080','008080','C0C0C0','808080'];
 function color(value,theme=defaults){
  if(!value)return null;let rgb=typeof value==='string'?value:value.argb||value.rgb||(value.theme!=null?theme[value.theme]:indexed[value.indexed]);
  if(Array.isArray(rgb))rgb=rgb.map(x=>Math.max(0,Math.min(255,x)).toString(16).padStart(2,'0')).join('');
  if(typeof rgb!=='string')return null;rgb=rgb.replace(/^#/,'').slice(-6);if(!/^[a-f0-9]{6}$/i.test(rgb))return null;
  const tint=Number(value.tint)||0;if(tint){rgb=rgb.match(/../g).map(s=>{const n=parseInt(s,16);return Math.round(tint<0?n*(1+tint):n+(255-n)*tint).toString(16).padStart(2,'0');}).join('');}return '#'+rgb;
 }
 function themeOf(excel){try{const xml=new DOMParser().parseFromString(excel._themes.theme1,'application/xml');const scheme=xml.getElementsByTagNameNS('*','clrScheme')[0];const colors=Array.from(scheme.children).map(e=>{const c=e.firstElementChild;return c.getAttribute('val')||c.getAttribute('lastClr');});return [colors[1],colors[0],colors[3],colors[2],...colors.slice(4)];}catch{return defaults;}}
 function borderStyle(value,theme){if(!value||!value.style)return null;const style=String(value.style);return `${/medium/i.test(style)?2:/thick/i.test(style)?3:1}px ${/double/i.test(style)?'double':/dash/i.test(style)?'dashed':/dot|hair/i.test(style)?'dotted':'solid'} ${color(value.color,theme)||'#000000'}`;}
 function applyStyle(td,s,theme){
  if(!s)return;const font=s.font||{},align=s.alignment||{},fill=s.fill||{},border=s.border||{};
  if(font.name)td.style.fontFamily=String(font.name).slice(0,150);if(font.size)td.style.fontSize=Math.max(1,Math.min(200,font.size))+'pt';
  if(font.bold)td.style.fontWeight='700';if(font.italic)td.style.fontStyle='italic';if(font.underline||font.strike)td.style.textDecoration=[font.underline?'underline':'',font.strike?'line-through':''].join(' ');
  const fg=color(font.color,theme);if(fg)td.style.color=fg;
  const bg=color(fill.fgColor||s.fgColor,theme);if(bg&&(fill.pattern==='solid'||fill.type==='solid'||s.patternType==='solid'))td.style.backgroundColor=bg;
  if(['left','center','right','justify','distributed'].includes(align.horizontal))td.style.textAlign=align.horizontal==='distributed'?'justify':align.horizontal;
  td.style.verticalAlign=({top:'top',middle:'middle',center:'middle',bottom:'bottom'})[align.vertical]||'bottom';
  if(align.wrapText)td.style.whiteSpace='pre-wrap';if(align.shrinkToFit)td.style.fontSize='10px';if(align.indent)td.style.paddingLeft=Math.min(100,align.indent*10)+'px';
  if(align.textRotation===90||align.textRotation===-90)td.style.writingMode='vertical-rl';
  for(const side of ['top','right','bottom','left']){const rule=borderStyle(border[side],theme);if(rule)td.style['border'+side[0].toUpperCase()+side.slice(1)]=rule;}
 }
 function richText(td,runs,theme){for(const run of runs){const span=document.createElement('span');span.textContent=String(run.text??'');applyStyle(span,{font:run.font},theme);td.append(span);}}
 function mergeMap(merges,range){const anchors=new Map(),covered=new Set();for(const m of merges.slice(0,MAX_MERGES)){
  const r0=Math.max(m.s.r,range.s.r),c0=Math.max(m.s.c,range.s.c),r1=Math.min(m.e.r,range.e.r),c1=Math.min(m.e.c,range.e.c);
  if(r0>r1||c0>c1)continue;anchors.set(r0+':'+c0,{rows:r1-r0+1,cols:c1-c0+1,source:global.XLSX.utils.encode_cell(m.s)});
  for(let r=r0;r<=r1;r++)for(let c=c0;c<=c1;c++)if(r!==r0||c!==c0)covered.add(r+':'+c);
 }return {anchors,covered};}
 function textOf(cell,date1904){if(!cell)return '';try{if(cell.z&&typeof cell.v==='number')return global.XLSX.SSF.format(cell.z,cell.v,{date1904:!!date1904});}catch{}if(cell.w!=null)return String(cell.w);return cell.v==null?'':String(cell.v);}
 // BIFF8 font/XF records enrich SheetJS' broad XLS parser with preview styles.
 function legacyStyles(bytes){
  const sheets=new Map(),fonts=[],xfs=[],palette=indexed.slice();let file;
  try{const cfb=global.XLSX.CFB.read(new Uint8Array(bytes),{type:'array'});file=(global.XLSX.CFB.find(cfb,'Workbook')||global.XLSX.CFB.find(cfb,'Book'))?.content;}catch{return sheets;}
  if(!file)return sheets;file=new Uint8Array(file);const v=new DataView(file.buffer,file.byteOffset,file.byteLength),bounds=[];
  const u16=p=>v.getUint16(p,true),u32=p=>v.getUint32(p,true);let sheet=null;
  for(let p=0;p+4<=file.length;){const id=u16(p),len=u16(p+2),s=p+4,end=s+len;if(end>file.length)break;
   if(id===0x85&&len>=8){const n=file[s+6],wide=file[s+7]&1;if(8+n*(wide?2:1)<=len){const name=new TextDecoder(wide?'utf-16le':'windows-1252').decode(file.subarray(s+8,s+8+n*(wide?2:1)));bounds.push({offset:u32(s),name});}}
   if(id===0x31&&len>=16){const count=file[s+14],wide=file[s+15]&1;const name=16+count*(wide?2:1)<=len?new TextDecoder(wide?'utf-16le':'windows-1252').decode(file.subarray(s+16,s+16+count*(wide?2:1))):'Calibri';fonts.push({name,size:u16(s)/20,bold:u16(s+6)>=700,italic:!!(u16(s+2)&2),strike:!!(u16(s+2)&8),underline:!!file[s+10],color:{indexed:u16(s+4)}});}
   if(id===0xE0&&len>=20)xfs.push({font:u16(s),align:file[s+6],rotation:file[s+7],indent:file[s+8]&15,borders:u32(s+10),fill:u32(s+14),colors:u16(s+18)});
   if(id===0x92&&len>=2){const n=Math.min(u16(s),56);for(let i=0;i<n&&s+2+i*4+3<=end;i++)palette[8+i]=Array.from(file.subarray(s+2+i*4,s+5+i*4)).map(x=>x.toString(16).padStart(2,'0')).join('');}
   const bound=bounds.find(b=>b.offset===p);if(bound){sheet={cells:new Map()};sheets.set(bound.name,sheet);}
   if(sheet&&[0x203,0x27E,0xFD,0x204,0x205,0x6,0x201].includes(id)&&len>=6)sheet.cells.set(u16(s)+':'+u16(s+2),u16(s+4));
   if(sheet&&id===0xBD&&len>=12){const r=u16(s),c=u16(s+2);for(let q=s+4,col=c;q+6<=end-2;q+=6,col++)sheet.cells.set(r+':'+col,u16(q));}
   p=end;
  }
  const css=xfs.map(x=>{let index=x.font;if(index>=4)index--;const a=x.align;const line=['','thin','medium','dashed','dotted','thick','double','hair','mediumDashed','dashDot','mediumDashDot','dashDotDot','mediumDashDotDot','slantDashDot'];const b=x.borders,f=x.fill,side=(style,index)=>({style:line[style],color:{rgb:palette[index]||'000000'}});return {font:{...fonts[index],color:{rgb:palette[fonts[index]?.color?.indexed]||'000000'}},alignment:{horizontal:['general','left','center','right','fill','justify','center','distributed'][a&7],vertical:['top','middle','bottom','justify','distributed'][(a>>4)&7],wrapText:!!(a&8),indent:x.indent,textRotation:x.rotation},border:{left:side(b&15,(b>>>16)&127),right:side((b>>>4)&15,(b>>>23)&127),top:side((b>>>8)&15,f&127),bottom:side((b>>>12)&15,(f>>>7)&127)},fill:{type:'pattern',pattern:(f>>>26)===1?'solid':null,fgColor:{rgb:palette[x.colors&127]||'FFFFFF'}}};});
  for(const sheet of sheets.values())sheet.style=(r,c)=>css[sheet.cells.get(r+':'+c)];return sheets;
 }
 async function odsStyles(bytes){
  const result=new Map();try{
   const zip=await global.JSZip.loadAsync(bytes),parse=async name=>zip.file(name)?new DOMParser().parseFromString(await zip.file(name).async('string'),'application/xml'):null;
   const docs=[await parse('styles.xml'),await parse('content.xml')].filter(Boolean),styles=new Map();
   const faces=new Map();for(const doc of docs)for(const face of doc.getElementsByTagNameNS('*','font-face'))faces.set(face.getAttribute('style:name'),face.getAttribute('svg:font-family'));
   const attr=(e,name)=>e?.getAttribute(name),num=x=>parseFloat(x)||0,px=x=>/cm$/.test(x)?num(x)*37.795:/mm$/.test(x)?num(x)*3.7795:/in$/.test(x)?num(x)*96:/pt$/.test(x)?num(x)*96/72:num(x);
   for(const doc of docs)for(const e of [...doc.getElementsByTagNameNS('*','default-style'),...doc.getElementsByTagNameNS('*','style')]){const name=attr(e,'style:name')||(attr(e,'style:family')==='table-cell'?'Default':null);if(!name)continue;const s={parent:attr(e,'style:parent-style-name')||(name!=='Default'&&attr(e,'style:family')==='table-cell'?'Default':null)};for(const p of e.children){if(p.localName==='text-properties'){s.font={};const family=attr(p,'fo:font-family')||attr(p,'style:font-name');if(family)s.font.name=faces.get(family)||family;if(attr(p,'fo:font-size'))s.font.size=num(attr(p,'fo:font-size'));if(attr(p,'fo:font-weight'))s.font.bold=attr(p,'fo:font-weight')==='bold';if(attr(p,'fo:font-style'))s.font.italic=attr(p,'fo:font-style')==='italic';if(attr(p,'style:text-underline-style'))s.font.underline=attr(p,'style:text-underline-style')!=='none';if(attr(p,'fo:color'))s.font.color=attr(p,'fo:color');}if(p.localName==='table-cell-properties'){if(attr(p,'fo:background-color'))s.fill={type:'solid',fgColor:attr(p,'fo:background-color')};s.alignment={};if(attr(p,'fo:wrap-option'))s.alignment.wrapText=attr(p,'fo:wrap-option')==='wrap';if(attr(p,'style:vertical-align'))s.alignment.vertical=attr(p,'style:vertical-align');if(attr(p,'fo:border'))s.cssBorder=attr(p,'fo:border');for(const side of ['top','right','bottom','left'])if(attr(p,'fo:border-'+side))s['cssBorder'+side]=attr(p,'fo:border-'+side);}if(p.localName==='paragraph-properties'&&attr(p,'fo:text-align'))s.alignment={...s.alignment,horizontal:attr(p,'fo:text-align')};if(p.localName==='table-column-properties')s.width=px(attr(p,'style:column-width'));if(p.localName==='table-row-properties')s.height=px(attr(p,'style:row-height'));}styles.set(name,s);}
   const resolve=(name,seen=new Set())=>{if(!name||seen.has(name))return {};seen.add(name);const s=styles.get(name)||{},parent=resolve(s.parent,seen);return {...parent,...s,font:{...parent.font,...s.font},alignment:{...parent.alignment,...s.alignment}};};
   const doc=docs[docs.length-1];for(const table of doc.getElementsByTagNameNS('*','table')){const name=attr(table,'table:name'),sheet={rows:[],cols:[],cells:new Map()};let col=0,row=0;
    for(const c of table.getElementsByTagNameNS('*','table-column')){const s=resolve(attr(c,'table:style-name')),repeat=Math.min(MAX_COLS-col,Number(attr(c,'table:number-columns-repeated'))||1);for(let k=0;k<repeat;k++)sheet.cols[col++]={width:s.width,hidden:attr(c,'table:visibility')==='collapse',defaultStyle:attr(c,'table:default-cell-style-name')};}
    for(const r of table.getElementsByTagNameNS('*','table-row')){if(row>=MAX_ROWS)break;const rs=resolve(attr(r,'table:style-name')),repeat=Math.min(MAX_ROWS-row,Number(attr(r,'table:number-rows-repeated'))||1);for(let rr=0;rr<repeat;rr++){sheet.rows[row]={height:rs.height,hidden:attr(r,'table:visibility')==='collapse'};let c=0;for(const cell of r.children){if(!['table-cell','covered-table-cell'].includes(cell.localName))continue;const n=Math.min(MAX_COLS-c,Number(attr(cell,'table:number-columns-repeated'))||1);for(let i=0;i<n;i++,c++){const sn=attr(cell,'table:style-name')||sheet.cols[c]?.defaultStyle;if(sn)sheet.cells.set(row+':'+c,resolve(sn));}}row++;}}result.set(name,sheet);
   }
  }catch(error){console.warn('ODS styles unavailable',error);}return result;
 }
 async function open(bytes,extension){
  const data=global.XLSX.read(bytes,{type:'array',cellHTML:false,cellFormula:false,cellStyles:true,cellNF:true,sheetRows:MAX_ROWS+1});
  let excel=null,extra=new Map();if(['xlsx','xlsm'].includes(extension)){excel=new global.ExcelJS.Workbook();try{await excel.xlsx.load(bytes,{ignoreNodes:['dataValidations','extLst']});}catch(error){console.warn('ExcelJS fallback',error);excel=null;}}
  else if(extension==='xls'){try{extra=legacyStyles(bytes);}catch(error){console.warn('XLS styles unavailable',error);}}else if(extension==='ods')extra=await odsStyles(bytes);
  return {data,excel,extra,theme:excel?themeOf(excel):defaults};
 }
 function render(book,name){
  const sheet=book.data.Sheets[name],extra=book.extra.get(name),excel=book.excel?.getWorksheet(name);let range=global.XLSX.utils.decode_range(sheet['!ref']||'A1');
  if(![range.s.r,range.s.c,range.e.r,range.e.c].every(Number.isSafeInteger)||range.s.r<0||range.s.c<0)throw Error('Invalid worksheet range');
  const original=global.XLSX.utils.decode_range(sheet['!fullref']||sheet['!ref']||'A1');let limited=original.e.r-range.s.r>=MAX_ROWS||range.e.c-range.s.c>=MAX_COLS;
  range.e.r=Math.min(range.e.r,range.s.r+MAX_ROWS-1);range.e.c=Math.min(range.e.c,range.s.c+MAX_COLS-1);
  const merges=(sheet['!merges']||[]).filter(m=>[m.s.r,m.s.c,m.e.r,m.e.c].every(Number.isSafeInteger)&&m.s.r<=m.e.r&&m.s.c<=m.e.c);if(merges.length>MAX_MERGES)limited=true;
  const {anchors,covered}=mergeMap(merges,range),table=document.createElement('table');table.className='spreadsheet';if(excel?.views?.[0]?.rightToLeft)table.dir='rtl';const columns=document.createElement('colgroup');table.append(columns);
  for(let c=range.s.c;c<=range.e.c;c++){const e=excel?.getColumn(c+1),s=sheet['!cols']?.[c],o=extra?.cols?.[c],col=document.createElement('col');const width=e?.width?e.width*7+5:o?.width||s?.wpx||(s?.wch? s.wch*7+5:80);col.style.width=Math.max(0,Math.min(2000,width))+'px';if(e?.hidden||s?.hidden||o?.hidden)col.style.display='none';columns.append(col);}
  const body=document.createElement('tbody');table.append(body);const widths=Array.from(columns.children).map(c=>c.style.display==='none'?0:parseFloat(c.style.width)),heights=[];
  for(let r=range.s.r;r<=range.e.r;r++){const row=document.createElement('tr'),er=excel?.getRow(r+1),sr=sheet['!rows']?.[r],or=extra?.rows?.[r];if(er?.hidden||sr?.hidden||or?.hidden)row.style.display='none';const height=er?.height?er.height*96/72:or?.height||sr?.hpx||(sr?.hpt?sr.hpt*96/72:0);if(height)row.style.height=Math.min(2000,height)+'px';body.append(row);
   heights.push(row.style.display==='none'?0:height||20);
   for(let c=range.s.c;c<=range.e.c;c++){const key=r+':'+c;if(covered.has(key))continue;const m=anchors.get(key),address=m?.source||global.XLSX.utils.encode_cell({r,c}),cell=sheet[address],ec=excel?.getCell(address),td=document.createElement('td');td.dataset.address=address;if(m){td.rowSpan=m.rows;td.colSpan=m.cols;}if(excel?.getColumn(c+1)?.hidden||sheet['!cols']?.[c]?.hidden||extra?.cols?.[c]?.hidden)td.style.display='none';
    const style=ec?.style||extra?.style?.(r,c)||extra?.cells?.get(key)||cell?.s;applyStyle(td,style,book.theme);
    const safeBorder=x=>typeof x==='string'&&/^[\d.]+(?:pt|px|cm|mm)\s+(?:solid|dashed|dotted|double)\s+#[0-9a-f]{6}$/i.test(x);if(safeBorder(style?.cssBorder))td.style.border=style.cssBorder;for(const side of ['top','right','bottom','left'])if(safeBorder(style?.['cssBorder'+side]))td.style['border'+side[0].toUpperCase()+side.slice(1)]=style['cssBorder'+side];
    if(ec?.value?.richText)richText(td,ec.value.richText,book.theme);else td.textContent=textOf(cell,book.data.Workbook?.WBProps?.date1904);
    if((!style?.alignment?.horizontal||style.alignment.horizontal==='general')&&cell?.t==='n')td.style.textAlign='right';
    row.append(td);
   }
  }
  const surface=document.createElement('div');surface.className='sheet-surface';surface.style.cssText='position:relative;display:inline-block';surface.append(table);
  if(excel)for(const drawing of excel.getImages().slice(0,100)){
   const media=book.excel.getImage(drawing.imageId),anchor=drawing.range;if(!media||!anchor?.tl||!['png','jpeg','jpg','gif'].includes(String(media.extension).toLowerCase()))continue;
   const point=a=>{const col=a.col??a.nativeCol,row=a.row??a.nativeRow;return {x:widths.slice(0,Math.max(0,Math.floor(col)-range.s.c)).reduce((a,b)=>a+b,0)+(col%1)*(widths[Math.floor(col)-range.s.c]||80),y:heights.slice(0,Math.max(0,Math.floor(row)-range.s.r)).reduce((a,b)=>a+b,0)+(row%1)*(heights[Math.floor(row)-range.s.r]||20)};};
   const tl=point(anchor.tl),br=anchor.br?point(anchor.br):{x:tl.x+(anchor.ext?.width||100),y:tl.y+(anchor.ext?.height||100)};if(anchor.tl.row>range.e.r||anchor.tl.col>range.e.c)continue;
   let base64=media.base64;if(!base64&&media.buffer&&media.buffer.length<=8*1024*1024){let text='';for(let i=0;i<media.buffer.length;i+=8192)text+=String.fromCharCode(...media.buffer.slice(i,i+8192));base64=btoa(text);}if(!base64)continue;
   const image=document.createElement('img');image.alt='';image.src=base64.startsWith('data:')?base64:`data:image/${media.extension};base64,${base64}`;image.style.cssText=`position:absolute;left:${tl.x}px;top:${tl.y}px;width:${Math.max(1,br.x-tl.x)}px;height:${Math.max(1,br.y-tl.y)}px;object-fit:contain;pointer-events:none`;surface.append(image);
  }
  return {table:surface,limited,excel:!!excel};
 }
 global.CompassSheets={open,render,color};
})(typeof window==='undefined'?globalThis:window);
