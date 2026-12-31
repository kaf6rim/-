using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    // The simulation owns assignments. UI requests are copied before validation.
    public sealed partial class MissionDirector
    {
        readonly Army army;
        readonly Dictionary<int,List<Mission>> reports=new Dictionary<int,List<Mission>>();
        readonly Dictionary<int,IReadOnlyList<Mission>> views=new Dictionary<int,IReadOnlyList<Mission>>();
        readonly List<Mission> active=new List<Mission>();
        int nextId;
        double Now=>army.Works.Time;

        internal MissionDirector(Army army){ this.army=army; }

        public IReadOnlyList<Mission> For(int side)=>
            views.TryGetValue(side,out var list)?list:Array.Empty<Mission>();

        public static bool IsScout(Troop type)=>type!=null&&
            (type.Spec.Key=="scout"||type.Spec==Roster.car||type.Spec==Roster.spotter);

        bool Eligible(Unit u,int side,int replacing)=>
            u.Side==side&&u.Spec.Mobile&&u.Hp>0&&(u.Ready||u.Sheltered)&&
            !u.Retreating&&!u.Job.Assigned&&(u.MissionId==0||u.MissionId==replacing);

        public int Available(int side,Troop type,int replacing=0){
            int n=0;
            foreach(var u in army.Units)if(u.Type==type&&Eligible(u,side,replacing))n++;
            return n;
        }

        public int Assigned(int side,Troop type){
            int n=0;
            foreach(var u in army.Units)
                if(u.Side==side&&u.Type==type&&u.Hp>0&&(u.MissionId!=0||u.Job.Assigned))n++;
            return n;
        }

        void Transition(Mission m,MissionState state,string label){
            if(m.State==state&&m.Status==label)return;
            if(m.State!=state)
                army.Journal?.Emit("mission",m.Side,"id",m.Id,"kind",m.Draft.Kind.ToString(),
                    "phase",state.ToString(),"status",label,"members",m.Members.Count);
            m.State=state;m.Status=label;
        }

        Mission Start(int side,MissionRequest request){
            var m=new Mission{Id=++nextId,Side=side,Created=Now,Draft=request};
            if(!reports.TryGetValue(side,out var list)){
                list=reports[side]=new List<Mission>();
                views[side]=list.AsReadOnly();
            }
            list.Add(m);
            army.Journal?.Emit("missionCreated",side,"id",m.Id,"a",request.A,"b",request.B,
                "kind",request.Kind.ToString(),"target",request.TargetPost);
            Transition(m,MissionState.Created,"创建");
            Transition(m,MissionState.Configuring,"配置兵力与目标");
            Transition(m,MissionState.Validating,"核验任务条件");
            return m;
        }

        Mission FindActive(int side,int id){
            foreach(var item in active)if(item.Id==id&&item.Side==side&&!item.Terminal)return item;
            return null;
        }

        static bool InBounds(VoxelWorld world,Place p)=>
            p.X>=world.MinXZ-.5&&p.X<world.MaxXZ+.5&&p.Z>=world.MinXZ-.5&&p.Z<world.MaxXZ+.5;

        bool Select(Mission m,int replacing,List<Unit> source,out string reason){
            int side=m.Side;
            var r=m.Draft;
            reason="";
            if(r.Kind==MissionKind.Assault){
                if(!ObserveObjective(m,r.TargetPost)){reason="请重新选择已侦察的敌方建筑";return false;}
            }else if(r.Kind!=MissionKind.Guard&&r.Kind!=MissionKind.Patrol&&r.Kind!=MissionKind.Bomb){
                reason="工程请先核验报价";return false;
            }
            if(!InBounds(army.World,r.A)||!InBounds(army.World,r.B)){reason="请在战区内选定目标";return false;}
            if(r.Kind==MissionKind.Bomb&&r.UnitIds.Count>0){
                r.Counts.Clear();
                foreach(int id in r.UnitIds){
                    if(!army.FindUnit(id,out var unit)||!Eligible(unit,side,replacing)||
                       unit.Type.BombWeapon==null||source.Contains(unit)){
                        reason="轰炸单位重复或已不可用";return false;
                    }
                    source.Add(unit);
                    r.Counts.TryGetValue(unit.Type,out int n);r.Counts[unit.Type]=n+1;
                }
            }else{
                foreach(var entry in r.Counts){
                    if(entry.Value<0||entry.Value>army.Units.Count){reason="请核对投入数量";return false;}
                    if(entry.Value==0)continue;
                    if(r.Kind==MissionKind.Bomb&&entry.Key.BombWeapon==null){
                        reason="所选兵种没有轰炸能力";return false;
                    }
                    int remaining=entry.Value;
                    // Prefer the current detachment when revising an order.
                    for(int pass=replacing==0?1:0;pass<=1&&remaining>0;pass++){
                        foreach(var unit in army.Units){
                            if(unit.Type!=entry.Key||!Eligible(unit,side,replacing)||
                               (pass==0)!=(unit.MissionId!=0))continue;
                            source.Add(unit);if(--remaining==0)break;
                        }
                    }
                    if(remaining>0){reason=entry.Key.Spec.Name+" 可用 "+(entry.Value-remaining)+"，请调整";return false;}
                }
            }
            if(source.Count==0){reason="请先选择兵种和数量";return false;}
            if(r.Kind==MissionKind.Bomb)return CheckBomb(r,source,out reason);
            if(r.Kind==MissionKind.Assault){
                if(!source.Exists(u=>(u.Type.Gun!=null&&(u.Type.Gun.Targets&Targets.Buildings)!=0))){
                    reason="至少需要一支可攻击建筑的部队";return false;
                }
            }else{
                r.Kind=source.TrueForAll(u=>IsScout(u.Type))?MissionKind.Patrol:MissionKind.Guard;
                PreparePositions(m,source);
                if(m.Slots.Count==0){reason="区域无合法部署位置  0/"+source.Count+"，请扩大范围";return false;}
            }
            return true;
        }

        public Mission Submit(int side,MissionRequest request,out string message,int replacing=0){
            if(request==null||side!=army.Battle.Active||side<0||!army.Battle.CanIssue(new OrderContext(side))){
                message="阵营无法发令";return null;
            }
            var old=FindActive(side,replacing);
            if(replacing!=0&&(old==null||old.Work.Assigned)){
                message="原任务已结束或需要重新报价";return null;
            }
            var m=Start(side,request.Copy());
            var chosen=new List<Unit>();
            if(!Select(m,replacing,chosen,out message)){
                Finish(m,MissionState.Failed,message);return null;
            }
            // A failed edit leaves its predecessor bound. Check the barracks exits
            // before releasing any previous orders. Movement never creates a unit.
            foreach(var u in chosen){
                if(!u.Sheltered)continue;
                var p=army.Battle.Teams[side].Get(Facility.Quarters);
                if(p==null||!u.Spec.Air&&!army.Map.Nearest(p.Site.Gate,u.Spec,12).HasValue){
                    message="兵营无可用出口";Finish(m,MissionState.Failed,message);return null;
                }
            }
            var kind=m.Draft.Kind;
            if(old!=null)Finish(old,MissionState.Cancelled,"改派至 #"+m.Id);
            foreach(var u in chosen){
                if((kind==MissionKind.Guard||kind==MissionKind.Patrol)&&!m.Slots.ContainsKey(u.Id))continue;
                if(u.Sheltered&&!army.Battle.DeployResident(side,u))continue;
                army.ReleaseOrder(u,"mission");
                u.MissionId=m.Id;u.BombRun=kind==MissionKind.Bomb;
                m.Members.Add(u.Id);
                if(!m.Slots.ContainsKey(u.Id))m.Slots.Add(u.Id,new MissionSlot());
                army.Journal?.Emit("missionMember",side,"id",m.Id,"unit",u.Id);
            }
            if(m.Members.Count==0){
                message="没有可出动单位";Finish(m,MissionState.Failed,message);return null;
            }
            m.Requested=chosen.Count;
            active.Add(m);
            message="任务 #"+m.Id+" 已受理 "+m.Members.Count+"/"+chosen.Count;
            if(m.Members.Count<chosen.Count)message+="  其余无合法点位";
            Transition(m,MissionState.Waiting,message);
            return m;
        }

        public bool Cancel(int side,int id,out string message){
            if(side!=army.Battle.Active){message="不能跨阵营操作";return false;}
            var m=FindActive(side,id);
            if(m==null){message="任务已结束或不属于本方";return false;}
            if(m.Work.Assigned&&!CancelWork(m)){message="工序状态已改变";return false;}
            message="已撤销任务 #"+id;
            Finish(m,MissionState.Cancelled,message);
            return true;
        }

        void Unbind(Mission m,Unit u){
            if(u.MissionId!=m.Id)return;
            u.MissionId=0;u.BombRun=false;
            if(!u.Job.Assigned&&u.Ready&&!u.Retreating)army.ReleaseOrder(u,"missionEnd");
        }

        void Finish(Mission m,MissionState state,string message){
            if(m.Terminal)return;
            m.Result=message;
            m.Reason=state==MissionState.Failed||state==MissionState.Interrupted?message:"";
            Transition(m,state,message);
            if(m.Work.Assigned)return;
            foreach(var id in m.Members)if(army.FindUnit(id,out var u))Unbind(m,u);
            m.Slots.Clear();
        }

        internal void EndMatch(){
            foreach(var m in active){
                if(m.Terminal)continue;
                if(m.Work.Assigned)UpdateWork(m);
                if(m.Terminal)continue;
                bool won=army.Battle.Result==m.Side+1&&m.Draft.Kind==MissionKind.Assault;
                Finish(m,won?MissionState.Completed:MissionState.Interrupted,won?"阵营获胜":"对局已结束");
            }
            active.Clear();
        }

        internal void Tick(){
            routeBudget=64;
            WatchReserve();
            if(active.Count==0)return;
            for(int i=active.Count-1;i>=0;i--){
                var m=active[i];
                if(!m.Terminal){
                    if(m.Draft.Kind==MissionKind.Guard||m.Draft.Kind==MissionKind.Patrol)CheckRoutes(m);
                    if(m.Work.Assigned)UpdateWork(m);
                    else if(army.Battle.Teams[m.Side].Defeated)Finish(m,MissionState.Interrupted,"阵营已退场");
                    else if(m.Draft.Kind==MissionKind.Bomb||Now+.0001>=m.NextDecision){
                        m.NextDecision=Now+TrialRules.VisionInterval;
                        Run(m);
                    }
                }
                if(m.Terminal)active.RemoveAt(i);
            }
        }

        void Run(Mission m){
            int count=0;
            foreach(var id in m.Members){
                if(!army.FindUnit(id,out var u)||u.MissionId!=m.Id)continue;
                if(!u.Ready||u.Job.Assigned||u.Retreating)Unbind(m,u);
                else count++;
            }
            if(count==0){Finish(m,MissionState.Failed,m.Unreachable>0?"可部署 0/"+m.Requested+"，请重选通路":"部队已全部损失或失去行动能力");return;}
            if(m.Draft.Kind==MissionKind.Bomb){
                if(!m.Dispatched){m.Dispatched=true;Transition(m,MissionState.Running,"出动中");}
                TickBomb(m);
                return;
            }
            Direct(m,count);
        }
    }

    public sealed partial class Mission
    {
        internal readonly Dictionary<int,MissionSlot> Slots=new Dictionary<int,MissionSlot>();
        internal bool Dispatched;
        internal double NextDecision;
        internal int Requested,Unreachable;
    }

    // A slot survives an interception. Its anchor and next waypoint are orders,
    // never a replacement for the path or the actual position owned by Movement.
    internal sealed class MissionSlot
    {
        internal Place Anchor;
        internal Place? AimingAt;
        internal readonly List<Place> Loop=new List<Place>();
        internal int Cursor,Attempts;
        internal long Order;
        internal Route TestPath,Backtrack;
        internal bool Confirmed;
        internal readonly List<Place> Rejected=new List<Place>();
        internal double NextOrder,PlanningSince;
        internal bool AwaitingRoute;
        internal bool Intercepting;
    }
}
