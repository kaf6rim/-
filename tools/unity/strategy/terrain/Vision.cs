using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using Fogvale;

// Offline test rig. It uses the simulator's own per-faction mask and public
// grid, with friend-only calls to separate geometric tests from unit orders.
static class Vision
{
    const double Marker=1.45;
    static string[] representatives={"rifle","apc","fighter","car","spotter"};
    static VoxelWorld Surface(string name,int n=320){
        var cells=new Column[n*n];
        for(int z=-n/2;z<n/2;z++)for(int x=-n/2;x<n/2;x++){
            double r=Sqrt(x*x+z*z);
            int h=name switch{
                "mountain" => 40+(int)Max(0,26-.53*r),
                "ridge" => x>=11&&x<=14?62:40,
                "canyon" => Abs(x)<=9?40:67,
                "river" => 40+(int)Min(28,Max(0,Abs(z-14)-7)*.54),
                "mixed" => 55+(int)Round(Sin((x+z*.35)/9)*8+Cos((x*.6-z)/13)*7),
                "wall"=> x>=6&&x<=7?47:40,
                "notch"=> Abs(x)>=3&&x+z==13?62:40,
                "spike"=>x==3&&z==1?53:40,
                _=>40
            };
            var wet=name=="river"&&Abs(z-14)<=4;
            cells[(z+n/2)*n+x+n/2]=new Column(wet?37:h,Block.Grass,water:wet?40:Column.Dry);
        }
        return new VoxelWorld(n,512,cells);
    }
    // Independent two-axis DDA. Test the complete chord through each 1 m
    // column against the lower end of its ray interval. Corner tangency is
    // excluded. Only used on closed, piecewise constant test surfaces.
    static bool Clear(VoxelWorld w,int x,int z,double eye,double target,int px=0,int pz=0){
        int a=0,b=0;
        double t=0;
        while(true){
            double tx=x==0?double.PositiveInfinity:(Abs(a)+.5)/Abs(x);
            double tz=z==0?double.PositiveInfinity:(Abs(b)+.5)/Abs(z);
            double u=Min(1,Min(tx,tz));
            double y=eye+(target-eye)*(target>eye?t:u);
            if(y+1e-8<Max(w.Top(a+px,b+pz),w.WaterTop(a+px,b+pz)))return false;
            if(u>=1)return true;
            if(tx<=tz)a+=Sign(x);
            if(tz<=tx)b+=Sign(z);
            t=u;
        }
    }
    static void Natural(string output,double slope){
        using var sw=new StreamWriter(Path.Combine(output,"natural.csv"));
        sw.WriteLine("land,seed,side,role,lift,base,lit,truth,leaks,misses");
        foreach(var (land,seed) in new[]{("plains",38L),("mountains",7L),("mixed",101L),
            ("canyon",3521958119L),("lake",7L)}){
            var gen=new MapGenerator(seed,land,512,640){Factions=2,OpposingBases=true};
            var w=gen.Generate();var info=new Recon(w);
            for(int side=0;side<2;side++){
                var home=w.Camps.Sites[side].At(w);
                foreach(string key in representatives){
                    var unit=TrialRules.Find(key);double lift=unit.Spec.Altitude;
                    var p=new Place(home.I,home.Y+lift,home.J);
                    double height=unit.Spec.Height*.9,eye=p.Y+height;
                    int range=unit.Sight,r=range+18;
                    Run(w,info,p,height,range);
                    int truth=0,leaks=0,misses=0;
                    for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++){
                        int tx=p.I+x,tz=p.J+z;
                        if(!w.Inside(tx,tz))continue;
                        double d=Sqrt(x*x+z*z);
                        bool lit=info.At(tx,tz)==2;
                        double y=Max(w.Top(tx,tz),w.WaterTop(tx,tz)),aim=y+Marker;
                        double cap=slope<0?range+Max(-range*.32,Min(Min(18,range/3),(p.Y-y)*.62)):
                            range+Max(-1,Min(Min(14,range/4),slope*(eye-aim)));
                        bool actual=d<=cap&&Clear(w,x,z,eye,aim,p.I,p.J);
                        if(lit&&!actual)leaks++;
                        if(!lit&&actual)misses++;
                        if(actual)truth++;
                    }
                    sw.WriteLine($"{land},{seed},{side},{key},{lift},{range},{info.Lit.Count},{truth},{leaks},{misses}");
                }
            }
        }
    }
    static void Run(VoxelWorld w,Recon info,Place p,double height,int range){
        info.Source(p,height,range);info.Refresh();
    }
    static void Map(string output,double slope){
        using var sw=new StreamWriter(Path.Combine(output,"areas.csv"));
        sw.WriteLine("land,role,lift,eye,base,lit,farthest,truth,leaks,misses,behind,outside,occluded");
        foreach(var land in new[]{"plain","mountain","ridge","canyon","river","mixed","notch","spike"}){
            var w=Surface(land);var info=new Recon(w);
            foreach(string key in representatives){
                var unit=TrialRules.Find(key);
                foreach(int lift in new[]{0,12,40,192}){
                    var p=new Place(0,w.Top(0,0)+lift,0);
                    double height=unit.Spec.Height*.9,eye=p.Y+height;
                    int range=unit.Sight,r=range+18;
                    Run(w,info,p,height,range);
                    double farthest=0;
                    int truth=0,leaks=0,misses=0,behind=0,outside=0;
                    for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++){
                        double d=Sqrt(x*x+z*z);
                        bool lit=info.At(x,z)==2;
                        double y=Max(w.Top(x,z),w.WaterTop(x,z)),aim=y+Marker;
                        double cap=slope<0?range+Max(-range*.32,Min(Min(18,range/3),(p.Y-y)*.62)):
                            range+Max(-1,Min(Min(14,range/4),slope*(eye-aim)));
                        bool actual=d<=cap&&Clear(w,x,z,eye,aim);
                        if(lit){
                            farthest=Max(d,farthest);
                            if(!actual)leaks++;
                            if(d>cap)outside++;
                            if(x>14&&Abs(z)<2)behind++;
                        }else if(actual)misses++;
                        if(actual)truth++;
                    }
                    sw.WriteLine($"{land},{key},{lift},{eye:F2},{range},{info.Lit.Count},{farthest:F3},{truth},{leaks},{misses},{behind},{outside},{leaks-outside}");
                }
            }
        }
    }
    static void Cache(string output){
        // Compare reused masks to a fresh scan while successive shifts, erasures
        // and block replacements invalidate different combinations of sources.
        const int n=128;
        var w=Surface("mixed",n);
        var cached=new Recon(w);
        var rng=new Random(734);
        var pos=new (int x,int z)[]{(-63,-60),(-32,1),(5,17),(54,55),(17,-21)};
        using var sw=new StreamWriter(Path.Combine(output,"cache.csv"));
        sw.WriteLine("step,observers,lit,revision,mismatches");
        var seen=new bool[n*n];
        for(int step=0;step<96;step++){
            int from=step%6,amount=step%11==0?0:step%7==1?3:5;
            int x=rng.Next(-64,64),z=rng.Next(-64,64);
            if(from==0)pos[step%5]=(x,z);
            if(from>=2){
                int top=(int)w.Top(x,z);
                if(from==2)w.Dig(x,top-1,z);
                else for(int y=top;y<top+5;y++)w.Set(x,y,z,Block.Stone);
            }
            var fresh=new Recon(w);
            for(int slot=0;slot<amount;slot++){
                var pt=pos[slot];
                var troop=TrialRules.Find(representatives[slot]);
                var where=new Place(pt.x,w.Top(pt.x,pt.z)+troop.Spec.Altitude,pt.z);
                cached.Source(where,.9*troop.Spec.Height,troop.Sight);
                fresh.Source(where,.9*troop.Spec.Height,troop.Sight);
            }
            cached.Refresh();fresh.Refresh();
            int mismatches=0;
            for(int i=0;i<n*n;i++){
                bool lit=fresh.State[i]==2;
                if(cached.State[i]!=(lit?2:seen[i]?1:0)||lit&&
                    (cached.Surface[i]!=fresh.Surface[i]||cached.Water[i]!=fresh.Water[i]))mismatches++;
                if(lit)seen[i]=true;
            }
            sw.WriteLine($"{step},{amount},{cached.Lit.Count},{cached.Revision},{mismatches}");
            if(mismatches!=0)throw new InvalidOperationException("stale observation on step "+step);
        }
    }
    static void Dynamic(string output){
        using var sw=new StreamWriter(Path.Combine(output,"changes.csv"));
        sw.WriteLine("case,probe,state,expected,revision");
        var w=Surface("wall");var info=new Recon(w);
        void Probe(string id,int expect,int x=13,int y=40,int start=0){
            Run(w,info,new Place(start,y,0),1.71,28);
            sw.WriteLine($"{id},{x},{info.At(x,0)},{expect},{info.Revision}");
        }
        Probe("ridge",0);
        for(int x=6;x<=7;x++)for(int z=-1;z<=1;z++)for(int y=40;y<47;y++)w.Dig(x,y,z);
        Probe("excavate",2);
        foreach(int z in new[]{-1,0,1})for(int y=40;y<45;y++)
            w.Set(6,y,z,new Piece(Block.Cobble,false,ProjectKind.Fill,Grade.Normal,240));
        Probe("fill",1);
        for(int y=40;y<45;y++)w.Dig(6,y,0);
        Probe("reopen",2);
        w.Set(6,46,0,new Piece(Block.Wood,false,ProjectKind.Bridge,Grade.Normal,120,Shape.Slab,true,46,46,.25,Part.Deck));
        Probe("slab",1);
        Probe("slabUnderObserver",1,6,40,6);
        w.Dig(6,46,0);
        Probe("slabGone",2);
        w.Set(6,40,0,new Piece(Block.Cobble,false,ProjectKind.Ramp,Grade.Normal,240,Shape.Ramp,true,42,43,0));
        Probe("ramp",1);
        w.Dig(6,40,0);
        for(int x=5;x<=8;x++)for(int y=40;y<49;y++)w.Set(x,y,0,Block.Stone);
        Probe("tunnelBefore",1);
        for(int x=5;x<=8;x++)for(int y=40;y<=43;y++)w.Dig(x,y,0);
        Probe("tunnelLayer",1);
        Probe("insideRoof",1,6,40,6);
        for(int x=5;x<=8;x++)for(int y=44;y<49;y++)w.Dig(x,y,0);
        Probe("roofGone",2);
        // A distant mutation must not pollute a local observer's last mask.
        w.Set(146,42,3,Block.Stone);
        Probe("distantEdit",2);
        info.Refresh();
        sw.WriteLine($"withdraw,13,{info.At(13,0)},1,{info.Revision}");
    }
    static void Perf(string output){
        using var sw=new StreamWriter(Path.Combine(output,"perf.csv"));
        sw.WriteLine("land,count,pattern,p50_ms,p95_ms,allocated_bytes_per_refresh,lit");
        var roster=Enumerable.Range(0,192).Select(i=>TrialRules.Find(
            i%48==0?"spotter":i%17==1?"car":i%5==2?"apc":"rifle")).ToArray();
        foreach(string land in new[]{"plain","mixed"}){
            var w=Surface(land,512);
            foreach(int count in new[]{24,192}){
                var info=new Recon(w);
                foreach(string pattern in new[]{"still","single","moving","farEdit","nearEdit"}){
                    var times=new double[40];
                    long bytes=0;
                    for(int k=-16;k<times.Length;k++){
                        int shift=k&1;
                        if(pattern.EndsWith("Edit")){
                            int col=pattern=="farEdit"?249:8;
                            if(shift==0)w.Set(col,82,0,Block.Stone);
                            else w.Dig(col,82,0);
                        }
                        long before=GC.GetAllocatedBytesForCurrentThread();
                        long start=Stopwatch.GetTimestamp();
                        for(int i=0;i<count;i++){
                            var u=roster[i];
                            int x=(i*37%201)-100+((pattern=="moving"||pattern=="single"&&i==0)?shift:0),z=(i*53%197)-98;
                            var p=new Place(x,w.Top(x,z)+u.Spec.Altitude,z);
                            info.Source(p,u.Spec.Height*.9,u.Sight);
                        }
                        info.Refresh();
                        if(k>=0){
                            times[k]=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
                            bytes+=GC.GetAllocatedBytesForCurrentThread()-before;
                        }
                    }
                    Array.Sort(times);
                    sw.WriteLine($"{land},{count},{pattern},{times[19]:F4},{times[37]:F4},{bytes/40},{info.Lit.Count}");
                }
            }
        }
    }
    static void Roles(string output){
        var w=Surface("plain");var info=new Recon(w);
        using var sw=new StreamWriter(Path.Combine(output,"roles.csv"));
        sw.WriteLine("role,sight,gun,referenceCells,nominalCells,highCells,highReach");
        foreach(var t in TrialRules.Units){
            var p=new Place(0,40,0);int b=t.Sight;
            double maxGun=Max(t.Gun?.Range??0,t.Second?.Range??0);
            if(b<=maxGun)throw new InvalidOperationException(t.Spec.Key+": sight <= gun");
            Run(w,info,p,Marker,b);int reference=info.Lit.Count;
            Run(w,info,new Place(0,40+t.Spec.Altitude,0),.9*t.Spec.Height,b);int normal=info.Lit.Count;
            Run(w,info,new Place(0,232,0),.9*t.Spec.Height,b);
            int reach=Enumerable.Range(0,150).Last(x=>info.At(x,0)==2);
            sw.WriteLine($"{t.Spec.Key},{b},{maxGun},{reference},{normal},{info.Lit.Count},{reach}");
        }
    }
    static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if(args.Length<2)throw new ArgumentException("Expected unused output path and slope (-1 baseline).");
        string dir=args[0];
        if(Directory.Exists(dir))throw new IOException("Output exists");
        Directory.CreateDirectory(dir);
        var slope=double.Parse(args[1]);
        Roles(dir);Dynamic(dir);Cache(dir);Map(dir,slope);Natural(dir,slope);
        if(args.Length<3)Perf(dir);
        Console.WriteLine("Wrote "+dir);
    }
}
