using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    // Orders start a route. Only contact during execution can commit a planned cut.
    public sealed partial class Movement {
        readonly Passage Map;
        readonly IReadOnlyList<Unit> Units;
        readonly Func<double> now;
        readonly Func<Unit,bool> NextAnchor;
        readonly Action<Unit,string> ended,blocked;
        VoxelWorld World=>Map.World;
        int cursor;
        public int LastExpanded {get;private set;}
        public Movement(Passage map,IReadOnlyList<Unit> units,Func<double> now,Func<Unit,bool> nextAnchor,
            Action<Unit,string> ended,Action<Unit,string> blocked){
            Map=map;Units=units;this.now=now;NextAnchor=nextAnchor;
            this.ended=ended;this.blocked=blocked;
        }
        public void Halt(Unit u,string reason="replaced"){
            if(u.Target.HasValue)ended(u,reason);
            u.CommandId=0;u.Target=null;u.Search=null;u.Path.Clear();u.Speed=u.Acceleration=u.YawRate=0;
            u.State=Activity.Idle;u.Reason="";u.Support=-1;u.Attempts=0;
        }
        public void Order(Unit u,Place target){
            u.Target=target;u.Attempts=0;Plan(u);
        }
        void Plan(Unit u){
            u.Path.Clear();u.Speed=0;u.State=Activity.Planning;u.Reason="";
            u.Search=new Route(Map,u.Spec,u.Position,u.Target.Value);u.Plans++;
        }
        public void Blocked(Unit u,string why){
            u.Speed=0;u.Reason=why;u.Search=null;u.Path.Clear();
            u.State=Activity.Blocked;u.Checked=World.Revision;u.Retry=now()+1.5;
            blocked(u,why);
        }
        public void Schedule(){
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
        public void Drive(Unit u,double dt){
            var s=u.Spec;
            if(!Supported(u,dt))return;
            if(!u.Job.IsTerrain&&u.State==Activity.Blocked&&u.Target.HasValue&&u.Checked!=World.Revision&&now()>=u.Retry){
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
    }
}
