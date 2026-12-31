import fs from 'node:fs'
import path from 'node:path'
import {setTimeout as sleep} from 'node:timers/promises'
import {pathToFileURL} from 'node:url'
const [dir,set,exe,mode]=process.argv.slice(2)
const rebuild=mode==='rebuild'
const target=pathToFileURL(path.join(path.dirname(exe),'resources','app.asar','index.html')).href.toLowerCase()
let page
for(let i=0;i<90&&!page;i++){
 await sleep(450)
 try{
   let port=parseInt(fs.readFileSync(dir+'/profile/DevToolsActivePort','utf8'))
   let targets=await (await fetch('http://127.0.0.1:'+port+'/json/list')).json()
   page=targets.find(t=>t.type==='page'&&t.url.split(/[?#]/)[0].toLowerCase()===target)
 }catch{}
}
if(!page)throw Error('Dedicated Blockbench window missing')
const endpoint=new URL(page.webSocketDebuggerUrl)
if(endpoint.hostname!=='127.0.0.1'||endpoint.protocol!=='ws:')throw Error('Expected local Blockbench window')
let sock=new WebSocket(endpoint)
await new Promise((r,j)=>{sock.onopen=r;sock.onerror=j})
let n=0
async function run(expression){
 let id=++n
 let reply=await new Promise((r,j)=>{
  sock.onclose=()=>j(Error("Lost connection to Blockbench"))
  sock.onmessage=ev=>{let a=JSON.parse(ev.data);if(id===a.id)a.error?j(Error(a.error.message)):r(a.result)}
  sock.send(JSON.stringify({id,method:'Runtime.evaluate',params:{expression,awaitPromise:true,returnByValue:true}}))
 })
 if(reply.exceptionDetails)throw Error(reply.exceptionDetails.exception?.description||reply.exceptionDetails.text)
 return reply.result.value
}
try{
 for(let i=0;i<120;i++){if(await run("typeof Blockbench!='undefined' && Blockbench.setup_successful && typeof Codecs.project=='object'"))break;await sleep(250)}
 console.log(await run("[Blockbench.version,typeof BBPlugin,typeof Mesh,typeof Codecs.project,typeof THREE,typeof Preview,typeof require,typeof newProject,typeof Texture,typeof Canvas,typeof Format]"))
 let input=path.resolve('tools/unity/strategy/atelier')
 const valley=set==='valley'||set.startsWith('valley_')
 const folder=valley?'Valley':'Workshop'
 const scripts=valley?['studio','valley','valleyTown','export']:['studio','air','vehicle','crew','post','ruins','export']
 let code=scripts.map(k=>fs.readFileSync(input+'/'+k+'.js','utf8')).join('\n')
 await run('(()=>{'+code+'\n})()')
 const catalog=await run('fogvale.keys')
 const keys=set==='all'||set==='valley'?catalog:[...new Set(set.split(','))]
 if(!keys.length||keys.some(k=>!catalog.includes(k)))throw Error('Unknown model set '+set)
 for(let key of keys){
   if(!/^[a-z0-9_.]+$/i.test(key))throw Error(key)
   let base='UnityStrategy/ArtSource/'+(valley?'Valley/':'')
   fs.mkdirSync(base,{recursive:true})
   let file=base+key+'.bbmodel'
   if(rebuild&&fs.existsSync(file))fs.copyFileSync(file,dir+'/'+key+'.before.bbmodel')
   let src=rebuild?await run('fogvale.build("'+key+'")'):fs.readFileSync(file,'utf8')
   let {chunks,sheet,atlas,size}=await run('fogvale.review("'+key+'",'+JSON.stringify(src)+')')
   const png=url=>Buffer.from(url.split(',')[1],'base64')
   let out='UnityStrategy/Assets/Fogvale/Art/'+folder+'/'
   fs.mkdirSync(out,{recursive:true})
   fs.writeFileSync(dir+'/'+key+'.png',png(sheet))
   if(!fs.existsSync(out+'Enamel.png'))fs.writeFileSync(out+'Enamel.png',png(atlas))
   else if(!fs.readFileSync(out+'Enamel.png').equals(png(atlas)))throw Error("Atlas differs from the shared Enamel.png")
   if(chunks.length>255||chunks.some(c=>!/^[a-zA-Z0-9_]{1,255}$/.test(c.name)||!c.geometry.length||c.geometry.length%24||!c.pivot.every(Number.isFinite))
     ||new Set(chunks.map(c=>c.name)).size!==chunks.length||!chunks.some(c=>c.name==='body'))throw Error('Invalid groups '+key)
   let buffers=[Buffer.from('FV02'),Buffer.from([chunks.length])]
   let tris=0
   for(let {name,pivot,geometry} of chunks){
     const count=geometry.length/8
     let head=Buffer.alloc(4);head.writeUInt32LE(count)
     buffers.push(Buffer.from([name.length]),Buffer.from(name),Buffer.from(Float32Array.from(pivot).buffer),head,Buffer.from(Float32Array.from(geometry).buffer))
     tris+=count/3
   }
   if(rebuild)fs.writeFileSync(file,src)
   let binary=Buffer.concat(buffers),dest=out+key+'.fvmesh'
   if(!fs.existsSync(dest)||!fs.readFileSync(dest).equals(binary))fs.writeFileSync(dest,binary)
   console.log(key,chunks.length,tris,size.map(x=>x.toFixed(2)).join('×'))
 }
}finally{
 await run("if(typeof Project!='undefined' && Project)Project.saved=true;setTimeout(()=>window.close(),250);true").catch(()=>{})
 sock.close()
}
