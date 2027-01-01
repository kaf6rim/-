"""Blender studio inspection of the procedural Unity vertex streams."""
import sys, pathlib, json, math, os
root=pathlib.Path(sys.argv[1]).resolve(strict=True)
if not (root/'geometry.txt').is_file() or (root/'Engineering.blend').exists() or any(root.glob('*.png')):
    raise SystemExit('Pass a fresh export directory containing geometry.txt and no previous render.')
os.environ['BLENDER_USER_RESOURCES']=str(root/'runtime-config')
os.environ['BLENDER_USER_EXTENSIONS']=str(root/'runtime-config'/'extensions')
os.environ['USERPROFILE']=str(root/'runtime-config')
os.environ['HOME']=str(root/'runtime-config')
import bpy
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.name='Fogvale — field engineering'
scene.render.engine='CYCLES'
scene.cycles.device='CPU'
scene.cycles.samples=10
scene.cycles.use_denoising=True
scene.cycles.max_bounces=3
scene.render.resolution_percentage=100
scene.render.resolution_x=1056
scene.render.resolution_y=616
scene.render.image_settings.file_format='PNG'
scene.render.film_transparent=False
scene.view_settings.view_transform='AgX'
scene.world=bpy.data.worlds.new('Overcast')
scene.world.use_nodes=True
sky=scene.world.node_tree.nodes.get('Background')
sky.inputs['Color'].default_value=(.52,.64,.81,1)
sky.inputs['Strength'].default_value=.58
materials={}
def surf(tint):
    if tint not in materials:
        m=bpy.data.materials.new('%06X'%tint)
        materials[tint]=m
        m.use_nodes=True
        bsdf=m.node_tree.nodes.get('Principled BSDF')
        rgb=[pow((tint>>k&255)/255,2.2) for k in (16,8,0)]
        m.diffuse_color=(*rgb,1)
        bsdf.inputs['Base Color'].default_value=(*rgb,1)
        bsdf.inputs['Roughness'].default_value=.57
        if tint in (0x50616a,0x94a3a2,0x242f37):bsdf.inputs['Metallic'].default_value=.32
        if tint==0x62f6ff:
            bsdf.inputs['Emission Color'].default_value=(*rgb,1)
            bsdf.inputs['Emission Strength'].default_value=3.4
    return materials[tint]
def add(name,verts,faces,col,origin,paints):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    if mesh.validate():raise ValueError('invalid mesh '+name)
    indexes={}
    for t in paints:
        if t not in indexes:
            indexes[t]=len(indexes)
            mesh.materials.append(surf(t))
    for p,t in zip(mesh.polygons,paints):p.material_index=indexes[t]
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    col.objects.link(obj)
    obj.location=origin
    return obj
def makegeo(name,quads,col,origin):
    verts=[]
    faces=[]
    paints=[]
    for face in quads:
        n=len(verts)
        paints.append(face[0])
        for i in range(1,13,3):
            x,y,z=face[i:i+3]
            verts.append((x,-z,y))
        faces.append((n,n+1,n+2,n+3))
    return add(name,verts,faces,col,origin,paints)
def cube(name,ctr,extent,col,origin,tint):
    verts=[(ctr[0]+a*extent[0]/2,ctr[1]+b*extent[1]/2,ctr[2]+c*extent[2]/2) for c in (-1,1) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))]
    faces=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    return add(name,verts,faces,col,origin,[tint]*len(faces))
for name,pos,energy,colour in [
    ('Key',(-6,-8,12),3.4,(1,.92,.79)),('Rim',(1,7,6),1.8,(.70,.85,1))]:
    data=bpy.data.lights.new(name,'SUN')
    data.energy=energy
    data.angle=.22
    data.color=colour
    obj=bpy.data.objects.new(name,data)
    obj.location=pos
    obj.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    scene.collection.objects.link(obj)
shots={}
def station(name,index,eye,target,scale,ground):
    centre=Vector((index*60,0,0))
    cmd=bpy.data.collections.new(name)
    scene.collection.children.link(cmd)
    faces=json.loads((root/(name+'.json')).read_text())
    meta=(root/'geometry.txt').read_text(encoding='utf-8-sig').splitlines()
    count=int(next(i for i in meta if i.startswith(name+' trim=')).split('=')[1].split()[0])
    makegeo(name+' | Garrison trim',faces[:count],cmd,centre)
    if len(faces)>count:makegeo(name+' | engineering pieces',faces[count:],cmd,centre)
    floor=0x263540
    cube('Studio ground',(0,0,ground-.13),(57,86,.26),cmd,centre,floor)
    if name in ('bridge','broken','ramp'):
        for k in (-1,1):
            h=(1 if name!='ramp' else 6 if k==1 else 0)-ground
            cube('Bank',(k*11.1,0,ground+h/2),(3.2,7.2,h),cmd,centre,0x414d4a)
    if name=='field':
        for k in (-1,1):
            cube('Bank',(.5,k*9.45,-1.5),(3.7,1.9,5),cmd,centre,0x414d4a)
    if name=='bore':
        for k in (-1,1):
            cube('Rock face',(k*4.25,0,3.50),(3.5,11,7),cmd,centre,0x525a57)
        cube('Rock roof',(0,0,5.50),(5,11,3),cmd,centre,0x575e58)
    camera=bpy.data.cameras.new(name+' | ortho')
    camera.type='ORTHO'
    camera.ortho_scale=scale
    view=bpy.data.objects.new(name+' | camera',camera)
    cmd.objects.link(view)
    view.location=centre+Vector(eye)
    view.rotation_euler=(Vector(target)-Vector(eye)).to_track_quat('-Z','Y').to_euler()
    shots[name]=view
station('bridge',0,(-11,-24,12),(0,0,.78),26.5,-3)
station('ramp',1,(-9,-28,12),(0,0,2),28.7,-3)
station('bore',2,(5,-22,6.3),(0,-5.3,2.48),11.2,0)
station('broken',3,(10,-24,16),(0,0,.78),26.5,-3)
station('field',4,(-20,-8,10),(0,0,.8),23,-4)
scene.camera=shots['bridge']
scene.render.filepath='//inspection.png'
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Engineering.blend'),compress=True)
for name in sys.argv[1:] or list(shots):
    scene.camera=shots[name]
    scene.render.filepath=str(root/(name+'.png'))
    bpy.ops.render.render(write_still=True)
print('BLENDER_OK',bpy.app.version_string)
