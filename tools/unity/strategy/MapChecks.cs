using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Diagnostics;
using Fogvale;

public static class MapChecks
{
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static void Measure(StreamWriter csv,long seed,string land,int size,int n,bool march){
        var t=Stopwatch.StartNew();
        var gen=new MapGenerator(seed,land,size,640){OpposingBases=true,Factions=n};
        var w=gen.Generate();
        long generation=t.ElapsedMilliseconds;var a=new Army(w);a.DeployRules();t.Stop();
        var c=w.Camps;var s=a.Scene;var b=a.Battle;
        Check(c.Sites.Length==n&&b.Teams.Length==n&&b.Teams.All(f=>f.Sites.Count==7),"incomplete roster");
        Check(b.Teams.All(f=>c.Mines.Contains(f.Mine))&&c.Mines.Distinct().Count()==c.Mines.Count,"mine indexing");
        var origins=c.Sites.Select(p=>p.At(w)).ToArray();
        double gap=origins.Min(p=>origins.Where(q=>!q.Equals(p)).Min(p.Distance));
        Check(gap>=112,"short separation");
        foreach(var road in c.Routes){
            Place At(int k)=>new Place(road[k].x,w.Top(road[k].x,road[k].z),road[k].z);
            for(int i=1;i<road.Length;i++)foreach(var spec in new[]{Roster.worker,Roster.tank,Roster.car,Roster.apc,Roster.dozer})
                Check(a.Map.Sweep(At(i-1),At(i),spec),"closed trunk road "+At(i)+" "+spec.Key);
        }
        foreach(var span in s.Spans)
            Check(a.Map.Sweep(span.start,span.end,Roster.worker)&&a.Map.Sweep(span.start,span.end,Roster.car),"bad span "+span.start);
        var mines=s.ExternalMines;
        var nearest=origins.Select(p=>mines.Min(m=>p.Distance(m.mine))).ToArray();
        Check(nearest.All(d=>d>=45&&d<=92),"missing local expansion");
        int maxFill=0;
        // Isolated site quotes use spawned observers around the perimeter.
        // Route sweeps and the separate first-worker march use the real map.
        foreach(var node in mines){
            var m=node.mine;var ground=new Place(m.I,w.Top(m.I,m.J),m.J);
            Check(a.Map.Sweep(node.approach,ground,Roster.worker),"mine approach obstructed "+m);
            foreach(int side in new[]{-1,1}){
                int x=m.I+6*side;
                a.Spawn(TrialRules.Find("scout").Spec,new Place(x,w.Top(x,m.J),m.J));
            }
        }
        b.Observe();
        foreach(var node in mines){
            var m=node.mine;var q=b.PreviewBuild(Facility.Extractor,m.I,m.J,Grade.Normal);
            Check(q.Error=="","mine "+m+" "+q.Error);
            maxFill=Math.Max(maxFill,q.Fill);
        }
        int builtTick=0;
        if(march){
            var u=a.Units[0];var m=mines[0].mine;
            var q=b.PreviewBuild(Facility.Extractor,m.I,m.J,Grade.Normal);var goal=q.Crew[0].goal;
            Check(a.Move(u,goal),"worker move refused");
            while(!u.Arrived&&a.Works.Time<90)a.Works.Tick();
            Check(u.Position.Distance(goal)<.25,"worker could not reach "+goal+" "+u.Position);
            a.SelectedCrew.Add(u.Id);
            Check(b.Build(Facility.Extractor,m.I,m.J,Grade.Normal),b.Message);
            var p=b.Posts.Last();
            double deadline=a.Works.Time+p.Duration+15; // Includes terrain-specific single-worker fill.
            while(!p.Live&&a.Works.Time<deadline)a.Works.Tick();
            Check(p.Live&&p.Kind==Facility.Extractor&&p.Side==0&&p.At.I==m.I&&p.At.J==m.J,
                $"unfinished extractor duration={p.Duration} remaining={p.Remaining} worker={u.State} location={u.Position}");
            builtTick=(int)Math.Round(a.Works.Time/Engineering.Tick);
        }
        var bridges=s.Spans.Count(r=>r.kind==ProjectKind.Bridge);
        var tunnels=s.Spans.Count(r=>r.kind==ProjectKind.Tunnel);
        csv.WriteLine($"{seed},{land},{size},{n},{gen.LayoutPass},{generation},{t.ElapsedMilliseconds},{gap:F2},{c.Mines.Count},{nearest.Min():F2},{nearest.Max():F2},{maxFill},{builtTick},{bridges},{s.Spans.Count-bridges-tunnels},{s.Wrecks},{s.ShellHoles},{s.BrokenRoad},{tunnels}");
    }
    public static void Run(string dir,bool sweep){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var csv=File.CreateText(Path.Combine(dir,"maps.csv"));csv.AutoFlush=true;
        using var err=File.CreateText(Path.Combine(dir,"exceptions.txt"));err.AutoFlush=true;
        csv.WriteLine("seed,terrain,size,factions,layoutPass,generationMs,deployTotalMs,minSeparation,mines,minExpansion,maxExpansion,maxFill,firstExtractorTick,bridges,ramps,largeRuins,craters,roadScars,tunnels");
        int ok=0,bad=0;
        void Case(long seed,string land,int size,int count,bool march){
            try{Measure(csv,seed,land,size,count,march);ok++;}
            catch(Exception ex){err.WriteLine($"{seed} {land} {size} {count} {ex}");bad++;}
        }
        foreach(int n in new[]{2,3,4,5,6})Case(7,"mountains",n<=4?512:1024,n,true);
        Case(38,"plains",512,3,true);Case(101,"mixed",512,4,true);
        Case(3521958119,"canyon",1024,5,true);Case(3932389379,"plains",1024,6,true);
        if(sweep)foreach(int size in new[]{512,1024})foreach(var land in new[]{"mountains","mixed","lake","canyon","plains"})
            foreach(int seed in new[]{7,38,101})Case(seed,land,size,size==512?4:6,false);
        foreach(int size in new[]{512,1024}){
            var oversize=new MapGenerator(7,"mountains",size,640){OpposingBases=true,Factions=size==512?5:7};
            try{oversize.Generate();throw new Exception("unsupported faction count accepted");}
            catch(ArgumentOutOfRangeException ex)when(ex.ParamName=="Factions"){}
        }
        Console.WriteLine($"Maps {ok} passed, {bad} failed. 2 unsupported populations rejected.");
        Check(bad==0,"See exceptions.txt");
    }
}
