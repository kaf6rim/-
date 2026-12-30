using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class Army : IMovementOrders
    {
        public ActionJournal Journal;
        public readonly Passage Map;
        public readonly Construction Works;
        readonly Dictionary<int,Unit> byId=new Dictionary<int,Unit>();
        internal bool FindUnit(int id,out Unit unit)=>byId.TryGetValue(id,out unit);
        public readonly List<Unit> Units=new List<Unit>();
        public VoxelWorld World=>Map.World;
        public Place Base {get;private set;}
        public Landscape Scene {get;private set;}
        public int LastExpanded=>motion.LastExpanded;
        readonly Movement motion;
        readonly Workforce crew;
        public void SelectWorkers(IEnumerable<Unit> selection){
            SelectedCrew.Clear();
            foreach(var u in selection)if(u.Spec.Rate>0)SelectedCrew.Add(u.Id);
        }
        public int SelectedCount=>SelectedCrew.Count;
        internal readonly HashSet<int> SelectedCrew=new HashSet<int>();
        public bool Protected(int x,int z)=>crew.Protected(x,z);
        public double EstimatedRate(ProjectPlan plan,int count)=>crew.EstimatedRate(plan,count);
        public int Available(ProjectPlan plan)=>crew.Available(plan);
        public bool Reachable(ProjectPlan plan)=>crew.Reachable(plan);
        void Assigned(Unit u,Place goal){
            Journal?.Emit("assign",u.Side,"unit",u.Id,"post",0,"job",u.Job.Id,"goal",goal,"order",Journal.CurrentOrder);
        }
        void BlockedEvent(Unit u,string why){
            Journal?.Emit("blocked",u.Side,"ticket",u.CommandId,"unit",u.Id,"at",u.Position,
                "reason",why,"goal",u.Target,"order",Journal.CurrentOrder);
        }
        void Ended(Unit u,string reason){
            if(u.Target.HasValue)Journal?.Emit("motionEnd",u.Side,"ticket",u.CommandId,"unit",u.Id,"at",u.Position,
                "heading",u.Heading,"goal",u.Target.Value,"reason",reason,"order",Journal.CurrentOrder,"shot",Journal.Shot);
        }
        public Army(VoxelWorld world){
            Map=new Passage(world);
            OrderContext PlayerWorkers()=>new OrderContext(Battle?.Active??0,SelectedCrew);
            motion=new Movement(Map,Units,()=>Works.Time,u=>crew.NextAnchor(u),Ended,BlockedEvent);
            crew=new Workforce(Units,Map,motion,()=>Works,PlayerWorkers,Assigned);
            Works=new Construction(world,crew,player:PlayerWorkers); Works.BeforeWork+=Step;
        }
        Landscape CreateLandscape(bool garden=false){
            Action<int,Compound> register=null;
            if(Battle!=null)register=(side,site)=>Battle.Register(side,site);
            return new Landscape(new LandscapeInputs(Map,Units,Base,Summit,register,Emit,Splash),garden);
        }
        public Unit Spawn(UnitSpec s,Place target,double yaw=PI/2,int side=0){
            var p=target;
            if(s.Air)p=new Place(p.X,motion.AirFloor(p.X,p.Z)+s.Altitude,p.Z);
            else if(!Map.Stand(p,s))throw new ArgumentException("部署净空不足 "+s.Name+" "+p);
            var u=new Unit(Units.Count+1,s,p,yaw);
            if(Battle!=null)Battle.Enlist(u,side);
            Units.Add(u);byId.Add(u.Id,u);
            return u;
        }
        public void Deploy(bool range=false,bool garden=false){
            if(!range&&!garden&&World.Camps!=null){DeployCamps(World.Camps);return;}
            // Authored test ranges and custom worlds have no campaign plan.
            int bx=range?-17:0,bz=range?-18:0;
            double score=double.PositiveInfinity;
            int limit=World.Size/2-36;
            if(!range)for(int z=-limit;z<=limit;z+=8)for(int x=-limit;x<=limit;x+=8){
                double loss=(x*x+z*z)*.00016;
                if(loss>=score)continue;
                double y=World.Top(x,z);
                for(int j=-12;j<=12;j+=4)for(int i=-12;i<=12;i+=4){
                    loss+=Abs(World.Top(x+i,z+j)-y)+(World.WaterTop(x+i,z+j)==Column.Dry?0:100);
                }
                // Keep the original river-side deployment preference while leaving the banks intact.
                bool river=false;
                for(int i=-20;i<=20;i+=4)if(World.WaterTop(x+i,z+20)!=Column.Dry||World.WaterTop(x-20,z+i)!=Column.Dry){river=true;break;}
                if(!river)loss+=32;
                if(loss<score){score=loss;bx=x;bz=z;}
            }
            Base=new Place(bx,World.Top(bx,bz),bz);
            if(!range){
                int x=bx+8,z=bz-9;
                double y=World.Top(x,z);
                Map.Register(new Barrier(x,z,9,8,y,9));
            }
            void Put(UnitSpec s,int x,int z){
                var target=new Place(x,World.Top(x,z),z);
                if(s.Air){Spawn(s,target);return;}
                bool Free(Place p){
                    if(World.WaterTop(p.I,p.J)!=Column.Dry)return false;
                    foreach(var u in Units)if(u.Position.Distance(p)<Max(s.Radius,s.Length/2)+Max(u.Spec.Radius,u.Spec.Length/2)+.7)return false;
                    return true;
                }
                var pos=Map.Nearest(target,s,48,Free)??Map.Nearest(target,s,World.Size/2);
                if(!pos.HasValue)throw new InvalidOperationException("无法部署 "+s.Name);
                Spawn(s,pos.Value);
            }
            foreach(int i in new[]{4,7,10})Put(Roster.worker,bx+i,bz+5);
            Put(Roster.worker,range?13:bx-3,range?-8:bz+5);
            Put(Roster.car,bx+8,bz);Put(Roster.apc,bx,bz-8);
            Put(Roster.tank,bx-6,bz);Put(Roster.dozer,bx-7,bz+6);
            Put(Roster.mg,bx,bz+10);Put(Roster.artillery,bx+13,bz+8);Put(Roster.car,bx-11,bz);
            Put(Roster.spotter,bx-12,bz-18);Put(Roster.bomber,bx+18,bz+24);
            if(!range)Scene=CreateLandscape(garden);
        }
        // Internal movement (pursuit, retreat, construction) is already owned by
        // the issuing simulation action and must not be attributed to the player.
        internal bool Owns(OrderContext actor,Unit u)=>u!=null&&u.Side==actor.Side&&
            FindUnit(u.Id,out var live)&&ReferenceEquals(live,u);
        bool MayMove(OrderContext actor)=>Battle==null||Battle.CanIssue(actor);
        internal bool StopInternal(Unit u)=>Stop(new OrderContext(u.Side),u);
        public bool Stop(Unit u)=>Stop(Battle?.Player??default,u);
        public bool Stop(OrderContext actor,Unit u){
            if(!MayMove(actor)||!Owns(actor,u))return false;
            bool command=Journal?.External==true;
            if(command)Journal.Begin(Battle,actor,"stop",unit:u.Id,at:u.Position);
            bool allowed=u.Ready&&u.Spec.Mobile&&!u.Job.Assigned;
            if(!allowed){
                if(command)Journal.End(actor.Side,false,"unitUnavailable");
                return false;
            }
            u.ResetOrders();
            motion.Halt(u,Journal?.Resolving==true?"automaticStop":"stop");
            if(u.Spec.Air)u.Target=motion.Orbit(u,u.Position);
            if(command)Journal.End(actor.Side,true,"stop");
            return true;
        }
        long sequence;
        internal bool MoveInternal(Unit u,Place target)=>Move(new OrderContext(u.Side),u,target);
        public bool Move(Unit u,Place target)=>Move(Battle?.Player??default,u,target);
        internal bool Move(OrderContext actor,Unit u,Place target){
            if(!MayMove(actor)||!Owns(actor,u))return false;
            bool command=Journal?.External==true;
            if(command)Journal.Begin(Battle,actor,"move",unit:u.Id,at:u.Position,goal:target);
            bool ok=Move(u,target,++sequence);
            if(command)Journal.End(actor.Side,ok,ok?"move":MoveError(u));
            return ok;
        }
        static string MoveError(Unit u)=>!u.Ready?"notReady":!u.Spec.Mobile?"immobile":u.Job.Assigned?"onDuty":u.Reason;
        void ReportMove(Unit u,Place target,long ticket,bool ok){
            Journal?.Emit("route",u.Side,"order",Journal.CurrentOrder,"ticket",ticket,"unit",u.Id,"at",u.Position,
                "heading",u.Heading,"goal",target,"resolved",ok?u.Target:null,"ok",ok,"reason",ok?"":MoveError(u));
        }
        bool Move(Unit u,Place target,long ticket){
            if(!u.Ready||!u.Spec.Mobile||u.Job.Assigned){ReportMove(u,target,ticket,false);return false;}
            u.ResetOrders();
            motion.Halt(u);
            if(u.Spec.Air)u.Target=motion.Orbit(u,target);
            else if(!Map.Stand(target,u.Spec)){
                u.Target=target;motion.Blocked(u,"目标净空、支撑或水深不合法");
                ReportMove(u,target,ticket,false);return false;
            }else motion.Order(u,target);
            u.CommandId=ticket;ReportMove(u,target,ticket,true);return true;
        }
        public int MoveGroup(IEnumerable<Unit> group,Place target)=>MoveGroup(Battle?.Player??default,group,target);
        public int MoveGroup(OrderContext actor,IEnumerable<Unit> group,Place target){
            if(!MayMove(actor)||group==null)return 0;
            long ticket=++sequence;
            Journal?.Begin(Battle,actor,"group",goal:target);
            var destinations=new List<(Place p,double r)>();
            int n=0,requested=0;
            foreach(var u in group){
                requested++;
                if(!Owns(actor,u))continue;
                if(!u.Spec.Mobile||u.Job.Assigned){ReportMove(u,target,ticket,false);continue;}
                if(u.Spec.Air){if(Move(u,target,ticket))n++;continue;}
                bool Free(Place q){
                    foreach(var other in destinations)if(q.Distance(other.p)<other.r+u.Spec.Radius+.1&&Abs(q.Y-other.p.Y)<1)return false;
                    return true;
                }
                var end=Map.Nearest(target,u.Spec,12,Free);
                if(Move(u,end??target,ticket)){destinations.Add((end??target,u.Spec.Radius));n++;}
            }
            Journal?.End(actor.Side,n>0,n==0?"noneAccepted":n==requested?"group":"partial",n);
            return n;
        }
#if BALANCE
        public long PathTicks;
#endif
        void Step(double dt){
            Scene?.AdvanceTrees(dt);
#if BALANCE
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            motion.Schedule();
#if BALANCE
            PathTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-stamp;
#endif
            foreach(var u in Units){
                u.Previous=u.Position;
                if(!u.Ready||!u.Spec.Mobile)continue;
                if(u.Spec.Air)motion.Fly(u,dt);
                else {motion.Drive(u,dt/2);motion.Drive(u,dt/2);WaterContact(u);}
            }
        }
    }
}
