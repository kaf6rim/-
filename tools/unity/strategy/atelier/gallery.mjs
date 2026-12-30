// Generate a self-contained photo directory, no browser server or external requests.
import path from 'node:path'
import fs from 'node:fs'
import {root,inventory} from './catalog.mjs'
const [bb,build,output]=process.argv.slice(2)
const folder=path.join(root,'reports/atelier')
if([bb,build,output].some(k=>!k||!/^[-_a-zA-Z0-9]+$/.test(k)))throw Error('gallery.mjs <BB directory> <build> <new album>')
const target=path.join(folder,output)
const all=inventory(),pages=[]
const base=build+'-38'
const files=new Map()
function shot(run,id,optional=false){
 const name=run+'-'+id+'.png'
 const source=path.join(folder,run,id+'.png')
 if(optional&&!fs.existsSync(source))return null
 const bytes=fs.readFileSync(source)
 if(bytes.readUInt32BE(0)!==0x89504e47||bytes.length<1024)throw Error('Bad PNG '+name)
 if(run===bb&&(bytes.readUInt32BE(16)!==1600||bytes.readUInt32BE(20)!==400))throw Error('Bad native sheet '+id)
 files.set(name,source)
 return 'plates/'+name
}
function page(category,id,label,subtitle,run=base,before,beforeId=id){
 const src=shot(run,id,true)
 if(!src)return
 pages.push({category,id:run+'-'+id,label,subtitle,src,before:before&&shot(before,beforeId,true)})
}
for(const seed of [38,7]){
 let run=build+'-'+seed
 let log=fs.readFileSync(path.join(folder,run,'player.log'),'utf8')
 if(!log.includes('ART_COMPLETE '+all.length+' assets 3 districts')||!log.includes('ART_BOUNDS True')||/Exception:|Shader error|Invalid AABB/.test(log))throw Error('Invalid proof '+run)
}
page('总览','flight-line','雾谷上空','四架飞机在实际地图上摆拍。左上为战斗机，右上为侦察机，左下为运输机，右下为轰炸机。')
page('总览','home','前线基地','种子 38 的开局视野。可与本轮接入新建筑前的版本对照。',base,'ArtMotor-38')
page('总览','headquarters','指挥基地近景','正交近景，检查观察窗、楼梯、天线与阵营标牌。')
page('总览','sides','六方涂装','从左往右依次为湖蓝、麦黄、丁香、叶绿、赤陶、象牙。建筑、坦克、飞机与步兵共用同一组色板。')
page('总览','insignia','个人识别区','头盔与袖标在不同底色和不同装备上的表现。')
page('总览','air-rts','航空轮廓','正常正交半高 38。依次为战斗机、运输机、侦察机、轰炸机。')
page('总览','aviation','航空近景','检查水平尾翼、机翼后掠角、发动机布局以及双尾撑间的留空。')
page('总览','motors','地面车辆','上排为坦克、侦察车、装甲车、运兵车。下排为工程车、自行防空车、机动防空护盾车、伴随防护车。')
page('总览','sections','步兵编制','工程兵、侦察兵、普通步兵、特战小队与反装甲小组。')
for(let i=1;i<=3;i++)page('总览','facilities'+i,'建筑外观 · '+['','Ⅰ','Ⅱ','Ⅲ'][i],'现有十种建筑的同档对照。低位反坦克炮和重型阵地炮共用现有升级路线。')
for(let seed of [7,38])for(let i of [0,1,2]){
 const run=build+'-'+seed,name=seed+' / '+(i+1)
 page('地图','district-'+i,'街区 '+name,'静态地形对照模式。对比本轮初版的地表与街沿，保留同一张地图的障碍、弹坑和地形。',run,'ArtCity-'+seed)
 page('地图','facade-'+i,'沿街立面 '+name,'同一街区的近景，检查屋顶断口、楼层与地面的连接。',run)
}
page('地图','start','三方对局 · 开场','三方自动对战，Windows 客户端标准画质，种子 38。',build+'-play')
page('地图','finish','三方对局 · 终局','同一次自动对战的终局镜头，保留玩家视野。',build+'-play')
for(let a of all)pages.push({...a,sheet:shot(bb,a.id),src:shot(base,a.id+'-detail'),rts:shot(base,a.id+'-rts')})
const html=fs.readFileSync(new URL('./gallery.html',import.meta.url),'utf8').replace('/*PAGES*/[]',()=>JSON.stringify(pages))
fs.mkdirSync(target)
fs.mkdirSync(path.join(target,'plates'))
for(const [name,src] of files)fs.copyFileSync(src,path.join(target,'plates',name))
fs.writeFileSync(path.join(target,'index.html'),html)
console.log(pages.length,'entries',files.size,'PNG images')
