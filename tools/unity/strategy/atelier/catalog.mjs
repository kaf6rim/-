// Regenerate the asset list from the saved native sources and their Unity geometry.
import fs from 'node:fs'
import {createHash} from 'node:crypto'
import {fileURLToPath} from 'node:url'
import path from 'node:path'
export const root=fileURLToPath(new URL('../../../../',import.meta.url))
const src=path.join(root,'UnityStrategy/ArtSource')
const assets=path.join(root,'UnityStrategy/Assets/Fogvale')
const hash=data=>createHash('sha256').update(data).digest('hex')
const sets={
 航空:{fighter:'战斗机',airlift:'运输机',spotter:'侦察机',bomber:'轰炸机'},
 车辆:{tank:'坦克',car:'侦察车',apc:'装甲车',carrier:'运兵车',dozer:'工程车',aa:'自行防空车',aegis:'机动防空护盾车',escort:'机动伴随防护车'},
 步兵:{worker:'工程兵',rifle:'普通步兵',scout:'侦察兵',special:'特战小队',lancer:'反装甲小组'},
 建筑:{Command:'指挥基地',Quarters:'兵营',Arsenal:'兵工厂',Extractor:'资源采集器',Depot:'资源仓库',MachineGun:'阵地机枪',Battery:'阵地炮',Flak:'高射炮',Shield:'防空保护罩',Watch:'观察哨'},
 街区:{city_forge:'旧工坊',city_hall:'砖砌公寓',city_library:'钟楼图书馆',city_hq:'街角商铺'},
 残骸:{ruin_house0:'塌顶民居',ruin_house1:'炉台遗迹',ruin_wall0:'断墙与拉杆',ruin_wall1:'歪斜栏杆',ruin_truck0:'烧毁轿车',ruin_truck1:'废弃皮卡',ruin_tank:'受损坦克',ruin_rubble0:'砖石堆',ruin_rubble1:'杂草瓦砾'},
 街沿:{street_cellar:'旧地基',street_lamp:'倒伏路灯',street_curb:'破损路缘',street_cover:'雨水井盖',street_scatter:'碎木砖块'}
}
function labels(){
 const list=[]
 for(const [category,group] of Object.entries(sets))for(const [base,title] of Object.entries(group)){
   const suffixes=category==='建筑'?[1,2,3]:category==='街区'?[0,1]:['']
   for(let index of suffixes){
     const name=base==='Battery'?(index===1?'反坦克炮阵地':'对地阵地炮'):title
     let label=name+(category==='建筑'?' · '+['','Ⅰ','Ⅱ','Ⅲ'][index]:category==='街区'?(index?' · 重损':' · 局部坍塌'):'')
     list.push({category,id:base+index,label})
   }
 }
 return list
}
export function inventory(){
 const list=labels()
 const atlas=fs.readFileSync(path.join(assets,'Art/Workshop/Enamel.png'))
 for(let [folder,suffix] of [[src,'.bbmodel'],[path.join(assets,'Art/Workshop'),'.fvmesh'],[path.join(assets,'Resources/Workshop'),'.prefab']]){
    const files=fs.readdirSync(folder).filter(n=>n.endsWith(suffix))
    if(files.length!==list.length||list.some(x=>!files.includes(x.id+suffix)))throw Error('Catalog mismatch in '+folder)
 }
 for(let entry of list){
   let {id}=entry
   const source=fs.readFileSync(path.join(src,id+'.bbmodel')),native=JSON.parse(source)
   const mesh=fs.readFileSync(path.join(assets,'Art/Workshop',id+'.fvmesh'))
   const prefab=fs.readFileSync(path.join(assets,'Resources/Workshop',id+'.prefab'))
   if(mesh.toString('ascii',0,4)!=='FV02'||!Buffer.from(native.textures[0].source.split(',')[1],'base64').equals(atlas))throw Error(id+' texture or format mismatch')
   const names=[],min=[Infinity,Infinity,Infinity],max=min.map(x=>-x)
   let at=5,vertices=0
   for(let i=0;i<mesh[4];i++){
     const length=mesh[at++]
     names.push(mesh.toString('ascii',at,at+length));at+=length
     const pivot=[0,1,2].map(j=>mesh.readFloatLE(at+4*j));at+=12
     const n=mesh.readUInt32LE(at);at+=4;vertices+=n
     for(let v=0;v<n;v++,at+=32)for(let j=0;j<3;j++){
       let x=mesh.readFloatLE(at+4*j)+pivot[j]
       min[j]=Math.min(min[j],x);max[j]=Math.max(max[j],x)
     }
   }
   if(at!==mesh.length||names.length!==native.groups.length||!native.groups.every(g=>names.includes(g.name)))throw Error(id+' group mismatch')
   Object.assign(entry,{groups:names.length,parts:native.elements.length,triangles:vertices/3,metersXYZ:max.map((x,j)=>(x-min[j]).toFixed(2)).join('×'),sourceSHA256:hash(source),meshSHA256:hash(mesh),prefabSHA256:hash(prefab),atlasSHA256:hash(atlas)})
 }
 return list
}
if(path.resolve(process.argv[1])===fileURLToPath(import.meta.url)){
 const data=inventory(),file=path.join(root,'docs/art/workshop.csv')
 const content=[Object.keys(data[0]),...data.map(x=>Object.values(x))].map(row=>row.join(',')).join('\n')+'\n'
 if(process.argv.includes('--check')){
   if(fs.readFileSync(file,'utf8').replaceAll('\r','')!==content)throw Error('Stale workshop.csv')
 }else fs.writeFileSync(file,content)
 console.log('Workshop catalog verified',data.length,'models,',data.reduce((s,x)=>s+x.triangles,0),'triangles')
}
