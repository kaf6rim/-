using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Object;

namespace Fogvale
{
    public sealed class ChunkView
    {
        sealed class Patch
        {
            public MeshFilter far,near,water,cover,structures,engineering;
            public LODGroup group;
            public Vector3 center;
        }
        VoxelWorld world;
        ReconTerrain terrainMemory;
        public VoxelWorld ObservedMap=>terrainMemory==null?world:
            ReconDisplay.Mode==0?terrainMemory.Active:terrainMemory.Initial;
        public byte[] roads;
        public MapCamera RigView;
        readonly Transform root;
        readonly Patch[] patches;
        readonly Material land,water,coverMaterial,hardware;
        readonly GroundCover coverBuilder=new GroundCover();
        FieldMemory fields;
        internal byte ObservedBurn(int index)=>coverBuilder.Burn?[index]??0;
        readonly HashSet<int> dirty=new HashSet<int>(),wet=new HashSet<int>();
        readonly SurfaceMesh structures=new SurfaceMesh();
        readonly FortMesh works=new FortMesh(1);
        readonly WaterMesh waterBuilder=new WaterMesh();
        public int WaterRebuilt {get;private set;}
        public int Rebuilt {get; private set;}
        public int Detailed {get; private set;}
        public int Count=>patches.Length;
        public int CoarseQuads {get; private set;}
        static float Enter=>VisualQuality.Detail==0?167:VisualQuality.Detail==1?195:235;
        static float Exit=>Enter+45;

