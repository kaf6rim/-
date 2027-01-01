using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Client")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Probes")]
namespace Fogvale
{
    public sealed partial class ArmyView
    {
        sealed class Batch
        {
            public Mesh mesh;
            public Material material;
            public bool shade,relic;
            public readonly List<MeshRenderer> pool=new List<MeshRenderer>();
            public int used;
            public MaterialPropertyBlock color,memory;
        }
        struct Instance
        {
            public Quaternion turn;
            public Batch near,far,trunk;
            public Landmark item;
        }
        sealed class Sector
        {
            public Bounds bounds;
            public readonly List<Instance> scenery=new List<Instance>();
        }
        readonly Dictionary<string,Batch> groups=new Dictionary<string,Batch>();
        readonly Dictionary<int,Sector> sectors=new Dictionary<int,Sector>();
        HashSet<TreeState>[] fallen;
        readonly Plane[] planes=new Plane[6],remotePlanes=new Plane[6];
        public int Submitted {get;private set;}
        // Use the existing residential blocks and their gate directions. A shared scar
        // gives nearby lots a damage gradient without adding barriers or changing the map.
        string StreetAsset(Landmark item){
            var key=item.Model;
            if(army.Battle==null)return key;
            int mix=unchecked(item.X*17681^item.Z*709^army.World.LandscapeSeed);
            if(key.StartsWith("ruin."))return key.Replace('.','_')+(key=="ruin.tank"?"":((mix>>3)&1).ToString());
            if(key!="forge"&&key!="library"&&key!="hall"&&key!="hq")return key;
            foreach(var centre in army.Scene.Villages){
                int dx=item.X-centre.I,dz=item.Z-centre.J;
                if(dx*dx+dz*dz>27*27)continue;
                int lane=unchecked(centre.I*71+centre.J*311+army.World.LandscapeSeed);
                int damage=StreetPlan.Scar(lane,dx,dz)>0?1:0;
                return "city_"+key+damage;
            }
            return key;
        }
        string TreeAsset(Landmark item){
            // Select once from original soil and water. No response to hidden edits.
            var w=army.World;
            int x=item.X,z=item.Z;
            var soil=w.Original(x,z);
            uint hash=unchecked((uint)(x*73856093^z*19349663^w.LandscapeSeed));
            hash=unchecked((hash^(hash>>16))*0x7feb352du);
            bool wet=false;
            for(int dz=-5;dz<=5&&!wet;dz+=2)for(int dx=-5;dx<=5;dx+=2){
                if(!w.Inside(x+dx,z+dz))continue;
                var water=w.Original(x+dx,z+dz).Water;
                if(water!=Column.Dry&&Mathf.Abs(soil.Base-water)<4){wet=true;break;}
            }
            string species=item.Model;
            if(species=="pine"){
                if(soil.Forest>152||soil.Base>84&&(hash&3)!=0)species="spruce";
            }else if(wet&&(hash&3)!=0)species="willow";
            return "valley_"+species+(hash>>10)%3;
        }
        void EnvironmentModels(){
            if(army.Scene==null)return;
            InitUtilities();
            fallen=new HashSet<TreeState>[army.Battle?.Teams.Length??0];
            for(int side=0;side<fallen.Length;side++)fallen[side]=new HashSet<TreeState>();
            Batch Group(string name,bool small){
                if(groups.TryGetValue(name,out var existing))return existing;
                if(name.StartsWith("valley_")){
                    var rig=Resources.Load<GameObject>("Valley/"+name);
                    if(!rig)throw new System.InvalidOperationException("Missing Valley prefab "+name);
                    var source=rig.transform.Find("body");
                    bool crown=char.IsDigit(name[name.Length-1])||name.EndsWith("L");
                    return groups[name]=new Batch{mesh=source.GetComponent<MeshFilter>().sharedMesh,
                        material=source.GetComponent<MeshRenderer>().sharedMaterial,relic=!crown,shade=!small,
                        color=new MaterialPropertyBlock(),memory=new MaterialPropertyBlock()};
                }
                if(name.StartsWith("ruin_")||name.StartsWith("city_")||name.StartsWith("street_")){
                    var source=ModelCatalog.WorkshopModel(name).transform.Find("body");
                    var paint=Own(new Material(source.GetComponent<MeshRenderer>().sharedMaterial){name=name});
                    paint.SetFloat("_Relic",1);
                    return groups[name]=new Batch{mesh=source.GetComponent<MeshFilter>().sharedMesh,material=paint,
                        relic=true,shade=!name.StartsWith("ruin_rubble")&&!name.StartsWith("street_"),color=new MaterialPropertyBlock(),memory=new MaterialPropertyBlock()};
                }
                var model=models[name][0];
                var mat=Own(new Material(model.Material){enableInstancing=SystemInfo.supportsInstancing,name=name});
                if(IsCanopy(name))mat.SetFloat("_Cull",0); // identical cutout on both faces, including shadow pass
                Color tint=name.StartsWith("pine")?new Color(.62f,.82f,.8f):
                    name.StartsWith("birch")?new Color(.88f,.99f,.83f):
                    name.StartsWith("oak")||name=="bush"?new Color(.74f,.91f,.78f):Color.white;
                mat.SetColor("_BaseColor",tint);
                var color=new MaterialPropertyBlock();
                color.SetColor("_BaseColor",tint);
                var memory=new MaterialPropertyBlock();
                memory.SetColor("_BaseColor",tint*new Color(.68f,.79f,.89f,1));
                return groups[name]=new Batch{mesh=model.Mesh,material=mat,shade=!small,color=color,memory=memory};
            }
            IEnumerable<Landmark> VisibleObjects(){
                foreach(var entry in army.Scene.Objects)if(!entry.Small||entry.Model=="scree")yield return entry;
                if(army.Battle!=null)foreach(var edge in StreetPlan.Edges(army))yield return edge;
            }
            foreach(var item in VisibleObjects()){
                var p=new Vector3(item.X,item.Y,item.Z);
                int id=army.World.ChunkAt(item.X,item.Z);
                if(!sectors.TryGetValue(id,out var sector))sectors[id]=sector=new Sector{bounds=new Bounds(p,Vector3.zero)};
                sector.bounds.Encapsulate(new Bounds(p+Vector3.up*7,new Vector3(15,17,15)));
                bool tree=item.Model=="pine"||item.Model=="oak"||item.Model=="birch";
                string model=tree?TreeAsset(item):StreetAsset(item);
                var near=Group(model,item.Small);
                var far=tree?Group(model+"L",false):near;
                float yaw=item.Turns*90;
                if(tree)yaw+=((item.X*13^item.Z*59)&31)-15;
                sector.scenery.Add(new Instance{turn=Quaternion.Euler(0,yaw,0),
                    near=near,far=far,item=item,trunk=tree?Group(item.Model=="birch"?"birchTrunk":"trunk",false):null});
            }
            Debug.Log($"Scenery instancing={SystemInfo.supportsInstancing}, {army.Scene.TreeCount} trees {army.Scene.Buildings} buildings {army.Scene.Objects.Count} instances, {sectors.Count} sectors");
        }
        readonly Vector4[] brushPos=new Vector4[64],brushDir=new Vector4[64];
        static bool IsCanopy(string name)=>name.StartsWith("oak")||name.StartsWith("birch")||name.StartsWith("pine");
        public int Bends {get;private set;}
        void Brush(float dt){
            int count=0;
            if(eye!=null&&EffectsOn)foreach(var pair in actors){
                var u=pair.Key;var a=pair.Value;
                if(!a.Root.gameObject.activeSelf||u.Spec.Air||!u.Spec.Mobile||u.Depth>.6)continue;
                var p=a.Root.position;
                if((p-DetailEye).sqrMagnitude>112*112)continue;
                float target=u.State==Activity.Moving?Mathf.Clamp01((float)u.Speed):0;
                a.bend=Mathf.MoveTowards(a.bend,target,dt*(target>0?9:2.7f));
                if(a.bend<.01f)continue;
                var d=a.Root.forward*a.bend;
                float r=(float)u.Spec.Radius+.92f;
                brushPos[count]=new Vector4(p.x,p.y,p.z,1/(r*r));brushDir[count]=new Vector4(d.x,d.z,0,0);
                if(++count==brushPos.Length)break;
            }
            Bends=count;
            Shader.SetGlobalInteger("_BrushCount",count);
            if(count>0){Shader.SetGlobalVectorArray("_BrushPos",brushPos);Shader.SetGlobalVectorArray("_BrushDir",brushDir);}
        }
        bool StreetObstructed(Landmark item){
            int rx=item.Model=="valley_yard"||item.Model=="street_cellar"||item.Model=="street_lamp"?2:1;
            int rz=item.Model=="street_cellar"?2:1;
            if(item.Turns%2!=0)(rx,rz)=(rz,rx);
            for(int x=item.X-rx;x<=item.X+rx;x++)for(int z=item.Z-rz;z<=item.Z+rz;z++){
                if(army.Battle.Sight.At(x,z)!=2)continue;
                if(army.Map.Protected(x,z)||army.World.HasEdits(x,z)||army.World.WaterTop(x,z)>item.Y+.05)return true;
            }
            return false;
        }
        public void DrawScenery(Camera cam)=>DrawScenery(cam,null);
        internal void DrawScenery(Camera cam,Camera remote){
            this.eye=cam;
            DrawUtilities();
            if(sectors.Count==0)return;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            if(remote!=null)GeometryUtility.CalculateFrustumPlanes(remote,remotePlanes);
            var eye=DetailEye;
            int quality=VisualQuality.Detail;
            float detail=quality==0?52:quality==1?100:145;
            float ground=quality==0?45:quality==1?90:135;
            // Keep the primary models at the front of each renderer pool.
            // An intermittent capture should not reassign the whole main scene.
            for(int pass=0;pass<(remote==null?1:2);pass++)
            foreach(var patch in sectors.Values){
                var bounds=patch.bounds;
                bounds.Expand(19);
                // Submit each sector once. Remote-only sectors retain the same
                // side's visibility checks and use the inexpensive far models.
                bool primary=pass==0;
                if(!GeometryUtility.TestPlanesAABB(primary?planes:remotePlanes,bounds))continue;
                if(!primary&&GeometryUtility.TestPlanesAABB(planes,bounds))continue;
                foreach(var inst in patch.scenery){
                    var p=inst.item;
                    bool live=true;
                    if(army.Battle!=null){
                        var b=army.Battle;
                        int state=ReconDisplay.Mode==2?0:ReconDisplay.Mode==1?1:b.Sight.At(p.X,p.Z);
                        if(state==0)continue;
                        live=state==2;
                        if(!live&&!inst.near.relic&&(p.Tree==null||ReconDisplay.Mode==0&&fallen[b.Active].Contains(p.Tree)))continue;
                    }
                    if(live&&p.Tree?.Phase==TreePhase.Removed){
                        if(army.Battle!=null)fallen[army.Battle.Active].Add(p.Tree);
                        continue;
                    }
                    float dx=p.X-eye.x,dz=p.Z-eye.z,dy=p.Y-eye.y,d=dx*dx+dy*dy+dz*dz;
                    if(p.Small){
                        if(!primary||d>ground*ground)continue;
                        if(live&&(inst.near.relic?StreetObstructed(p):
                            army.Battle!=null&&army.Map.Protected(p.X,p.Z)||army.World.HasEdits(p.X,p.Z)||army.World.WaterTop(p.X,p.Z)>p.Y+.05))continue;
                    }
                    // URP render requests and the game loop both see the same persistent renderers.
                    float range=detail*(.88f+p.Scale*.14f);
                    var batch=primary&&d<range*range?inst.near:inst.far;
                    // Clear only crowns immediately around the lens. Keep the
                    // trunk visible and the physical footprint unchanged.
                    if(live&&!cam.orthographic&&inst.trunk!=null&&p.Tree.Phase==TreePhase.Standing&&dy<0&&dy> -14*p.Scale){
                        float radius=(p.Model=="birch"?4.6f:5.4f)*p.Scale+1;
                        if(dx*dx+dz*dz<radius*radius)batch=inst.trunk;
                    }
                    if(batch.pool.Count==batch.used){
                        var go=new GameObject(batch.material.name,typeof(MeshFilter),typeof(MeshRenderer));
                        go.transform.SetParent(root,false);
                        go.GetComponent<MeshFilter>().sharedMesh=batch.mesh;
                        var mr=go.GetComponent<MeshRenderer>();
                        mr.sharedMaterial=batch.material;
                        if(batch.shade)mr.SetPropertyBlock(batch.color);
                        mr.lightProbeUsage=LightProbeUsage.Off;mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        mr.shadowCastingMode=batch.shade?ShadowCastingMode.On:ShadowCastingMode.Off;
                        mr.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                        batch.pool.Add(mr);
                    }
                    var renderer=batch.pool[batch.used++];
                    if(batch.shade&&army.Battle!=null)renderer.SetPropertyBlock(live?batch.color:batch.memory);
                    if(!renderer.enabled)renderer.enabled=true;
                    var tr=renderer.transform;
                    var pos=new Vector3(p.X,p.Y,p.Z);
                    var turn=inst.turn;
                    if(live&&p.Tree?.Phase==TreePhase.Falling){
                        var t=p.Tree;
                        float alpha=(float)System.Math.Max(0,t.Progress-.05/TreeState.Duration+presentationFraction*.05/TreeState.Duration);
                        turn=Quaternion.AngleAxis((float)t.Angle(alpha)*Mathf.Rad2Deg,new Vector3((float)t.Z,0,-(float)t.X))*turn;
                        if(alpha>.914f)pos.y-=Mathf.SmoothStep(0,.45f,(alpha-.914f)/.086f);
                    }
                    if(tr.position!=pos||tr.localScale.x!=p.Scale||tr.rotation!=turn){
                        tr.SetPositionAndRotation(pos,turn);tr.localScale=Vector3.one*p.Scale;
                    }
                }
            }
            int shown=0;
            foreach(var batch in groups.Values){
                shown+=batch.used;
                for(int i=batch.used;i<batch.pool.Count&&batch.pool[i].enabled;i++)batch.pool[i].enabled=false;
                batch.used=0;
            }
            Submitted=shown;
        }
    }
}
