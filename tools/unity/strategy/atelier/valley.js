// Separate Valley atlas. Reuse the civil finishes without changing the original enamel.
const foliage={
 oak:['26452f','37683b','588142','84a54e'],
 birch:['425937','63833f','91aa4c','b1c769'],
 spruce:['183532','214a40','326151','527961'],
 pine:['233f34','305844','507758','769552'],
 willow:['344f39','4a7147','729658','94b35a']
}
function paintTile(index,hex,birch=false){
 const rgb=hex.match(/../g).map(h=>parseInt(h,16))
 for(let y=0;y<32;y++)for(let x=0;x<32;x++){
   let a=noise(x,y), v=(noise(x>>2,y>>2)-.5)*18+(noise(x>>1,y>>1)-.5)*35+(a-.5)*20
   if(birch)v=noise(x>>3,y)>.89?-115:a*29-15
   else if(a>.95)v+=32
   pen.fillStyle='rgb('+rgb.map(k=>Math.round(k+v)).join(',')+')'
   pen.fillRect(index%8*32+x,Math.floor(index/8)*32+y,1,1)
 }
}
// Keep shader slots for paint, tracks, windows and lamps intact.
let spare=[2,3,4,5,7,8,9,10,11,12,13,14,15,16,17,18,21,23,40,42,43,45,46,47]
for(let [kind,palette] of Object.entries(foliage))palette.forEach((hex,j)=>{
 let i=spare.shift();colors[i]=kind+j;paintTile(i,hex)
})
colors[43]='whitebark';paintTile(43,'cecbb4',true)
colors[45]='copper';paintTile(45,'b27547')
colors[46]='ivory';paintTile(46,'efe0b9')
colors[47]='reed';paintTile(47,'aba35c')

