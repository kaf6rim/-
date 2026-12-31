using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class Workforce : IWorkforce
    {
        readonly List<Unit> Units;
        readonly Passage Map;
        readonly Movement movement;
        readonly Func<Construction> orders;
        readonly Func<OrderContext> player;
        readonly Action<Unit,Place> assigned;
        Construction Works=>orders();
        VoxelWorld World=>Map.World;
        public Workforce(List<Unit> units,Passage map,Movement movement,Func<Construction> orders,
            Func<OrderContext> player,Action<Unit,Place> assigned){
            Units=units;Map=map;this.movement=movement;this.orders=orders;
            this.player=player;this.assigned=assigned;
        }
        sealed class Assignment
        {
            public ProjectPlan Plan;
            public List<Place> Spots;
            public int Index;
            public Place Anchor;
        }
        readonly Dictionary<Unit,Assignment> tasks=new Dictionary<Unit,Assignment>();
        public bool Protected(int x,int z){
            if(Map.Protected(x,z))return true;
            foreach(var u in Units)if(!u.Spec.Mobile&&u.Position.Overlaps(x,z,u.Spec.Radius+.04))return true;
            return false;
        }
        OrderContext PlayerWorkers=>player();
        static bool Eligible(OrderContext actor,Unit u)=>u.Ready&&u.Side==actor.Side&&u.Spec.Rate>0&&u.MissionId==0&&!u.Job.Assigned&&actor.Allows(u.Id);
        public int Available(ProjectPlan plan)=>Available(PlayerWorkers,plan);
        public int Available(OrderContext actor,ProjectPlan plan){
            int count=0;
            foreach(var u in Units)if(Eligible(actor,u))count++;
            return count;
        }
        static bool Outside(Place p,UnitSpec s,ProjectPlan plan){
            foreach(var op in plan.Actions)if(p.Overlaps(op.Point.X,op.Point.Z,s.Radius+.04))return false;
            return true;
        }
        // Match engineering.js: choose a legal anchor near pending work, outside
        // the entire footprint. A valid existing anchor serves the rest of that job.
        List<Place> Spots(Unit u,ProjectPlan plan,int index){
            var result=new List<Place>();
            var op=plan.Actions[index];var a=op.Point;var s=u.Spec;
            int r=(int)Floor(s.Reach);
            double level=op.Value.Empty?a.Y+.5:op.Value.Top(a.Y)-.1;
            for(int i=a.X-r;i<=a.X+r;i++)for(int j=a.Z-r;j<=a.Z+r;j++){
                if((i-a.X)*(i-a.X)+(j-a.Z)*(j-a.Z)>s.Reach*s.Reach)continue;
                foreach(double h in World.Surfaces(i,j)){
                    var p=new Place(i,h,j);
                    if(Abs(h-level)<=5&&Outside(p,s,plan)&&Map.Stand(p,s))result.Add(p);
                }
            }
            double Cost(Place p)=>u.Position.Distance(p)+.6*Abs(p.Y-u.Position.Y);
            result.Sort((a,b)=>Cost(a).CompareTo(Cost(b)));
            if(result.Count>7)result.RemoveRange(7,result.Count-7);
            return result;
        }
        public bool Reachable(ProjectPlan plan)=>Reachable(PlayerWorkers,plan);
        public bool Reachable(OrderContext actor,ProjectPlan plan){
            foreach(var u in Units)if(Eligible(actor,u)&&Spots(u,plan,0).Count!=0)return true;
            return false;
        }
        public double EstimatedRate(ProjectPlan plan,int count){
            double rate=0;
            foreach(var u in Candidates(PlayerWorkers,plan))if(count-->0)rate+=u.Spec.Rate;
            return rate;
        }
        List<Unit> Candidates(OrderContext actor,ProjectPlan plan){
            var a=plan.Actions[0].Point;var goal=new Place(a.X,a.Y,a.Z);
            var list=Units.FindAll(u=>Eligible(actor,u));
            list.Sort((u,v)=>u.Position.Distance(goal).CompareTo(v.Position.Distance(goal)));
            return list;
        }
        public bool Reserve(int id,ProjectPlan plan,int count)=>Reserve(PlayerWorkers,id,plan,count);
        public bool Reserve(OrderContext actor,int id,ProjectPlan plan,int count){
            var crew=new List<(Unit unit,List<Place> spots)>();
            foreach(var u in Candidates(actor,plan)){
                var spots=Spots(u,plan,0);
                if(spots.Count>0)crew.Add((u,spots));
                if(crew.Count==count)break;
            }
            if(crew.Count!=count)return false;
            foreach(var (u,spots) in crew){
                u.ResetOrders();movement.Halt(u);u.Job=WorkId.Terrain(id);
                tasks[u]=new Assignment{Plan=plan,Spots=spots};
                NextAnchor(u);
            }
            return true;
        }
        public bool NextAnchor(Unit u){
            var a=tasks[u];
            if(a.Index==a.Spots.Count)return false;
            a.Anchor=a.Spots[a.Index++];movement.Order(u,a.Anchor);
            assigned(u,a.Anchor);
            return true;
        }
        public double ArrivedRate(int id,Operation op){
            double total=0;bool enroute=false;
            foreach(var u in Units){
                if(u.Job!=WorkId.Terrain(id)||u.Hp<=0)continue;
                var a=tasks[u];
                if(u.State==Activity.Blocked&&Works.Time>=u.Retry&&World.Revision!=u.Checked){
                    a.Spots=Spots(u,a.Plan,Works.Find(id).Completed);a.Index=0;
                    if(!NextAnchor(u))movement.Blocked(u,"无可用工位");
                }
                if(u.State==Activity.Falling||u.State==Activity.Stranded||u.State==Activity.Blocked)continue;
                if(u.Position.Distance(a.Anchor)<.15&&Abs(u.Position.Y-a.Anchor.Y)<.12&&Map.Stand(u.Position,u.Spec)){
                    if(u.State!=Activity.Working){movement.Halt(u,"arrived");u.State=Activity.Working;}
                    total+=u.Spec.Rate;
                }else if(u.Arrived){movement.Order(u,a.Anchor);enroute=true;}
                else enroute=true;
            }
            return total>0?total:enroute?0:-1;
        }
        public bool WaitForClearance(int id,Operation op){
            var p=op.Point;bool wait=false;
            foreach(var u in Units){
                if(u.Spec.Air||!u.Ready||!u.Position.Overlaps(p.X,p.Z,u.Spec.Radius+.04))continue;
                if(u.Position.Y+u.Spec.Height<=op.Geometry.MinY(p.Y)+.01||
                    u.Position.Y>op.Geometry.MaxY(p.Y)+(op.Value.Empty?.02:-.01))continue;
                wait=true;
                if(u.Side!=Works.Find(id).Side||u.MissionId!=0||!u.Spec.Mobile||u.Job.Assigned||u.Path.Count>0||u.Search!=null||Works.Time<u.Retry)continue;
                var q=Map.Nearest(u.Position,u.Spec,10,t=>Outside(t,u.Spec,Works.Find(id).Plan));
                if(q.HasValue)movement.Order(u,q.Value);
                u.Retry=Works.Time+1.5;
            }
            return wait;
        }
        public void Release(int id){
            foreach(var u in Units)if(u.Job==WorkId.Terrain(id)){u.Job=WorkId.None;tasks.Remove(u);movement.Halt(u,"released");}
        }
    }
}
