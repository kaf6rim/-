using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public enum ProjectState { Enroute,Working,WaitingClear,Blocked,Completed,Cancelled,Failed }

    // The host owns agent identity, routing and occupancy. It supplies actual
    // arrived labor per action; only Construction changes ore, progress and blocks.
    public interface IWorkforce
    {
        bool Protected(int x,int z);
        int Available(OrderContext actor,ProjectPlan plan);
        bool Reachable(OrderContext actor,ProjectPlan plan);
        bool Reserve(OrderContext actor,int jobId,ProjectPlan plan,int count);
        double ArrivedRate(int jobId,Operation action);
        bool WaitForClearance(int jobId,Operation action);
        void Release(int jobId);
    }
    public sealed class Project
    {
        public readonly int Id,Crew;
        public int Side {get;internal set;}
        public readonly ProjectPlan Plan;
        public readonly double Created;
        public int Spent {get;internal set;}
        public int Completed {get;internal set;}
        public double Worked {get;internal set;}
        public ProjectState State {get;internal set;}=ProjectState.Enroute;
        public string Reason {get;internal set;}="";
        public bool ExternalChange {get;internal set;}
        internal long WaterRevision=-1,LandRevision=-1;
        public bool Terminal=>State==ProjectState.Completed||State==ProjectState.Cancelled||State==ProjectState.Failed;
        public double Progress=>Worked/Plan.Work;
        internal Project(int id,int count,ProjectPlan plan,double time){
            Id=id; Crew=count; Plan=plan; Created=time;
        }
    }

    public sealed class Construction : ICrewOrders
    {
        readonly VoxelWorld world;
        readonly IWorkforce workforce;
        readonly List<Project> jobs=new List<Project>();
        readonly Dictionary<int,Project> byId=new Dictionary<int,Project>();
        internal Project Find(int id)=>byId[id];
        public IReadOnlyList<Project> Jobs {get;}
        int ore;
        readonly Func<OrderContext> selected;
        IWorkSession Battle;
        IWorkLog Journal=>Battle?.Log;
        OrderContext PlayerCrew=>selected?.Invoke()??default;
        public int Ore=>Balance(PlayerCrew.Side);
        int Balance(int side)=>Battle?.Balance(side)??ore;
        void Credit(int side,int delta){
            if(Battle==null)ore+=delta;else Battle.Credit(side,delta);
        }
        public void Bind(IWorkSession session){
            if(Battle!=null)throw new InvalidOperationException("Work session already bound");
            Battle=session??throw new ArgumentNullException(nameof(session));
        }
        bool Valid(OrderContext actor)=>Battle==null?actor.Side==0:Battle.CanIssue(actor);
        public double Time {get;private set;}
        public event Action<Project,Operation> Applied;
        public event Action WorkChanged;
        public event Action<double> BeforeWork;
        public event Action TickBegan,TickEnded;
        public Construction(VoxelWorld map,IWorkforce workers,int ore=Engineering.InitialOre,Func<OrderContext> player=null){
            selected=player;
            world=map; workforce=workers??throw new ArgumentNullException(nameof(workers)); this.ore=ore;
            Jobs=jobs.AsReadOnly();
        }
        static bool Overlap(ProjectPlan a,ProjectPlan b)
        {
            var byColumn=new Dictionary<(int,int),List<Operation>>();
            foreach(var op in a.Actions){
                var key=(op.Point.X,op.Point.Z);
                if(!byColumn.TryGetValue(key,out var list)) byColumn[key]=list=new List<Operation>();
                list.Add(op);
            }
            foreach(var op in b.Actions){
                var p=op.Point;
                if(!byColumn.TryGetValue((p.X,p.Z),out var list)) continue;
                foreach(var o in list)
                    if(op.Geometry.MinY(p.Y)<o.Geometry.MaxY(o.Point.Y)-.0001&&
                       op.Geometry.MaxY(p.Y)>o.Geometry.MinY(o.Point.Y)+.0001) return true;
            }
            return false;
        }
        public ProjectPlan Preview(ProjectRequest request)=>Preview(PlayerCrew,request);
        public ProjectPlan Preview(OrderContext actor,ProjectRequest request)
        {
            if(!Valid(actor))throw new ArgumentException("阵营不可用");
            // Do not let a quote reveal the composition of unseen terrain,
            // including empty slices of a tunnel or a partially visible crossing.
            if(Battle!=null){
                void RequireSight(int x,int z){
                    if(!world.Inside(x,z)||!Battle.Visible(actor.Side,x,z))
                        throw new ArgumentException("施工范围需要当前视野");
                }
                if(request.Kind==ProjectKind.Fill||request.Kind==ProjectKind.Dig){
                    if(request.Area!=null)foreach(var at in request.Area)RequireSight(at.X,at.Z);
                }else{
                    Site a=request.Start,b=request.End;
                    RequireSight(a.X,a.Z);RequireSight(b.X,b.Z);
                    int x=b.X-a.X,z=b.Z-a.Z;
                    bool axis=Abs(x)>=Abs(z);
                    int dir=Sign(axis?x:z),length=Max(Abs(x),Abs(z));
                    if(request.Width<2||request.Width>12)throw new ArgumentException("工程宽度为 2–12 格");
                    for(int i=0;i<=length;i++)for(int j=0;j<request.Width;j++){
                        int k=j-(request.Width-1)/2;
                        RequireSight(a.X+(axis?dir*i:k),a.Z+(axis?k:dir*i));
                    }
                }
            }
            var p=Engineering.Plan(world,request,Battle!=null);
            if(Battle!=null)foreach(var a in p.Actions)if(!Battle.Visible(actor.Side,a.Point.X,a.Point.Z))
                throw new ArgumentException("施工范围需要当前视野");
            foreach(var a in p.Actions) if(workforce.Protected(a.Point.X,a.Point.Z)) throw new ArgumentException("工程碰到受保护地基");
            foreach(var other in jobs) if(!other.Terminal&&Overlap(other.Plan,p)) throw new ArgumentException("工程与未结束项目重叠");
            p.Available=workforce.Available(actor,p);
            p.Reachable=workforce.Reachable(actor,p);
            p.Reason=request.Crew<1||request.Crew>p.Available?"可用施工人员不足":
                !p.Reachable?"首个施工位置无法抵达":Balance(actor.Side)<p.Cost?"矿石不足":"";
            return p;
        }
        public void Declined(ProjectRequest request,string reason)=>Declined(PlayerCrew,request,reason);
        public void Declined(OrderContext actor,ProjectRequest request,string reason)
        {
            if(Journal==null||!Valid(actor))return;
            Journal.Request(actor,request,"survey");Journal.End(actor.Side,false,reason);
        }
        public Project Create(ProjectRequest request,ProjectPlan approved)=>Create(PlayerCrew,request,approved);
        public Project Create(OrderContext actor,ProjectRequest request,ProjectPlan approved)
        {
            if(!Valid(actor))throw new ArgumentException("阵营不可用");
            if(Journal==null)return Commit(actor,request,approved);
            Journal.Request(actor,request,"project");
            try{
                var job=Commit(actor,request,approved);
                Journal.End(actor.Side,true,"reserved");
                return job;
            }catch(ArgumentException error){
                Journal.End(actor.Side,false,error.Message);throw;
            }
        }
        Project Commit(OrderContext actor,ProjectRequest request,ProjectPlan approved)
        {
            var plan=Preview(actor,request);
            if(!plan.Matches(approved)) throw new ArgumentException("预览已失效，请重新选择");
            if(plan.Reason.Length!=0) throw new ArgumentException(plan.Reason);
            var job=new Project(jobs.Count+1,request.Crew,plan,Time){Side=actor.Side};
            if(!workforce.Reserve(actor,job.Id,plan,job.Crew)) throw new ArgumentException("施工人员已被占用");
            Credit(job.Side,-plan.Cost); jobs.Add(job);byId.Add(job.Id,job);
            WorkChanged?.Invoke();
            if(Journal!=null){
                Journal.Ore(job.Side,-plan.Cost,"project",job:job.Id,key:plan.Kind.ToString());
                Journal.Job(job);
                if(plan.Kind!=ProjectKind.Dig&&plan.Kind!=ProjectKind.Fill){
                    var a=request.Start;var z=request.End;
                    int dx=Abs(a.X-z.X),dz=Abs(a.Z-z.Z);
                    // Match Engineering.Plan's principal-axis projection. The clicked
                    // endpoint may differ from the constructed endpoint.
                    int x=dx>=dz?z.X:a.X,y=dx>=dz?a.Z:z.Z;
                    Journal.Emit("span",job.Side,"job",job.Id,"from",new Place(a.X,world.GroundAt(a.X,a.Z,a.Y),a.Z),
                        "to",new Place(x,world.GroundAt(x,y,z.Y),y),"length",Max(dx,dz),"width",plan.Width);
                }
            }
            return job;
        }
        public bool Cancel(int id)=>Cancel(PlayerCrew,id);
        public bool Cancel(OrderContext actor,int id)
        {
            if(!Valid(actor))return false;
            Journal?.Cancel(actor,id);
            if(!byId.ContainsKey(id)){Journal?.End(actor.Side,false,"unknownJob");return false;}
            var job=Find(id);
            if(job.Terminal||Battle!=null&&job.Side!=actor.Side){
                Journal?.End(actor.Side,false,job.Terminal?"alreadyTerminal":"wrongSide");return false;
            }
            job.State=ProjectState.Cancelled; job.Reason="";
            Credit(job.Side,job.Plan.Cost-job.Spent);
            Journal?.Ore(job.Side,job.Plan.Cost-job.Spent,"refundProject",job:id,key:job.Plan.Kind.ToString());
            workforce.Release(id);
            Journal?.Job(job);
            Journal?.End(actor.Side,true,"cancelled");
            WorkChanged?.Invoke();
            return true;
        }
        public void Fail(int id){
            var job=Find(id);
            if(job.Terminal)return;
            job.State=ProjectState.Failed;job.Reason="受击中断，材料不退";workforce.Release(id);
            Journal?.Job(job);
        }
        // The full cost was reserved at Create. Spent counts only installed work.
        public void Blast(Place center,double radius,List<Unit> units)
        {
            foreach(var job in jobs){
                if(job.Terminal)continue;
                bool hit=false;
                foreach(var u in units){
                    if(u.Job!=WorkId.Terrain(job.Id))continue;
                    var p=u.Position;
                    double h=Max(0,Max(p.Y-center.Y,center.Y-p.Y-u.Spec.Height));
                    double d=Max(0,center.Distance(p)-u.Spec.Radius);
                    if(h*h+d*d<=radius*radius){hit=true;break;}
                }
                for(int i=0;!hit&&i<job.Plan.Actions.Count;i++){
                    var op=job.Plan.Actions[i];
                    if(op.Geometry.InBlast(op.Point,center,radius)){hit=true;break;}
                }
                if(!hit)continue;
                job.State=ProjectState.Failed; job.Reason="爆炸波及，工程失败，材料不退";
                workforce.Release(job.Id);
                Journal?.Job(job);
            }
        }
        public void Tick()
        {
            if(Battle!=null&&Battle.Result!=0)return;
            Time+=Engineering.Tick;
            TickBegan?.Invoke();
            world.Water.Step();
            BeforeWork?.Invoke(Engineering.Tick);
            Battle?.Step(Engineering.Tick);
            if(Battle==null||Battle.Result==0)
                foreach(var job in jobs) if(!job.Terminal&&!job.ExternalChange) Advance(job);
            TickEnded?.Invoke();
        }
        static void Block(Project job,string reason){
            job.ExternalChange=true; job.Reason=reason; job.State=ProjectState.Blocked;
        }
        void Advance(Project job)
        {
            var before=job.State;string reason=job.Reason;
            AdvanceStep(job);
            if(job.State!=before||job.Reason!=reason)Journal?.Job(job);
        }
        void AdvanceStep(Project job)
        {
            var op=job.Plan.Actions[job.Completed];
            var p=op.Point;
            bool changed=job.LandRevision!=world.LandRevision;
            if(changed){
                job.LandRevision=world.LandRevision;
                for(int i=0;i<job.Completed;i++){
                    var done=job.Plan.Actions[i];var q=done.Point;
                    if(!done.Value.Matches(world.Get(q.X,q.Y,q.Z))){
                        Block(job,"已施工部分已改变，请取消并重新预览"); return;
                    }
                }
            }
            if(job.Plan.Kind==ProjectKind.Bridge&&(job.WaterRevision!=world.Water.Revision||changed)){
                job.WaterRevision=world.Water.Revision;
                foreach(var a in job.Plan.Actions) if(!Engineering.Dry(world,a)){
                    Block(job,"水位升高，取消后按当前水位重新架桥"); return;
                }
            }
            var here=world.Get(p.X,p.Y,p.Z);
            if(!op.Expected.Matches(here)||op.Expected.Natural!=here.Natural||
                (job.Plan.Kind==ProjectKind.Fill&&!world.CanFill(p.X,p.Y,p.Z))||
                (job.Plan.Kind==ProjectKind.Road&&(world.WaterTop(p.X,p.Z)!=Column.Dry||world.Top(p.X,p.Z)!=p.Y+1))){
                Block(job,"施工位置已改变，请取消并重新预览"); return;
            }
            double rate=workforce.ArrivedRate(job.Id,op);
            if(rate<=0){job.State=rate<0?ProjectState.Blocked:ProjectState.Enroute; job.Reason=rate<0?"暂时无法抵达":"";return;}
            if(workforce.WaitForClearance(job.Id,op)){
                job.State=ProjectState.WaitingClear; job.Reason="等待施工位置清空"; return;
            }
            job.Reason=""; job.State=ProjectState.Working;
            double amount=Min(op.Work-op.Progress,rate*Engineering.Tick);
            op.Progress+=amount; job.Worked+=amount;
            if(op.Progress<op.Work) return;
            if(!world.Set(p.X,p.Y,p.Z,op.Value)){
                Block(job,"地形写入失败，请重新预览"); return;
            }
            job.LandRevision=world.LandRevision;
            job.Spent+=op.Cost; op.Done=true; job.Completed++;
            Journal?.Emit("operation",job.Side,"job",job.Id,"index",job.Completed-1,"voxel",new Place(p.X,p.Y,p.Z),
                "at",new Place(p.X,op.Geometry.Top(p.Y),p.Z),"removed",op.Value.Empty,"hp",op.Value.Hp,
                "cost",op.Cost,"spent",job.Spent,"done",job.Completed,"progress",job.Progress);
            if(job.Completed==job.Plan.Actions.Count){
                job.State=ProjectState.Completed; workforce.Release(job.Id);
            }
            Applied?.Invoke(job,op);
        }
    }
}
