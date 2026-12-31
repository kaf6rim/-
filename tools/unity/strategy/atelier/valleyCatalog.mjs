import fs from 'node:fs'
import path from 'node:path'
import {createHash} from 'node:crypto'
import {fileURLToPath} from 'node:url'
const root=fileURLToPath(new URL('../../../../',import.meta.url))
const src='UnityStrategy/ArtSource/Valley/', art='UnityStrategy/Assets/Fogvale/Art/Valley/', lib='UnityStrategy/Assets/Fogvale/Resources/Valley/'
const read=p=>fs.readFileSync(path.join(root,p))
const guid=p=>read(p+'.meta').toString().match(/^guid: ([0-9a-f]{32})/m)[1]
const sha=p=>createHash('sha256').update(read(p)).digest('hex')
const atlas=read(art+'Enamel.png')
if(!read(art+'Valley.mat').includes(guid(art+'Enamel.png')))throw Error('Valley atlas reference')
const ids=['arcade','battery','barn','breach','cottage','fountain','mill','pump','tenement','tower','yard']
for(const kind of ['pine','spruce','oak','willow','birch'])for(let i=0;i<3;i++)for(let suffix of ['','L'])ids.push(kind+i+suffix)
const records=['id,parts,triangles,width,height,depth,sourceSHA256,meshSHA256,prefabSHA256']
for(let [folder,extension] of [[src,'.bbmodel'],[art,'.fvmesh'],[lib,'.prefab']]){
 if(fs.readdirSync(path.join(root,folder)).filter(p=>p.endsWith(extension)).length!==ids.length)throw Error('Stale inventory '+folder)
}
for(let key of ids.sort()){
 let id='valley_'+key,source=src+id+'.bbmodel',mesh=art+id+'.fvmesh',prefab=lib+id+'.prefab'
 let native=JSON.parse(read(source)),fv=read(mesh),rig=read(prefab).toString()
 if(native.groups.length!==1||native.groups[0].name!=='body'||!native.elements.length||
    !Buffer.from(native.textures[0].source.split(',')[1],'base64').equals(atlas)||
    !rig.includes(guid(mesh))||!rig.includes(guid(art+'Valley.mat'))||rig.includes('Collider:')||
    fv.toString('ascii',0,4)!=='FV02'||fv[4]!==1||fv.toString('ascii',6,10)!=='body')throw Error('Invalid binding '+key)
 let n=fv.readUInt32LE(22),low=[Infinity,Infinity,Infinity],high=low.map(x=>-x)
 if(n<3||n%3||fv.length!==26+32*n)throw Error('Invalid bytes '+key)
 for(let i=0;i<n;i++)for(let j=0;j<8;j++){
   let value=fv.readFloatLE(26+i*32+j*4)
   if(!Number.isFinite(value))throw Error(key+' NaN')
   if(j<3){low[j]=Math.min(low[j],value);high[j]=Math.max(high[j],value)}
 }
 records.push([id,native.elements.length,n/3,...high.map((x,i)=>(x-low[i]).toFixed(2)),sha(source),sha(mesh),sha(prefab)].join(','))
}
const csv=records.join('\n')+'\n',file='docs/art/valley.csv'
if(process.argv.includes('--check')){
 if(read(file).toString().replaceAll('\r','')!==csv)throw Error('Stale '+file)
}else fs.writeFileSync(path.join(root,file),csv)
console.log(ids.length+' editable sources, FV02 meshes and linked prefabs verified')
