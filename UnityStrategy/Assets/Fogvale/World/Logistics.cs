using System;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Engagement
    {
        bool Control(Unit u)=>Control(Player,u);
        bool Control(OrderContext actor,Unit u)=>CanIssue(actor)&&army.Owns(actor,u)&&u.Ready&&!u.Job.Assigned;
        public bool Retreat(Unit u)=>Publish(Retreat(Player,u));
        public bool Retreat(OrderContext actor, Unit u){
            if(!CanIssue(actor))return false;
            var p=Teams[actor.Side].Get(Facility.Quarters);
            Journal?.Begin(this,actor,"retreat",unit:u?.Id??0,post:p?.Id??0,goal:p?.Site.Gate,at:u?.Position);
            if(!Control(actor,u)||p==null)return Reply(actor,false,"需要可用兵营和空闲单位");
            var q=u.Spec.Air?p.Site.Gate:army.Map.Nearest(p.Site.Gate,u.Spec,9);
            if(!q.HasValue||!army.Move(actor,u,q.Value))return Reply(actor,false,"兵营入口不可达");
            u.Retreating=true;return Reply(actor,true,"向兵营撤退");
        }
        public bool DeployResident()=>Publish(DeployResident(Player));
        public bool DeployResident(OrderContext actor){
            if(!CanIssue(actor))return false;
            var p=Teams[actor.Side].Get(Facility.Quarters);
            var u=army.Units.Find(a=>a.Side==actor.Side&&a.Sheltered);
            Journal?.Begin(this,actor,"deploy",unit:u?.Id??0,post:p?.Id??0,at:u?.Position,goal:p?.Site.Gate);
            if(u==null||p==null)return Reply(actor,false,"暂无驻营部队或兵营待重建");
            var q=u.Spec.Air?p.Site.Gate:army.Map.Nearest(p.Site.Gate,u.Spec,12);
            if(!q.HasValue)return Reply(actor,false,"无合法出口");
            var l=q.Value;
            u.Sheltered=false;u.Position=u.Previous=u.Spec.Air?new Place(l.X,army.Map.Roof(l.X,l.Z,l.Y)+u.Spec.Altitude,l.Z):l;
            army.ReleaseOrder(u,"deployed");
            Journal?.Emit("resident",actor.Side,"unit",u.Id,"post",p.Id,"at",u.Position,"inside",false,"order",Journal.CurrentOrder);
            return Reply(actor,true,"已出营 "+u.Spec.Name);
        }
        public bool Load(Unit vehicle,Unit passenger){
            Journal?.Begin(this,"load",unit:vehicle?.Id??0,target:passenger?.Id??0,at:vehicle?.Position,goal:passenger?.Position);
            if(!Control(vehicle)||!Control(passenger)||vehicle==passenger||passenger.Spec.Air||passenger.Cargo.Count!=0||
               vehicle.Type.Seats<vehicle.Load+passenger.Type.Load)return Reject("载量不足或乘员不可用");
            if(vehicle.Position.Distance(passenger.Position)>(vehicle.Spec.Air?14:5)||
                (!vehicle.Spec.Air&&Abs(vehicle.Position.Y-passenger.Position.Y)>2))return Reject("请靠近运输工具");
            army.ReleaseOrder(passenger,"loaded");vehicle.Cargo.Add(passenger);passenger.Transport=vehicle;
            Journal?.Emit("cargo",Active,"unit",passenger.Id,"vehicle",vehicle.Id,"at",vehicle.Position,"state","loaded",
                "order",Journal.CurrentOrder,"shot",Journal.Shot);
            return Accept("装载 "+passenger.Spec.Name);
        }
        bool Exit(Unit vehicle,Unit u){
            var p=vehicle.Position;
            var q=army.Map.Nearest(p,u.Spec,9,t=>vehicle.Spec.Air||Abs(t.Y-p.Y)<=2);
            if(!q.HasValue)return false;
            u.Transport=null;u.Landing=q.Value;
            u.Drop=vehicle.Spec.Air?TrialRules.DropTime:0;
            u.Position=u.Previous=u.Drop>0?new Place(q.Value.X,Max(p.Y,q.Value.Y+3),q.Value.Z):q.Value;
            army.ReleaseOrder(u,"unloaded");return true;
        }
        void Unload(Unit vehicle,bool crash){
            double roll=crash?Noise.Hash(vehicle.Id,vehicle.Side,42):0;
            int survivors=crash?(int)Floor(vehicle.Cargo.Count*TrialRules.Survival+roll):vehicle.Cargo.Count;
            if(crash&&vehicle.Cargo.Count>0)Journal?.Emit("survival",vehicle.Side,"vehicle",vehicle.Id,"shot",Journal.Shot,
                "at",vehicle.Position,"seed",42,"roll",roll,"total",vehicle.Cargo.Count,"eligible",survivors);
            for(int i=vehicle.Cargo.Count-1;i>=0;i--){
                var u=vehicle.Cargo[i];
                bool exited=i<survivors&&Exit(vehicle,u);
                if(exited)vehicle.Cargo.RemoveAt(i);
                else if(crash){u.Transport=null;u.Hp=0;vehicle.Cargo.RemoveAt(i);}
                Journal?.Emit("cargo",vehicle.Side,"unit",u.Id,"vehicle",vehicle.Id,"at",exited?u.Position:vehicle.Position,
                    "state",exited?(crash?"survivor":"unloaded"):(crash?"dead":"noLanding"),"order",Journal.CurrentOrder,
                    "shot",Journal.Shot,"goal",exited?(Place?)u.Landing:null,"drop",u.Drop,"hp",u.Hp);
            }
        }
        public bool Unload(Unit vehicle){
            Journal?.Begin(this,"unload",unit:vehicle?.Id??0,at:vehicle?.Position);
            if(!Control(vehicle)||vehicle.Cargo.Count==0)return Reject("没有乘员");
            Unload(vehicle,false);return vehicle.Cargo.Count==0?Accept("已卸载"):Reject("部分乘员缺少落点");
        }
        public bool Boost(Unit u){
            Journal?.Begin(this,"boost",unit:u?.Id??0,at:u?.Position);
            if(!Control(u)||u.Spec!=Roster.bomber||u.Boost>0||Current.Ore<TrialRules.BoostCost||u.Ammo==u.Spec.Ammo)
                return Reject("补弹条件不满足");
            Current.Adjust(-TrialRules.BoostCost);u.Boost=TrialRules.BoostSeconds;
            Journal?.Ore(this,Active,-TrialRules.BoostCost,"boost",unit:u.Id,key:u.Spec.Key);
            return Accept("加速补弹");
        }
        static void Restore(ref double charge,ref double delay,int max,double dt){
            if(delay>0)delay-=dt;else charge=Min(max,charge+dt*TrialRules.Recovery);
        }
        void Logistics(double dt){
            foreach(var p in Posts)if(p.Live&&p.Kind==Facility.Shield)
                Restore(ref p.Charge,ref p.Recharge,TrialRules.ShieldMax(p.Level),dt);
            foreach(var u in army.Units){
                if(u.Hp<=0)continue;
                if(u.Drop>0){
                    var p=u.Position;var q=u.Landing;
                    u.Position=new Place(q.X,p.Y+(q.Y-p.Y)*Min(1,dt/u.Drop),q.Z);
                    u.Drop=Max(0,u.Drop-dt);
                    if(u.Drop==0&&!army.Map.Stand(q,u.Spec))u.Position=army.Map.Nearest(q,u.Spec,10)??q;
                    if(u.Drop==0)Journal?.Emit("landed",u.Side,"unit",u.Id,"goal",q,"at",u.Position);
                }
                if(!u.Ready)continue;
                if(u.Retreating){
                    var barracks=Teams[u.Side].Get(Facility.Quarters);
                    if(barracks==null)army.StopInternal(u);
                    else if(u.Position.Distance(barracks.Site.Gate)<=(u.Spec.Air?30:10)&&(u.Arrived||u.Spec.Air)){
                        u.Sheltered=true;army.ReleaseOrder(u,"sheltered");
                        Journal?.Emit("resident",u.Side,"unit",u.Id,"post",barracks.Id,"at",u.Position,"inside",true,"order",Journal.CurrentOrder);
                    }
                }
                if(u.Screen)Restore(ref u.Charge,ref u.Recharge,TrialRules.MobileShield,dt);
                if(u.Spec==Roster.bomber){
                    if(u.Ammo<u.Spec.Ammo){
                        u.Reload+=dt*(u.Boost>0?3:1);
                        if(u.Reload>=TrialRules.AmmoPeriod){u.Ammo++;u.Reload=0;}
                    }
                    u.Boost=Max(0,u.Boost-dt);
                }
            }
        }
    }
}
