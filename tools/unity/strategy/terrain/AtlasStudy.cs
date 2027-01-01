using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Globalization;
using static System.Math;
using Fogvale;

// Post-deployment measurement. Never consumed by a commander.
static class AtlasStudy {
    static readonly string[] lands={"plains","mountains","mixed","canyon","lake"};
    static readonly long[,] seeds={{38,7,101,3521958119,7},{17,66,81,93,101},{7,38,38,38,38},{101,101,7,7,17}};
    static void Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        string dir=args[0]; if(Directory.Exists(dir))throw new IOException("Use a new directory");
        Directory.CreateDirectory(dir);
        int count=int.Parse(args[1]);
        var failures=new List<string>();
        Parallel.For(args.Length>3?int.Parse(args[3]):0,count,new ParallelOptions{MaxDegreeOfParallelism=int.Parse(args[2])},id=>{
            int k=id%5,group=id/5,sides=group==4?4:group==5?6:2,size=sides>4?512*2:512;
            string land=lands[k];long seed=group>=6?2000+id*113:seeds[group%4,k];
            string tag=$"{id:D2}-{land}-{seed}";
            try{Run(id,dir+"/"+tag,seed,land,size,sides,args.Contains("original"));Console.WriteLine(tag);}
            catch(Exception ex){lock(failures)failures.Add(tag+" "+ex);Console.WriteLine("FAIL "+tag+" "+ex.Message);}
        });
        File.WriteAllLines(dir+"/failures.txt",failures);
        foreach(string kind in new[]{"sites","ore","links","rings"}){
            var files=Directory.GetFiles(dir,"*-"+kind+".csv").OrderBy(s=>s).ToList();
            File.WriteAllLines(dir+"/"+kind+".csv",files.SelectMany((p,i)=>File.ReadLines(p).Skip(i==0?0:1)));
        }
        if(failures.Count>0)Environment.ExitCode=1;
    }

    static void Run(int id,string name,long seed,string land,int size,int n,bool original){
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var gen=new MapGenerator(seed,land,size,640){Factions=n,OpposingBases=true};
        if(original)typeof(MapGenerator).GetProperty("OriginalMap")?.SetValue(gen,true);
        var w=gen.Generate();var army=new Army(w);army.DeployRules();clock.Stop();
        var homes=w.Camps.Sites.Select(s=>s.At(w)).ToArray();
        var mines=army.Scene.ExternalMines;
        var stats=new List<string>{"id,seed,terrain,size,n,side,x,z,y,hqx,hqz,startx,startz,pass,ms,intel,workerExits,tankExits,trunk,spans,closestSpan,flatLots,localTpi,midTpi,midBarrier,midWater,midOpen,midHigh,midGully,roadNeck"};
        var ore=new List<string>{"id,side,mine,x,z,y,approachX,approachZ,fill,direct,route,seconds,segments,works,initialLit"};
        var links=new List<string>{"id,side,to,straight,rise,workerRoute,workerSec,tankTrunk,sampledNecks"};
        var rings=new List<string>{"id,side,ring,sector,cells,tpi,slope,relief,water,open,high,gully,blocked,space"};
        Place Ground(int x,int z)=>new Place(x,w.Top(x,z),z);
        (double d,double t,int segments,int works) Travel(Place start,Place goal){
            var path=new Route(army.Map,Roster.worker,start,goal);
            while(!path.Advance(1000)){}
            if(path.Path.Count==0)return (-1,-1,0,0);
            double d=0,time=0;var a=start;int works=0;
            foreach(var leg in path.Path){
                var b=leg.End;double dist=a.Distance(b);int steps=Max(1,(int)Ceiling(dist*4));
                for(int k=0;k<steps;k++){
                    double t=(k+.5)/steps;
                    var p=army.Map.Ground(a.X+t*(b.X-a.X),a.Z+t*(b.Z-a.Z),a.Y+t*(b.Y-a.Y));
                    time+=dist/steps/army.Map.Factor(p,Roster.worker)/Roster.worker.Speed;
                    if(w.Get(p.I,(int)Ceiling(p.Y)-1,p.J).Kind!=ProjectKind.None)works++;
                }
                d+=dist;a=b;
            }
            return (d,time,path.Path.Count,works);
        }
        bool Room(int x,int z){
            int lo=int.MaxValue,hi=int.MinValue,sum=0;
            for(int i=x-4;i<=x+4;i++)for(int j=z-4;j<=z+4;j++){
                if(!w.Inside(i,j)||w.WaterTop(i,j)!=Column.Dry||army.Map.Protected(i,j))return false;
                int y=(int)w.Top(i,j);
                var p=w.Get(i,y-1,j);
                if(!p.Natural&&p.Kind!=ProjectKind.Fill)return false;
                lo=Min(lo,y);hi=Max(hi,y);sum+=y;
                if(hi-lo>TrialRules.MaxRelief)return false;
            }
            return hi*81-sum<=TrialRules.MaxFill&&!w.Camps.Mines.Exists(m=>Abs(m.I-x)<=8&&Abs(m.J-z)<=8);
        }
        var lengths=new double[n];var necks=new int[n];
        for(int r=0;r<n-1;r++){
            var road=w.Camps.Routes[r];
            for(int i=1;i<road.Length;i++){
                var p=road[i-1];var q=road[i];
                Place a=Ground(p.x,p.z),b=Ground(q.x,q.z);
                if(!army.Map.Sweep(a,b,Roster.tank))throw new Exception("Tank road closed");
                lengths[r+1]+=a.Distance(b);
                int dx=Sign(p.z-q.z)*5,dz=Sign(q.x-p.x)*5;
                bool Bypass(int sign)=>army.Map.Sweep(Ground(p.x+sign*dx,p.z+sign*dz),Ground(q.x+sign*dx,q.z+sign*dz),Roster.tank);
                if(!Bypass(1)&&!Bypass(-1))necks[r+1]++;
            }
        }
        for(int side=0;side<n;side++){
            var home=homes[side];var team=army.Battle.Teams[side];var hq=team.Get(Facility.Command).At;
            int exits=0,armor=0,lots=0;
            for(int t=0;t<16;t++){
                int x=home.I+(int)Round(24*Cos(t*PI/8)),z=home.J+(int)Round(24*Sin(t*PI/8));
                if(army.Map.Sweep(home,Ground(x,z),Roster.worker))exits++;
                if(army.Map.Sweep(home,Ground(x,z),Roster.tank))armor++;
            }
            var bins=new CellStats[3,9];
            for(int h=0;h<3;h++)for(int s=0;s<9;s++)bins[h,s]=new CellStats();
            for(int z=w.MinXZ;z<=w.MaxXZ;z+=4)for(int x=w.MinXZ;x<=w.MaxXZ;x+=4){
                int dx=x-home.I,dz=z-home.J;
                double d=Sqrt(dx*dx+dz*dz);
                int ring=d<=40?0:d<=112?1:2;
                int sector=(int)Floor((Atan2(dz,dx)+PI*2+PI/8)/(PI/4))%8;
                double v=w.Top(x,z),delta=v-home.Y;
                double sx=w.Top(Min(w.MaxXZ,x+2),z)-w.Top(Max(w.MinXZ,x-2),z);
                double sz=w.Top(x,Min(w.MaxXZ,z+2))-w.Top(x,Max(w.MinXZ,z-2));
                double slope=Sqrt(sx*sx+sz*sz)/4;
                bool wet=w.WaterTop(x,z)!=Column.Dry;
                bool blocked=w.Water.Depth(x,z,v)>Roster.worker.Water||slope>Roster.worker.Slope;
                bool space=Room(x,z);
                if(space&&ring==0)lots++;
                double weight=1/(1+d/(ring==0?40:ring==1?112:size*.5));
                foreach(int s in new[]{sector,8}){
                    var c=bins[ring,s];c.cells++;c.mass+=weight;c.rel-=weight*delta;c.slope+=weight*slope;
                    c.lo=Min(c.lo,v);c.hi=Max(c.hi,v);
                    if(wet)c.water+=weight;
                    if(blocked)c.block+=weight;
                    if(space)c.space+=weight;
                    if(!wet&&slope<=.25)c.open+=weight;
                    if(delta>=16)c.high+=weight;
                    if(delta<=-12&&slope>=.5)c.gully+=weight;
                }
            }
            for(int h=0;h<3;h++)for(int s=0;s<9;s++){
                var c=bins[h,s];if(c.cells==0)continue;
                rings.Add($"{id},{side},{h},{s},{c.cells},{c.rel/c.mass:F3},{c.slope/c.mass:F3},{c.hi-c.lo:F2},{c.water/c.mass:F4},{c.open/c.mass:F4},{c.high/c.mass:F4},{c.gully/c.mass:F4},{c.block/c.mass:F4},{c.space/c.mass:F4}");
            }
            double span=army.Scene.Spans.Select(x=>Min(home.Distance(x.start),home.Distance(x.end))).DefaultIfEmpty(-1).Min();
            var local=bins[0,8];var mid=bins[1,8];
            stats.Add($"{id},{seed},{land},{size},{n},{side},{home.I},{home.J},{home.Y},{hq.I},{hq.J},{team.Mine.I},{team.Mine.J},{gen.LayoutPass},{clock.ElapsedMilliseconds},{army.Battle.Intel[side].Lit.Count},{exits},{armor},{(side==0?lengths.Sum():lengths[side]):F2},{army.Scene.Spans.Count},{span:F1},{lots},{local.rel/local.mass:F2},{mid.rel/mid.mass:F2},{mid.block/mid.mass:F4},{mid.water/mid.mass:F4},{mid.open/mid.mass:F4},{mid.high/mid.mass:F4},{mid.gully/mid.mass:F4},{(side==0?necks.Sum():necks[side])}");
            for(int j=0;j<mines.Count;j++){
                var m=mines[j];var p=m.mine;int fill=0,lit=0;
                for(int x=p.I-4;x<=p.I+4;x++)for(int z=p.J-4;z<=p.J+4;z++){
                    fill+=(int)(p.Y-w.Top(x,z));
                    if(army.Battle.Visible(side,x,z))lit++;
                }
                var target=Ground(p.I,p.J);
                if(!army.Map.Sweep(m.approach,target,Roster.worker))throw new Exception("Mine spur closed");
                var cost=Travel(home,target);
                ore.Add($"{id},{side},{j},{p.I},{p.J},{p.Y},{m.approach.I},{m.approach.J},{fill},{home.Distance(p):F3},{cost.d:F3},{cost.t:F3},{cost.segments},{cost.works},{lit}");
            }
            for(int j=0;j<n;j++)if(j!=side){
                var rival=homes[j];var cost=Travel(home,rival);
                links.Add($"{id},{side},{j},{home.Distance(rival):F3},{rival.Y-home.Y},{cost.d:F3},{cost.t:F3},{lengths[side]+lengths[j]:F3},{necks[side]+necks[j]}");
            }
        }
        File.WriteAllLines(name+"-sites.csv",stats);File.WriteAllLines(name+"-ore.csv",ore);
        File.WriteAllLines(name+"-links.csv",links);File.WriteAllLines(name+"-rings.csv",rings);
    }
    class CellStats {
        internal int cells;
        internal double lo=1e6,hi=-1e6,rel,slope,mass,water,open,high,gully,block,space;
    }
}
