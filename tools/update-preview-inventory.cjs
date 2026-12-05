/* Regenerate dependency notices/inventory after reviewing pinned preview inputs.
   node --use-system-ca tools/update-preview-inventory.cjs
   Requires the ExcelJS 4.4.0 npm distribution under work/preview-render-tests. */
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),zlib=require('node:zlib');
const root=path.resolve(__dirname,'..'),preview=path.join(root,'source/preview'),cache=path.join(root,'work/preview-license-cache');fs.mkdirSync(cache,{recursive:true});
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
async function get(url){const response=await fetch(url);if(!response.ok)throw Error(response.status+' '+url);return Buffer.from(await response.arrayBuffer());}
function licenseFromTar(bytes){const tar=zlib.gunzipSync(bytes),texts=[],readmes=[];for(let p=0;p+512<=tar.length;){const h=tar.subarray(p,p+512),name=h.subarray(0,100).toString().replace(/\0.*/,''),size=parseInt(h.subarray(124,136).toString().replace(/\0.*/,''),8)||0;if(!name)break;if(/^package\/(?:licen[sc]e|copying|notice)(?:[.\-_][^/]*)?$/i.test(name))texts.push(tar.subarray(p+512,p+512+size).toString());if(/^package\/readme(?:\.[^/]*)?$/i.test(name))readmes.push(tar.subarray(p+512,p+512+size).toString());p+=512+Math.ceil(size/512)*512;}return texts.length?texts:readmes.filter(t=>/license|copyright/i.test(t));}
(async()=>{
 const dist=path.join(root,'work/preview-render-tests/node_modules/exceljs/dist'),map=JSON.parse(fs.readFileSync(path.join(dist,'exceljs.min.js.map')));
 if(!fs.readFileSync(path.join(dist,'exceljs.min.js')).equals(fs.readFileSync(path.join(preview,'exceljs.min.js'))))throw Error('ExcelJS source map does not match pinned distribution');
 const names=[...new Set(map.sources.filter(s=>s.startsWith('node_modules/')).map(s=>s.split('/').slice(1,s.split('/')[1].startsWith('@')?3:2).join('/')))];
 const metadata=JSON.parse((await get('https://registry.npmjs.org/exceljs')).toString()),cutoff=Date.parse(metadata.time['4.4.0']),notices=new Map();
 // The original bundled sources remain authoritative for copyright notices.
 // Supplemental package license texts are taken from the last release available
 // when ExcelJS 4.4.0 was published; versions are provenance, not a reconstruction
 // of the unpublished upstream browser build lockfile.
 for(let i=0;i<names.length;i+=5)await Promise.all(names.slice(i,i+5).map(async name=>{
  const record=path.join(cache,name.replace(/[^\w.-]/g,'_')+'.json');let result;if(fs.existsSync(record))result=JSON.parse(fs.readFileSync(record));else{
   const meta=JSON.parse((await get('https://registry.npmjs.org/'+encodeURIComponent(name))).toString());const versions=Object.entries(meta.time).filter(([v,t])=>meta.versions[v]&&Date.parse(t)<=cutoff).sort((a,b)=>Date.parse(b[1])-Date.parse(a[1]));if(!versions.length)throw Error('No license reference for '+name);const version=versions[0][0],pkg=meta.versions[version],tar=await get(pkg.dist.tarball),texts=licenseFromTar(tar);if(!texts.length&&name==='saxes')texts.push((await get('https://raw.githubusercontent.com/lddubeau/saxes/v6.0.0/LICENSE')).toString());if(!texts.length)throw Error('Missing license text for '+name);result={name,version,license:pkg.license,source:pkg.dist.tarball,texts};fs.writeFileSync(record,JSON.stringify(result,null,2));
  }notices.set(name,result);
 }));
 let notice='ExcelJS 4.4.0 browser bundle - third-party notices\n\nOriginal bundle: https://www.npmjs.com/package/exceljs/v/4.4.0\nSHA-256: '+sha(fs.readFileSync(path.join(preview,'exceljs.min.js')))+'\n\nThe sections below retain copyright/license headers from the original bundled\nsource map, followed by supplemental original package license texts. Reference\npackage versions are notice provenance, not an assertion of exact bundled versions.\n';
 for(const name of names.sort()){const info=notices.get(name);notice+='\n\n========== '+name+' ==========\nLicense reference: '+info.source+'\n';const headers=new Set();for(let i=0;i<map.sources.length;i++){if(!map.sources[i].startsWith('node_modules/'+name+'/'))continue;const source=map.sourcesContent[i]||'';for(const comment of source.match(/\/\*[\s\S]*?\*\//g)||[])if(/copyright|@license|permission is hereby|redistribution and use/i.test(comment))headers.add(comment);}notice+=[...headers].join('\n')+'\n'+info.texts.join('\n');}
 fs.writeFileSync(path.join(preview,'ExcelJS-THIRD-PARTY-NOTICES.txt'),notice);
 const inventoryPath=path.join(root,'source/dependencies.json'),inventory=JSON.parse(fs.readFileSync(inventoryPath,'utf8').replace(/^\uFEFF/,''));
 const newInputs=[['preview/exceljs.min.js','exceljs','MIT and bundled dependency terms',['preview/ExcelJS-LICENSE.txt','preview/ExcelJS-THIRD-PARTY-NOTICES.txt']],['preview/legacy-doc/b2xtranslator.dll','legacy-doc','BSD-3-Clause',['preview/B2XTranslator-LICENSE.txt']],['preview/legacy-doc/b2xtranslator.doc.dll','legacy-doc','BSD-3-Clause',['preview/B2XTranslator-LICENSE.txt']]];
 for(const [file,component,license,originalNotices] of newInputs){const item={file,sha256:sha(fs.readFileSync(path.join(root,'source',file))),component,license,notices:originalNotices};const old=inventory.binaries.findIndex(x=>x.file===file);if(old<0)inventory.binaries.push(item);else inventory.binaries[old]=item;}
 const manifest=[];function scan(folder){for(const item of fs.readdirSync(folder,{withFileTypes:true})){const file=path.join(folder,item.name);if(item.isDirectory())scan(file);else if(file!==path.join(preview,'manifest.json')){const bytes=fs.readFileSync(file);manifest.push({File:path.relative(preview,file).replace(/\\/g,'/'),Bytes:bytes.length,SHA256:sha(bytes)});}}}scan(preview);fs.writeFileSync(path.join(preview,'manifest.json'),JSON.stringify(manifest,null,2)+'\n');
 const paths=['preview/manifest.json','preview/docx-preview-LICENSE.txt','preview/ExcelJS-LICENSE.txt','preview/ExcelJS-THIRD-PARTY-NOTICES.txt','preview/B2XTranslator-LICENSE.txt','preview/ebooks/LICENSE','preview/ebooks/NOTICE.txt','preview/ebooks/vendor/fflate-LICENSE.txt','preview/ebooks/vendor/zip-LICENSE.txt'];
 for(const file of paths){const item={file,sha256:sha(fs.readFileSync(path.join(root,'source',file)))};const old=inventory.originalNotices.findIndex(x=>x.file===file);if(old<0)inventory.originalNotices.push(item);else inventory.originalNotices[old]=item;}
 fs.writeFileSync(inventoryPath,JSON.stringify(inventory,null,2)+'\n');console.log('Preview inventory updated; '+names.length+' bundled dependency notices; '+Buffer.byteLength(notice)+' notice bytes.');
})().catch(error=>{console.error(error.message);process.exitCode=1;});
