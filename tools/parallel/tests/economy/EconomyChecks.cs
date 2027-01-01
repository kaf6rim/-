using System;
using System.Collections.Generic;
using Fogvale;

// No world fixture or friend assembly. Keep the deployment gate blocked so
// production must retain its paid work and retry through the public callback.
public sealed class EconomyChecks : ActionJournal, IOrderIssuer
{
    readonly Force[] teams={new Force(),new Force()};
    readonly OrderContext side=new OrderContext(1);
    readonly Production production;
    readonly List<(int post,int delta,string reason)> entries=new List<(int,int,string)>();
    Force Team=>teams[side.Side];
    int balance=TrialRules.StartOre,gateChecks;
    public int Active=>0;
    public int Vision(int faction)=>faction;
    public int Balance(int faction)=>teams[faction].Ore;
    public ActionJournal Journal=>this;
    public bool CanIssue(OrderContext actor)=>actor.Side==side.Side&&!Team.Defeated;
    public bool Reply(OrderContext actor,bool ok,string reason)=>ok;

    EconomyChecks(){
        production=new Production(this,teams,Array.Empty<Unit>(),
            (gate,spec,radius)=>{gateChecks++;return null;},
            (spec,at,yaw,faction)=>throw new InvalidOperationException("spawned at a blocked gate"));
        Add(Facility.Command);
    }
    static void Check(bool condition,string problem){
        if(!condition)throw new InvalidOperationException(problem);
    }
    Post Add(Facility kind){
        int id=Team.Sites.Count+1;
        var lot=new Barrier(10*id,0,3,3,0,4);
        var post=new Post(side.Side,id,new Compound(kind,lot,0,new Place(lot.X,0,3),default));
        Team.Sites.Add(post);
        return post;
    }
    public override void Emit(string kind,int faction,params object[] fields){
        Check(faction==side.Side,"wrong journal owner");
        if(kind!="ore")return;
        object Get(string key){
            for(int i=0;i<fields.Length;i+=2)if((string)fields[i]==key)return fields[i+1];
            throw new InvalidOperationException("missing ore field "+key);
        }
        int delta=(int)Get("delta");
        balance+=delta;
        Check(delta!=0&&balance==(int)Get("balance")&&balance==Team.Ore,"ledger imbalance");
        entries.Add(((int)Get("post"),delta,(string)Get("reason")));
    }
    void Collect(){
        Add(Facility.Depot);
        var home=Add(Facility.Extractor);
        var front=Add(Facility.Extractor);
        Team.Mine=home.At;
        Check(Team.Income==TrialRules.Income[0]+TrialRules.FrontIncome[0],"mine rates");
        production.Produce(1,.2);
        Check(entries.Count==0&&Team.Ore==TrialRules.StartOre,"premature rounding");
        production.Produce(1,.2);
        Check(entries.Count==2&&entries[0]==(home.Id,1,"mine")&&entries[1]==(front.Id,1,"mine"),"mine carry or source");
        production.Produce(1,12);
        Check(Team.Ore==TrialRules.StartOre+2+Team.Income/5,"combined mine income");
        // Allow both mines time to reach capacity from the configured opening balance.
        double refill=60d*(Team.Capacity-Team.Ore+2)/Team.Income;
        production.Produce(1,refill);
        Check(Team.Capacity==TrialRules.Cap[0]&&Team.Ore==Team.Capacity,"warehouse cap");
        var prior=(entries.Count,home.Remainder,front.Remainder);
        production.Produce(1,60);
        Check(prior==(entries.Count,home.Remainder,front.Remainder),"credit accrued while full");
    }
    void Queue(){
        Add(Facility.Depot);
        var factory=Add(Facility.Arsenal);
        var quarters=Add(Facility.Quarters);
        var rifle=TrialRules.Find("rifle");
        var scout=TrialRules.Find("scout");
        Check(!production.Train(side,TrialRules.Find("tank")),"ignored factory tier");
        quarters.Building=true;
        Check(!production.Train(side,rifle)&&entries.Count==0,"unavailable population charged");
        quarters.Building=false;
        Check(production.Train(side,rifle)&&production.Train(side,scout),"valid training refused");
        Check(Team.Ore==TrialRules.StartOre-rifle.Cost-scout.Cost&&production.Used(1)==rifle.Pop+scout.Pop,"queue reservation");
        production.Produce(1,1);
        int paid=Team.Ore;
        Check(production.CancelTraining(side)&&Team.Queue.Count==1&&Team.Queue[0]==rifle&&Team.Training==1,"tail cancellation reset head");
        Check(Team.Ore==paid+scout.Cost&&entries[^1]==(factory.Id,scout.Cost,"cancelTraining"),"wrong queue refund");
        factory.Building=true;
        production.Produce(1,1);
        Check(Team.Training==1&&gateChecks==0,"paused factory made progress");
        factory.Building=false;
        production.Produce(1,60d*(Team.Capacity-Team.Ore+1)/Team.Income);
        Check(Team.Ore==Team.Capacity&&Team.Queue.Count==1&&gateChecks==1,"blocked deployment lost paid unit");
        Check(production.CancelTraining(side)&&Team.Ore==Team.Capacity+rifle.Cost,"refund clipped at storage limit");
        Check(Team.Training==0&&production.Used(1)==0&&!production.CancelTraining(side),"empty queue refund or population");
        production.Produce(1,60);
        Check(Team.Ore==Team.Capacity+rifle.Cost,"mining changed over-cap balance");
    }
    void Reserve(){
        Add(Facility.Arsenal);
        Add(Facility.Quarters);
        var worker=TrialRules.Find("worker");
        // A boundary quote spends exactly the remaining stock in one permitted
        // slot. No direct assignment to the wallet or shared roster is needed.
        var exact=new Troop(worker.Spec,1,worker.Armor,worker.Health,Team.Ore,worker.Seconds,worker.Pop,worker.Sight);
        Check(production.Train(side,exact)&&Team.Ore==0,"exact funds rejected");
        Check(!production.Train(side,worker)&&entries.Count==1&&Team.Ore==0&&Team.Queue.Count==1,"insufficient funds modified stock or queue");
        Check(Team.Capacity==TrialRules.ReserveCapacity&&Team.Income==TrialRules.EmergencyIncome,"fallback rates");
        production.Produce(1,60);
        Check(entries[^1]==(Team.Get(Facility.Command).Id,TrialRules.EmergencyIncome,"emergency"),"emergency source");
        production.Produce(1,600);
        Check(Team.Ore==TrialRules.ReserveCapacity,"reserve cap");
        Team.Defeated=true;
        int previous=gateChecks;
        production.Produce(1,60);
        Check(Team.Income==0&&!production.CancelTraining(side)&&gateChecks==previous,"defeated team still producing");
    }
    void Rescue(){
        var worker=TrialRules.Find("worker");
        Check(production.NeedsRescue(1)&&production.Train(side,worker),"headquarters rescue unavailable");
        Check(entries[0]==(Team.Get(Facility.Command).Id,-worker.Cost,"train")&&Team.Rescue==worker.Seconds,"rescue payment");
        Check(!production.Train(side,worker)&&!production.CancelTraining(side),"duplicate emergency order or ordinary cancellation");
        production.Produce(1,worker.Seconds);
        Check(gateChecks==1&&Team.Rescue>0,"rescue retry not scheduled");
        production.Produce(1,Team.Rescue);
        Check(gateChecks==2&&entries.Count==1&&Team.Ore==TrialRules.StartOre-worker.Cost,"retry billed twice");
    }
    static void Run(Action<EconomyChecks> scenario,string name){
        var test=new EconomyChecks();
        scenario(test);
        Check(test.balance==test.Team.Ore&&test.teams[0].Ore==TrialRules.StartOre&&test.teams[0].Queue.Count==0,"final stock or wrong faction");
        Console.WriteLine($"PASS {name} transactions={test.entries.Count} stock={test.balance}");
    }
    public static void Main(){
        Run(t=>t.Collect(),"collection");
        Run(t=>t.Queue(),"queue");
        Run(t=>t.Reserve(),"reserve");
        Run(t=>t.Rescue(),"rescue");
    }
}
