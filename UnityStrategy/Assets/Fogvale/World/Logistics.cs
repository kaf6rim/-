using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    internal sealed class Logistics
    {
        readonly Army army;
        readonly Force[] Teams;
        readonly IReadOnlyList<Post> Posts;
        readonly IOrderIssuer issuer;
        ActionJournal Journal=>issuer.Journal;
        public Logistics(Army army,Force[] teams,IReadOnlyList<Post> posts,IOrderIssuer issuer){
            this.army=army;Teams=teams;Posts=posts;this.issuer=issuer;
        }
        public bool Control(OrderContext actor,Unit u)=>issuer.CanIssue(actor)&&army.Owns(actor,u)&&u.Ready&&u.MissionId==0&&!u.Job.Assigned;
        public bool Retreat(OrderContext actor, Unit u){
            if(!issuer.CanIssue(actor))return false;
            var p=Teams[actor.Side].Get(Facility.Quarters);
            Journal?.Begin(issuer,actor,"retreat",unit:u?.Id??0,post:p?.Id??0,goal:p?.Site.Gate,at:u?.Position);
            if(!Control(actor,u)||p==null)return issuer.Reply(actor,false,"需要可用兵营和空闲单位");
            var q=u.Spec.Air?p.Site.Gate:army.Map.Nearest(p.Site.Gate,u.Spec,9);
            if(!q.HasValue||!army.Move(actor,u,q.Value))return issuer.Reply(actor,false,"兵营入口不可达");
            u.Retreating=true;return issuer.Reply(actor,true,"向兵营撤退");
        }
        public bool DeployResident(OrderContext actor,Unit selected=null){
            if(!issuer.CanIssue(actor))return false;
            var p=Teams[actor.Side].Get(Facility.Quarters);
            var u=army.Units.Find(a=>a.Side==actor.Side&&a.Sheltered&&a.Hp>0&&(selected==null||selected==a));
            Journal?.Begin(issuer,actor,"deploy",unit:u?.Id??0,post:p?.Id??0,at:u?.Position,goal:p?.Site.Gate);
            if(u==null||p==null)return issuer.Reply(actor,false,"暂无驻营部队或兵营待重建");
            var q=u.Spec.Air?p.Site.Gate:army.Map.Nearest(p.Site.Gate,u.Spec,12);
            if(!q.HasValue)return issuer.Reply(actor,false,"无合法出口");
            var l=q.Value;
            u.Sheltered=false;u.Position=u.Previous=u.Spec.Air?new Place(l.X,army.Map.Roof(l.X,l.Z,l.Y)+u.Spec.Altitude,l.Z):l;
            army.ReleaseOrder(u,"deployed");
            Journal?.Emit("resident",actor.Side,"unit",u.Id,"post",p.Id,"at",u.Position,"inside",false,"order",Journal.CurrentOrder);
            return issuer.Reply(actor,true,"已出营 "+u.Spec.Name);
        }
        public bool Load(OrderContext actor,Unit vehicle,Unit passenger){
            Journal?.Begin(issuer,actor,"load",unit:vehicle?.Id??0,target:passenger?.Id??0,at:vehicle?.Position,goal:passenger?.Position);
            if(!Control(actor,vehicle)||!Control(actor,passenger)||vehicle==passenger||passenger.Spec.Air||passenger.Cargo.Count!=0||
               vehicle.Type.Seats<vehicle.Load+passenger.Type.Load)return issuer.Reply(actor,false,"载量不足或乘员不可用");
            if(vehicle.Position.Distance(passenger.Position)>(vehicle.Spec.Air?14:5)||
                (!vehicle.Spec.Air&&Abs(vehicle.Position.Y-passenger.Position.Y)>2))return issuer.Reply(actor,false,"请靠近运输工具");
            army.ReleaseOrder(passenger,"loaded");vehicle.Cargo.Add(passenger);passenger.Transport=vehicle;
            Journal?.Emit("cargo",actor.Side,"unit",passenger.Id,"vehicle",vehicle.Id,"at",vehicle.Position,"state","loaded",
                "order",Journal.CurrentOrder,"shot",Journal.Shot);
            return issuer.Reply(actor,true,"装载 "+passenger.Spec.Name);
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
        public void Unload(Unit vehicle,bool crash){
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
        public bool Unload(OrderContext actor,Unit vehicle){
            Journal?.Begin(issuer,actor,"unload",unit:vehicle?.Id??0,at:vehicle?.Position);
            if(!Control(actor,vehicle)||vehicle.Cargo.Count==0)return issuer.Reply(actor,false,"没有乘员");
            Unload(vehicle,false);return vehicle.Cargo.Count==0?issuer.Reply(actor,true,"已卸载"):issuer.Reply(actor,false,"部分乘员缺少落点");
        }
        public bool Boost(OrderContext actor,Unit u){
            Journal?.Begin(issuer,actor,"boost",unit:u?.Id??0,at:u?.Position);
            if(!Control(actor,u)||u.Type.BombWeapon==null||u.Boost>0||Teams[actor.Side].Ore<TrialRules.BoostCost||u.Ammo==u.Spec.Ammo)
                return issuer.Reply(actor,false,"补弹条件不满足");
            Teams[actor.Side].Adjust(-TrialRules.BoostCost);u.Boost=TrialRules.BoostSeconds;
            Journal?.Ore(issuer,actor.Side,-TrialRules.BoostCost,"boost",unit:u.Id,key:u.Spec.Key);
            return issuer.Reply(actor,true,"加速补弹");
        }
        static void Restore(ref double charge,ref double delay,int max,double dt){
            if(delay>0)delay-=dt;else charge=Min(max,charge+dt*TrialRules.Recovery);
        }
        public void Advance(double dt){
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
                if(u.Type.BombWeapon!=null){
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
