using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Army
    {
        public Engagement Battle {get;private set;}
        public MissionDirector Missions {get;private set;}
        public void DeployRules(){
            var plan=World.Camps??throw new InvalidOperationException("规则测试需要双营地地图");
            Battle=new Engagement(this);
            Base=plan.Main.At(World);
            int side=0;
            foreach(var site in plan.Sites){
                Map.Register(site.House);
                for(int i=-4;i<=4;i+=2){
                    var p=Map.Nearest(site.At(World,i,4),Roster.worker,14);
                    Spawn(Roster.worker,p??throw new InvalidOperationException("工程兵部署失败"),PI/2,side);
                }
                side++;
            }
            Scene=CreateLandscape();
            Battle.Begin();
            Missions=new MissionDirector(this);
            Works.WorkChanged+=Missions.SyncWorks;
        }
        internal void ReleaseOrder(Unit u,string reason="released"){u.ResetOrders();motion.Halt(u,reason);}
    }
    public sealed partial class Engagement : IFactionOrders,IBuildingHost,IObservation
    {
        readonly VisionOrders vision;
        readonly Func<int,IReadOnlyList<Post>> teamSites;
        double scan;
        public Recon[] Intel {get;}
        public Recon Sight=>Intel[Active];
        public bool Visible(int side,int x,int z)=>vision.Visible(side,x,z);
        public bool Visible(int side,Unit u)=>u.Hp>0&&!u.Sheltered&&u.Transport==null&&
            (u.Side==side||Intel[side].ContactVisible(u));
        public bool See(Unit u)=>Visible(Active,u);
        public void Observe(){
            scan=TrialRules.VisionInterval;
            vision.Observe(army.Units,Posts,teamSites);
        }
        readonly Production production;
        readonly BuildingWorks sites;
        readonly Dictionary<int,Post> postById=new Dictionary<int,Post>();
        ActionJournal IOrderIssuer.Journal=>Journal;
        bool IOrderIssuer.CanIssue(OrderContext actor)=>CanIssue(actor);
        bool IOrderIssuer.Reply(OrderContext actor,bool ok,string reason)=>Reply(actor,ok,reason);
        IReadOnlyList<Unit> IBuildingHost.Units=>army.Units;
        bool IBuildingHost.Protected(int x,int z)=>army.Protected(x,z);
        double IBuildingHost.RememberedHeight(int side,int x,int z)=>Intel[side].Surface[Intel[side].Index(x,z)];
        Post IBuildingHost.Register(int side,Compound site)=>Register(side,site);
        bool IBuildingHost.Move(OrderContext actor,Unit unit,Place goal)=>army.Move(actor,unit,goal);
        void IBuildingHost.ReleaseOrder(Unit unit,string reason)=>army.ReleaseOrder(unit,reason);
        internal ActionJournal Journal=>army.Journal;
        int IOrderFacts.Vision(int side)=>Intel[side].Revision;
        int IOrderFacts.Balance(int side)=>Teams[side].Ore;
        readonly Army army;
        readonly VoxelWorld w;
        public readonly Force[] Teams;
        readonly HomeField[] grid;
        public HomeField HomeField(int side)=>grid[side].AtTime(army.Works.Time);
        public readonly List<Post> Posts=new List<Post>();
        public int Active {get;private set;}
        public int Result {get;private set;}
        public Force Current=>Teams[Active];
        public string Message {get;private set;}="";
        internal Engagement(Army a){
            army=a;w=a.World;
            weapons=new FireControl(this,a.Map,Visible);
            a.Works.Bind(new WorkSession(this));
            Teams=new Force[w.Camps?.Sites.Length??2];Intel=new Recon[Teams.Length];
            grid=new HomeField[Teams.Length];
            vision=new VisionOrders(Intel);
            teamSites=side=>Teams[side].Sites;
            sites=new BuildingWorks(this,Teams,a.Works,a.Map);
            logistics=new Logistics(a,Teams,Posts,this);
            production=new Production(this,Teams,a.Units,(pos,spec,r)=>a.Map.Nearest(pos,spec,r),a.Spawn);
            interrupts=new WorkInterrupt(a.Works,sites,id=>postById[id]);
            feedback=new string[Teams.Length];
            for(int i=0;i<Teams.Length;i++)Teams[i]=new Force();
        }
        internal void Enlist(Unit u,int side){
            u.Type=TrialRules.Find(u.Spec.Key)??throw new ArgumentException("无配置 "+u.Spec.Key);
            u.Side=side;u.Hp=u.Type.Health;
            if(u.Screen)u.Charge=TrialRules.MobileShield;
        }
        internal bool FindPost(int id,out Post post)=>postById.TryGetValue(id,out post);
        internal Post Register(int side,Compound site){
            var p=new Post(side,Posts.Count+1,site);
            Teams[side].Sites.Add(p);Posts.Add(p);postById.Add(p.Id,p);
            if(site.Type==Facility.Extractor&&Intel[side]==null)Teams[side].Mine=p.At;
            return p;
        }
        internal void Begin(){
            for(int i=0;i<Teams.Length;i++){
                if(Teams[i].Sites.Count!=7)throw new InvalidOperationException("开局设施不完整 "+i);
                grid[i]=new HomeField(Teams[i].Get(Facility.Command).At,Teams[i].Sites);
                Intel[i]=new Recon(w);
            }
            Observe();
        }
        public void Switch(){
            Journal?.Emit("switch",Active,"to",1-Active);
            Active=1-Active;army.SelectedCrew.Clear();Message="";
        }
        // Only the legacy player-facing wrappers publish to the HUD.
        readonly string[] feedback;
        internal bool CanIssue(OrderContext actor)=>(uint)actor.Side<Teams.Length&&!Teams[actor.Side].Defeated&&Result==0;
        internal string FeedbackFor(int side)=>feedback[side]??"";
        internal OrderContext Player=>new OrderContext(Active);
        internal OrderContext PlayerCrew=>new OrderContext(Active,army.SelectedCrew);
        bool Publish(bool ok){
            Message=CanIssue(Player)?FeedbackFor(Active):"对局已结束";
            return ok;
        }
        bool Reply(OrderContext actor,bool ok,string reason){
            feedback[actor.Side]=reason;
            Journal?.End(actor.Side,ok,reason);return ok;
        }
        readonly Logistics logistics;
        public bool Load(Unit vehicle,Unit passenger)=>Publish(logistics.Load(Player,vehicle,passenger));
        public bool Unload(Unit vehicle)=>Publish(logistics.Unload(Player,vehicle));
        public bool Boost(Unit u)=>Publish(logistics.Boost(Player,u));
        public bool Retreat(OrderContext actor,Unit u)=>logistics.Retreat(actor,u);
        public bool Retreat(Unit u)=>Publish(Retreat(Player,u));
        internal bool DeployResident(int side,Unit unit)=>logistics.DeployResident(new OrderContext(side),unit);
        public bool DeployResident(OrderContext actor)=>logistics.DeployResident(actor);
        public bool DeployResident()=>Publish(DeployResident(Player));
        public int Used(int side)=>production.Used(side);
        public bool NeedsRescue(int side)=>production.NeedsRescue(side);
        public bool Train(OrderContext actor,Troop type)=>production.Train(actor,type);
        public bool CancelTraining(OrderContext actor)=>production.CancelTraining(actor);
        public bool Train(Troop r)=>Publish(Train(Player,r));
        public bool CancelTraining()=>Publish(CancelTraining(Player));
        internal FireControl MissionFire=>weapons;
        internal bool CanFire(Unit u,Contact t)=>weapons.CanFire(u,t);
        bool ReportWorks(bool ok){
            if(ok)army.Missions?.SyncWorks();
            return ok;
        }
        public bool Upgrade(OrderContext actor,Post post)=>ReportWorks(sites.Upgrade(actor,post));
        public bool Build(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null)=>ReportWorks(sites.Build(actor,kind,x,z,grade,ruin));
        public bool Cancel(OrderContext actor,Post post)=>ReportWorks(sites.Cancel(actor,post));
        public Foundation PreviewBuild(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null)
            =>sites.PreviewBuild(actor,kind,x,z,grade,ruin);
        public Foundation PreviewBuild(Facility kind,int x,int z,Grade grade,Post ruin=null)
            =>PreviewBuild(PlayerCrew,kind,x,z,grade,ruin);
        public bool Upgrade(Post p)=>Publish(Upgrade(Player,p));
        public bool Build(Facility kind,int x,int z,Grade grade,Post ruin=null)=>Publish(Build(PlayerCrew,kind,x,z,grade,ruin));
        public bool Cancel(Post p)=>Publish(Cancel(Player,p));
        void Eliminate(int side){
            var f=Teams[side];f.Defeated=true;
            Journal?.Emit("eliminated",side,"at",f.Sites.Find(p=>p.Kind==Facility.Command).At);
            foreach(var j in army.Works.Jobs)if(j.Side==side&&!j.Terminal)army.Works.Fail(j.Id);
            foreach(var p in f.Sites){
                if(p.Busy)sites.Finish(p,true,false);
                if(p.Hp<=0)continue;
                army.Map.Unregister(p.Site.Lot);p.Hp=0;
                Journal?.Site(p,"retired",side);
            }
            foreach(var u in army.Units)if(u.Side==side&&u.Hp>0){
                army.ReleaseOrder(u,"eliminated");u.Hp=0;u.Transport=null;u.Cargo.Clear();
            }
            f.Queue.Clear();f.Rescue=f.Training=0;
        }

        internal void Step(double dt){
            if(Result!=0)return;
            if(Journal!=null)Journal.Resolving=true;
            foreach(var p in Posts)sites.AdvancePost(p,dt);
            for(int i=0;i<Teams.Length;i++)production.Produce(i,dt);
            logistics.Advance(dt);
            scan-=dt;
#if BALANCE
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            if(scan<=0){Observe();long now=System.Diagnostics.Stopwatch.GetTimestamp();VisionTicks+=now-stamp;stamp=now;}
#else
            if(scan<=0)Observe();
#endif
            army.Missions?.Tick();
            weapons.Fight(dt);
#if BALANCE
            FightTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-stamp;
#endif
            int alive=0,last=0;
            for(int i=0;i<Teams.Length;i++){
                if(Teams[i].Defeated)continue;
                if(Teams[i].Level(Facility.Command)==0)Eliminate(i);
                else {alive++;last=i;}
            }
            if(alive<=1){
                Result=alive==0?-1:last+1;
                army.Missions?.EndMatch();
            }
            if(Journal!=null)Journal.Resolving=false;
        }
#if BALANCE
        public long VisionTicks,FightTicks;
        public double FirstShot=-1,FirstHit=-1;
        public readonly double[] Threat={-1,-1},BaseHit={-1,-1};
        public int Shots,Impacts;
        public double Skirmish=-1;
        readonly Queue<(double t,int damage)> recent=new Queue<(double,int)>();
        int total;
        void Track(int damage){
            if(Skirmish>=0)return;
            double now=army.Works.Time;
            recent.Enqueue((now,damage));total+=damage;
            while(recent.Count>0&&recent.Peek().t<now-12)total-=recent.Dequeue().damage;
            if(total>=250)Skirmish=now;
        }
#endif
    }
}
