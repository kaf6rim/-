using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
using System.Collections.Generic;
using Fogvale;

// One isolated copy of a deployed strategic map for each strike. Audits
// post-deployment geometry; no unit receives the survey routes as commands.
static class TrafficSpans {
    // If the real bounded planner gives up, independently flood integer-centred
    // support cells from both ends. A meeting is a constructive detour witness.
    // Missing this graph still does not exclude all continuous or off-grid paths.
    static bool GridBypass(Passage map,Place origin,Place goal){
        var marks=new Dictionary<Place,bool>{{origin,false},{goal,true}};
        var from=new Queue<Place>();from.Enqueue(origin);
        var to=new Queue<Place>();to.Enqueue(goal);
        while(from.Count>0&&to.Count>0){
            bool backward=from.Count>to.Count;
            var q=backward?to:from;
            var at=q.Dequeue();
            for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++){
                int x=at.I+dx,z=at.J+dz;
                if(dx==0&&dz==0||!map.World.Inside(x,z))continue;
                foreach(var h in map.World.Surfaces(x,z)){
                    if(Math.Abs(h-at.Y)>2.03)continue;
                    var next=new Place(x,h,z);
                    bool seen=marks.TryGetValue(next,out var mark);
                    if(seen&&mark==backward)continue;
                    if(!(backward?map.Sweep(next,at,Roster.worker):map.Sweep(at,next,Roster.worker)))continue;
                    if(seen)return true;
                    marks.Add(next,backward);q.Enqueue(next);
                }
            }
        }
        return false;
    }
    static (double length,string status,int expanded,int ticks) TryRoute(Army a,Place origin,Place goal){
        var route=new Route(a.Map,Roster.worker,origin,goal);
        int ticks=0;
        do{ticks++;}while(!route.Advance(16));
        if(route.Path.Count==0)return (-1,GridBypass(a.Map,origin,goal)?"gridOnly":"missing",route.Expanded,ticks);
        double length=0;
        foreach(var leg in route.Path){
            if(!a.Map.Sweep(origin,leg.End,Roster.worker))
                throw new InvalidOperationException("Route includes an impassable segment");
            length+=origin.Distance(leg.End);origin=leg.End;
        }
        return (length,ticks*16<=25000?"found":"extended",route.Expanded,ticks);
    }
    static int Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        string root=args[0];
        if(Directory.Exists(root))throw new IOException("Select unused output");
        Directory.CreateDirectory(root);
        var cases=new (string land,long seed)[]{
            ("plains",38),("mountains",7),("mixed",101),("canyon",3521958119),("lake",7),
            ("plains",17),("mountains",66),("mixed",81),("canyon",93),("lake",101)};
        var gun=TrialRules.Find("bomber").BombWeapon;
        int errors=0;
        Parallel.ForEach(cases,new ParallelOptions {MaxDegreeOfParallelism=4},pair=>{
            string key=pair.land+"-"+pair.seed;
            using var rows=File.CreateText(Path.Combine(root,key+".csv"));
            rows.WriteLine("land,seed,bridges,index,x,z,span,workerBefore,carBefore,workerAfter,carAfter,afterPath,status,deckRemoved,trunkBefore,trunkAfter,approachesBefore,approachesAfter,expanded,ticks16");
            try {
                Army Load(){
                    var g=new MapGenerator(pair.seed,pair.land,512,640){OpposingBases=true,Factions=2};
                    var a=new Army(g.Generate());a.DeployRules();return a;
                }
                var a=Load();
                var spans=a.Scene.Spans.Where(s=>s.kind==ProjectKind.Bridge).ToArray();
                if(spans.Length==0)rows.WriteLine($"{pair.land},{pair.seed},0,-1,,,,,,,,,none,,,,,,,");
                for(int i=0;i<spans.Length;i++){
                    if(i>0)a=Load();
                    var (kind,start,end)=spans[i];
                    var map=a.Map;var w=a.World;
                    int x=Place.Cell((start.X+end.X)/2),z=Place.Cell((start.Z+end.Z)/2);
                    var center=w.Shapes(x,z).Single(q=>q.value.Kind==ProjectKind.Bridge);
                    var impact=new Place(x,center.value.Top(center.row),z);
                    bool Trunk(){
                        Place Ground((int x,int z) p)=>new Place(p.x,w.Top(p.x,p.z),p.z);
                        foreach(var path in w.Camps.Routes)
                            for(int r=1;r<path.Length;r++)
                                if(!map.Sweep(Ground(path[r-1]),Ground(path[r]),Roster.tank))return false;
                        return true;
                    }
                    bool Mines()=>a.Scene.ExternalMines.All(m=>map.Sweep(m.approach,
                        new Place(m.mine.I,w.Top(m.mine.I,m.mine.J),m.mine.J),Roster.worker));
                    bool worker=map.Link(start,end,Roster.worker),car=map.Link(start,end,Roster.car);
                    bool trunk=Trunk(),mines=Mines();
                    a.Battle.Bomb(impact,gun.Damage,gun.Radius);
                    w.Water.Settle();
                    bool workerAfter=map.Link(start,end,Roster.worker),carAfter=map.Link(start,end,Roster.car);
                    var result=TryRoute(a,start,end);
                    bool gone=w.Get(x,center.row,z).Empty,remaining=Trunk(),access=Mines();
                    rows.WriteLine($"{pair.land},{pair.seed},{spans.Length},{i},{x},{z},{start.Distance(end):F2},{worker},{car},{workerAfter},{carAfter},{result.length:F2},{result.status},{gone},{trunk},{remaining},{mines},{access},{result.expanded},{result.ticks}");
                    if(!worker||!car||!gone||!trunk||!mines||!remaining||!access||
                       args.Contains("--require-detours")&&(workerAfter||carAfter||result.length<0))
                        System.Threading.Interlocked.Increment(ref errors);
                }
                Console.WriteLine(key+" bridges="+spans.Length);
            }catch(Exception ex){
                System.Threading.Interlocked.Increment(ref errors);
                File.WriteAllText(Path.Combine(root,key+".fail.txt"),ex.ToString());
                Console.Error.WriteLine(key+" failed "+ex.Message);
            }
        });
        return errors==0?0:1;
    }
}
