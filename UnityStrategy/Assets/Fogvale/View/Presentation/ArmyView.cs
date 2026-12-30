using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Fogvale
{
    // Rigid groups baked from the GLBs and the Three.js assembly code share
    // meshes/materials between units. Colliders are query-only selection proxies.
    public sealed partial class ArmyView : IDisposable
    {
        sealed class Rig {
            public Transform Root;
            public readonly Strand strand=new Strand();
            public readonly List<(ModelPart part,Transform bone)> Bones=new List<(ModelPart,Transform)>();
            public LineRenderer Ring;
            public Vector3 spread;
            public MaterialPropertyBlock belt;
            public readonly List<Renderer> tracks=new List<Renderer>();
            public float nextDust,bend,Chassis,Pitch,Roll,Yaw,Turret;
        }
        readonly Transform root=new GameObject("Field units").transform;
        readonly List<Object> owned=new List<Object>();
        readonly Dictionary<string,List<ModelPart>> models=new Dictionary<string,List<ModelPart>>();
        readonly Dictionary<Collider,Unit> targets=new Dictionary<Collider,Unit>();
        readonly Dictionary<Unit,Rig> actors=new Dictionary<Unit,Rig>();
        readonly Army army;
        readonly Material selected,working;
        static Vector3 V(Place p)=>new Vector3((float)p.X,(float)p.Y,(float)p.Z);
        T Own<T>(T asset) where T:Object{owned.Add(asset);return asset;}
        public static void Insignia(Renderer renderer,int side){
            var data=new MaterialPropertyBlock();
            data.SetColor("_Mark",Livery.ColorFor(side));renderer.SetPropertyBlock(data);
        }
        Rig Model(string key,Vector3 p,int side=0){
            var rig=new Rig{Root=new GameObject(key).transform,Chassis=p.y};
            rig.Root.SetParent(root,false);rig.Root.position=p;
            foreach(var part in models[key]){
                var bone=new GameObject(part.Name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                bone.SetParent(rig.Root,false);bone.localPosition=part.Pivot;
                bone.GetComponent<MeshFilter>().sharedMesh=part.Mesh;bone.GetComponent<MeshRenderer>().sharedMaterial=part.Material;
                if(part.Material.shader.name=="Fogvale/Workshop")Insignia(bone.GetComponent<MeshRenderer>(),side);
                if(part.Name=="tread"){
                    rig.belt??=new MaterialPropertyBlock();
                    rig.tracks.Add(bone.GetComponent<MeshRenderer>());
                }else if(part.Name!="body")rig.Bones.Add((part,bone));
            }
            return rig;
        }
        public ArmyView(Army world,Material template,Material outline){
            army=world;ModelCatalog.Import(template,models,owned);EnvironmentModels();InitEffects();
            Material Ink(Color c){var m=Own(new Material(outline));m.SetColor("_BaseColor",c);return m;}
            selected=Ink(new Color(.59f,.774f,.648f));working=Ink(new Color(.427f,.717f,.774f));
            if(army.Summit!=null)BuildSites(army.Summit,template);
            else if(army.Scene?.Facilities.Count>0)BuildGarrison();
            else if(army.Map.Barriers.Count!=0){
                var b=army.Map.Barriers[0];
                var pos=new Vector3((float)b.X,(float)b.Bottom,(float)b.Z);
                Model("hq",pos);Model("signal",pos);
            }
            if(army.Battle!=null)InitBattleView();
            foreach(var u in army.Units)AddActor(u);
            if(army.Battle==null)InitOrders();
        }
        void AddActor(Unit u){
                var s=u.Spec;var a=actors[u]=Model(s.Key,V(u.Position),u.Side);
                a.Yaw=a.Turret=(float)u.Heading*Mathf.Rad2Deg;
                var box=a.Root.gameObject.AddComponent<BoxCollider>();
                box.isTrigger=true;a.Root.gameObject.layer=2;
                box.size=new Vector3((float)Math.Max(s.Width,s.Radius*2),(float)s.Height,(float)Math.Max(s.Length,s.Radius*2));
                box.center=s.Air?Vector3.zero:Vector3.up*(float)s.Height*.5f;
                targets[box]=u;
                LineRenderer Line(){
                    var l=new GameObject("Selection",typeof(LineRenderer)).GetComponent<LineRenderer>();
                    l.transform.SetParent(root,false);l.sharedMaterial=selected;l.loop=true;
                    l.shadowCastingMode=ShadowCastingMode.Off;l.receiveShadows=false;l.enabled=false;return l;
                }
                a.Ring=Line();a.Ring.positionCount=40;
        }
        public Unit Pick(Ray ray,Camera camera,Vector2 mouse,float limit){
            Physics.SyncTransforms();
            if(Physics.Raycast(ray,out var hit,limit,1<<2,QueryTriggerInteraction.Collide)&&targets.TryGetValue(hit.collider,out var u))return u;
            Unit result=null;float best=12;
            foreach(var item in actors){
                if(!item.Value.Root.gameObject.activeSelf)continue;
                var p=camera.WorldToScreenPoint(item.Value.Root.position+Vector3.up*.85f);
                float d=Vector2.Distance(mouse,p);
                if(p.z>0&&d<best&&p.z-camera.nearClipPlane<limit){result=item.Key;best=d;}
            }
            return result;
        }
        // Small render-only offsets for coincident silhouettes. The simulation
        // keeps the original path and all of its support and collision rules.
        Vector3 Spread(Unit u,Rig rig,Vector3 p,float dt){
            if(!u.Spec.Mobile||u.Spec.Air||u.State==Activity.Falling)return p;
            Vector3 bias=Vector3.zero;
            foreach(var other in army.Units){
                if(u==other||!other.Ready||other.Spec.Air||Math.Abs(u.Position.Y-other.Position.Y)>1.2)continue;
                Vector3 d=V(u.Position)-V(other.Position);d.y=0;
                float r=(float)(u.Spec.Radius+other.Spec.Radius);
                if(d.sqrMagnitude>=r*r)continue;
                var dir=d.sqrMagnitude<.002f?(u.Id<other.Id?Vector3.left:Vector3.right):d.normalized;
                bias+=dir*((r-d.magnitude)*.32f);
            }
            rig.spread=Vector3.Lerp(rig.spread,Vector3.ClampMagnitude(bias,.32f),1-Mathf.Exp(-9*dt));
            if(rig.spread.sqrMagnitude<.00001f)return p;
            var q=p+rig.spread;
            var support=army.Map.Ground(q.x,q.z,q.y);
            return Math.Abs(support.Y-q.y)<.07&&army.Map.Stand(support,u.Spec)?q:p;
        }
        float presentationFraction=1;
        public void Present(float alpha,float dt,float distance,HashSet<Unit> selection){
            presentationFraction=alpha;
            AdvanceEffects(dt);
            if(army.Battle!=null)BattleView();
            foreach(var pair in actors){
                var u=pair.Key;var a=pair.Value;var s=u.Spec;
                if(army.Battle!=null){
                    bool show=ReconDisplay.Mode==0&&army.Battle.See(u);
                    if(a.Root.gameObject.activeSelf!=show)a.Root.gameObject.SetActive(show);
                    if(!show){a.Ring.enabled=false;continue;}
                }
                Vector3 p=Vector3.Lerp(V(u.Previous),V(u.Position),alpha);
                float yaw=(float)u.Heading*Mathf.Rad2Deg;
                a.Yaw=Mathf.LerpAngle(a.Yaw,yaw,s.Air?1:1-Mathf.Exp(-12*dt));
                bool car=s.Wheelbase>0,work=u.State==Activity.Working,fall=u.State==Activity.Falling||u.Drop>0;
                float move=Mathf.Clamp01((float)u.Speed),wet=Mathf.Clamp01((float)u.Depth);
                p=Spread(u,a,p,dt);
                float travel=(float)Math.Max(0,u.Travel-(1-alpha)*u.Speed*Engineering.Tick);
                float phase=travel*8;
                if(a.belt!=null){
                    a.belt.SetFloat("_Travel",travel*.56f);
                    a.belt.SetVector("_BaseMap_ST",new Vector4(1,1,travel,0));
                    foreach(var track in a.tracks)track.SetPropertyBlock(a.belt);
                }
                var dir=Quaternion.Euler(0,a.Yaw,0);
                float Level(float f,float side){
                    var pos=p+dir*new Vector3(side,0,f);
                    return (float)army.Map.Ground(pos.x,pos.z,p.y).Y;
                }
                if(s.Air){a.Pitch=(float)u.Pitch*Mathf.Rad2Deg;a.Roll=(float)u.Bank*Mathf.Rad2Deg;a.Chassis=p.y;}
                else if(s.Mobile){
                    float len=car?(float)s.Wheelbase:.7f,wid=car?(float)s.Track:.38f,off=(float)s.Offset;
                    float fl=Level(len/2+off,-wid/2),fr=Level(len/2+off,wid/2),bl=Level(-len/2+off,-wid/2),br=Level(-len/2+off,wid/2);
                    float pitch=-Mathf.Atan2((fl+fr-bl-br)/2,len)*(car?1:.34f)+(car?Mathf.Clamp((float)u.Acceleration,-5,5)*.008f:wet*move*.08f);
                    float roll=Mathf.Atan2((fr+br-fl-bl)/2,wid)*(car?1:.2f);
                    float k=1-Mathf.Exp(-(car?9:12)*dt);
                    a.Pitch=Mathf.Lerp(a.Pitch,fall?0:Mathf.Clamp(pitch,-.6f,.6f)*Mathf.Rad2Deg,k);
                    a.Roll=Mathf.Lerp(a.Roll,fall?0:Mathf.Clamp(roll,-.4f,.4f)*Mathf.Rad2Deg,k);
                    float h=car?p.y+Mathf.Clamp((fl+fr+bl+br)*.25f-p.y,-.65f,.65f)+Mathf.Sin(phase*1.5f)*move*.012f:p.y+Mathf.Abs(Mathf.Sin(phase))*move*.038f;
                    a.Chassis=fall?p.y:Mathf.Lerp(a.Chassis,h,1-Mathf.Exp(-14.4f*dt));
                }
                a.Root.SetPositionAndRotation(new Vector3(p.x,a.Chassis,p.z),Quaternion.Euler(a.Pitch,a.Yaw,a.Roll));
                // Hold the world-space gun heading as the hull steers, then catch up.
                a.Turret=Mathf.MoveTowardsAngle(a.Turret,yaw,48*dt);
                foreach(var (part,bone) in a.Bones){
                    string name=part.Name;
                    if(name=="turret")bone.localRotation=Quaternion.Euler(0,Mathf.DeltaAngle(a.Yaw,a.Turret),0);
                    else if(name.StartsWith("wheel",StringComparison.Ordinal)){
                        bool front=part.Pivot.z>0;
                        float steer=front?Mathf.Clamp((float)Math.Atan(u.YawRate*s.Wheelbase/Math.Max(.5,u.Speed)),-.5f,.5f):0;
                        bone.localRotation=Quaternion.Euler(travel/Mathf.Max(.1f,part.Pivot.y)*Mathf.Rad2Deg,steer*Mathf.Rad2Deg,0);
                    }else if(name.StartsWith("propeller",StringComparison.Ordinal))bone.localRotation=Quaternion.Euler(0,0,travel*12f*Mathf.Rad2Deg);
                    else if(name.StartsWith("blade",StringComparison.Ordinal))bone.localPosition=part.Pivot-Vector3.up*(work?.12f+.08f*Mathf.Sin(Time.time*7):0);
                    else if(name.StartsWith("legleft",StringComparison.Ordinal)||name.StartsWith("legright",StringComparison.Ordinal)){
                        float side=name.StartsWith("legleft",StringComparison.Ordinal)?1:-1,swing=side*Mathf.Sin(phase)*move;
                        float lift=Mathf.Max(0,swing)*(.09f+.16f*wet);
                        float foot=Mathf.Clamp(Level(.26f*swing,.19f*side)-p.y,-.2f,.32f)*move;
                        bone.localPosition=part.Pivot+Vector3.up*(foot+lift);
                        bone.localRotation=Quaternion.Euler(swing*(39+11*wet),0,0);
                    }else if(name.StartsWith("arm",StringComparison.Ordinal)||name.StartsWith("headcontrol",StringComparison.Ordinal))
                        bone.localRotation=Quaternion.Euler(work?(name.StartsWith("arm",StringComparison.Ordinal)?-16:5)+Mathf.Sin(Time.time*5)*10:
                            name.StartsWith("arm",StringComparison.Ordinal)?Mathf.Sin(phase*2)*move*4:-a.Pitch*.45f,
                            name.StartsWith("headcontrol",StringComparison.Ordinal)?Mathf.Clamp(Mathf.DeltaAngle(a.Yaw,yaw),-19,19):0,0);
                }
                if(!s.Air&&s.Mobile&&!fall&&move>.27f&&wet<.05f&&travel>=a.nextDust){
                    a.nextDust=travel+(car?Mathf.Max(.77f,(float)u.Speed*.16f):.78f);
                    Trail(p,a.Root,car,(float)s.Track,(float)s.Wheelbase,travel);
                }
                bool chosen=selection.Contains(u);
                a.Ring.enabled=chosen||u.Job.Assigned;
                if(!a.Ring.enabled)continue;
                a.Ring.sharedMaterial=u.Job.Assigned?working:selected;
                a.Ring.widthMultiplier=Mathf.Clamp(distance*.0028f,.045f,.32f);
                float r=Mathf.Max((float)s.Radius,(float)s.Width*.55f)+.22f;
                float length=Mathf.Max(r,(float)s.Length*.58f);
                for(int i=0;i<40;i++){
                    var q=p+dir*new Vector3(Mathf.Cos(i*Mathf.PI/20)*r,.085f,Mathf.Sin(i*Mathf.PI/20)*length);
                    if(!s.Air)q.y=Mathf.Max(q.y,(float)army.Map.Ground(q.x,q.z,p.y).Y+.07f);
                    a.Ring.SetPosition(i,q);
                }
            }
            Brush(dt);if(army.Battle==null)Commands(distance);
        }
        public void Dispose(){
            if(army.Battle!=null)Shader.SetGlobalFloat("_ReconSize",0);
            army.Signal-=Effect;army.World.BlockChanged-=Excavated;
            Shader.SetGlobalInteger("_BrushCount",0);
            if(root!=null)Object.Destroy(root.gameObject);
            foreach(var o in owned)if(o!=null)Object.Destroy(o);
            owned.Clear();
        }
    }
}
