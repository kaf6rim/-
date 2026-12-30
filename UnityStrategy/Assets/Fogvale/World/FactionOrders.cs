using System;
using System.Collections.Generic;

namespace Fogvale
{
    // The simulation quote holds real workers. Return eligibility by ID only.
    public readonly struct SiteOffer
    {
        readonly Foundation quote;
        internal SiteOffer(Foundation value){quote=value;}
        public string Error=>quote.Error;
        public int Cost=>quote.Cost;
        public bool CanAssign(int unitId)=>quote.Crew.Exists(c=>c.u.Id==unitId);
    }

    // Each instance binds its issuer once. Individual commands carry a fresh
    // immutable crew selection where required, never the player's shared set.
    public sealed class FactionOrders
    {
        readonly Army army;
        readonly OrderContext actor;
        readonly IFactionOrders battle;
        readonly IMovementOrders movement;
        readonly ICrewOrders construction;
        readonly List<Unit> group=new List<Unit>();
        public FactionView View {get;}
        public string Message=>army.Battle.FeedbackFor(actor.Side);
        public bool Recording=>army.Journal!=null;
        public FactionOrders(Army a,int side){
            army=a??throw new ArgumentNullException(nameof(a));
            battle=a.Battle??throw new InvalidOperationException("Requires DeployRules");
            if((uint)side>=a.Battle.Teams.Length)throw new ArgumentOutOfRangeException(nameof(side));
            actor=new OrderContext(side);movement=army;construction=army.Works;
            View=new FactionView(army,side);
        }
        public void BeginDecision(int id){
            View.Refresh();
            army.Journal?.Decision(actor.Side,id);
        }
        public void EndDecision()=>army.Journal?.Decision(actor.Side,0);
        public void Emit(string kind,params object[] values)=>army.Journal?.Emit(kind,actor.Side,values);

        public bool Train(Troop type)=>battle.Train(actor,type);
        public bool CancelTraining()=>battle.CancelTraining(actor);
        public bool Upgrade(FriendlySite site)=>battle.Upgrade(actor,site.Source);
        public SiteOffer PreviewBuild(Facility kind,int x,int z,Grade grade,FriendlySite ruin)=>
            new SiteOffer(battle.PreviewBuild(actor,kind,x,z,grade,ruin?.Source));
        public bool Build(Facility kind,int x,int z,Grade grade,FriendlySite ruin,ICollection<int> crew){
            bool ok=battle.Build(new OrderContext(actor.Side,crew),kind,x,z,grade,ruin?.Source);
            View.SyncSites();
            return ok;
        }
        public bool Cancel(FriendlySite site)=>battle.Cancel(actor,site.Source);
        public ProjectPlan Preview(ProjectRequest request)=>construction.Preview(actor,request);
        public Project Create(ProjectRequest request,ProjectPlan plan)=>construction.Create(actor,request,plan);
        public void Declined(ProjectRequest request,string reason)=>army.Works.Declined(actor,request,reason);
        public bool Cancel(int job)=>construction.Cancel(actor,job);

        public bool DeployResident()=>battle.DeployResident(actor);
        public bool Retreat(FriendlyUnit unit)=>battle.Retreat(actor,unit.Source);
        public bool Stop(FriendlyUnit unit)=>movement.Stop(actor,unit.Source);
        public int MoveGroup(IReadOnlyList<FriendlyUnit> units,Place goal){
            group.Clear();
            for(int i=0;i<units.Count;i++)group.Add(units[i].Source);
            return movement.MoveGroup(actor,group,goal);
        }
        public bool Attack(FriendlyUnit unit,ObservedContact enemy){
            // Resolve the stable ID at dispatch. Attack validates visibility again.
            var id=enemy.Identity;
            Contact target;
            if(id.Kind==EntityKind.Unit&&army.FindUnit(id.Value,out var u))target=new Contact(u);
            else if(id.Kind==EntityKind.Facility&&army.Battle.FindPost(id.Value,out var p))target=new Contact(p);
            else return false;
            return battle.Attack(actor,unit.Source,target);
        }
    }
}
