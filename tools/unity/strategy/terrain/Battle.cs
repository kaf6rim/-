using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fogvale;

// Observations are sampled only by the auditor. No orders, objects or state
// from this sink are passed to a commander.
sealed class Battle : ActionJournal {
    sealed class Side {
        public double seen=-1,decision=-1,shot=-1,hqLoss=-1,claim=-1,open=-1,unitSeen=-1;
        public int income,external,emergency,charges,refunds,stockLoss,kills,shots,blocked,attackedMines,opened,ruined,foundation;
        public readonly HashSet<(int,int)> held=new HashSet<(int,int)>();
    }
    Army a;
    double Now=>a.Works.Time;
    readonly Side[] totals={new Side(),new Side()};
    public override void Emit(string kind,int side,params object[] fields){
        if(side<0)return;
        object Get(string name){for(int i=0;i<fields.Length;i+=2)if((string)fields[i]==name)return fields[i+1];return null;}
        var s=totals[side];
        switch(kind){
            case "sighted": if(s.decision<0)s.decision=Now;break;
            case "shot":
                s.shots++;
                if(s.shot<0)s.shot=Now;
                int id=(int)Get("target");
                if(id<0&&a.Battle.Posts[-id-1].Kind==Facility.Extractor)s.attackedMines++;
                break;
            case "damage":
                int t=(int)Get("target");
                if(t<0&&a.Battle.Posts[-t-1].Kind==Facility.Command&&s.hqLoss<0&&(int)Get("loss")>0)s.hqLoss=Now;
                if(t>0&&(int)Get("hp")==0)s.kills++;
                break;
            case "blocked":s.blocked++;break;
            case "foundation":s.foundation+=(int)Get("ore");break;
            case "ore":
                int delta=(int)Get("delta");
                switch((string)Get("reason")){
                    case "mine":
                        s.income+=delta;
                        if(!a.Battle.Teams[side].Starter(a.Battle.Posts[(int)Get("post")-1]))s.external+=delta;
                        break;
                    case "emergency":s.emergency+=delta;break;
                    case "stockLoss":s.stockLoss-=delta;break;
                    default:if(delta<0)s.charges-=delta;else s.refunds+=delta;break;
                }
                break;
            case "construction":
                if((string)Get("key")!="Extractor")break;
                var p=a.Battle.Posts[(int)Get("post")-1];
                switch((string)Get("state")){
                    case "destroyed":s.ruined++;break;
                    case "build":case "rebuild":
                        if(s.claim<0&&!a.Battle.Teams[side].Starter(p))s.claim=Now;
                        break;
                    case "built":
                        s.held.Add((p.At.I,p.At.J));
                        if(a.Battle.Teams[side].Starter(p))break;
                        s.opened++;
                        if(s.open<0)s.open=Now;
                        break;
                }
                break;
        }
    }
    void FirstSight(){
        for(int side=0;side<2;side++){
            var s=totals[side];
            if(s.unitSeen>=0)continue;
            foreach(var u in a.Units)if(u.Side!=side&&a.Battle.Seen(side,new Contact(u))){
                s.unitSeen=Now;if(s.seen<0)s.seen=Now;break;
            }
            if(s.seen<0)foreach(var p in a.Battle.Teams[1-side].Sites)
                if(a.Battle.Seen(side,new Contact(p))){s.seen=Now;break;}
        }
    }
    static StreamWriter Open(string dir,string name)=>new StreamWriter(new FileStream(Path.Combine(dir,name),FileMode.CreateNew));
    void Run(string root,string scenario,int swap,int limit,Doctrine left,Doctrine right){
        string land=scenario.Split('-')[0];
        long seed=long.Parse(scenario.Split('-')[1]);
        string key=scenario+"-"+swap;
        string dir=Path.Combine(root,key);
        Directory.CreateDirectory(dir);
        var sw=Stopwatch.StartNew();
        var g=new MapGenerator(seed,land,512,640){OpposingBases=true,Factions=2};
        a=new Army(g.Generate());a.DeployRules();
        var b=a.Battle;
        var ai=new[]{new TrialCommander(a,0,swap==0?left:right),new TrialCommander(a,1,swap==0?right:left)};
        var hq=b.Teams.Select(f=>f.Get(Facility.Command)).ToArray();
        for(int k=0;k<2;k++)totals[k].held.Add((b.Teams[k].Mine.I,b.Teams[k].Mine.J));
        using var minutes=Open(dir,"minutes.csv");
        minutes.WriteLine("second,side,hp,hq,arsenal,stock,mined,external,income,extractors,workers,alive,orders,projects,blocked");
        a.Journal=this;
        FirstSight();
        int peak=0;
        for(int i=1;b.Result==0&&i<=limit*20;i++){
            ai[0].Tick();ai[1].Tick();
            a.Works.Tick();
            FirstSight();
            if(i%20==0)peak=Math.Max(peak,a.Units.Count(u=>u.Hp>0));
            if(i%1200!=0&&b.Result==0&&i<limit*20)continue;
            foreach(var c in ai){
                var j=c.Side;var f=b.Teams[j];var s=totals[j];
                var live=a.Units.Where(u=>u.Side==j&&u.Hp>0).ToArray();
                minutes.WriteLine($"{Now:F2},{j},{hq[j].Hp},{hq[j].Level},{f.Level(Facility.Arsenal)},{f.Ore},{s.income},{s.external},{f.Income},{f.Sites.Count(p=>p.Live&&p.Kind==Facility.Extractor)},{live.Count(u=>u.Spec.Rate>0)},{live.Length},{c.Commands},{c.Projects},{s.blocked}");
            }
            minutes.Flush();
        }
        using var result=Open(dir,"result.csv");
        result.WriteLine("land,seed,swap,side,doctrine,x,y,z,dh,ores,end,result,seen,unitSeen,decision,shot,sawHQ,hqLoss,hp,mined,external,emergency,firstClaim,firstOpen,opens,ruined,shared,shotsAtMines,works,finished,bridges,ramps,fills,installed,foundation,reroutes,blocked,dead,shots,unitsPeak,wall");
        foreach(var c in ai){
            int j=c.Side;var f=b.Teams[j];var s=totals[j];var h=hq[j];
            if(f.Ore!=TrialRules.StartOre+s.income+s.emergency+s.refunds-s.charges-s.stockLoss)
                throw new InvalidOperationException("Ledger mismatch "+key+" "+j);
            var jobs=a.Works.Jobs.Where(q=>q.Side==j).ToList();
            int Built(ProjectKind kind)=>jobs.Count(q=>q.Plan.Kind==kind&&q.State==ProjectState.Completed);
            int shared=s.held.Intersect(totals[1-j].held).Count();
            result.WriteLine($"{land},{seed},{swap},{j},{c.Route},{h.At.I},{h.At.Y},{h.At.J},{h.At.Y-hq[1-j].At.Y},{a.World.Camps.Mines.Count},{Now:F2},{b.Result},{s.seen:F2},{s.unitSeen:F2},{s.decision:F2},{s.shot:F2},{c.FirstHeadquarters:F2},{s.hqLoss:F2},{h.Hp},{s.income},{s.external},{s.emergency},{s.claim:F2},{s.open:F2},{s.opened},{s.ruined},{shared},{s.attackedMines},{jobs.Count},{jobs.Count(q=>q.State==ProjectState.Completed)},{Built(ProjectKind.Bridge)},{Built(ProjectKind.Ramp)},{Built(ProjectKind.Fill)},{jobs.Sum(q=>q.Spent)},{s.foundation},{c.Reroutes},{s.blocked},{s.kills},{s.shots},{peak},{sw.Elapsed.TotalSeconds:F3}");
        }
        Console.WriteLine($"{key} result={b.Result} sim={Now:F2} elapsed={sw.Elapsed.TotalSeconds:F2}");
    }
    public static int Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        if(args.Length<3)throw new ArgumentException("output parallelism limit [maps] [strategy0] [strategy1]");
        if(Directory.Exists(args[0]))throw new IOException("Choose a new run directory");
        Directory.CreateDirectory(args[0]);
        int failures=0;
        var maps=(args.Length>3?args[3]:"plains-38,mountains-7,mixed-101,canyon-3521958119,lake-7").Split(',');
        var left=args.Length>4?Enum.Parse<Doctrine>(args[4]):Doctrine.Economy;
        var right=args.Length>5?Enum.Parse<Doctrine>(args[5]):Doctrine.Engineering;
        var order=from swap in new[]{0,1} from scenario in maps select (scenario,swap);
        Parallel.ForEach(order,new ParallelOptions{MaxDegreeOfParallelism=int.Parse(args[1])},job=>{
            try {new Battle().Run(args[0],job.scenario,job.swap,int.Parse(args[2]),left,right);}
            catch(Exception e){
                System.Threading.Interlocked.Increment(ref failures);
                File.WriteAllText(Path.Combine(args[0],job.scenario+"-"+job.swap+".fail.txt"),e.ToString());
                Console.Error.WriteLine(job+" failed "+e.Message);
            }
        });
        return failures==0?0:1;
    }
}