        public ChunkView(VoxelWorld world,Transform root,Material land,Material water,Material cover)
        {
            this.world=world; this.root=root; this.land=land; this.water=water; coverMaterial=new Material(Resources.Load<Shader>("Brush"));
            hardware=new Material(Resources.Load<Shader>("Garrison"));
            hardware.SetFloat("_Cull",(float)CullMode.Back);
            hardware.SetFloat("_Relic",1);
            patches=new Patch[world.Across*world.Across];
            world.ChunkChanged+=Mark; world.WaterChanged+=MarkWater;
            LODGroup.crossFadeAnimationDuration=.32f;
        }
        public void SetPlants(Landscape scene,Passage lots=null){
            coverBuilder.Lots=lots;coverBuilder.SetPlants(world,scene);
            fields?.Dispose();
            fields=new FieldMemory(world,scene,coverBuilder);
        }
        public void BindRecon(Engagement battle)
        {
            terrainMemory=new ReconTerrain(world,battle);
            world.ChunkChanged-=Mark;world.WaterChanged-=MarkWater;
            world=ObservedMap;
            world.ChunkChanged+=Mark;world.WaterChanged+=MarkWater;
            ReconDisplay.Sync+=Sync;
            // Real-time building footprints would cut holes in unseen meadow.
            coverBuilder.Battle=battle;
            fields?.Bind(battle);
        }
        void Sync(){
            if(world!=ObservedMap)Flush();
        }
        void Mark(int id)=>dirty.Add(id);
        void MarkWater(int id)=>wet.Add(id);
        static MeshFilter Surface(Transform parent,string name,Material material,bool casts)
        {
            var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(parent,false);
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=casts?ShadowCastingMode.On:ShadowCastingMode.Off;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return obj.GetComponent<MeshFilter>();
        }
        static void Replace(MeshFilter filter,List<Quad> data)
        {
            var old=filter.sharedMesh;
            filter.sharedMesh=ChunkUpload.Create(data);
            if(old!=null) Destroy(old);
        }
        public void Load()
        {
            var maps=new ChunkMesh[Count];
            Parallel.For(0,Count,new ParallelOptions{MaxDegreeOfParallelism=8},i=>maps[i]=ChunkMesher.Build(world,i,true,coverBuilder.Crops));
            for(int i=0;i<Count;i++){
                var node=new GameObject("Sector "+i);
                node.transform.SetParent(root,false);
                var p=patches[i]=new Patch();
                p.far=Surface(node.transform,"Relief",land,true);
                int x=world.MinXZ+(i%world.Across)*32+16,z=world.MinXZ+(i/world.Across)*32+16;
                p.center=new Vector3(x,(float)world.Top(x,z),z);
                CoarseQuads+=maps[i].Solid.Count;
                Apply(i,maps[i]); maps[i]=null;
            }
        }
        static void UpdateSurface(Patch p,ref MeshFilter filter,Mesh mesh,string name,Material mat,bool casts)
        {
            if(filter==null&&mesh!=null) filter=Surface(p.far.transform.parent,name,mat,casts);
            if(filter==null) return;
            Release(filter); filter.sharedMesh=mesh;
        }
        void WaterOnly(int id)
        {
            var p=patches[id];
            UpdateSurface(p,ref p.water,waterBuilder.Build(world,id),"Water",water,false);
        }
        void Apply(int id,ChunkMesh map)
        {
            var p=patches[id];
            Replace(p.far,map.Solid);
            UpdateSurface(p,ref p.structures,structures.Structures(world,id),"Structures",land,true);
            UpdateSurface(p,ref p.engineering,works.Infrastructure(world,id),"Engineering",hardware,true);
            WaterOnly(id);
        }
        void Detail(int id,Patch p,ChunkMesh full=null)
        {
            if(p.near==null){
                var parent=p.far.transform.parent;
                p.near=Surface(parent,"Voxels",land,true);
                p.cover=Surface(parent,"Cover",coverMaterial,true);
                p.group=parent.gameObject.AddComponent<LODGroup>();
                p.group.fadeMode=LODFadeMode.CrossFade; p.group.animateCrossFading=true;
                p.group.SetLODs(new[]{
                    new LOD(.245f,new Renderer[]{p.near.GetComponent<MeshRenderer>(),p.cover.GetComponent<MeshRenderer>()}),
                    new LOD(.0001f,new Renderer[]{p.far.GetComponent<MeshRenderer>()})
                });
                p.group.localReferencePoint=p.center;
                p.group.size=32;
                Detailed++;
            }
            Release(p.cover); p.cover.sharedMesh=coverBuilder.Build(world,id,roads);
            Replace(p.near,(full??ChunkMesher.Build(world,id,false,coverBuilder.Crops)).Solid);
        }
        static void Release(MeshFilter filter){
            if(filter!=null&&filter.sharedMesh!=null) Destroy(filter.sharedMesh);
        }
        public void Flush()
        {
            if(terrainMemory!=null){
                terrainMemory.Refresh();
                if(world!=ObservedMap){
                    var next=ObservedMap;
                    world.ChunkChanged-=Mark;world.WaterChanged-=MarkWater;
                    for(int i=0;i<Count;i++)
                        if(world.Version(i)>0||next.Version(i)>0)dirty.Add(i);
                    world=next;
                    world.ChunkChanged+=Mark;world.WaterChanged+=MarkWater;
                }
            }
            Rebuilt=dirty.Count;
            if(fields!=null){
                var vegetation=fields.Refresh();
                vegetation.UnionWith(wet);
                vegetation.ExceptWith(dirty);
                foreach(int id in vegetation){
                    var filter=patches[id]?.cover;
                    if(filter==null)continue;
                    Release(filter);filter.sharedMesh=coverBuilder.Build(world,id,roads);
                }
                vegetation.Clear();
            }
            wet.ExceptWith(dirty); WaterRebuilt=wet.Count+Rebuilt;
            foreach(int id in wet) WaterOnly(id);
            wet.Clear();
            foreach(int id in dirty){
                var p=patches[id];
                var map=ChunkMesher.Build(world,id,true,coverBuilder.Crops);
                Apply(id,map);
                // Edited sectors bypass Reduce, so both LODs use the same
                // faces. Keep separate Unity mesh lifetimes for streaming.
                if(p.near!=null) Detail(id,p,world.Edited(id)?map:null);
            }
            dirty.Clear();
        }
        public void Focus(Vector3 eye,int budget=4)
        {
            if(RigView?.Strategy==true)eye=RigView.Focus+Vector3.up*RigView.Span;
            // Load before the 46-degree camera reaches the cross-fade distance.
            for(int i=0;i<Count;i++){
                var p=patches[i];
                float d=(p.center-eye).sqrMagnitude;
                if(p.near==null){
                    if(budget>0&&d<Enter*Enter){Detail(i,p); budget--;}
                }else if(d>Exit*Exit){
                    p.group.enabled=false;
                    p.far.GetComponent<MeshRenderer>().enabled=true;
                    Release(p.cover); Destroy(p.cover.gameObject); p.cover=null;
                    Release(p.near); Destroy(p.near.gameObject); Destroy(p.group);
                    p.group=null; p.near=null; Detailed--;
                }
            }
        }
        public void Dispose()
        {
            fields?.Dispose();
            if(terrainMemory!=null){ReconDisplay.Sync-=Sync;terrainMemory.Dispose();}
            world.ChunkChanged-=Mark; world.WaterChanged-=MarkWater;
            foreach(var p in patches) if(p!=null){
                Release(p.far); Release(p.structures); Release(p.engineering); Release(p.near); Release(p.water); Release(p.cover);
            }
            if(root!=null) Destroy(root.gameObject);
            if(coverMaterial!=null)Destroy(coverMaterial);
            if(hardware!=null)Destroy(hardware);
        }
    }
}
