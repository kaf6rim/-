using System;
using System.Linq;
using Fogvale;

// Observe player state during synchronous orders. Checking only the state at
// the end of a Tick misses a temporary side/selection swap restored on exit.
public sealed class Isolation : ActionJournal
{
    Army army;
    Engagement Battle=>army.Battle;
    int side=-1,decision,selected,stock,orders,outcomes,oreEvents,thoughts;
    string message,crew;
    static void Check(bool condition,string why){
        if(!condition)throw new InvalidOperationException(why);
    }
    void PlayerUnchanged(){
        Check(Battle.Active==0&&Battle.Message==message,"player side or message changed");
        Check(army.SelectedCrew.Count==1&&army.SelectedCrew.Contains(selected),"player selection changed");
        Check(Battle.Current.Ore==stock,"AI used player stock");
    }
    public override void Emit(string kind,int issuer,params object[] values){
        object Get(string key){
            for(int i=0;i<values.Length;i+=2)if((string)values[i]==key)return values[i+1];
            throw new InvalidOperationException("Missing "+kind+"."+key);
        }
        if(side<0)return;
        if(side>0)PlayerUnchanged();
        if(kind=="think")thoughts++;
        if(kind=="request"&&crew!=null)Check((string)Get("selected")==crew,"wrong engineering crew");
        if(kind=="order"){
            orders++;
            Check(issuer==side&&CurrentOrder==(long)Get("id"),"order owner");
            Check((int)Get("decision")==decision&&(string)Get("actor")==(decision==0?"player":"ai"),"attribution");
            Check((int)Get("vision")==Battle.Intel[side].Revision&&(int)Get("ore")==Battle.Teams[side].Ore,"order facts");
        }
        if(kind=="outcome"){
            outcomes++;
            Check(issuer==side&&CurrentOrder==(long)Get("id"),"outcome owner");
        }
        if(kind=="ore"){
            oreEvents++;
            Check(issuer==side&&(int)Get("balance")==Battle.Teams[side].Ore&&CurrentOrder==(long)Get("order"),"ledger owner");
        }
    }
    void CrewAndOwnership(FactionOrders red){
        var own=army.Units.First(u=>u.Side==1);
        var other=army.Units.First(u=>u.Side==0);
        int[] ids={own.Id};
        var actor=new OrderContext(1,ids);
        ids[0]=other.Id;
        crew=own.Id.ToString();
        Check(actor.Allows(own.Id)&&!actor.Allows(other.Id),"mutable order selection");
        IFactionOrders battle=Battle;
        IMovementOrders moves=army;
        ICrewOrders works=army.Works;
        Check(!battle.Upgrade(actor,Battle.Current.Get(Facility.Command)),"foreign facility");
        Check(!battle.March(actor,other,own.Position)&&!moves.Stop(actor,other),"foreign unit");
        Check(moves.MoveGroup(actor,new[]{other},own.Position)==0&&!other.Target.HasValue,"foreign group");
        for(int i=-9;i<=9;i++)for(int j=-9;j<=9;j++){
            var r=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(own.Position.I+i,own.Position.J+j)}};
            ProjectPlan plan;
            try{plan=works.Preview(actor,r);}catch(ArgumentException){continue;}
            if(plan.Reason!="")continue;
            Check(plan.Available==1&&works.Preview(new OrderContext(1,ids),r).Available==0,"foreign workers");
            int before=red.View.Ore;
            var job=works.Create(actor,r,plan);
            Check(job.Side==1&&own.Job==WorkId.Terrain(job.Id)&&red.View.Ore==before-plan.Cost,"worker reservation or debit");
            side=2;decision=73;
            Check(!works.Cancel(new OrderContext(2),job.Id)&&!job.Terminal,"foreign cancellation");
            side=1;decision=51;
            Check(works.Cancel(actor,job.Id)&&red.View.Ore==before&&!own.Job.Assigned,"refund or release");
            crew=null;
            return;
        }
        throw new InvalidOperationException("test requires a visible fill area");
    }
    void Visibility(FactionOrders red){
        var target=Battle.Teams[2].Get(Facility.Command);
        var home=Battle.Teams[1].Get(Facility.Command);
        int x=target.At.I,z=target.At.J;
        Check(red.View.At(x,z)==0&&red.View.Surface(x,z)==0&&red.View.Contacts.Count==0,"unseen enemy");
        var scout=army.Spawn(Roster.spotter,target.At,0,1);
        var rifle=army.Spawn(TrialRules.Find("rifle").Spec,army.Units.First(u=>u.Side==1).Position,0,1);
        Battle.Observe();red.BeginDecision(++decision);
        var contact=red.View.Contacts.Single(t=>t.RefId==-target.Id);
        Check(contact.Side==2&&red.View.At(x,z)==2,"scout discovery");
        var unit=red.View.Units.Single(u=>u.Id==rifle.Id);
        red.EndDecision();
        // Remove all of this side's eyes from the foreign camp in the fixture.
        scout.Position=home.At;rifle.Position=home.At;
        Battle.Observe();red.BeginDecision(++decision);
        Check(red.View.At(x,z)==1&&!red.View.Contacts.Any(t=>t.RefId==-target.Id),"lost sight");
        Check(red.View.Known.Any(t=>t.kind==Facility.Command&&t.at.I==x&&t.at.J==z),"missing memory");
        Check(!red.Attack(unit,contact),"stale target accepted");
    }
    string Verify(){
        Check(typeof(Army).Assembly!=typeof(TrialCommander).Assembly,"AI compiled into World");
        army=new Army(new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=3}.Generate());
        army.DeployRules();
        Battle.CancelTraining();message=Battle.Message;stock=Battle.Current.Ore;
        selected=army.Units.First(u=>u.Side==0).Id;
        army.SelectedCrew.Add(selected);army.Journal=this;
        var red=new FactionOrders(army,1);
        var third=new FactionOrders(army,2);
        third.BeginDecision(73);
        side=1;decision=51;red.BeginDecision(decision);
        CrewAndOwnership(red);
        Visibility(red);
        // A player order inside two open decisions must not inherit either id.
        side=0;decision=0;
        Check(!Battle.CancelTraining(),"unexpected player queue");
        red.EndDecision();third.EndDecision();
        foreach(Doctrine route in Enum.GetValues(typeof(Doctrine))){
            side=1+(int)route%2;decision=1;
            var ai=new TrialCommander(army,side,route);
            ai.Tick();
            Check(ai.Decisions==1&&ai.Side==side,"commander tick");
            PlayerUnchanged();
        }
        Check(thoughts==6&&oreEvents>=4&&orders==outcomes&&CurrentOrder==0,"journal completeness");
        return $"PASS split assemblies, three sides, six doctrines, visibility, ownership, crew, ledger, journal. orders={orders} outcomes={outcomes} ore={oreEvents} decisions={thoughts}";
    }
    public static string Run()=>new Isolation().Verify();
}