// A connected skeleton carries clusters of leaves. Only the outer voxel skin is
// exported. Keep the same skeleton and cluster centres at both viewing distances.
function tree(kind,form,far){
 const conifer=kind==='pine'||kind==='spruce', silver=kind==='birch', willow=kind==='willow'
 const height=(conifer?12:silver?9:8)*[.99,.9,.96][form]
 const grid=far?.79:.36, leaves=new Map()
 let seed=827*form+kind.charCodeAt(0)*71
 function rand(){seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296}
 const key=(x,y,z)=>x+64*(y+64*z)
 function cloud([x,y,z],rx,ry,rz){
   const cells=d=>Math.round(d/grid)
   for(let i=cells(x-rx);i<=cells(x+rx);i++)
   for(let j=cells(y-ry);j<=Math.min(Math.floor(height/grid)-1,cells(y+ry));j++)
   for(let k=cells(z-rz);k<=cells(z+rz);k++){
     const h=noise(i+form*2+k*113,j+33*k)
     let d=((i*grid-x)/rx)**2+((j*grid-y)/ry)**2+((k*grid-z)/rz)**2
     if(d<.83+.51*h)leaves.set(key(i,j,k),[i,j,k])
   }
 }
 const wood=silver?'whitebark':'bark'
 function branch(a,b,d,k=wood){beam(k,a,b,d,d)}
 function out(p,ang,r,h){return [p[0]+Math.cos(ang)*r,p[1]+h,p[2]+Math.sin(ang)*r]}
 const lean=(kind==='pine'?[.65,1.92,-1.27]:[.1,.86,-.55])[form]
 const trunk=t=>[t*t*lean+.17*Math.sin(t*6),height*t,.38*t*Math.sin(t*4+form*3)]
 const radius=kind==='oak'?.92:silver?.47:willow?.78:.63
 part('root_flare')
 if(!far)for(let i=0;i<5;i++)branch([0,.67,0],out([0,-.09,0],i*TAU/5,radius*.94,0),radius*.32)
 part('leader')
 const tip=kind==='spruce'?.963:kind==='pine'?.9:silver?.882:willow?.66:.773
 const levels=[0,.11,.32,tip*.78,tip].sort((a,b)=>a-b)
 Y([wood,wood,kind==='pine'?'wood':wood,kind==='pine'?'copper':wood],
   levels.map((t,i)=>{let [x,y,z]=trunk(t),d=radius*[1.32,1,.83,.56,.23][i];return [y-.085,x,z,d,d]}),0)
 if(!far&&silver)for(let t of [.09,.18,.28,.34,.48]){
   let [x,y,z]=trunk(t);B('burn',x,y,z,radius*(1.14-t),.082,radius*(1.13-t))
 }
 if(kind==='spruce'){
   // Offset whorls, long dropped lower boughs and a narrow spire.
   for(let layer=0;layer<6;layer++){
     part('whorl_'+layer)
     let t=.23+layer*.123+(form===1?.04:0),start=trunk(t)
     for(let j=0;j<5;j++){
       let a=layer*1.79+j*1.257+form*.54,r=(1.05-t)*(2.38+rand()*1.21)
       if(form===2&&Math.cos(a)<-.3)r*=.52
       let end=out(start,a,r,-.32-rand()*.42)
       branch(start,end,.133)
       cloud(out(start,a,r*.46,-.04),.65+r*.17,.89,.65+r*.17)
       cloud(end,.57+r*.11,.55+rand()*.35,.57+r*.1)
     }
   }
   cloud(trunk(.89),.67,1.54,.65)
 }else{
   const count=silver?9:kind==='pine'?8:willow?8:7
   for(let j=0;j<count;j++){
     part('scaffold_'+j)
     const u=j/(count-1),a=2.4*j+form*1.56+rand()*.35
     const t=kind==='pine'?.345+u*.39:willow?.21+u*.19:silver?.275+u*.375:.238+u*.285
     const reach=(silver?1.71:kind==='pine'?3.35:willow?3.08:3.12)*(.76+rand()*.42)*(1-u*(willow?.32:.52))
     let origin=trunk(t),elbow=out(origin,a+.29,reach*.52,silver?.89:willow?1.58:.65+rand()*.79)
     let end=out(elbow,a-.17,reach*.48,kind==='pine'?.15:silver?.67:.45+.64*rand())
     if(kind==='pine')end[0]+=lean*.54
     end[1]=Math.min(end[1],height-1.07)
     const d=(silver?.16:conifer?.24:.38)*(1-u*.42)
     branch(origin,elbow,d,kind==='pine'?'wood':wood)
     branch(elbow,end,d*.72,kind==='pine'?'copper':wood)
     let fork=out(elbow,a+1.22,.89,.58+rand()*.67)
     fork[1]=Math.min(fork[1],height-1.1)
     branch(elbow,fork,d*.53)
     const size=(silver?.74:kind==='pine'?1.18:willow?1.31:1.36)*(.77+rand()*.33)
     cloud(end,size,silver?1.08:conifer?.69:1.12,size*.94)
     cloud(fork,size*.69,conifer?.61:.91,size*.69)
     if(willow||silver)for(let k=-1;k<=1;k++){
       let length=Math.min(end[1]-1.28,(willow?1.62:.38)+rand()*(willow?2.02:.86))
       let q=out(end,a+k*.88,size*.87,.09)
       cloud(q,.49,.54,.49)
       for(let v=.44;v<length;v+=.42)
         cloud(out(q,a,.24*v/length,-v),.46-v/length*.147,.55,.48-v/length*.154)
     }
   }
   if(kind!=='pine')cloud(trunk(tip),silver?.76:1.3,silver?.94:1.41,silver?.78:1.27)
   else cloud(trunk(.882),1.49,.94,1.26)
 }
 // Trim disconnected corner pixels before skinning.
 const dirs=[1,-1,64,-64,4096,-4096]
 for(let i of leaves.keys())if(!dirs.some(d=>leaves.has(i+d)))leaves.delete(i)
 // Remove loose flecks that would read as leaves floating outside the crown.
 let unseen=new Set(leaves.keys())
 while(unseen.size){
   let patch=[unseen.values().next().value];unseen.delete(patch[0])
   for(let i of patch)for(let d of dirs)if(unseen.delete(i+d))patch.push(i+d)
   if(patch.length<(far?2:10))for(let i of patch)leaves.delete(i)
 }
 const vertices=new Map()
 function corner(p){
   let id=key(...p)
   if(!vertices.has(id))vertices.set(id,piece.addVertices(point(p.map((u,j)=>(u-(j===1?0:.5))*grid)))[0])
   return vertices.get(id)
 }
 part('foliage')
 for(let [idx,p] of leaves)for(let axis=0;axis<3;axis++)for(let s of sides){
   if(leaves.has(idx+s*64**axis))continue
   let u=(axis+1)%3,v=(axis+2)%3,q=p.slice()
   if(s>0)q[axis]++
   let corners=[[0,0],[1,0],[1,1],[0,1]].map(([a,b])=>{let t=q.slice();t[u]+=a;t[v]+=b;return corner(t)})
   let h=noise(p[0]*31+p[2],p[1]*13+form)
   let tone=(leaves.has(idx+128)||leaves.has(idx+192)?0:1)+(axis===1?s:0)+(h>.69?1:0)+(p[1]*grid>height*.7&&h>.41?1:0)
   surface(s>0?corners:corners.reverse(),kind+Math.min(3,Math.max(0,tone)))
 }
}
for(const kind of Object.keys(foliage))for(let v=0;v<3;v++)for(let far of [false,true])
 designs['valley_'+kind+v+(far?'L':'')]=()=>tree(kind,v,far)
