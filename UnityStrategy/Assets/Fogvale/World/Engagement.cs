using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Army
    {
        public Engagement Battle {get;private set;}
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
            Scene=new Landscape(this);
            Battle.Begin();
        }
        internal void ReleaseOrder(Unit u,string reason="released"){u.ResetOrders();Halt(u,reason);}
    }
    public sealed partial class Unit
    {
        public int Side;
        public Troop Type;
        public Unit Transport;
        public bool Sheltered,Retreating;
        public double Drop,Charge,Recharge,Reload,Boost,Cooldown,Secondary;
        public Place Landing;
        public readonly List<Unit> Cargo=new List<Unit>();
        public bool Ready=>Hp>0&&Transport==null&&!Sheltered&&Drop<=0;
        public bool Screen=>Spec.Key=="aegis"||Spec.Key=="escort";
        public int Load {get{int n=0;foreach(var u in Cargo)n+=u.Type.Load;return n;}}
        internal Contact? Focus;
        public bool Attacking=>Focus.HasValue||Assault.HasValue;
        internal Place? Assault;
        internal double Reorder;
        internal void ResetOrders(){Focus=null;Assault=null;Retreating=false;Reorder=0;}
    }
    public sealed class Post
    {
        public readonly int Side,Id;
        public Compound Site;
        public Facility Kind=>Site.Type;
        public FacilitySpec Spec=>TrialRules.Buildings[Kind];
        public Place At=>new Place(Site.Lot.X,Site.Lot.Bottom,Site.Lot.Z);
        public int Level=1,Hp,Cost;
        public Grade Grade=Grade.Normal;
        public double Remaining,Duration,Cooldown,Charge,Recharge,Remainder;
        public readonly List<GridPoint> FillSteps=new List<GridPoint>();
        public int Filled,FillCost;
        public double FillSeconds;
        public bool Filling=>Building&&Filled<FillSteps.Count;
        public bool Building,Established;
        public bool Live=>Hp>0&&!Building;
        public bool Busy=>Remaining>0;
        public int MaxHp=>(int)Ceiling(Spec.Health*TrialRules.HealthBonus(Kind,Level)*TrialRules.Strength[(int)Grade]);
        public Post(int side,int id,Compound site){Side=side;Id=id;Site=site;Established=true;Hp=MaxHp;
            if(Kind==Facility.Shield)Charge=TrialRules.ShieldMax(1);}
    }
    public sealed class Force
    {
#if BALANCE
        public int Received,LostStock;
        public double Potential;
#endif
        public int Ore=TrialRules.StartOre;
        public Place Mine;
        public bool Defeated;
        public double Rescue,LastAirHit=-1000;
        public bool Starter(Post p)=>p.At.I==Mine.I&&p.At.J==Mine.J;
        public int Rate(Post p)=>Starter(p)?TrialRules.Income[p.Level-1]:TrialRules.FrontIncome[p.Level-1];
        public double Fraction,Training;
        public readonly List<Troop> Queue=new List<Troop>();
        public readonly List<Post> Sites=new List<Post>();
        public Post Get(Facility kind)=>Sites.Find(p=>p.Live&&p.Kind==kind);
        public int Level(Facility kind)=>Get(kind)?.Level??0;
        public int Population=>Level(Facility.Quarters)>0?TrialRules.Population[Level(Facility.Quarters)-1]:0;
        public int Capacity=>Level(Facility.Depot)>0?TrialRules.Cap[Level(Facility.Depot)-1]:TrialRules.ReserveCapacity;
        public int Income{
            get{
                if(Defeated)return 0;
                int total=0;
                foreach(var p in Sites)if(p.Live&&p.Kind==Facility.Extractor)total+=Rate(p);
                return total==0?TrialRules.EmergencyIncome:total;
            }
        }
    }
    public sealed partial class Engagement : IFactionOrders
    {
        readonly Army army;
        readonly VoxelWorld w;
        public readonly Force[] Teams;
        public readonly List<Post> Posts=new List<Post>();
        public int Active {get;private set;}
        public int Result {get;private set;}
        public Force Current=>Teams[Active];
        public string Message {get;private set;}="";
        internal Engagement(Army a){
            army=a;w=a.World;
            Teams=new Force[w.Camps?.Sites.Length??2];Intel=new Recon[Teams.Length];
            feedback=new string[Teams.Length];
            for(int i=0;i<Teams.Length;i++)Teams[i]=new Force();
        }
        internal void Enlist(Unit u,int side){
            u.Type=TrialRules.Find(u.Spec.Key)??throw new ArgumentException("无配置 "+u.Spec.Key);
            u.Side=side;u.Hp=u.Type.Health;
            if(u.Screen)u.Charge=TrialRules.MobileShield;
        }
        internal Post Register(int side,Compound site){
            var p=new Post(side,Posts.Count+1,site);
            Teams[side].Sites.Add(p);Posts.Add(p);
            if(site.Type==Facility.Extractor&&Intel[side]==null)Teams[side].Mine=p.At;
            return p;
        }
        internal void Begin(){
            for(int i=0;i<Teams.Length;i++){
                if(Teams[i].Sites.Count!=7)throw new InvalidOperationException("开局设施不完整 "+i);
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
        bool Owns(OrderContext actor,Post p)=>p!=null&&p.Side==actor.Side&&Teams[actor.Side].Sites.Contains(p);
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
        bool Reject(string reason){Message=reason;Journal?.End(Active,false,reason);return false;}
        bool Accept(string text="已接令"){Message=text;Journal?.End(Active,true,text);return true;}
        public int Used(int side){
            int count=0;
            foreach(var u in army.Units)if(u.Side==side&&u.Hp>0)count+=u.Type.Pop;
            foreach(var r in Teams[side].Queue)count+=r.Pop;
            return count;
        }
        public bool NeedsRescue(int side){
            var f=Teams[side];
            if(f.Defeated||f.Rescue>0||f.Get(Facility.Command)==null)return false;
            foreach(var u in army.Units)if(u.Side==side&&u.Hp>0&&u.Spec.Rate>0)return false;
            return f.Get(Facility.Arsenal)==null||f.Population<=Used(side);
        }
        public bool Train(Troop r)=>Publish(Train(Player,r));
        public bool Train(OrderContext actor, Troop r){
            if(!CanIssue(actor))return false;
            if(r?.Spec.Key=="worker"&&NeedsRescue(actor.Side)){
                var h=Teams[actor.Side].Get(Facility.Command);
                Journal?.Begin(this,actor,"train",post:h.Id,key:"worker");
                if(Teams[actor.Side].Ore<r.Cost)return Reply(actor,false,"应急工人矿石不足");
                Teams[actor.Side].Ore-=r.Cost;Teams[actor.Side].Rescue=r.Seconds;
                Journal?.Ore(this,actor.Side,-r.Cost,"train",post:h.Id,key:"worker");
                return Reply(actor,true,"指挥基地紧急补充一名工程兵");
            }
            if(Teams[actor.Side].Rescue>0&&r?.Spec.Key=="worker"){
                Journal?.Begin(this,actor,"train",key:"worker");return Reply(actor,false,"总部正在训练应急工人");
            }
            Journal?.Begin(this,actor,"train",post:Teams[actor.Side].Get(Facility.Arsenal)?.Id??0,key:r?.Spec.Key);
            var f=Teams[actor.Side];
            if(r==null||f.Level(Facility.Arsenal)<r.Level)return Reply(actor,false,"兵工厂等级不足");
            if(f.Queue.Count>=TrialRules.QueueLimit)return Reply(actor,false,"队列已满");
            if(f.Population<Used(actor.Side)+r.Pop)return Reply(actor,false,"兵营容量不足");
            if(f.Ore<r.Cost)return Reply(actor,false,"矿石不足");
            f.Ore-=r.Cost;f.Queue.Add(r);
            Journal?.Ore(this,actor.Side,-r.Cost,"train",post:f.Get(Facility.Arsenal).Id,key:r.Spec.Key);
            return Reply(actor,true,"排队训练 "+r.Spec.Name);
        }
        public bool CancelTraining()=>Publish(CancelTraining(Player));
        public bool CancelTraining(OrderContext actor){
            if(!CanIssue(actor))return false;
            var f=Teams[actor.Side];int i=f.Queue.Count-1;
            Journal?.Begin(this,actor,"cancelTraining",post:f.Get(Facility.Arsenal)?.Id??0,key:i<0?null:f.Queue[i].Spec.Key);
            if(i<0)return Reply(actor,false,"无排队训练");
            f.Ore+=f.Queue[i].Cost;
            Journal?.Ore(this,actor.Side,f.Queue[i].Cost,"cancelTraining",post:f.Get(Facility.Arsenal)?.Id??0,key:f.Queue[i].Spec.Key);
            f.Queue.RemoveAt(i);
            if(i==0)f.Training=0;
            return Reply(actor,true,"已撤销队尾训练");
        }
        void Produce(int side,double dt){
            var f=Teams[side];
            if(f.Defeated)return;
            void Credit(Post src,int rate,ref double carry,string cause){
                if(f.Ore>=f.Capacity)return;
                carry+=dt*rate/60;
                int amount=(int)carry;
                if(amount==0)return;
                carry-=amount;amount=Min(amount,f.Capacity-f.Ore);f.Ore+=amount;
                Journal?.Ore(this,side,amount,cause,post:src.Id);
#if BALANCE
                f.Received+=amount;
#endif
            }
#if BALANCE
            f.Potential+=dt*f.Income/60;
#endif
            bool activeMine=false;
            foreach(var mine in f.Sites)if(mine.Live&&mine.Kind==Facility.Extractor){
                activeMine=true;Credit(mine,f.Rate(mine),ref mine.Remainder,"mine");
            }
            var h=f.Get(Facility.Command);
            if(h==null)return;
            if(!activeMine)Credit(h,TrialRules.EmergencyIncome,ref f.Fraction,"emergency");
            if(f.Rescue>0){
                f.Rescue-=dt;
                if(f.Rescue<=1e-7){
                    var gatePoint=army.Map.Nearest(h.Site.Gate,Roster.worker,16);
                    if(gatePoint.HasValue){
                        f.Rescue=0;
                        var worker=army.Spawn(Roster.worker,gatePoint.Value,PI/2,side);
                        Journal?.Emit("trained",side,"post",h.Id,"unit",worker.Id,"key","worker","at",worker.Position,
                            "heading",worker.Heading,"training",TrialRules.Find("worker").Seconds);
                    }else f.Rescue=.5;
                }
            }
            var factory=f.Get(Facility.Arsenal);
            if(f.Queue.Count==0||factory==null||f.Population<Used(side))return;
            var r=f.Queue[0];
            f.Training+=dt;
            if(f.Training<r.Seconds)return;
            var gate=factory.Site.Gate;
            Place? p=r.Spec.Air?gate:army.Map.Nearest(gate,r.Spec,12);
            if(!p.HasValue)return;
            var trained=army.Spawn(r.Spec,p.Value,PI/2,side);
            Journal?.Emit("trained",side,"post",factory.Id,"unit",trained.Id,"key",r.Spec.Key,"at",trained.Position,
                "heading",trained.Heading,"training",f.Training);
            f.Training=0;f.Queue.RemoveAt(0);
        }
        public bool Upgrade(Post p)=>Publish(Upgrade(Player,p));
        public bool Upgrade(OrderContext actor, Post p){
            if(!CanIssue(actor))return false;
            Journal?.Begin(this,actor,"upgrade",post:p?.Id??0,at:p?.At,key:p?.Kind.ToString());
            if(!Owns(actor,p)||!p.Live||p.Busy)return Reply(actor,false,"设施不可升级");
            if(p.Level>=TrialRules.MaxLevel||p.Kind!=Facility.Command&&p.Level>=Teams[actor.Side].Level(Facility.Command))
                return Reply(actor,false,"达到等级上限");
            p.Cost=TrialRules.UpgradeCost(p.Spec,p.Level);
            if(Teams[actor.Side].Ore<p.Cost)return Reply(actor,false,"矿石不足");
            Teams[actor.Side].Ore-=p.Cost;p.Duration=p.Remaining=TrialRules.UpgradeTime(p.Spec,p.Level);
            Journal?.Ore(this,actor.Side,-p.Cost,"upgrade",post:p.Id,key:p.Kind.ToString());
            Journal?.Site(p,"upgrade",actor.Side);
            return Reply(actor,true,"升级中");
        }
        public bool Build(Facility kind,int x,int z,Grade grade,Post ruin=null)=>Publish(Build(PlayerCrew,kind,x,z,grade,ruin));
        public bool Build(OrderContext actor, Facility kind,int x,int z,Grade grade,Post ruin=null){
            if(!CanIssue(actor))return false;
            Journal?.Begin(this,actor,ruin==null?"build":"rebuild",post:ruin?.Id??0,key:kind.ToString(),
                goal:Owns(actor,ruin)?ruin.At:(Visible(actor.Side,x,z)?new Place(x,Intel[actor.Side].Surface[Intel[actor.Side].Index(x,z)],z):(Place?)null),grade:grade.ToString());
            Journal?.Emit("footprint",actor.Side,"order",Journal.CurrentOrder,"x",x,"z",z,"selected",actor.CrewIds);
            var q=PreviewBuild(actor,kind,x,z,grade,ruin);
            if(q.Error!="")return Reply(actor,false,q.Error);
            if(Teams[actor.Side].Ore<q.Cost)return Reply(actor,false,"矿石不足，含填筑需 "+q.Cost);
            var s=TrialRules.Buildings[kind];
            var lot=q.Lot;var crew=q.Crew;int cost=q.Cost;
            var site=new Compound(kind,lot,ruin?.Site.Turns??0,crew[0].goal,new Place(x,lot.Bottom,z));
            var retired=Teams[actor.Side].Sites.Find(a=>!a.Established&&a.Hp==0&&a.Kind==kind&&a.At.I==x&&a.At.J==z);
            var p=ruin??retired??Register(actor.Side,site);
            p.Established=ruin!=null;p.Site=site;p.Grade=grade;p.Building=true;p.Hp=1;
            p.FillSteps.Clear();p.FillSteps.AddRange(q.Steps);p.Filled=0;p.FillCost=q.Extra;p.FillSeconds=q.Work;
            p.Duration=p.Remaining=s.Seconds+q.Work;p.Cost=cost;Teams[actor.Side].Ore-=cost;
            Journal?.Emit("foundation",actor.Side,"post",p.Id,"order",Journal.CurrentOrder,"count",q.Fill,"ore",q.Extra,"work",q.Work);
            if(Journal!=null){
                string action=ruin==null?"build":"rebuild";
                Journal.Ore(this,actor.Side,-cost,action,post:p.Id,key:kind.ToString());
                Journal.Site(p,action,actor.Side);
            }
            army.Map.Add(lot);
            int assigned=0;
            foreach(var pair in crew){
                if(army.Move(actor,pair.u,pair.goal)){
                    pair.u.Job=WorkId.Building(p.Id);assigned++;
                    Journal?.Emit("assign",actor.Side,"unit",pair.u.Id,"post",p.Id,"job",0,"goal",pair.goal,"order",Journal.CurrentOrder);
                }
            }
            if(assigned==0){Finish(p,true,true);return Reply(actor,false,"工位已不可用");}
            return Reply(actor,true,"已派工 "+assigned+" 人/车");
        }
        public bool Cancel(Post p)=>Publish(Cancel(Player,p));
        public bool Cancel(OrderContext actor, Post p){
            if(!CanIssue(actor))return false;
            Journal?.Begin(this,actor,"cancelSite",post:p?.Id??0,key:p?.Kind.ToString(),at:p?.At);
            if(!Owns(actor,p)||!p.Busy)return Reply(actor,false,"无可取消的工序");
            Finish(p,true,true);return Reply(actor,true,"已退未施工部分");
        }
        void Finish(Post p,bool abort,bool refund){
            if(refund){
                int value=(int)Floor(p.Cost*p.Remaining/p.Duration);
                Teams[p.Side].Ore+=value;
                Journal?.Ore(this,p.Side,value,p.Building?"refundBuild":"refundUpgrade",post:p.Id,key:p.Kind.ToString());
            }
            foreach(var u in army.Units)if(u.Job==WorkId.Building(p.Id)){u.Job=WorkId.None;army.ReleaseOrder(u,abort?"siteInterrupted":"siteCompleted");}
            if(p.Building){
                p.Charge=0;p.Recharge=0;
                if(abort){army.Map.Unregister(p.Site.Lot);p.Hp=0;}
                else{p.Hp=p.MaxHp;p.Established=true;if(p.Kind==Facility.Shield)p.Charge=TrialRules.ShieldMax(p.Level);}
            }else if(!abort){
                int old=p.MaxHp;p.Level++;p.Hp+=p.MaxHp-old;
            }
            Journal?.Site(p,abort?(refund?"cancelled":"interrupted"):(p.Building?"built":"upgraded"),p.Side);
            p.Remaining=0;p.Building=false;
        }
        void AdvancePost(Post p,double dt){
            if(!p.Busy)return;
            double rate=1;
            if(p.Building){
                rate=0;
                foreach(var u in army.Units)if(u.Job==WorkId.Building(p.Id)&&u.Ready&&u.State==Activity.Working&&p.Site.Lot.Contains(u.Position.X,u.Position.Z,u.Spec.Reach)&&Abs(u.Position.Y-p.At.Y)<=3)
                    rate+=u.Spec.Rate/Roster.worker.Rate;
            }
            if(p.Filling&&rate>0){
                double work=p.Duration-p.Remaining+rate*dt;
                while(p.Filled<p.FillSteps.Count&&work+1e-7>=(p.Filled+1)*TrialRules.FoundationSeconds){
                    var point=p.FillSteps[p.Filled];
                    if(!w.CanFill(point.X,point.Y,point.Z)||Abs(w.Top(point.X,point.Z)-point.Y)>.01||
                       w.WaterTop(point.X,point.Z)!=Column.Dry||
                       !w.Set(point.X,point.Y,point.Z,new Piece(Block.Cobble,false,ProjectKind.Fill,Grade.Normal,TrialRules.Material(Stock.Stone).hp))){
                        Finish(p,true,false);return;
                    }
                    p.Filled++;
                    Journal?.Emit("pad",p.Side,"post",p.Id,"at",new Place(point.X,point.Y,point.Z),"progress",p.Filled);
                }
            }
            p.Remaining-=rate*dt;
            if(p.Remaining<=0)Finish(p,false,false);
            else if(p.Building)p.Hp=Max(1,(int)(p.MaxHp*(1-p.Remaining/p.Duration)));
        }
        internal void Step(double dt){
            if(Result!=0)return;
            if(Journal!=null)Journal.Resolving=true;
            foreach(var p in Posts)AdvancePost(p,dt);
            for(int i=0;i<Teams.Length;i++)Produce(i,dt);
            Logistics(dt);
            scan-=dt;
#if BALANCE
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
            if(scan<=0){Observe();long now=System.Diagnostics.Stopwatch.GetTimestamp();VisionTicks+=now-stamp;stamp=now;}
#else
            if(scan<=0)Observe();
#endif
            Fight(dt);
#if BALANCE
            FightTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-stamp;
#endif
            int alive=0,last=0;
            for(int i=0;i<Teams.Length;i++){
                if(Teams[i].Defeated)continue;
                if(Teams[i].Level(Facility.Command)==0)Eliminate(i);
                else {alive++;last=i;}
            }
            if(alive<=1)Result=alive==0?-1:last+1;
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
