using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public enum Activity { Idle,Planning,Moving,Turning,Blocked,Falling,Stranded,Working,Patrol,Guarding }
    public sealed partial class Unit
    {
        public readonly int Id;
        public readonly UnitSpec Spec;
        public int Hp=100,Ammo;
        public WorkId Job {get;internal set;}
        public Place Position,Previous;
        public double Heading,Speed,Acceleration,YawRate,Travel,Vertical,Depth,Pitch,Bank;
        public Activity State;
        public Place? Target {get;internal set;}
        public readonly List<Leg> Path=new List<Leg>();
        public string Reason="";
        internal Route Search;
        internal int Attempts;
        internal long Checked=-1,Support=-1;
        internal double Retry;
        internal Place Origin;
        public int Plans {get;internal set;}
        public long CommandId {get;internal set;}
        public bool Arrived=>State==Activity.Idle||State==Activity.Working;
        internal Unit(int id,UnitSpec spec,Place p,double yaw){
            Id=id; Spec=spec; Ammo=spec.Ammo; Position=Previous=p; Heading=yaw;
            State=spec.Mobile?Activity.Idle:Activity.Guarding;
        }
    }

    public sealed partial class Army : IWorkforce, IMovementOrders
    {
        public readonly Passage Map;
        public readonly Construction Works;
        public readonly List<Unit> Units=new List<Unit>();
        public VoxelWorld World=>Map.World;
        public Place Base {get;private set;}
        public Landscape Scene {get;private set;}
        public int LastExpanded {get;private set;}
        int cursor;
        public Army(VoxelWorld world){
            Map=new Passage(world);
            Works=new Construction(world,this); Works.BeforeWork+=Step;
        }
        public Unit Spawn(UnitSpec s,Place target,double yaw=PI/2,int side=0){
            var p=target;
            if(s.Air)p=new Place(p.X,AirFloor(p.X,p.Z)+s.Altitude,p.Z);
            else if(!Map.Stand(p,s))throw new ArgumentException("部署净空不足 "+s.Name+" "+p);
            var u=new Unit(Units.Count+1,s,p,yaw);
            if(Battle!=null)Battle.Enlist(u,side);
            Units.Add(u);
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
            if(!range)Scene=new Landscape(this,garden);
        }
        // Internal movement (pursuit, retreat, construction) is already owned by
        // the issuing simulation action and must not be attributed to the player.
        internal bool Owns(OrderContext actor,Unit u)=>u!=null&&u.Side==actor.Side&&
            (uint)(u.Id-1)<Units.Count&&ReferenceEquals(Units[u.Id-1],u);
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
            Halt(u,Journal?.Resolving==true?"automaticStop":"stop");
            if(u.Spec.Air)u.Target=Orbit(u,u.Position);
            if(command)Journal.End(actor.Side,true,"stop");
            return true;
        }
        void Halt(Unit u,string reason="replaced"){
            if(u.Target.HasValue)Journal?.Emit("motionEnd",u.Side,"ticket",u.CommandId,"unit",u.Id,"at",u.Position,
                "heading",u.Heading,"goal",u.Target.Value,"reason",reason,"order",Journal.CurrentOrder,"shot",Journal.Shot);
            u.CommandId=0;u.Target=null;u.Search=null;u.Path.Clear();u.Speed=u.Acceleration=u.YawRate=0;
            u.State=Activity.Idle;u.Reason="";u.Support=-1;u.Attempts=0;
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
            Halt(u);
            if(u.Spec.Air)u.Target=Orbit(u,target);
            else if(!Map.Stand(target,u.Spec)){
                u.Target=target;Blocked(u,"目标净空、支撑或水深不合法");
                ReportMove(u,target,ticket,false);return false;
            }else Order(u,target);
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
        void Order(Unit u,Place target){
            u.Target=target;u.Attempts=0;Plan(u);
        }
        void Plan(Unit u){
            u.Path.Clear();u.Speed=0;u.State=Activity.Planning;u.Reason="";
            u.Search=new Route(Map,u.Spec,u.Position,u.Target.Value);u.Plans++;
        }
        void Blocked(Unit u,string why){
            u.Speed=0;u.Reason=why;u.Search=null;u.Path.Clear();
            u.State=Activity.Blocked;u.Checked=World.Revision;u.Retry=Works.Time+1.5;
            Journal?.Emit("blocked",u.Side,"ticket",u.CommandId,"unit",u.Id,"at",u.Position,
                "reason",why,"goal",u.Target,"order",Journal.CurrentOrder);
        }
        void Schedule(){
            LastExpanded=0;
            int n=Units.Count;
            for(int i=0;i<n;i++){
                var u=Units[cursor++%n];var search=u.Search;
                if(search==null)continue;
                int before=search.Expanded;
                bool done=search.Advance(16);
                LastExpanded+=search.Expanded-before;
                if(done){
                    u.Search=null;
                    if(search.Path.Count==0){
                        if(u.Job.IsTerrain&&NextAnchor(u))continue;
                        Blocked(u,"无法通行，等待地形变化");
                        // An opening made after this search visited its frontier
                        // must still qualify for the normal delayed retry.
                        u.Checked=search.Revision;
                    }else{
                        u.Path.AddRange(search.Path);u.Origin=u.Position;
                        u.State=Activity.Moving;u.Checked=search.Revision;
                    }
                }
                if(LastExpanded>=64)break;
            }
        }
        bool Validate(Unit u){
            if(u.Checked==World.Revision)return true;
            var p=u.Position;
            foreach(var leg in u.Path){
                if((Map.Changed(p,leg.End,u.Checked)||leg.Cuts!=null)&&!Map.Recheck(p,leg.End,u.Spec,leg.Cuts))return false;
                p=leg.End;
            }
            u.Checked=World.Revision;return true;
        }
        bool Supported(Unit u,double dt){
            var p=u.Position;
            if(u.Support==World.Version(World.ChunkAt(p.I,p.J))&&u.State!=Activity.Falling)return u.State!=Activity.Stranded;
            double below=World.NearestFloor(p.I,p.J,p.X-p.I,p.Z-p.J,p.Y,p.Y+.04);
            if(World.SolidAt(p.I,p.Y+.045,p.J,p.X-p.I,p.Z-p.J)){
                var lift=Map.Ground(p.X,p.Z,p.Y);
                if(lift.Y>p.Y&&Map.Stand(lift,u.Spec)){
                    u.Position=p=lift;below=lift.Y;
                    if(u.Target.HasValue)Plan(u);
                }
            }
            if(p.Y>below+.04&&!World.SolidAt(p.I,p.Y+.04,p.J,p.X-p.I,p.Z-p.J)){
                u.State=Activity.Falling;u.Speed=0;u.Path.Clear();u.Search=null;u.Vertical-=12*dt;
                u.Position=new Place(p.X,Max(below,p.Y+u.Vertical*dt),p.Z);
                u.Support=-1;return false;
            }
            u.Vertical=0;u.Depth=World.Water.Depth(p.I,p.J,p.Y);
            u.Support=World.Version(World.ChunkAt(p.I,p.J));
            if(!Map.Stand(p,u.Spec)){
                u.State=Activity.Stranded;u.Speed=0;u.Path.Clear();u.Search=null;
                u.Reason=u.Depth>u.Spec.Water+.015?"涉水超限":"支撑或净空不足";return false;
            }
            if(u.State==Activity.Falling||u.State==Activity.Stranded){
                u.Reason="";u.State=Activity.Idle;
                if(u.Target.HasValue)Plan(u);
            }
            return true;
        }
        static double Limit(double v,double d)=>Max(-d,Min(d,v));
        static double Angle(double a)=>Atan2(Sin(a),Cos(a));
        void Drive(Unit u,double dt){
            var s=u.Spec;
            if(!Supported(u,dt))return;
            if(!u.Job.IsTerrain&&u.State==Activity.Blocked&&u.Target.HasValue&&u.Checked!=World.Revision&&Works.Time>=u.Retry){
                // Distant water flow also advances Revision. A route cannot
                // succeed while the requested destination itself is illegal.
                if(Map.Stand(u.Target.Value,s))Plan(u);
                else Blocked(u,"目标净空、支撑或水深不合法");
                return;
            }
            if(u.Path.Count==0){if(u.State!=Activity.Turning)u.Acceleration=0;return;}
            if(!Validate(u)){Plan(u);return;}
            var leg=u.Path[0];var end=leg.End;var p=u.Position;
            double distance=p.Distance(end);
            if(distance<.035&&Abs(end.Y-p.Y)<.1){
                u.Path.RemoveAt(0);u.Origin=p;
                if(u.Path.Count==0){Halt(u,"arrived");u.State=!u.Job.Assigned?Activity.Idle:Activity.Working;}
                return;
            }
            double heading=Atan2(end.X-p.X,end.Z-p.Z),delta=Angle(heading-u.Heading);
            u.YawRate=0;
            if(s.Turn>0){
                double yaw=Limit(delta,s.Turn*dt);
                u.YawRate=yaw/dt;
                if(Abs(delta)>s.Turn*dt){
                    heading=u.Heading+yaw;
                    double look=Min(distance*.4,Max(.12,u.Speed*dt+.03));
                    var q=Map.Ground(p.X+Sin(heading)*look,p.Z+Cos(heading)*look,p.Y);
                    if(leg.Cuts!=null||Abs(delta)>=.84||distance<=Max(.55,u.Speed*Abs(delta)/s.Turn*1.4)||
                        !Map.Sweep(p,q,s)||!Map.Sweep(q,end,s)){
                        u.State=Activity.Turning;u.Heading=heading;u.Speed=u.Acceleration=0;return;
                    }
                }
            }
            double target=s.Speed*Map.Factor(p,s)*(u.Retreating?TrialRules.RetreatSpeed:1);
            if(u.Path.Count==1)target=Min(target,Sqrt(2*s.Acceleration*distance));
            u.Acceleration=Limit((target-u.Speed)/dt,s.Acceleration);u.Speed+=u.Acceleration*dt;
            double amount=Min(distance,u.Speed*dt),x=p.X+Sin(heading)*amount,z=p.Z+Cos(heading)*amount;
            double t=Min(1,u.Origin.Distance(new Place(x,0,z))/Max(.001,u.Origin.Distance(end)));
            if(leg.Cuts!=null)Map.CommitContact(new Place(x,p.Y,z),s,leg.Cuts);
            var next=Map.Ground(x,z,u.Origin.Y+(end.Y-u.Origin.Y)*t);
            if(!Map.Sweep(p,next,s)){
                if(++u.Attempts>3)Blocked(u,"路径变化，已停车");else Plan(u);
                return;
            }
            u.Position=next;u.Heading=heading;u.Travel+=amount;u.Support=-1;u.State=Activity.Moving;
        }
#if BALANCE
        public long PathTicks;
#endif
        void Step(double dt){
            Scene?.AdvanceTrees(dt);
#if BALANCE
            long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            Schedule();
#if BALANCE
            PathTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-stamp;
#endif
            foreach(var u in Units){
                u.Previous=u.Position;
                if(!u.Ready||!u.Spec.Mobile)continue;
                if(u.Spec.Air)Fly(u,dt);
                else {Drive(u,dt/2);Drive(u,dt/2);WaterContact(u);}
            }
        }
    }
}
