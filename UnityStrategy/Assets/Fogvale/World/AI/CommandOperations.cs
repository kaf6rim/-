using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class TrialCommander
    {
        enum Role { Scout, Survey, Escort, Patrol, Defence, Rally, Strike, Reinforce, Withdraw, Clear, Evacuate }
        sealed class Mission
        {
            public Role Role;
            public Place Goal,Leg,Last;
            public double Started,Progress;
            public int Squad,Hp;
            public EntityId Target;
            public bool Flank;
        }
        readonly Dictionary<FriendlyUnit,Mission> missions=new Dictionary<FriendlyUnit,Mission>();
        readonly HashSet<FriendlyUnit> withdrawn=new HashSet<FriendlyUnit>();
        readonly Dictionary<FriendlyUnit,double> retry=new Dictionary<FriendlyUnit,double>();
        readonly List<FriendlyUnit> squad=new List<FriendlyUnit>();
        int searchIndex,squadId,failedApproaches,lastLane;
        double waitingSince=-1,lastAttackWave=-1000,nextEscort,nextPatrol,nextRally;
        Place? lastObjective;
        int losses;
        bool Assault(Role r)=>r==Role.Strike||r==Role.Reinforce;
        bool OnCooldown(FriendlyUnit u)=>retry.TryGetValue(u,out double t)&&t>now;
        bool IsAssigned(Role role,Place point,double radius){
            foreach(var m in missions.Values)if(m.Role==role&&point.Distance(m.Goal)<radius)return true;
            return false;
        }
        void Track(FriendlyUnit u,Role role,Place goal,Place leg,int number,bool flank){
            missions[u]=new Mission{Role=role,Goal=goal,Leg=leg,Last=u.Position,Progress=now,
                Started=now,Squad=number,Flank=flank};
            if(orders.Recording)orders.Emit("task","decision",Decisions,"unit",u.Id,"role",role.ToString(),
                "squad",number,"goal",goal,"leg",leg,"ticket",u.CommandId,"flank",flank);
        }
        // Only the ordinary move command resolves a destination and path. A group
        // can be accepted in part, and a later failed search invalidates that leg.
        int Dispatch(List<FriendlyUnit> troops,Role role,Place goal,Place? first=null,int number=0){
            if(troops.Count==0)return 0;
            var leg=first??goal;
            if(number==0)number=++squadId;
            int moved=orders.MoveGroup(troops,leg);
            foreach(var u in troops){
                if(moved==0||u.State==Activity.Blocked){
                    Failed(u,role,leg,"destination");
                    continue;
                }
                Track(u,role,goal,leg,number,first.HasValue);
            }
            if(moved>0)Record(role.ToString().ToLowerInvariant()+" "+moved);
            return moved;
        }
        bool Send(FriendlyUnit u,Role role,Place goal,Place? first=null,int number=0){
            detachment.Clear();detachment.Add(u);
            return Dispatch(detachment,role,goal,first,number)>0;
        }
        // Global ids include unseen enemy spawns. Stagger retries and lot
        // clearing by the stable order of our own roster instead.
        int LocalNumber(FriendlyUnit u){
            for(int i=0;i<team.Units.Count;i++)if(team.Units[i]==u)return i+1;
            throw new InvalidOperationException("Missing friendly unit");
        }
        void Failed(FriendlyUnit u,Role role,Place at,string reason){
            Note(reason,at,u.Id);
            if(u.Ready&&!u.Job.Assigned)orders.Stop(u);
            missions.Remove(u);retry[u]=now+6+LocalNumber(u)%5;
            if(role==Role.Scout||role==Role.Survey)Avoid(at,45);
            if(Assault(role)){failedApproaches++;nextWave=Min(nextWave,now+8);}
            Reroutes++;
        }
        bool Engage(FriendlyUnit u,Mission task){
            var gun=u.Gun;
            if(gun==null||u.Retreating||u.Hp<=0)return false;
            ObservedContact? best=null;double low=double.MaxValue;
            foreach(var t in targets){
                if((gun.Targets&t.Class)==0)continue;
                double d=u.Position.Distance(t.At);
                if(d>u.ResponseRange(t))continue;
                if(task!=null&&(task.Role==Role.Defence||task.Role==Role.Patrol||task.Role==Role.Escort)&&
                    d>gun.Range&&task.Goal.Distance(t.At)>u.ResponseRange(t))continue;
                if(t.Class==Targets.Aircraft)d-=gun.Range*3;
                else if(t.Facility==Facility.Command)d-=gun.Range*2;
                else if(t.Facility.HasValue&&t.Gun!=null||t.Class==Targets.Vehicles&&gun.Type==Fire.AP)d-=gun.Range;
                else if(t.Facility==Facility.Extractor)d-=gun.Range*.6;
                if(d<low){best=t;low=d;}
            }
            if(!best.HasValue)return false;
            var chosen=best.Value;
            int hp=chosen.Hp;
            if(task!=null&&task.Target==chosen.Identity&&u.FocusId==chosen.Identity){
                if(task.Hp!=hp||task.Last.Distance(u.Position)>5&&u.Position.Distance(chosen.At)>gun.Range){
                    task.Last=u.Position;task.Progress=now;task.Hp=hp;
                }
                if(now-task.Progress>14){
                    Failed(u,task.Role,chosen.At,"noFireEffect");return true;
                }
                return true;
            }
            if(!orders.Attack(u,chosen)){Note("attackRejected",chosen.At,u.Id);return false;}
            if(task==null){
                Track(u,Role.Defence,chosen.At,chosen.At,++squadId,false);
                task=missions[u];
            }
            task.Target=chosen.Identity;task.Progress=now;task.Hp=hp;
            Attacks++;Record("attack "+chosen.Key);
            return true;
        }
        bool Continue(FriendlyUnit u,Mission task){
            if(u.State==Activity.Blocked||u.State==Activity.Stranded){
                Failed(u,task.Role,task.Leg,u.Reason);return true;
            }
            if(task.Role==Role.Withdraw&&!u.Retreating)return false;
            if(Assault(task.Role)&&u.Hp<u.Health*.30&&!withdrawn.Contains(u)
                &&u.Position.Distance(home)>55&&u.Position.Distance(task.Goal)>20&&orders.Retreat(u)){
                withdrawn.Add(u);Retreats++;
                Track(u,Role.Withdraw,home,home,task.Squad,false);
                Record("retreat "+u.Key);return true;
            }
            if(task.Role!=Role.Scout&&task.Role!=Role.Survey&&Engage(u,task))return true;
            if(task.Target.Assigned){
                if(Assault(task.Role)&&now-task.Started<100)return Send(u,task.Role,task.Goal,null,task.Squad)||OnCooldown(u);
                if(u.FocusId.HasValue)orders.Stop(u);
                return false;
            }
            double age=now-task.Started;
            bool there=u.Arrived||u.Position.Distance(task.Leg)<(u.Air?34:5);
            if(there&&task.Flank){
                Send(u,task.Role,task.Goal,null,task.Squad);
                return true;
            }
            if(u.Position.Distance(task.Last)>2){task.Last=u.Position;task.Progress=now;}
            if(!there&&now-task.Progress>Max(20,team.Size/20)){
                Failed(u,task.Role,task.Leg,"noMotion");return true;
            }
            if(age>Max(105,team.Size/Max(1,u.Speed)*2+50)){
                Failed(u,task.Role,task.Leg,"taskTimeout");return true;
            }
            if(task.Role==Role.Scout&&Seen(task.Goal)){
                if(prospect.HasValue&&task.Goal.Distance(prospect.Value)<8&&age<38)return true;
                return false;
            }
            if(task.Role==Role.Survey&&Seen(task.Goal)&&age>16)return false;
            if(task.Role==Role.Defence&&!alarm&&!attacked&&age>12)return false;
            if(!there)return true;
            if(Assault(task.Role))return age<18;
            if(task.Role==Role.Rally||task.Role==Role.Clear)return false;
            return age<(task.Role==Role.Escort?48:task.Role==Role.Patrol?32:14);
        }
        bool RecruitObserver(Place target){
            if(IsAssigned(Role.Survey,target,15)||IsAssigned(Role.Scout,target,14))return true;
            FriendlyUnit best=null;double distance=double.MaxValue;
            foreach(var u in team.Units){
                if(!u.Ready||u.Job.Assigned||u.Retreating||u.State==Activity.Stranded||OnCooldown(u))continue;
                if(missions.TryGetValue(u,out var m)&&m.Role!=Role.Rally&&m.Role!=Role.Patrol)continue;
                double d=u.Position.Distance(target)+(Scout(u)?0:u.Rate>0?5:22);
                if(d<distance){distance=d;best=u;}
            }
            if(best==null)return false;
            var eye=Offset(target,home,9,0);
            return Send(best,Role.Survey,eye);
        }
        bool Evacuate(FriendlyUnit u){
            if(!airAlarm||!Dangerous(u.Position,1))return false;
            // Send exposed, idle workers into surveyed cover on the far
            // side of the camp. Never move committed workers out of a job.
            Place? best=null;double distance=double.MaxValue;
            for(int i=0;i<18;i++){
                double angle=i*2.39996;
                var at=Point(home.X+Cos(angle)*35,home.Z+Sin(angle)*35);
                var sight=team;
                if(sight.At(at.I,at.J)==0||sight.Water(at.I,at.J)||Dangerous(at,4))continue;
                double d=u.Position.Distance(at);
                if(d<distance){best=at;distance=d;}
            }
            return best.HasValue&&Send(u,Role.Evacuate,best.Value);
        }
        void Mobilize(){
            reserves.Clear();
            foreach(var u in team.Units){
                missions.TryGetValue(u,out var task);
                if(u.Hp<=0){
                    if(task!=null&&Assault(task.Role))losses++;
                    missions.Remove(u);withdrawn.Remove(u);retry.Remove(u);
                    continue;
                }
                if(u.Sheltered){
                    missions.Remove(u);
                    if(Have(Facility.Quarters)&&orders.DeployResident())Record("deploy");
                    continue;
                }
                if(!u.Ready||u.Job.Assigned){missions.Remove(u);continue;}
                if(OnCooldown(u))continue;
                if(task!=null){
                    // Air defence gets recalled only to an observed threat.
                    bool recall=airAlarm&&(u.Key=="fighter"||u.Key=="aa")&&
                        task.Role!=Role.Defence&&task.Role!=Role.Withdraw&&u.Position.Distance(threat)>36;
                    if(recall){Recalls++;Send(u,Role.Defence,threat);continue;}
                    if(Continue(u,task))continue;
                    missions.Remove(u);
                }
                if(u.State==Activity.Stranded||u.Retreating)continue;
                if(u.Rate>0){Evacuate(u);continue;}
                if(Scout(u)){
                    var at=Explore(searchIndex++);
                    if(Send(u,Role.Scout,at)){
                        Scouts++;lastScout=now;
                        if(FirstScout<0)FirstScout=now;
                    }
                    continue;
                }
                if((alarm||u.Position.Distance(home)>40)&&Engage(u,null))continue;
                if(u.Key=="aa"||u.Key=="aegis"||airAlarm&&u.Key=="fighter"){
                    Place post=airAlarm?threat:incomeSites.Count>1&&antiAir>1?incomeSites[1].At:home;
                    var point=Offset(post,home.Distance(post)<1?objective:home,9,6);
                    if(u.Position.Distance(point)>14&&Send(u,Role.Defence,point))DefenceOrders++;
                    continue;
                }
                reserves.Add(u);
            }
            // Intercept near a threatened site. Riflemen are never earmarked
            // against aircraft. Rotate a patrol between the expanded deposits.
            int guards=0;
            foreach(var m in missions.Values)if(m.Role==Role.Defence)guards++;
            if(alarm&&!airAlarm&&guards<3){
                for(int i=reserves.Count-1;i>=0&&guards<3;i--){
                    var u=reserves[i];
                    if(u.Gun==null||u.Position.Distance(threat)<u.Gun.Range*.6)continue;
                    if(Send(u,Role.Defence,threat)){guards++;DefenceOrders++;}
                    reserves.RemoveAt(i);
                }
            }
            if(nextEscort<=now&&site!=null&&site.Building&&site.At.Distance(home)>44&&reserves.Count>(Sorties==0?7:2)){
                nextEscort=now+26;
                if(!IsAssigned(Role.Escort,site.At,20))Guard(site.At,Role.Escort);
            }
            if(nextPatrol<=now&&incomeSites.Count>1&&reserves.Count>(Sorties==0?7:3)&&!alarm){
                nextPatrol=now+42;
                var mine=incomeSites[(int)(now/42)%(incomeSites.Count-1)+1].At;
                if(!IsAssigned(Role.Patrol,mine,24))Guard(mine,Role.Patrol);
            }
            Sortie();
        }
        void Guard(Place target,Role role){
            for(int i=0;i<reserves.Count;i++){
                var u=reserves[i];if(u.Gun==null||u.Air)continue;
                if(Send(u,role,Offset(target,home,10,6)))DefenceOrders++;
                reserves.RemoveAt(i);return;
            }
        }
        double Risk(Place via){
            double danger=0;
            foreach(var p in memory){
                var gun=TrialRules.Buildings[p.kind].Gun;
                if(gun==null||(gun.Targets&Targets.Land)==0)continue;
                danger+=Max(0,gun.Range+10-via.Distance(p.at));
            }
            return danger;
        }
        void Sortie(){
            int strength=0,count=0;
            foreach(var u in reserves){
                strength+=u.Pop;if(u.Gun!=null)count++;
            }
            if(count==0)return;
            if(waitingSince<0)waitingSince=now;
            double waiting=now-waitingSince;
            bool full=free<=1;
            int keep=alarm&&!airAlarm?2:count>=(Sorties==0?8:6)&&!full?1:0;
            bool counter=State==Situation.Counterattack;
            int wave=Sorties==0?7:plan.Wave;
            if(gunsAtTarget>=2&&losses>=3)wave+=Min(5,losses);
            if(full||counter||waiting>90)wave=Min(4,wave);
            if(waiting>135||full&&count<3)wave=1;
            if(now<nextWave||strength<keep+wave||count<=keep){
                if(nextRally<=now&&count>=3&&waiting<45&&!alarm){
                    nextRally=now+24;
                    squad.Clear();
                    foreach(var u in reserves)if(!u.Air&&u.Position.Distance(home)<32)squad.Add(u);
                    Dispatch(squad,Role.Rally,Forward(19,6));
                }
                return;
            }
            squad.Clear();
            foreach(var u in reserves){
                if(keep>0&&u.Gun!=null&&!u.Air){keep--;continue;}
                squad.Add(u);
            }
            if(squad.Count==0)return;
            bool change=failedApproaches>0||losses>=3;
            var goal=raid.HasValue&&(Sorties%3==1||change&&Sorties%2==1)?raid.Value:objective;
            if(!hasTarget)goal=Explore(searchIndex++);
            if(lastObjective.HasValue&&change&&goal.Distance(lastObjective.Value)<20)Reroutes++;
            double length=home.Distance(goal),step=Max(0,length-Min(52,length*.33));
            var left=Offset(home,goal,step,32);var right=Offset(home,goal,step,-32);
            int lane=Risk(left)<=Risk(right)?1:-1;
            if(change||Sorties%3==2)lane=lastLane==0?-lane:-lastLane;
            else if(!hasTarget||Sorties%3==0&&gunsAtTarget<2)lane=0;
            int moved=0;
            bool reinforce=now-lastAttackWave<55&&lastObjective.HasValue&&goal.Distance(lastObjective.Value)<25;
            var role=reinforce?Role.Reinforce:Role.Strike;
            if(squad.Count>=7&&length>75){
                detachment.Clear();
                for(int i=squad.Count-1;i>=0&&detachment.Count<Max(2,count/3);i--){
                    if(squad[i].Gun==null)continue;
                    detachment.Add(squad[i]);squad.RemoveAt(i);
                }
                moved+=Dispatch(detachment,role,goal,lane>=0?right:left);
            }
            moved+=Dispatch(squad,role,goal,lane==0||length<70?(Place?)null:lane>0?left:right);
            lastLane=lane;lastObjective=goal;
            if(moved==0){nextWave=now+7;return;}
            losses=failedApproaches=0;
            nextWave=now+(counter?10:22);lastAttackWave=now;waitingSince=-1;
            Sorties++;if(FirstSortie<0)FirstSortie=now;
        }
    }
}
