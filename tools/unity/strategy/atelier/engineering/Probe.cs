using System;
using System.Text.Json;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Fogvale {
    internal sealed partial class FortMesh {
        static List<object> Capture(VoxelWorld w, string name, bool terrain=false) {
            var quads=new List<object>();
            var points=new List<Vector3>();
            void Quad(int c,Vector3 a,Vector3 b,Vector3 m,Vector3 d){
                if(!float.IsFinite(a.x+a.y+a.z+b.x+b.y+b.z+m.x+m.y+m.z+d.x+d.y+d.z)||Vector3.Cross(b-a,d-a).magnitude<1e-6)throw new Exception("invalid quad");
                quads.Add(new object[]{c,a.x,a.y,a.z,b.x,b.y,b.z,m.x,m.y,m.z,d.x,d.y,d.z});
                points.Add(a);points.Add(b);points.Add(m);points.Add(d);
            }
            int maxVerts=0;
            for(int k=0;k<w.Across*w.Across;k++){
                var mesh=new FortMesh(1);
                mesh.Infrastructure(w,k);
                maxVerts=Math.Max(maxVerts,mesh.p.Count);
                for(int j=0;j<mesh.p.Count;j+=4){
                    var c=mesh.colors[j];
                    Quad(c.r<<16|c.g<<8|c.b,mesh.p[j],mesh.p[j+1],mesh.p[j+2],mesh.p[j+3]);
                }
            }
            int detail=quads.Count;
            Console.WriteLine($"{name} trim={detail} quads peak={maxVerts} vertices");
            if(name=="empty"||name=="crater"||name=="flat-open"||name=="demolished"||name=="closed"||name=="short-cut"||name=="low-cut"){
                if(detail!=0)throw new Exception(name+" unexpected trim");
                return quads;
            }
            if(detail==0)throw new Exception(name+" missing trim");
            if(name=="bore"&&points.Any(a=>Math.Abs(a.x)<2.5&&a.y<4-.001))throw new Exception("intruding portal");
            if(name=="ramp"&&points.Any(a=>Math.Abs(a.z)<1.4&&a.x>0&&a.y<1.1))throw new Exception("ramp filled");
            if(name=="broken"&&points.Any(a=>Math.Abs(a.x)<.499))throw new Exception("detached rigging");
            // The outer bracing penetrates the rock by 0.275m. Nothing from
            // the portal may reach past the centre of the first covered cell.
            if(name=="incline"&&points.Any(a=>Math.Abs(a.x)<5))throw new Exception("false interior portal");
            if(name=="field"&&points.Any(a=>Math.Abs(a.z)>9.51))throw new Exception("field bridge overflow");
            w.ExistingEdits((pt,f)=>{
                if(f.Empty)return;
                int c=f.Material==Fogvale.Block.Wood?wood:f.Material==Fogvale.Block.Iron?steel:stone;
                Vector3 V(float x,float z,bool top)=>new Vector3(pt.X+x,(float)(top?f.Top(pt.Y,x,z):f.Bottom(pt.Y,x,z)),pt.Z+z);
                var a=V(-.5f,-.5f,true);var b=V(-.5f,.5f,true);var d=V(.5f,-.5f,true);var m=V(.5f,.5f,true);
                var e=V(-.5f,-.5f,false);var g=V(-.5f,.5f,false);var h=V(.5f,-.5f,false);var i=V(.5f,.5f,false);
                Quad(c,a,b,m,d);Quad(c,e,h,i,g);Quad(c,a,d,h,e);Quad(c,b,a,e,g);Quad(c,m,b,g,i);Quad(c,d,m,i,h);
            });
            System.IO.File.WriteAllText(name+".json",JsonSerializer.Serialize(quads));
            return quads;
        }
        static void Benchmark(VoxelWorld w,string name){
            var mesh=new FortMesh(1);
            void Build(){
                for(int k=0;k<w.Across*w.Across;k++){
                    mesh.Infrastructure(w,k);
                    mesh.p.Clear();mesh.n.Clear();mesh.colors.Clear();mesh.uv.Clear();mesh.indices.Clear();
                }
            }
            for(int i=0;i<30;i++)Build();
            var samples=new double[100];
            long mem=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<samples.Length;i++){
                var a=System.Diagnostics.Stopwatch.GetTimestamp();
                Build();
                samples[i]=System.Diagnostics.Stopwatch.GetElapsedTime(a).TotalMilliseconds;
            }
            long cost=(GC.GetAllocatedBytesForCurrentThread()-mem)/samples.Length;
            Array.Sort(samples);
            Console.WriteLine($"{name} emission-only 4x32² median={samples[49]:F3} ms p95={samples[94]:F3} ms bytes={cost}");
        }
        static VoxelWorld Map(Func<int,int,int> height) {
            var cols=new Column[64*64];
            for(int x=-32;x<32;x++)for(int z=-32;z<32;z++)cols[(z+32)*64+x+32]=new Column(height(x,z),Fogvale.Block.Grass);
            return new VoxelWorld(64,64,cols);
        }
        static void Main(){
            var w=Map((x,z)=>Math.Abs(x)<10?-3:1);
            Capture(w,"empty");
            Benchmark(w,"empty");
            ProjectPlan Plan(ProjectKind k,int x,int z,int q,int r,Stock stock,int width=5,int thickness=1)=>Engineering.Plan(w,new ProjectRequest{Kind=k,Start=new Site(x,z,w.Top(x,z)),End=new Site(q,r,w.Top(q,r)),Material=stock,Width=width,Thickness=thickness},true);
            void Apply(ProjectPlan plan,bool rig=false){
                foreach(var op in plan.Actions){
                    var f=op.Value;var a=op.Point;
                    if(rig){
                        f=new Piece(f.Material,false,f.Kind,f.Grade,f.Hp,f.Shape,f.AlongX,f.Low,f.High,f.Thickness,Part.Deck);
                        if(Math.Abs(a.Z)==2)w.CableEdges[a]=(20,a.X+10,Math.Sign(a.Z));
                    }
                    w.Set(a.X,a.Y,a.Z,f);
                }
            }
            var plan=Plan(ProjectKind.Bridge,-10,0,10,0,Stock.Wood);
            Apply(plan,true);
            Capture(w,"bridge");
            Benchmark(w,"bridge");
            var initial=new VoxelWorld(w,true);
            var memory=new VoxelWorld(initial,false);
            foreach(var op in plan.Actions)if(op.Point.X==0)w.Set(0,op.Point.Y,op.Point.Z,Piece.Air);
            int damaged=Capture(w,"broken").Count;
            if(Capture(memory,"remembered").Count!=Capture(initial,"initial").Count)throw new Exception("leak");
            for(int z=-2;z<=2;z++)memory.RememberColumn(w,(z+32)*64+32,true);
            if(Capture(memory,"seen").Count!=damaged)throw new Exception("stale");
            foreach(var op in plan.Actions)w.Set(op.Point.X,op.Point.Y,op.Point.Z,Piece.Air);
            Capture(w,"demolished");
            w=Map((x,z)=>Math.Abs(z)<9?-4:1);
            Apply(Plan(ProjectKind.Bridge,0,9,0,-9,Stock.Metal,2));
            Capture(w,"field");
            w=Map((x,z)=>x<=-10?0:x>=10?6:-3);
            Apply(Plan(ProjectKind.Ramp,-10,0,10,0,Stock.Stone));
            Capture(w,"ramp");
            Benchmark(w,"ramp");
            w=Map((x,z)=>z>=10?0:z<=-10?6:-3);
            Apply(Plan(ProjectKind.Ramp,0,10,0,-10,Stock.Metal,12,3));
            Capture(w,"wide");
            Benchmark(w,"wide");
            w=Map((x,z)=>Math.Abs(z)<=5?7:0);
            Apply(Plan(ProjectKind.Tunnel,0,-6,0,6,Stock.Stone));
            Capture(w,"bore");
            Benchmark(w,"bore");
            for(int x=-2;x<=2;x++)for(int y=0;y<4;y++)for(int z=-5;z<=5;z++)w.Set(x,y,z,Fogvale.Block.Stone);
            Capture(w,"closed");
            w=Map((x,z)=>Math.Abs(x)<=5?7:0);
            for(int x=-5;x<=5;x++)for(int z=-2;z<=2;z++)for(int y=0;y<3;y++)w.Set(x,y,z,Piece.Air);
            Capture(w,"low-cut");
            w=Map((x,z)=>x==0?7:0);
            for(int z=-2;z<=2;z++)for(int y=0;y<4;y++)w.Set(0,y,z,Piece.Air);
            Capture(w,"short-cut");
            w=Map((x,z)=>Math.Abs(x)<=5?9:x>0?0:3);
            Apply(Plan(ProjectKind.Tunnel,6,0,-6,0,Stock.Stone));
            Capture(w,"incline");
            w=Map((x,z)=>6);
            for(int x=-5;x<=5;x++)for(int z=-4;z<=4;z++)for(int y=0;y<6;y++)w.Set(x,y,z,Piece.Air);
            Capture(w,"flat-open");
            w=Map((x,z)=>7);
            for(int x=-5;x<=5;x++)for(int z=-5;z<=5;z++)for(int y=-3;y<=7;y++)if(x*x+z*z+(y-4)*(y-4)<=24)w.Set(x,y,z,Piece.Air);
            Capture(w,"crater");
        }
    }
}
