using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using Fogvale;

class League : ActionJournal {
    Army a;
    double Now=>a.Works.Time;
    double scout=-1,clash=-1,threat=-1,lastShot=-60,lastOrder=-60;
    int shots,total,peak,activeSeconds,involved,quiet,starved,building,training,moving,survey,assembly;
    Dictionary<int,double> fired=new Dictionary<int,double>();
    HashSet<int> parties=new HashSet<int>();
    HashSet<int> victimSides=new HashSet<int>();
    int[] mined,paid,dead,assembled;
    int attackPairs,rebuilt,loss,ground,air;
    double lastAssembly=-120,lastSurvey=-120;
    public override void Emit(string kind,int s,params object[] fields){
        object Get(string key){for(int i=0;i<fields.Length;i+=2)if((string)fields[i]==key)return fields[i+1];return null;}
        switch(kind){
            case "sighted": if(scout<0)scout=Now;break;
            case "ore": int delta=(int)Get("delta");if(delta>0)mined[s]+=delta;else paid[s]-=delta;break;
            case "outcome": if((bool)Get("ok"))lastOrder=Now;break;
            case "task": if((string)Get("role")=="Rally"){assembled[s]++;lastAssembly=Now;} if((string)Get("role")=="Scout"||(string)Get("role")=="Survey")lastSurvey=Now;break;
            case "construction":if((string)Get("state")=="destroyed")loss++;if((string)Get("state")=="rebuild")rebuilt++;break;
            case "shot":
                if(clash<0)clash=Now;lastShot=Now;shots++;
                int id=(int)Get("source"),target=(int)Get("target");
                if(target<0&&threat<0)threat=Now;
                int to=target<0?a.Battle.Posts[-target-1].Side:a.Units.Find(u=>u.Id==target).Side;
                if(victimSides.Add(s*100+to)&&s!=0&&to!=0)attackPairs++;
                if(id>0)fired[id]=Now;
                if(target>0)fired[target]=Now;
                if((bool)Get("air"))air++;else ground++;
                break;
        }
    }
    static void Main(string[] args)=>new League().Run(args);
    void Run(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var dir=args[0];Directory.CreateDirectory(dir);
        int n=int.Parse(args[1]),size=int.Parse(args[2]),max=int.Parse(args[5]);
        var sw=Stopwatch.StartNew();
        mined=new int[n];paid=new int[n];dead=new int[n];assembled=new int[n];
        var gen=new MapGenerator(long.Parse(args[3]),args[4],size,640){OpposingBases=true,Factions=n};
        a=new Army(gen.Generate());a.DeployRules();
        var b=a.Battle;
        var plans=args[6].Split(',');
        var ai=Enumerable.Range(0,n).Select(i=>new TrialCommander(a,i,Enum.Parse<Doctrine>(plans[i%plans.Length]))).ToArray();
        var sep=(from i in a.World.Camps.Sites from j in a.World.Camps.Sites where i!=j select i.At(a.World).Distance(j.At(a.World))).Min();
        a.Journal=this;
        using(var detail=new StreamWriter(Path.Combine(dir,"minutes.csv"))){
            detail.WriteLine("sec,side,hp,hq,arsenal,ore,income,mine,workers,units,used,cap,sorties,trains,seen,orders,state,blocked");
            for(int k=0;k<max*20&&b.Result==0;k++){
                foreach(var c in ai)c.Tick();
                a.Works.Tick();
                if(k%20!=19)continue;
                total++;
                var live=a.Units.Where(u=>u.Hp>0).ToList();
                peak=Math.Max(peak,live.Count);
                bool busy=b.Posts.Exists(p=>p.Busy)||a.Works.Jobs.Any(j=>!j.Terminal),train=b.Teams.Any(f=>f.Queue.Count>0||f.Rescue>0),move=live.Any(u=>u.Speed>.1);
                if(Now-lastShot<5){activeSeconds++;involved+=fired.Count(kv=>Now-kv.Value<5);}
                else if(!busy&&!train&&!move&&Now-lastOrder>=5)quiet++;
                if(b.Teams.Any(f=>!f.Defeated&&f.Ore<TrialRules.Find("rifle").Cost&&f.Queue.Count==0))starved++;
                if(busy)building++;if(train)training++;if(move)moving++;
                if(Now-lastAssembly<10)assembly++;if(Now-lastSurvey<10)survey++;
                if(total%60==0||b.Result!=0){
                    foreach(var c in ai){
                        int s=c.Side;var f=b.Teams[s];
                        var units=live.Where(u=>u.Side==s).ToArray();
                        detail.WriteLine($"{total},{s},{f.Get(Facility.Command)?.Hp??0},{f.Level(Facility.Command)},{f.Level(Facility.Arsenal)},{f.Ore},{f.Income},{f.Sites.Count(p=>p.Live&&p.Kind==Facility.Extractor)},{units.Count(u=>u.Spec.Rate>0)},{units.Length},{b.Used(s)},{f.Population},{c.Sorties},{c.Trains},{c.KnownHeadquarters},{c.Commands},{c.State},{units.Count(u=>u.State==Fogvale.Activity.Blocked)}");
                    }
                    detail.Flush();
                }
            }
        }
        File.WriteAllLines(Path.Combine(dir,"result.csv"),new[]{
        "sides,size,seed,land,sep,ores,sec,result,firstSight,firstShot,firstPost,active,avgInvolved,idle,noOre,building,training,moving,survey10,rally10,peak,shots,air,AIpairs,loss,rebuild,receipts,spend,wall",
        $"{n},{size},{args[3]},{args[4]},{sep:F1},{a.World.Camps.Mines.Count},{Now:F2},{b.Result},{scout:F2},{clash:F2},{threat:F2},{activeSeconds},{(double)involved/Math.Max(1,activeSeconds):F2},{quiet},{starved},{building},{training},{moving},{survey},{assembly},{peak},{shots},{air},{attackPairs},{loss},{rebuilt},{mined.Sum()},{paid.Sum()},{sw.Elapsed.TotalSeconds:F2}"});
        Console.WriteLine(File.ReadAllLines(Path.Combine(dir,"result.csv"))[1]);
    }
}
