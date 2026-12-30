// Desktop Blockbench script, executed in the dedicated Free Model session.
const S=8, sides=[-1,1], TAU=Math.PI*2, designs={}, wait=t=>new Promise(r=>setTimeout(r,t))
const swatches={
 team:'69c1d0', coal:'252e32', steel:'556267', rim:'99a59c', bone:'e5e0c7', amber:'e6af4e', light:'ffdf91', red:'b35438',
 moss:'4c5d47', camo:'7a8763', sage:'9ca683', dark:'38473f', duck:'aea17c', bag:'837456', web:'655945', cloth:'576448',
 air:'879da1', belly:'c3cbc4', blue:'4c646f', pane:'366779', shine:'85c5ce', tyre:'292b29', tread:'444745', vent:'313b3d',
 slab:'aea990', plaster:'d1c7ac', stone:'7a8074', brick:'975f49', roof:'526462', zinc:'829391', wood:'8c6245', door:'68503b',
 ash:'544b43', burn:'393431', rust:'85452c', rubble:'a28b77', grass:'788441', leaf:'494f2a', soil:'685741', road:'666565',
 skin:'c78e65', visor:'193b49', boot:'423933', ink:'333e47', aqua:'4ed6d2', gold:'bd873b', stripe:'c0974d', radio:'787c62',
 tile:'875848', drab:'65705b', bark:'685041', soot:'2e2928', mud:'766b55', ice:'b2c8c8', plate:'697870', gauze:'b9aa89'
}
const colors=Object.keys(swatches), canvas=document.createElement('canvas')
canvas.width=canvas.height=256
const pen=canvas.getContext('2d')
function noise(x,y){let f=Math.sin(x*573.84+y*81.6)*3574.33;return f-Math.floor(f)}
colors.forEach((k,i)=>{
 const base=swatches[k].match(/../g).map(x=>parseInt(x,16))
 for(let y=0;y<32;y++)for(let x=0;x<32;x++){
   let a=noise(x,i*32+y),v=(a-.5)*14+(noise(x>>1,y>>1)-.5)*8
   let c=base, edge=Math.min(x,y,31-x,31-y)
   if(['camo','air','cloth','drab','moss','duck'].includes(k)){
     let q=noise(x>>3,(y+2)>>3)*.65+noise(x>>2,y>>2)*.3+noise(x>>1,y>>1)*.18
     v+=q>.84?20:q<.35?-24:0
   }
   if(['camo','air','steel','zinc','plate','blue','belly','moss','roof','radio','slab'].includes(k)){
     if(x===1||y===1)v+=13
     if(x===30||y===30)v-=18
     if((x===3||x===28)&&(y===3||y===28))v+=32
     if(edge<3&&a<.1)v+=25
   }
   if(['brick','tile'].includes(k)){
     let h=k==='tile'?8:5
     v+=(noise((x+Math.floor(y/h)*6)>>4,Math.floor(y/h))-.5)*29
     if(y%h===0||(x+Math.floor(y/h)*6)%16===0)v+=k==='tile'?-32:33
   }
   if(k==='wood'||k==='door')v+=y%6===0?-29:noise(x>>3,y)*19
   if(['vent','roof','tyre','tread','stripe'].includes(k)){
     let t=(y+(k==='stripe'?x:k==='tread'?Math.abs(x-16)>>1:0))%(k==='stripe'?12:5)
     v+=k==='stripe'?(t<6?-104:12):t===0?-21:t===1?13:0
   }
   if(['pane','visor','shine','ice'].includes(k))v+=18-y*.94+((x+y*.6)%23<4?21:0)
   if(['rust','burn','ash','stone','slab','plaster','rubble','road','mud'].includes(k))v+=Math.floor(noise(x>>2,y>>2)*4)*6-10+(a>.89?-21:0)
   if(['cloth','duck','bag','web'].includes(k))v+=(x+y)%2?4:-4
   if(edge===0)v-=12
   pen.fillStyle='rgb('+c.map(p=>Math.round(p+v)).join(',')+')'
   pen.fillRect(i%8*32+x,Math.floor(i/8)*32+y,1,1)
 }
})
let bone,piece,tex,offset,rigs,parts
function joint(id='body',x=0,y=0,z=0){
 if(!rigs[id])rigs[id]=new Group({name:id,origin:[x,y,z].map((a,i)=>(a+offset[i])*S)}).init()
 bone=rigs[id];part('frame')
}
function part(id){
 let name=bone.name+'/'+id
 piece=parts[name]??=new Mesh({name:id,vertices:{},origin:[0,0,0]})
}
function point(p){return p.map((v,i)=>Math.round((v+offset[i])*S*10000)/10000)}
function surface(ids,k){
 const slot=colors.indexOf(k)
 if(slot<0)throw Error('Unknown finish '+k)
 let uv={},u=slot%8*32,v=(slot>>3)*32
 let p=ids.map(id=>piece.vertices[id])
 let len=(a,b)=>Math.hypot(...p[a].map((x,i)=>x-p[b][i]))/S
 let w=Math.min(30,Math.max(5,len(0,1)*16)),h=Math.min(30,Math.max(5,len(0,ids.length-1)*16))
 if(['team','stripe','vent','tread'].includes(k))w=h=30
 const pattern=[[1,1],[1+w,1],[1+w,1+h],[1,1+h]]
 ids.forEach((id,i)=>uv[id]=[u+pattern[i][0],v+pattern[i][1]])
 piece.addFaces(new MeshFace(piece,{vertices:ids,uv,texture:tex.uuid}))
}
// Closed loft. Cross sections are clockwise as seen from the negative end.
function shell(rings,k,flip=false){
 let faces=rings.map(row=>piece.addVertices(...row.map(point))),n=rings[0].length
 const side=(l,c)=>surface(flip?l.reverse():l,c)
 for(let i=1;i<rings.length;i++){
   let a=faces[i-1],b=faces[i]
   for(let j=0;j<n;j++){
     let r=(j+1)%n
     side([a[j],a[r],b[r],b[j]],Array.isArray(k)?k[i-1]:k)
   }
 }
 for(let f of [0,faces.length-1]){
   let ids=faces[f].slice()
   if(!f)ids.reverse()
   let col=Array.isArray(k)?k[f?f-1:0]:k
   if(n===4)side(ids,col)
   else for(let j=1;j<n-1;j++)side([ids[0],ids[j],ids[j+1]],col)
 }
}
function shape(w,h,cut){
 let a=w*.5,b=h*.5
 if(!cut)return [[-a,-b],[a,-b],[a,b],[-a,b]]
 if(cut>=3)return Array.from({length:cut},(_,i)=>[a*Math.cos(TAU*i/cut),b*Math.sin(TAU*i/cut)])
 let d=Math.min(a,b)*cut
 return [[-a+d,-b],[a-d,-b],[a,-b+d],[a,b-d],[a-d,b],[-a+d,b],[-a,b-d],[-a,-b+d]]
}
// Sections are [axis coordinate, transverse centre, elevation/depth centre, width, height/depth].
function loft(axis,k,rows,cut=.48){
 shell(rows.map(([t,a,b,w,h])=>shape(w,h,cut).map(([u,v])=>axis==='z'?[a+u,b+v,t]:axis==='x'?[t,b+v,a-u]:[a+u,t,b-v])),k)
}
const Z=(k,rows,c)=>loft('z',k,rows,c),Y=(k,rows,c)=>loft('y',k,rows,c)
function wing(s,k,rows,c=.45){
 let r=rows.map(([x,...p])=>[s*x,...p])
 if(s<0){r.reverse();if(Array.isArray(k))k=k.slice().reverse()}
 loft('x',k,r,c)
}
function block(k,x,y,z,w,h,d,cut=0){
 Y(k,[[y-h/2,x,z,w,d],[y+h/2,x,z,w,d]],cut)
}
const B=block
function drum(k,x,y,z,d,h,n=10){B(k,x,y,z,d,h,d,n)}
function axle(k,x,y,z,d,w,n=12){wing(1,k,[[x-w/2,z,y,d,d],[x+w/2,z,y,d,d]],n)}
function tube(k,x,y,z,d,l,n=8){Z(k,[[z-l/2,x,y,d,d],[z+l/2,x,y,d,d]],n)}
function beam(k,a,b,w,h=w,cut=0){
 let dir=new THREE.Vector3(...b).sub(new THREE.Vector3(...a)).normalize()
 let right=new THREE.Vector3().crossVectors(Math.abs(dir.y)>.99?new THREE.Vector3(0,0,1):new THREE.Vector3(0,1,0),dir).normalize()
 let up=new THREE.Vector3().crossVectors(dir,right)
 shell([a,b].map(p=>shape(w,h,cut).map(([i,j])=>new THREE.Vector3(...p).addScaledVector(right,i).addScaledVector(up,j).toArray())),k)
}
function hatch(x,y,z,r=.34){
 drum('coal',x,y,z,r*2,.11);drum('plate',x,y+.08,z,r*1.78,.08)
 B('rim',x,y+.15,z,r*.85,.06,.07)
}
function mark(x,y,z,w,d){
 B('coal',x,y,z,w+.06,.035,d+.07)
 B('team',x,y+.025,z,w,.03,d)
 B('bone',x-w*.32,y+.044,z,.065*w,.013,d*.92)
 for(let s of sides)beam('dark',[x+w*(.07+s*.24),y+.047,z-.18*d],[x+.07*w,y+.047,z+.21*d],w*.095,.013)
}
