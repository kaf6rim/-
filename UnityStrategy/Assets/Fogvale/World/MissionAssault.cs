using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class MissionDirector
    {
        // Opt-in for interactive sessions. Scenario runners and AI do not enroll.
        // No MissionId is taken, so the commander can deploy the reserve at once.
        public bool AutoDefend {get;set;}
        readonly Dictionary<int,MissionSlot> reserve=new Dictionary<int,MissionSlot>();
        double nextReserve;
        int lastSide=-1;

        void WatchReserve(){
            if(!AutoDefend||Now+.0001<nextReserve)return;
            nextReserve=Now+TrialRules.VisionInterval;
            int side=army.Battle.Active;
            if(lastSide!=side){reserve.Clear();lastSide=side;}
            var enemies=VisibleEnemies(side);
            foreach(var u in army.Units){
                if(u.Side!=side||u.Type.Gun==null||u.Spec.Rate>0||u.Type.BombWeapon!=null||u.Type.Seats>0)continue;
                reserve.TryGetValue(u.Id,out var slot);
                if(u.MissionId!=0||!u.Ready||u.Job.Assigned||u.Retreating||u.Attacking||u.Boost>0||
                   u.Cargo.Count>0||(!u.Spec.Air&&u.Target.HasValue&&(slot==null||slot.Order!=u.CommandId))){
                    reserve.Remove(u.Id);continue;
                }
                if(slot==null)reserve.Add(u.Id,slot=new MissionSlot{Anchor=u.Position});
                double best=Recon.MaxReach(u.Type.Sight);
                Contact? nearest=null;
                foreach(var t in enemies){
                    if((u.Type.Gun.Targets&t.Class)==0||
                       slot.Anchor.Distance(t.At)>Recon.Reach(u.Type.Sight,slot.Anchor.Y+u.Spec.Height*.9,t.At.Y+Recon.Marker))continue;
                    double d=u.Position.Distance(t.At);
                    if(d<=best){best=d;nearest=t;}
                }
                if(nearest is Contact enemy){
                    slot.Intercepting=true;
                    if(army.Battle.CanFire(u,enemy)){
                        if(!u.Spec.Air&&u.Target.HasValue)army.ReleaseOrder(u,"reserveDefence");
                        slot.NextOrder=0;
                    }else Approach(u,slot,enemy.At,false,default,true);
                }else if(slot.Intercepting){
                    slot.Intercepting=false;slot.AimingAt=null;
                    var home=u.Spec.Air?slot.Anchor:army.Map.Nearest(slot.Anchor,u.Spec,5);
                    if(home.HasValue)army.MoveInternal(u,home.Value);
                }
                slot.Order=u.CommandId;
            }
        }

        readonly Dictionary<int,List<Contact>> observed=new Dictionary<int,List<Contact>>();
        readonly Dictionary<int,double> refreshed=new Dictionary<int,double>();

        // A single observed snapshot per issuing side per decision instant. Fire
        // control still performs the final visibility and line-of-fire check.
        List<Contact> VisibleEnemies(int side){
            if(!observed.TryGetValue(side,out var result))result=observed[side]=new List<Contact>();
            if(refreshed.TryGetValue(side,out var time)&&time==Now)return result;
            refreshed[side]=Now;result.Clear();
            foreach(var unit in army.Units){
                var t=new Contact(unit);
                if(army.Battle.Seen(side,t))result.Add(t);
            }
            foreach(var site in army.Battle.Posts){
                var t=new Contact(site);
                if(army.Battle.Seen(side,t))result.Add(t);
            }
            return result;
        }

        bool ObserveObjective(Mission m,int id){
            var b=army.Battle;
            if(!b.Intel[m.Side].Known.TryGetValue(id,out var known))return false;
            foreach(var site in b.Teams[m.Side].Sites)if(site.Id==id)return false;
            var lot=known.site.Lot;
            m.Draft.A=m.Draft.B=new Place(lot.X,lot.Bottom,lot.Z);
            m.Draft.TargetPost=id;
            return true;
        }

        static int Rank(Mission m,Post p){
            int index=m.Draft.Priorities.IndexOf(p.Kind);
            return index<0?m.Draft.Priorities.Count:index;
        }

        bool ReviewObjective(Mission m,List<Contact> targets){
            // If the last known position is dark the only order is to scout it.
            // The disappearance of a hidden building is never a completion signal.
            var old=m.Draft.A;
            if(!army.Battle.Visible(m.Side,old.I,old.J))return true;
            int rank=int.MaxValue;double distance=double.MaxValue;
            Post next=null;
            foreach(var target in targets){
                var p=target.P;
                if(p==null)continue;
                if(p.Id==m.Draft.TargetPost)return true;
                int order=Rank(m,p);double d=old.Distance(target.At);
                if(order<rank||order==rank&&d<distance){
                    rank=order;distance=d;next=p;
                }
            }
            if(next!=null&&ObserveObjective(m,next.Id)){
                army.Journal?.Emit("retarget",m.Side,"id",m.Id,"target",next.Id,"at",m.Draft.A);
                return true;
            }
            Finish(m,MissionState.Completed,"目标区域已确认，无后续可见建筑");
            return false;
        }

        Contact? Acquire(Mission m,Unit u,Sector area,List<Contact> targets,bool attack){
            var gun=u.Type.Gun;
            if(gun==null)return null;
            Contact? picked=null;
            double score=double.MaxValue;
            foreach(var t in targets){
                if((gun.Targets&t.Class)==0)continue;
                double d=u.Position.Distance(t.At);
                bool objective=attack&&t.P!=null&&t.P.Id==m.Draft.TargetPost;
                if(d>Recon.MaxReach(u.Type.Sight)&&!objective)continue;
                if(!attack&&!area.Contains(t.At)&&d>gun.Range){
                    double x=Max(area.X,Min(area.X+area.Width-1,t.At.X));
                    double z=Max(area.Z,Min(area.Z+area.Depth-1,t.At.Z));
                    if(t.At.Distance(new Place(x,0,z))>gun.Range)continue;
                }
                // Outside local detection the formation marches on the objective.
                // In contact, equally ranked enemies are resolved by proximity.
                double cost=d;
                if(attack&&t.P!=null&&d<=u.Type.Sight){
                    cost-=objective?.25:0;
                    if(m.Draft.Priorities.Count>0)cost-=200*(m.Draft.Priorities.Count-Rank(m,t.P));
                }
                if(u.Focus?.Identity==t.Identity)cost-=1;
                if(cost>=score)continue;
                picked=t;score=cost;
            }
            return picked;
        }

        bool Approach(Unit u,MissionSlot seat,Place point,bool constrained,Sector area,bool contact){
            if(u.State==Activity.Falling||u.State==Activity.Stranded)return false;
            bool blocked=u.State==Activity.Blocked;
            if(Now<seat.NextOrder)return !blocked;
            // Do not reset a route while its incremental search is running.
            if(u.State==Activity.Planning)return true;
            if(constrained&&area.Contains(u.Position)&&u.Path.Count>0&&!area.Contains(u.Path[0].End)){
                army.ReleaseOrder(u,"sectorBoundary");seat.AimingAt=null;
                seat.Attempts++;seat.NextOrder=Now+1;
                return false;
            }
            if(!blocked&&u.Target.HasValue&&seat.AimingAt.HasValue&&seat.AimingAt.Value.Distance(point)<3)return true;
            seat.AimingAt=point;
            if(blocked)seat.Attempts++;
            if(u.Spec.Air){
                seat.NextOrder=Now+.65;
                if(constrained)point=new Place(Max(area.X,Min(area.X+area.Width-1,point.X)),0,
                    Max(area.Z,Min(area.Z+area.Depth-1,point.Z)));
                return army.MoveInternal(u,point);
            }
            // Approach the near edge of the weapon envelope. If the muzzle is
            // occluded inside range, take a different firing position on a flank.
            double d=u.Position.Distance(point);
            double range=contact?u.Type.Gun.Range:0;
            double theta=Atan2(u.Position.Z-point.Z,u.Position.X-point.X);
            double radius=contact?Max(1,Min(range*.78,d*.58)):0;
            if(contact&&d<=range)theta+=seat.Attempts%2==0?.66:-.66;
            if(seat.Attempts>0)theta+=seat.Attempts*2.4;
            double x=point.X+radius*Cos(theta),z=point.Z+radius*Sin(theta);
            if(constrained){
                x=Max(area.X,Min(area.X+area.Width-1,x));
                z=Max(area.Z,Min(area.Z+area.Depth-1,z));
            }
            x=Max(army.World.MinXZ,Min(army.World.MaxXZ,x));
            z=Max(army.World.MinXZ,Min(army.World.MaxXZ,z));
            var pivot=new Place(x,army.World.Top(Place.Cell(x),Place.Cell(z)),z);
            bool Allowed(Place p)=> (!constrained||area.Contains(p))&&
                (!contact||p.Distance(u.Position)>.55)&&
                (!blocked||!u.Target.HasValue||p.Distance(u.Target.Value)>1.5);
            var next=army.Map.Nearest(pivot,u.Spec,12,Allowed);
            if(!next.HasValue&&contact)next=army.Map.Nearest(point,u.Spec,12,Allowed);
            if(!next.HasValue){seat.NextOrder=Now+1.5;return false;}
            if(!blocked&&u.Target.HasValue&&next.Value.Distance(u.Target.Value)<2)return true;
            seat.NextOrder=Now+(blocked?2:.65);
            return army.MoveInternal(u,next.Value);
        }

        void Direct(Mission m,int living){
            var targets=VisibleEnemies(m.Side);
            bool attack=m.Draft.Kind==MissionKind.Assault;
            if(attack&&!ReviewObjective(m,targets))return;
            if(attack){
                bool equipped=false;
                foreach(var id in m.Members)
                    if(army.FindUnit(id,out var fighter)&&fighter.MissionId==m.Id&&fighter.Ready&&
                       fighter.Type.Gun!=null&&(fighter.Type.Gun.Targets&Targets.Buildings)!=0){equipped=true;break;}
                if(!equipped){
                    m.Reason="对建筑火力已损失，请改派或取消";
                    Transition(m,MissionState.Waiting,"等待可攻击建筑的部队");
                    return;
                }
            }
            var area=new Sector(m.Draft);
            int blocked=0,engaged=0,ready=0,patrol=0,pending=0,searching=0;
            foreach(var id in m.Members){
                if(!army.FindUnit(id,out var u)||u.MissionId!=m.Id)continue;
                var slot=m.Slots[id];
                if(!attack&&!slot.Confirmed){pending++;continue;}
                if(u.State!=Activity.Planning)slot.AwaitingRoute=false;
                else{
                    if(!slot.AwaitingRoute){slot.PlanningSince=Now;slot.AwaitingRoute=true;}
                    if(Now-slot.PlanningSince>=2){searching++;continue;}
                }
                var enemy=Acquire(m,u,area,targets,attack);
                if(enemy is Contact t){
                    engaged++;slot.Intercepting=true;
                    if(army.Battle.CanFire(u,t)){
                        if(!u.Spec.Air&&u.Target.HasValue)army.ReleaseOrder(u,"firingPosition");
                        slot.NextOrder=0;slot.Attempts=0;slot.AimingAt=null;
                    }else if(!Approach(u,slot,t.At,!attack,area,true)){
                        blocked++;
                    }
                    u.Focus=t;
                    continue;
                }
                u.Focus=null;
                // A bend around water can briefly hide a contact. Keep the
                // previously issued leg without consulting the hidden target.
                if(slot.Intercepting&&slot.AimingAt.HasValue&&u.Target.HasValue&&
                   u.State!=Activity.Blocked&&!ArrivedAt(u,u.Target.Value))continue;
                if(!attack&&slot.Intercepting&&slot.AimingAt is Place last&&area.Contains(last)&&
                   !army.Battle.Visible(m.Side,last.I,last.J)&&u.Position.Distance(last)>1){
                    if(!Approach(u,slot,last,true,area,false))blocked++;
                    continue;
                }
                if(attack){
                    var goal=m.Draft.A;
                    if(!Approach(u,slot,goal,false,area,false))blocked++;
                    continue;
                }
                if(!InSectorOrder(m,u,slot,area)){blocked++;continue;}
                if(slot.Loop.Count!=0)patrol++;
                else if(ArrivedAt(u,slot.Anchor))ready++;
            }
            m.Reason=blocked>0?"受阻 "+blocked+"，重选通路或改派":"";
            string label;
            if(attack){
                bool visible=army.Battle.Visible(m.Side,m.Draft.A.I,m.Draft.A.J);
                label=engaged>0?"接敌 "+engaged+"/"+living:visible?"向目标推进":"前往最后观察点复查";
            }else{
                label="驻守 "+ready+"  巡逻 "+patrol+"  接敌 "+engaged;
                if(ready+patrol+engaged==0)label="前往部署区";
                label+="  可达 "+(living-pending)+"/"+m.Requested;
                if(pending>0)label+="  验路 "+pending;
                if(m.Unreachable>0)m.Reason="不可达 "+m.Unreachable+"，已释放至储备";
            }
            if(blocked>0)label+="  受阻 "+blocked;
            if(searching>0){
                label+="  寻路 "+searching;
                m.Reason="通路未确认，持续寻路或改派";
            }
            if(pending>0&&Now-m.Created>2)m.Reason="部署通路未确认，持续验路或改派";
            Transition(m,blocked+pending+searching==living?MissionState.Waiting:MissionState.Running,label);
        }
    }
}
