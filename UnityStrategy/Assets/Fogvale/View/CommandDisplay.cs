using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Fogvale
{
    // All geometry is transient. No operation in this file writes a simulation path.
    internal sealed partial class ArmyView
    {
        const int Samples=9;
        sealed class Strand {
            public readonly Vector3[] samples=new Vector3[Samples];
            public (WorkId job,long command) order;
            public int anchor,number;
            public Color color;
            public Transform mount;
            public Mesh plate;
            public MeshRenderer tag;
            public bool flying;
            public float length;
        }
        sealed class Bundle {
            public readonly List<Strand> members=new List<Strand>();
            public Unit leader;
            public Vector3 start,end;
            public Vector2 label;
        }
        // Short bitmap numerals remain readable at small sizes and use no font atlases.
        sealed class InkMesh {
            readonly List<Vector3> vertices=new List<Vector3>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int> indices=new List<int>();
            public Vector3 origin,right,up;
            static readonly int[] digits={0x7b6f,0x2c97,0x73e7,0x73cf,0x5bc9,0x79cf,0x79ef,0x7249,0x7bef,0x7bcf};
            void Vertex(Vector2 p,Color32 c){vertices.Add(origin+p.x*right+p.y*up);colors.Add(c);uv.Add(Vector2.zero);}
            public void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color){
                int i=vertices.Count;
                Vertex(a,color);Vertex(b,color);Vertex(c,color);Vertex(d,color);
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }
            public void Rect(Vector2 o,float w,float h,Color c){
                var x=Vector2.right*(w*.5f);var y=Vector2.up*(h*.5f);Quad(o-x-y,o+x-y,o+x+y,o-x+y,c);
            }
            public void Number(int n,Vector2 o,float size,Color c){
                int count=1;for(int j=n;j>=10;j/=10)count++;
                float x=o.x+2*size*(count-1);
                for(int k=0;k<count;k++,n/=10,x-=size*4){
                    int v=digits[n%10];
                    for(int j=0;j<15;j++)if((v&(1<<(14-j)))!=0)
                        Rect(new Vector2(x+(j%3-1)*size,o.y+(2-j/3)*size),size*1.012f,size*1.012f,c);
                }
            }
            public void Stroke(Vector2 a,Vector2 b,float width,Color c){
                var n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
                Quad(a-n,b-n,b+n,a+n,c);
            }
            public void Dash(Vector2 a,Vector2 b,float width,float from,float to,Color c){
                var n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
                int i=vertices.Count;
                Quad(a-n,b-n,b+n,a+n,c);
                uv[i]=new Vector2(from,.55f);uv[i+3]=new Vector2(from,1.45f);
                uv[i+1]=new Vector2(to,.55f);uv[i+2]=new Vector2(to,1.45f);
            }
            public void Badge(Vector2 p,float size,Color color){
                int i=vertices.Count;
                Rect(p,size,size,color);
                uv[i]=new Vector2(-1,2);uv[i+1]=new Vector2(1,2);
                uv[i+2]=new Vector2(1,4);uv[i+3]=new Vector2(-1,4);
            }
            public void Upload(Mesh mesh){
                mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);uv.Clear();mesh.SetTriangles(indices,0);
                vertices.Clear();colors.Clear();indices.Clear();
            }
        }
        static readonly Color shadow=new Color(.022f,.035f,.033f,.97f);
        static readonly Color[] tones={
            new Color(.96f,.66f,.235f),new Color(.237f,.763f,.679f),new Color(.932f,.369f,.202f),
            new Color(.652f,.506f,.91f),new Color(.574f,.782f,.318f),new Color(.83f,.76f,.63f)
        };
        readonly InkMesh ribbon=new InkMesh(),plates=new InkMesh();
        readonly List<Bundle> pool=new List<Bundle>();
        readonly Dictionary<(WorkId,long),int> tickets=new Dictionary<(WorkId,long),int>();
        readonly List<(WorkId,long)> expired=new List<(WorkId,long)>();
        Material ink,patchInk;
        Mesh routeMesh;
        MeshRenderer routeDisplay;
        int nextNumber;
        public int Bundles {get;private set;}
        public int Marked {get;private set;}
        public int Largest {get;private set;}
        public int NumberOf(Unit u)=>actors[u].strand.number;
        Mesh Surface(string key,Transform parent,Material paint,out MeshRenderer mr){
            var go=new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);mr=go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
            mr.sharedMaterial=paint;mr.enabled=false;
            var mesh=Own(new Mesh{name=key,indexFormat=IndexFormat.UInt32});mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=mesh;return mesh;
        }
        void InitOrders(){
            ink=Own(new Material(Resources.Load<Shader>("OrdersInk")));
            patchInk=Own(new Material(ink));patchInk.SetFloat("_Depth",4);patchInk.renderQueue=2980;
            routeMesh=Surface("Command paths",root,ink,out routeDisplay);
            foreach(var pair in actors){
                var a=pair.Value;var s=a.strand;s.mount=a.Root;
                foreach(var (part,bone) in a.Bones)if(part.Name=="turret"){s.mount=bone;break;}
                s.plate=Surface("Section plate",s.mount,patchInk,out s.tag);
            }
        }
        void Mark(Unit u,Strand s){
            (WorkId job,long command) id=u.Job.Assigned?(u.Job,0L):(WorkId.None,u.CommandId);
            if(u.Hp<=0||!u.Target.HasValue)id=default;
            if(s.order==id)return;
            s.anchor=0;s.order=id;s.tag.enabled=id!=default((WorkId,long));
            if(id==default((WorkId,long))){s.number=0;return;}
            if(!tickets.TryGetValue(id,out var num))tickets[id]=num=++nextNumber;
            s.number=num;
            s.color=num<=tones.Length?tones[num-1]:Color.HSVToRGB(Mathf.Repeat(num*.618034f,1),.54f,.93f);
            s.flying=u.Spec.Air;
            // Coordinates relative to the hull or the rotating turret. No retint of the source models.
            void Panel(Vector3 pos,Vector3 right,Vector3 up,float width){
                plates.origin=pos;plates.right=right;plates.up=up;
                plates.Rect(Vector2.zero,width,width*.587f,shadow);
                plates.Rect(Vector2.zero,width*.934f,width*.51f,s.color);
                plates.Number(num,Vector2.zero,width*Mathf.Min(.078f,.87f/(4*Mathf.Floor(Mathf.Log10(num))+3)),shadow);
            }
            var spec=u.Spec;
            bool tank=spec==Roster.tank,apc=spec==Roster.apc,man=spec==Roster.worker;
            for(int i=-1;i<=1;i+=2){
                float side=man?.341f:tank?1.288f:apc?.901f:spec==Roster.dozer?1.012f:spec.Air?.181f:1.275f;
                float y=man?1.14f:tank||apc?.171f:spec==Roster.dozer?1.923f:spec.Air?1.14f:1.028f;
                float z=man?.01f:tank||apc?-.19f:spec.Air?(float)-spec.Length*.46f:spec==Roster.dozer?-.85f:.15f;
                Panel(new Vector3(i*side,y,z),Vector3.forward*i,Vector3.up,man?.247f:spec.Air?.932f:.715f);
            }
            if(man)Panel(new Vector3(0,1.012f,-.427f),Vector3.right,Vector3.up,.36f);
            else {
                var pos=spec.Air?new Vector3(1.85f,.224f,.12f):tank||apc?new Vector3(.47f,.957f,-.31f):
                    spec==Roster.dozer?new Vector3(.35f,2.941f,-.65f):new Vector3(0,1.756f,.18f);
                Panel(pos,Vector3.right,Vector3.forward,spec.Air?1.15f:tank||apc?.71f:.865f);
            }
            plates.Upload(s.plate);
        }
        static void Sample(Unit u,Strand s,Vector3 start,Vector3 finish){
            var path=u.Path;
            float length=0;var p=start;
            for(int j=0;j<path.Count;j++){var q=V(path[j].End);length+=Vector3.Distance(p,q);p=q;}
            if(path.Count==0)length=Vector3.Distance(start,finish);
            s.length=length;s.samples[0]=start;s.samples[Samples-1]=finish;
            p=start;float at=0;int k=1;
            for(int j=0;j<Mathf.Max(1,path.Count);j++){
                Vector3 q=path.Count==0?finish:V(path[j].End);
                float len=Vector3.Distance(p,q);
                while(k<Samples-1&&length*k/(Samples-1)<=at+len+.001f){
                    s.samples[k]=Vector3.Lerp(p,q,(length*k/(Samples-1)-at)/Mathf.Max(.0001f,len));k++;
                }
                at+=len;p=q;
            }
        }
        static bool Similar(Strand a,Strand b,float limit){
            if(a.order!=b.order||a.flying!=b.flying)return false;
            var x=a.samples;var y=b.samples;
            var start=x[0]-y[0];var end=x[Samples-1]-y[Samples-1];
            if(start.sqrMagnitude>limit*limit||end.sqrMagnitude>limit*limit*.78f||Mathf.Abs(start.y)>1.7f||Mathf.Abs(end.y)>1.7f)return false;
            if(Vector3.Dot(x[Samples-1]-x[0],y[Samples-1]-y[0])<0||Mathf.Abs(a.length-b.length)>limit*1.45f)return false;
            for(int j=1;j<Samples-1;j++){
                var delta=x[j]-y[j];
                var divergence=delta-Vector3.Lerp(start,end,j/(Samples-1f));
                if(Mathf.Abs(delta.y)>1.8f||divergence.sqrMagnitude>limit*limit*.18f||delta.sqrMagnitude>limit*limit)return false;
            }
            return true;
        }
        void Commands(float distance){
            if(eye==null)return;
            Bundles=Marked=Largest=0;
            float merge=Mathf.Clamp(5.45f+distance*.093f,5.5f,14);
            foreach(var pair in actors){
                var u=pair.Key;var s=pair.Value.strand;
                Mark(u,s);if(s.order==default((WorkId,long)))continue;
                Marked++;
                if(!s.flying&&u.Path.Count==0){s.anchor=0;continue;}
                Vector3 finish=V(u.Target.Value);
                if(s.flying)finish.y=(float)army.World.Top(u.Target.Value.I,u.Target.Value.J);
                Sample(u,s,V(u.Position),finish);
                Bundle match=null;
                for(int i=0;i<Bundles;i++){
                    var c=pool[i];bool ok=true;
                    float limit=merge*(s.anchor==c.leader.Id?1.24f:1);
                    foreach(var other in c.members)if(!Similar(s,other,limit)){ok=false;break;}
                    if(ok){match=c;break;}
                }
                if(match==null){
                    if(pool.Count==Bundles)pool.Add(new Bundle());
                    match=pool[Bundles++];match.members.Clear();match.leader=u;
                    match.start=match.end=Vector3.zero;
                }
                match.members.Add(s);match.start+=s.samples[0];match.end+=finish;s.anchor=match.leader.Id;
                Largest=Mathf.Max(Largest,match.members.Count);
            }
            if(tickets.Count>0){
                expired.Clear();
                foreach(var pair in tickets){
                    bool live=false;foreach(var a in actors.Values)if(a.strand.order==pair.Key){live=true;break;}
                    if(!live)expired.Add(pair.Key);
                }
                foreach(var k in expired)tickets.Remove(k);
            }
            routeDisplay.enabled=Bundles!=0;
            if(Bundles==0)return;
            float z=eye.nearClipPlane+.4f;
            ribbon.origin=eye.ScreenToWorldPoint(new Vector3(0,0,z));
            ribbon.right=(eye.ScreenToWorldPoint(new Vector3(eye.pixelWidth,0,z))-ribbon.origin)/eye.pixelWidth;
            ribbon.up=(eye.ScreenToWorldPoint(new Vector3(0,eye.pixelHeight,z))-ribbon.origin)/eye.pixelHeight;
            for(int i=0;i<Bundles;i++)DrawBundle(pool[i],i);
            ribbon.Upload(routeMesh);
        }
        void DrawBundle(Bundle c,int index){
            var leader=c.leader;var s=c.members[0];var color=s.color;
            c.start/=c.members.Count;c.end/=c.members.Count;
            Vector3 target=eye.WorldToScreenPoint(c.end),start=eye.WorldToScreenPoint(c.start);
            c.label=new Vector2(-9999,-9999);
            if(target.z<.1f||start.z<.1f)return;
            float ui=Mathf.Clamp(eye.pixelHeight/900f,.86f,1.55f)*Mathf.Lerp(1,.79f,Mathf.InverseLerp(12,38,Bundles));
            Vector2 marker=target;
            for(int n=0;n<80;n++){
                bool conflict=false;for(int j=0;j<index;j++)if((pool[j].label-marker).sqrMagnitude<1350*ui*ui){conflict=true;break;}
                if(!conflict)break;
                float a=n*2.4f;
                marker=(Vector2)target+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*ui*(41+13*(n/6));
            }
            c.label=marker;
            var prev=(Vector2)start;
            int legs=Mathf.Max(1,leader.Path.Count);
            float phase=0;
            for(int i=0;i<legs;i++){
                Vector2 next=i==legs-1?marker:(Vector2)eye.WorldToScreenPoint(V(leader.Path[i].End));
                var dir=(next-prev).normalized;
                float length=Mathf.Min(5000,Vector2.Distance(next,prev));
                if(i==legs-1)length-=32*ui;
                float dash=19*ui;
                if(length>0){
                    Vector2 b=prev+dir*length;
                    ribbon.Dash(prev,b,5.5f*ui,phase/dash,(phase+length)/dash,color);
                }
                phase=Mathf.Repeat(phase+length,dash);
                if(i==legs-1){
                    if(dir.sqrMagnitude<.01f)dir=Vector2.up;
                    var perp=Vector2.Perpendicular(dir);
                    void Arrow(float w,Color hue){
                        var tip=next-dir*17*ui;
                        for(int j=-1;j<=1;j+=2)ribbon.Stroke(tip,tip+(-dir*13+perp*8*j)*ui,w*ui,hue);
                    }
                    Arrow(6.7f,shadow);Arrow(3.4f,color);
                }
                prev=next;
            }
            ribbon.Badge(marker,35.5f*ui,color);
            ribbon.Number(s.number,marker,ui*(s.number<10?3.12f:s.number<100?2.52f:Mathf.Min(1.75f,18f/(4*Mathf.Floor(Mathf.Log10(s.number))+3))),color);
        }
    }
}
