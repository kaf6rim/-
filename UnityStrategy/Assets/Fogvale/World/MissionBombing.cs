using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class Mission
    {
        // Route only when a new burst starts or a previous leg must be retried.
        internal int BombLeg=-1;
        internal double BombProgress, BombRetry, BombDistance;
    }

    public sealed partial class MissionDirector
    {
        // The same sequence is used by preview and simulation. Concentration
        // changes dispersion, never the weapon's damage, blast radius or delay.
        public static Place BombPoint(MissionRequest request,int index){
            double x=(request.A.X+request.B.X)*.5,z=(request.A.Z+request.B.Z)*.5;
            if(index==0||request.Intensity==3)return new Place(x,0,z);
            double angle=index*PI*(3-Sqrt(5));
            double k=Sqrt((double)index/Max(1,request.Ammo-1))*(request.Intensity==1?.5:.25);
            return new Place(x+Abs(request.B.X-request.A.X)*Cos(angle)*k,0,
                             z+Abs(request.B.Z-request.A.Z)*Sin(angle)*k);
        }

        bool CheckBomb(MissionRequest request,List<Unit> chosen,out string message){
            message="";
            if(request.Intensity<1||request.Intensity>3)message="选择分散、均衡或集中投弹";
            else if(chosen.Count==0)message="请选择具有轰炸能力的单位";
            else if(!army.World.Inside(request.A.I,request.A.J)||!army.World.Inside(request.B.I,request.B.J))
                message="轰炸范围超出战区";
            else {
                int stock=0;
                foreach(var u in chosen){
                    if(u.Type?.BombWeapon==null||u.Side!=chosen[0].Side){
                        message="所选单位无法执行轰炸";return false;
                    }
                    stock+=u.Ammo;
                }
                Place center=BombPoint(request,0);
                if(request.Ammo<=0||request.Ammo>stock)message=$"已选单位备弹 {stock}，请调整弹数";
                else if(!army.Battle.Visible(chosen[0].Side,center.I,center.J))message="中心未在当前视野，请先侦察";
            }
            return message.Length==0;
        }

        void TickBomb(Mission m){
            var r=m.Draft;
            double now=army.Works.Time;
            bool sight=false,available=false,inRange=false,reachable=false;
            int alive=0;
            double nearest=double.MaxValue;
            bool reroute=m.BombLeg!=m.SpentAmmo||now>=m.BombRetry;
            if(m.BombLeg!=m.SpentAmmo){
                m.BombProgress=now;
                m.BombDistance=double.MaxValue;
                m.BombLeg=m.SpentAmmo;
            }
            if(reroute)m.BombRetry=now+3;
            foreach(int id in m.Units){
                if(!army.FindUnit(id,out var u)||!u.Ready||u.MissionId!=m.Id||u.Side!=m.Side||
                   !u.BombRun||u.Type.BombWeapon==null)continue;
                alive++;
                Place aim=BombPoint(r,m.SpentAmmo);
                int x=aim.I,z=aim.J;
                bool visible=army.Battle.Visible(m.Side,x,z);
                sight|=visible;
                available|=u.Ammo>0;
                double distance=u.Position.Distance(aim);
                nearest=Min(nearest,distance);
                if(distance<=u.Type.BombWeapon.Range&&(!u.Spec.Air||visible)){
                    inRange=true;
                    reachable=true;
                    // Do not sample hidden terrain. Recheck sight, weapon range,
                    // cooldown and magazine immediately before each release.
                    if(!visible||u.Ammo<=0)continue;
                    double y=Max(army.World.Top(x,z),army.World.WaterTop(x,z));
                    if(!army.Battle.MissionFire.Drop(u,new Place(aim.X,y,aim.Z)))continue;
                    m.SpentAmmo++;
                    m.BombProgress=now;
                    if(m.SpentAmmo==r.Ammo){
                        Finish(m,MissionState.Completed,$"已投 {m.SpentAmmo} 枚");return;
                    }
                    continue;
                }
                if(!reroute||(!u.Spec.Air&&!u.Arrived&&u.State!=Activity.Blocked&&u.Target.HasValue)){
                    reachable|=u.Target.HasValue;continue;
                }
                Place? goal=u.Spec.Air?aim:army.Map.Nearest(aim,u.Spec,Min(12,(int)u.Type.BombWeapon.Range));
                // A previous blast can hide its crater behind the rim. Steer
                // the tangent of the aircraft orbit across the last known point
                // for a fresh look. Never use the hidden height to do so.
                if(u.Spec.Air&&!visible&&distance>1&&distance<=u.Type.BombWeapon.Range*1.5){
                    double shift=(u.Spec.Speed/u.Spec.Turn+3)/distance;
                    goal=new Place(aim.X-(aim.Z-u.Position.Z)*shift,0,aim.Z+(aim.X-u.Position.X)*shift);
                }
                // Flying units orbit the point. Refreshing the same course each
                // tick resets yaw and can prevent reaching the requested radius.
                if(goal.HasValue&&((u.Target.HasValue&&u.Target.Value.Distance(goal.Value)<.1)||
                    army.MoveInternal(u,goal.Value)))reachable=true;
            }
            if(alive==0){Finish(m,MissionState.Interrupted,$"轰炸力量损失，已投 {m.SpentAmmo} 枚");return;}
            if(nearest+.5<m.BombDistance){m.BombDistance=nearest;m.BombProgress=now;}
            if(now-m.BombProgress>Max(30,TrialRules.AmmoPeriod*2)){
                Finish(m,MissionState.Interrupted,$"{(sight?"航线无法进入投弹范围":"投弹点持续失视")}，已投 {m.SpentAmmo} 枚");return;
            }
            m.Reason=!sight?"投弹点失视，等待重新侦察":!available?"等待自动补弹":!reachable?"未找到投弹位置，重试中":"";
            var state=m.Reason.Length==0?MissionState.Running:MissionState.Waiting;
            Transition(m,state,$"{(state==MissionState.Waiting?"待命":inRange?"投弹":"接近目标")}  {m.SpentAmmo}/{r.Ammo}");
        }
    }
}
