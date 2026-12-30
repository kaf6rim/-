// The Unity buffers are read back from the reopened native project, including hand edits.
async function build(id){
 newProject('free'); Project.name=id;Project.texture_width=Project.texture_height=256
 tex=new Texture({name:'Enamel.png',width:256,height:256,uv_width:256,uv_height:256}).fromDataURL(canvas.toDataURL()).add(false)
 rigs={};parts={};offset=[0,0,0];joint()
 designs[id]()
 for(let [key,obj] of Object.entries(parts)){
   if(!Object.keys(obj.faces).length)continue
   obj.addTo(rigs[key.split('/')[0]]).init()
 }
 Canvas.updateAll()
 await wait(80)
 const raw=Codecs.project.compile({raw:true,bitmaps:true})
 if(!raw.textures[0]?.source)throw Error('Missing bitmap')
 Project.saved=true;await Project.close(true)
 return JSON.stringify(raw)
}
async function review(id,source){
 const raw=JSON.parse(source)
 if(raw.meta?.model_format!=='free'||raw.textures?.length!==1||!raw.textures[0].source?.startsWith('data:image/png;base64,')||
   raw.elements.some(el=>el.type!=='mesh'))throw Error('Expected Free, meshes and embedded Enamel.png for '+id)
 raw.textures[0].path='';raw.textures[0].relative_path=''
 Codecs.project.load(raw,{path:id+'.bbmodel',no_file:true})
 await wait(85);Canvas.updateAll();Canvas.scene.updateMatrixWorld(true)
 if(!Mesh.all.length||!Texture.all.length||!Texture.all[0].img.naturalWidth)throw Error('Bad import '+id)
 const bounds=new THREE.Box3(), chunks=[]
 if(Mesh.all.some(m=>m.parent?.parent!=='root')||Group.all.some(g=>g.parent!=='root'))throw Error('Place meshes directly inside a root rigid group '+id)
 for(let group of Group.all){
   let parts=Mesh.all.filter(m=>m.parent===group)
   if(!parts.length)throw Error('Empty group '+group.name)
   let geometry=[],pivot=group.mesh.getWorldPosition(new THREE.Vector3()).toArray().map(x=>x/S)
   for(let obj of parts){
     let g=obj.mesh.geometry.clone().applyMatrix4(obj.mesh.matrixWorld)
     let {position:p,normal:n,uv}=g.attributes
     for(let i=0;i<p.count;i++)bounds.expandByPoint(new THREE.Vector3().fromBufferAttribute(p,i))
     let arr=[]
     for(let i of g.index.array){
       arr.push(p.getX(i)/S-pivot[0],p.getY(i)/S-pivot[1],p.getZ(i)/S-pivot[2],n.getX(i),n.getY(i),n.getZ(i),uv.getX(i),uv.getY(i))
     }
     if(arr.some(v=>!Number.isFinite(v)))throw Error('Invalid mesh '+obj.name)
     for(let value of arr)geometry.push(value);g.dispose()
   }
   chunks.push({name:group.name,pivot,geometry})
 }
 if(!chunks.length)throw Error('No rigid groups '+Group.all.map(g=>g.parent?.name||typeof g.parent))
 let c=bounds.getCenter(new THREE.Vector3()),r=bounds.getSize(new THREE.Vector3()).length()
 let sheet=document.createElement('canvas');sheet.width=1600;sheet.height=400
 let ctx=sheet.getContext('2d');ctx.fillStyle='#303a40';ctx.fillRect(0,0,1600,400)
 let renderer=Preview.selected.renderer
 const dst=new THREE.WebGLRenderTarget(400,400,{depthBuffer:true})
 dst.texture.colorSpace=THREE.SRGBColorSpace
 let old=renderer.getRenderTarget()
 Canvas.withoutGizmos(()=>{
   for(let [i,dir] of [[0,0,1],[1,0,0],[0,1,.0001],[.82,.71,1]].entries()){
     const cam=new THREE.OrthographicCamera(-r*.46,r*.46,r*.46,-r*.46,.01,10*r)
     cam.position.copy(c).addScaledVector(new THREE.Vector3(...dir).normalize(),2*r);cam.lookAt(c)
     let span=0
     cam.updateMatrixWorld()
     for(let obj of Mesh.all){
       let p=obj.mesh.geometry.attributes.position,m=cam.matrixWorldInverse.clone().multiply(obj.mesh.matrixWorld)
       for(let j=0;j<p.count;j++){let v=new THREE.Vector3().fromBufferAttribute(p,j).applyMatrix4(m);span=Math.max(span,Math.abs(v.x),Math.abs(v.y))}
     }
     cam.zoom=r*.42/span;cam.updateProjectionMatrix()
     renderer.setRenderTarget(dst);renderer.render(Canvas.scene,cam)
     let data=new Uint8Array(400*400*4);renderer.readRenderTargetPixels(dst,0,0,400,400,data)
     let tile=document.createElement('canvas');tile.width=tile.height=400
     tile.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(data.buffer),400,400),0,0)
     ctx.save();ctx.translate(i*400,400);ctx.scale(1,-1);ctx.drawImage(tile,0,0);ctx.restore()
   }
 })
 renderer.setRenderTarget(old);dst.dispose()
 let atlas=Texture.all[0].getDataURL()
 Project.saved=true;await Project.close(true)
 return {chunks,atlas,sheet:sheet.toDataURL(),size:bounds.getSize(new THREE.Vector3()).divideScalar(S).toArray()}
}
globalThis.fogvale={build,review,keys:Object.keys(designs)}
