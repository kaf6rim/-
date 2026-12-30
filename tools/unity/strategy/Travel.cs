using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Fogvale;
using static System.Math;

// Use the deployed field with all static footprints, but no opponents or
// simultaneous traffic. Each march has its own scheduler, search and sight.
public static class Travel
{
    static readonly string[] types={"rifle","car","tank","dozer","fighter"};
    static StreamWriter runs,trace;
    static int id;
    static string Pos(Place p)=>$"{p.X:R},{p.Y:R},{p.Z:R}";
    static void Trial(Army original,long seed,string land,int sides,string label,Place origin,Place target,
        string key,int ore=0,double build=0){
        var army=new Army(original.World);
        foreach(var box in original.Map.Barriers)army.Map.Register(box);
        var type=TrialRules.Find(key);var spec=type.Spec;
        var u=army.Spawn(spec,origin);
        var recon=new Recon(army.World);
        var start=u.Position;
        bool ok=army.Move(u,target);
        var resolved=u.Target??target;
        int tick=0;
        double path=0,firstMove=-1,sight=-1,range=-1,planning=0,turning=0,water=0;
        double best=start.Distance(target),next=0;
        double sec()=>tick*Engineering.Tick;
        void Sample(){
            var p=u.Position;var distance=p.Distance(target);best=Min(best,distance);
            if(sight<0&&sec()+1e-9>=next){
                recon.Source(p,spec.Height*.9,type.Sight);recon.Refresh();
                if(recon.At(target.I,target.J)==2)sight=sec();
                next+=TrialRules.VisionInterval;
            }
            if(type.Gun!=null&&distance<=type.Gun.Range&&range<0)range=sec();
            trace.WriteLine($"{id},{tick},{Pos(p)},{u.Heading:R},{u.State},{distance:R}");
        }
        id++;Sample();
        string result=ok?"timeout":"declined";
        while(ok&&sec()<(spec.Air?90:420)){
            var p=u.Position;
            if(u.State==Activity.Planning)planning+=Engineering.Tick;
            if(!spec.Air&&army.Map.Factor(p,spec)<1)water+=Engineering.Tick;
            army.Works.Tick();tick++;
            double step=p.Distance(u.Position);
            if(step>0&&firstMove<0)firstMove=sec();
            if(u.State==Activity.Turning)turning+=Engineering.Tick;
            path+=step;Sample();
            if(spec.Air){
                if(range>=0&&sight>=0){result="inRange";break;}
            }else if(u.Arrived&&u.Position.Distance(target)<.1){result="arrived";break;}
            else if(u.State==Activity.Blocked||u.State==Activity.Stranded){result=u.State.ToString();break;}
        }
        double direct=start.Distance(target);
        double detour=spec.Air||result!="arrived"?-1:path/direct;
        runs.WriteLine($"{id},{seed},{land},{army.World.Size},{sides},{label},{key},{spec.Speed:R},{Pos(start)},{Pos(target)},"+
            $"{Pos(resolved)},{direct:R},{path:R},{detour:R},{firstMove:F2},{sight:F2},{range:F2},{sec():F2},{planning:F2},{turning:F2},"+
            $"{water:F2},{best:R},{u.Plans},{ore},{build:F2},{result},{u.Reason}");
    }
    static void Field(long seed,string land,int size,int sides){
        Army Create(){
            var g=new MapGenerator(seed,land,size,640){OpposingBases=true,Factions=sides};
            var a=new Army(g.Generate());a.DeployRules();return a;
        }
        var a=Create();var w=a.World;var camps=w.Camps;
        var road=camps.Routes.OrderBy(r=>r.Length).First();
        Place At(int index){
            var point=road[index];return new Place(point.x,w.Top(point.x,point.z),point.z);
        }
        var mine=a.Scene.ExternalMines.OrderBy(m=>m.mine.Distance(a.Base)).First().mine;
        var goals=new[]{("mine",new Place(mine.I,w.Top(mine.I,mine.J),mine.J)),
            ("front",At(road.Length/2)),("battlefield",At(road.Length-5))};
        long initial=a.World.Revision;
        foreach(var (name,point) in goals)foreach(string key in types){
            // Tank contact can cut a lip. Don't let another trial inherit it.
            if(a.World.Revision!=initial){a=Create();initial=a.World.Revision;}
            Trial(a,seed,land,sides,name,a.Base,point,key);
        }
        Console.WriteLine($"{land} {seed} {sides}: {id} rows");
    }
    static void Crossing(){
        const int half=96;
        var cells=new Column[half*half*4];
        for(int z=-half;z<half;z++)for(int x=-half;x<half;x++)
            cells[(z+half)*half*2+x+half]=new Column(Abs(x)<=3&&Abs(z)<=61?-5:0,Block.Grass);
        var world=new VoxelWorld(2*half,512,cells);
        for(int x=-3;x<=3;x++)for(int z=-61;z<=61;z++)world.Water.SetSource(x,-1,z);
        world.Water.Settle();
        var a=new Army(world);a.OpenWorksFixture();
        var start=new Place(-25,0,0);var goal=new Place(25,0,0);
        void Send(string label,int spent=0,double build=0){
            foreach(var key in types.Take(4))Trial(a,0,"controlled",2,label,start,goal,key,spent,build);
        }
        Send("river");
        for(int z=-2;z<=2;z++)a.Spawn(TrialRules.Find(z==0?"dozer":"worker").Spec,new Place(-18,0,z));
        foreach(int x in new[]{-6,6})a.Spawn(TrialRules.Find("scout").Spec,new Place(x,0,-6));
        a.Battle.Observe();
        var req=new ProjectRequest{Kind=ProjectKind.Bridge,Width=6,Grade=Grade.Normal,Material=Stock.Wood,
            Start=new Site(-10,0),End=new Site(10,0),Crew=5};
        var sim=a.Works;
        var job=sim.Create(req,sim.Preview(req));
        while(!job.Terminal&&sim.Time<300)sim.Tick();
        if(job.State!=ProjectState.Completed||job.Spent!=job.Plan.Cost)
            throw new InvalidOperationException("Bridge "+job.State+" "+job.Reason);
        Send("bridge",job.Spent,sim.Time);
    }
    public static void Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var csv=runs=File.CreateText(Path.Combine(args[0],"runs.csv"));csv.AutoFlush=true;
        using var trajectories=trace=File.CreateText(Path.Combine(args[0],"tracks.csv"));
        csv.WriteLine("trial,seed,terrain,size,factions,route,unit,speed,x0,y0,z0,x1,y1,z1,rx,ry,rz,direct,path,detour,firstMove,sight,range,seconds,planning,turning,water,minDistance,plans,ore,build,result,reason");
        trace.WriteLine("trial,tick,x,y,z,heading,state,remaining");
        Crossing();
        Field(7,"mountains",512,2);
        Field(38,"plains",512,3);
        Field(101,"mixed",512,4);
        Field(7,"lake",512,2);
        Field(3521958119,"canyon",1024,5);
        Field(3932389379,"plains",1024,6);
    }
}
