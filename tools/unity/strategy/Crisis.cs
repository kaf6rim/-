using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Fogvale;

// Controlled regression scenarios. This observer does not select AI targets.
// All changes after preparation use the same tick and order APIs as the game.
public sealed class Crisis:ActionJournal
{
    Army a;
    Force red;
    TrialCommander ai;
    Post factory,barracks;
    Unit fighter;
    string scenario;
    double Now=>a.Works.Time;
    StreamWriter actions;
    readonly List<string> intents=new List<string>();
    readonly HashSet<string> roles=new HashSet<string>();
    readonly HashSet<string> states=new HashSet<string>();
    int balance,paid,earned,rebuilds,interruptions,queueSpend,redAirShots,blueAirShots,firstParty;
    int factoryBill,barracksBill,pads;
    double store=-1,highest=-1;
    double seen=-1,aaOrder=-1,flak=-1,worker=-1,aaShot=-1,kill=-1,lost=-1,rebuilt=-1,quarters=-1,firstThreat=-1;
    int scoutId;
    Place? initialGoal;
    double diverted=-1;
    bool retention=true;
    void Mark(string name,string detail){
        actions.WriteLine($"{Now:F2},{name},{detail.Replace(',',';')},{red.Ore},{red.Income},{red.Population},{a.Battle.Used(1)}");
    }
    void Require(bool condition,string description){
        if(!condition)throw new InvalidOperationException($"{scenario} at {Now:F2}s: {description}");
    }
    public override void Emit(string kind,int side,params object[] values){
        object Get(string name){
            for(int i=0;i<values.Length;i+=2)if((string)values[i]==name)return values[i+1];
            return null;
        }
        if(kind=="shot"){
            if(side==0&&(bool)Get("air"))blueAirShots++;
            if(side==1&&fighter!=null&&(int)Get("target")==fighter.Id){
                if(redAirShots++==0){aaShot=Now;Mark("airShot",Get("source").ToString());}
            }
            return;
        }
        if(side!=1)return;
        switch(kind){
            case "think":
                string state=(string)Get("state");
                if(states.Add(state))Mark("state",state);
                break;
            case "ore":
                int delta=(int)Get("delta");
                balance+=delta;
                Require(balance==(int)Get("balance"),"resource event does not reconcile");
                if(delta>0)earned+=delta;else paid-=delta;
                var reason=(string)Get("reason");
                if(delta<0||reason.StartsWith("refund"))Mark("ore",$"{reason} {Get("key")} {delta}");
                if(reason=="rebuild"){
                    if((int)Get("post")==factory.Id)factoryBill-=delta;
                    if((int)Get("post")==barracks.Id)barracksBill-=delta;
                }
                if(seen>=0&&aaOrder<0&&flak<0&&reason=="train"&&(string)Get("key")!="aa"&&(string)Get("key")!="worker")
                    queueSpend-=delta;
                break;
            case "construction":
                var p=a.Battle.Posts[(int)Get("post")-1];
                string action=(string)Get("state");
                Mark(action,$"{p.Kind} #{p.Id} L{p.Level} ore={p.Cost} fill={p.FillSteps.Count} duration={p.Duration:F2}");
                if(action=="rebuild"){
                    rebuilds++;
                    int expected=(int)Math.Ceiling(p.Spec.Cost*TrialRules.Strength(p.Grade))+p.FillSteps.Count*TrialRules.FoundationOre;
                    Require(p.Cost==expected,"rebuild price differs from foundation volume and selected grade");
                    Require(Math.Abs(p.Duration-p.Spec.Seconds-p.FillSteps.Count*TrialRules.FoundationSeconds)<1e-6,"rebuild duration");
                }
                if(action=="destroyed"&&p==factory&&lost<0)lost=Now;
                if(action=="interrupted"&&p==factory)interruptions++;
                if(action=="built"){
                    if(p==factory){rebuilt=Now;retention&=p.Level==3;}
                    if(p==barracks){quarters=Now;retention&=p.Level==2;}
                }
                if(action=="upgraded"&&p.Kind==Facility.Depot&&store<0)store=Now;
                if(action=="upgraded"&&p.Kind==Facility.Command&&p.Level==5)highest=Now;
                break;
            case "pad":pads++;break;
            case "task":
                string role=(string)Get("role");
                roles.Add(role);
                if(role=="Scout"&&(int)Get("unit")==scoutId&&initialGoal.HasValue&&
                    ((Place)Get("goal")).Distance(initialGoal.Value)>10&&diverted<0)diverted=Now;
                if(role=="Strike"&&ai.Sorties==0)firstParty++;
                Mark("task",$"{role} unit={Get("unit")} goal={Get("goal")} via={Get("leg")}");
                break;
            case "defer":Mark("defer",$"{Get("reason")} {Get("at")}");break;
            case "damage":
                if(fighter!=null&&(int)Get("source")==fighter.Id&&firstThreat<0)firstThreat=Now;
                break;
        }
    }
    void Case(string name,string dir,StreamWriter summary,int seconds){
        scenario=name;
        var map=new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=name=="stock"?3:2};
        a=new Army(map.Generate());a.DeployRules();
        var b=a.Battle;
        var blue=b.Teams[0];red=b.Teams[1];
        var home=red.Get(Facility.Command);
        var blueHome=blue.Get(Facility.Command);
        factory=red.Get(Facility.Arsenal);barracks=red.Get(Facility.Quarters);
        bool opener=name=="route"||name=="threeTierGap";
        if(!opener){home.Level=factory.Level=3;barracks.Level=2;}
        if(name=="twoTierGap")home.Level=factory.Level=2;
        if(name=="stock")home.Level=factory.Level=4;
        if(name=="air90"||name=="quiet"||name=="hidden")red.Ore=90;
        if(name=="airFactory")factory.Hp=36;
        bool sortie=name=="firstFlight"||name.EndsWith("TierGap");
        if(sortie){
            blueHome.Level=blue.Get(Facility.Arsenal).Level=4;
            Require(b.Train(TrialRules.Find("fighter")),"blue first training");
        }
        using var stream=new StreamWriter(Path.Combine(dir,name+".csv"));
        actions=stream;actions.WriteLine("seconds,kind,detail,ore,income,population,used");
        balance=red.Ore;
        ai=new TrialCommander(a,1,name=="stock"?Doctrine.Air:Doctrine.Engineering);
        ai.Log=order=>{
            intents.Add($"{Now:F2} {order}");Mark("intent",order);
            if(order=="train aa"&&aaOrder<0)aaOrder=Now;
            if(order=="build Flak"&&flak<0)flak=Now;
            if(order=="train worker"&&worker<0)worker=Now;
        };
        a.Journal=this;
        Mark("fixture",$"{name} HQ{home.Level} arsenal L{factory.Level} hp={factory.Hp} quarters L{barracks.Level}");
        if(name=="rescue"||name=="retry"){
            // This fixture starts after a catastrophic breach. Exercise real absorption too.
            b.Hit(new Contact(factory),Fire.AP,50000,false);
            Require(factory.Hp==0,"fixture did not penetrate the opening grid");
            if(name=="rescue"){
                b.Hit(new Contact(barracks),Fire.AP,50000,false);
                Require(barracks.Hp==0,"fixture did not destroy quarters");
                foreach(var u in a.Units)if(u.Side==1)b.Hit(new Contact(u),Fire.AP,5000,false);
            }
        }
        if(name=="hidden"||name=="air90"||name=="airFactory"){
            var at=name=="hidden"?blueHome.At:name=="airFactory"?factory.At:home.At;
            fighter=a.Spawn(TrialRules.Find("fighter").Spec,at,0,0);
            Require(a.Move(fighter,at),"fighter orbit");
            b.Observe();
            if(name=="airFactory")Require(b.Attack(fighter,new Contact(factory)),"scripted opening attack");
        }
        b.Observe();
        int[] crew={a.Units[0].Id,a.Units[1].Id};
        a.SelectedCrew.UnionWith(crew);
        bool cut=false;
        for(int tick=0;tick<seconds/Engineering.Tick&&b.Result==0;tick++){
            if(sortie&&fighter==null){
                fighter=a.Units.Find(u=>u.Side==0&&u.Spec.Key=="fighter");
                if(fighter!=null){
                    // Scripted raid on a public point. The simulation only
                    // permits targeted fire against revealed structures.
                    var raid=a.World.Camps.Mines.OrderBy(p=>p.Distance(new Place(44,0,-155))).First();
                    Require(a.Move(fighter,raid),"fighter mission");
                    Mark("trained",$"blue fighter {fighter.Id}");
                }
            }
            if(fighter!=null&&fighter.Ready&&b.Visible(1,fighter.Position.I,fighter.Position.J)&&seen<0){
                seen=Now;Mark("visual","fighter");
            }
            if(name=="airFactory"&&tick==800&&fighter.Ready){
                a.Move(fighter,blueHome.At);Mark("fixture","withdraw surviving raider at 40 s");
            }
            string prior=b.Message;int stock=blue.Ore;
            ai.Tick();
            Require(b.Active==0&&b.Message==prior&&a.SelectedCrew.SetEquals(crew)&&stock==blue.Ore,"changed human controls or ore");
            if(name=="retry"&&!cut&&factory.Building&&factory.Duration-factory.Remaining>3){
                cut=true;b.Hit(new Contact(factory),Fire.Bullet,10,false);
                Mark("fixture","interrupt paid construction");
            }
            if(name=="route"&&!cut){
                var scout=a.Units.Find(u=>u.Side==1&&u.Spec.Key=="scout"&&u.State==Activity.Planning);
                if(scout!=null){
                    initialGoal=scout.Target;scoutId=scout.Id;
                    var q=initialGoal.Value;
                    a.Map.Add(new Barrier(q.X,q.Z,3,3,q.Y,4));
                    Mark("fixture","new obstacle at accepted scout destination "+q);cut=true;
                }
            }
            a.Works.Tick();
            if(fighter!=null&&fighter.Hp==0&&kill<0){kill=Now;Mark("down","fighter");}
            Require(red.Ore==balance,"untracked ore mutation");
        }
        summary.WriteLine($"{name},{Now:F2},{seen:F2},{firstThreat:F2},{aaOrder:F2},{flak:F2},{aaShot:F2},{kill:F2},{blueAirShots},{redAirShots},{queueSpend},{lost:F2},{worker:F2},{rebuilt:F2},{quarters:F2},{rebuilds},{interruptions},{factoryBill},{barracksBill},{pads},{retention},{ai.FirstScout:F2},{ai.FirstSortie:F2},{firstParty},{diverted:F2},{ai.Claims},{ai.Reroutes},{ai.Commands},{earned},{paid},{balance},{string.Join("|",roles.OrderBy(x=>x))},{string.Join("|",states.OrderBy(x=>x))}");
        summary.Flush();
        Require(retention,"lost upgrade levels");
        if(name=="air90")Require(seen==0&&aaOrder>=0&&aaShot>=0&&kill>=0&&queueSpend==0,"air reserve or intercept");
        if(name=="quiet"||name=="hidden")Require(seen<0&&aaOrder<0&&flak<0,"responded to hidden information");
        if(name=="firstFlight")Require(fighter!=null&&seen>0&&blueAirShots>0&&aaShot>=0,"live flight interception");
        if(name.EndsWith("TierGap")){
            Require(fighter!=null&&seen>0&&blueAirShots>0,"scripted tech lead missing");
            Console.WriteLine($"OBSERVE {name} first return fire {aaShot:F2}, fighter down {kill:F2}");
        }
        if(name=="airFactory")Require(lost>=0&&firstThreat>=0&&rebuilt>lost,"factory did not recover after air attack");
        if(name=="rescue")Require(worker==0&&rebuilt>=0&&quarters>=0&&red.Population>0&&ai.Trains>1,"rescue did not restore training");
        if(name=="retry")Require(interruptions==1&&rebuilt>=0&&rebuilds>=2,"aborted site never retried");
        if(name=="stock")Require(store>0&&highest>store,"research never crossed the first depot cap");
        if(name=="route")Require(diverted>0&&firstParty>=7&&ai.Claims>0,"reroute / first wave / expansion");
    }
    public static void Run(string destination){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.CreateDirectory(destination);
        using var summary=new StreamWriter(Path.Combine(destination,"summary.csv"));
        summary.WriteLine("case,end,visible,firstAirDamage,aaOrder,flakOrder,firstReturnFire,fighterDown,blueAirShots,redAirShots,otherTroopSpendBeforeAA,factoryLost,workerOrder,factoryRestored,quartersRestored,rebuilds,interruptions,factoryCost,quartersCost,padsInstalled,retainedLevel,scout,firstSortie,party,changedGoal,claims,reroutes,orders,receivedWithRefunds,spentWithLosses,balance,roles,states");
        var fail=new List<string>();var reference=new List<string>();
        foreach(var e in new[]{("quiet",44),("hidden",44),("air90",110),("firstFlight",400),("twoTierGap",400),("threeTierGap",400),("airFactory",400),("rescue",560),("retry",320),("route",280),("stock",850)}){
            var run=new Crisis();
            try{
                run.Case(e.Item1,destination,summary,e.Item2);
                if(e.Item1=="quiet")reference=run.intents;
                if(e.Item1=="hidden")run.Require(reference.SequenceEqual(run.intents),"different orders with hidden fighter");
                if(!e.Item1.EndsWith("TierGap"))Console.WriteLine("PASS "+e.Item1);
            }catch(Exception ex){
                fail.Add(ex.ToString());Console.WriteLine("FAIL "+ex.Message);
            }
        }
        if(fail.Count>0)throw new Exception(string.Join(Environment.NewLine,fail));
    }
}
