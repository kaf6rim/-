using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class Production {
        readonly IOrderIssuer issuer;
        readonly Force[] Teams;
        readonly IReadOnlyList<Unit> units;
        readonly Func<Place,UnitSpec,int,Place?> nearest;
        readonly Func<UnitSpec,Place,double,int,Unit> spawn;
        ActionJournal Journal=>issuer.Journal;
        public Production(IOrderIssuer issuer,Force[] teams,IReadOnlyList<Unit> units,
            Func<Place,UnitSpec,int,Place?> nearest,Func<UnitSpec,Place,double,int,Unit> spawn){
            this.issuer=issuer;Teams=teams;this.units=units;this.nearest=nearest;this.spawn=spawn;
        }
        public int Used(int side){
            int count=0;
            foreach(var u in units)if(u.Side==side&&u.Hp>0)count+=u.Type.Pop;
            foreach(var r in Teams[side].Queue)count+=r.Pop;
            return count;
        }
        public bool NeedsRescue(int side){
            var f=Teams[side];
            if(f.Defeated||f.Rescue>0||f.Get(Facility.Command)==null)return false;
            foreach(var u in units)if(u.Side==side&&u.Hp>0&&u.Spec.Rate>0)return false;
            return f.Get(Facility.Arsenal)==null||f.Population<=Used(side);
        }
        public bool Train(OrderContext actor, Troop r){
            if(!issuer.CanIssue(actor))return false;
            if(r?.Spec.Key=="worker"&&NeedsRescue(actor.Side)){
                var h=Teams[actor.Side].Get(Facility.Command);
                Journal?.Begin(issuer,actor,"train",post:h.Id,key:"worker");
                if(Teams[actor.Side].Ore<r.Cost)return issuer.Reply(actor,false,"应急工人矿石不足");
                Teams[actor.Side].Adjust(-r.Cost);Teams[actor.Side].Rescue=r.Seconds;
                Journal?.Ore(issuer,actor.Side,-r.Cost,"train",post:h.Id,key:"worker");
                return issuer.Reply(actor,true,"指挥基地紧急补充一名工程兵");
            }
            if(Teams[actor.Side].Rescue>0&&r?.Spec.Key=="worker"){
                Journal?.Begin(issuer,actor,"train",key:"worker");return issuer.Reply(actor,false,"总部正在训练应急工人");
            }
            Journal?.Begin(issuer,actor,"train",post:Teams[actor.Side].Get(Facility.Arsenal)?.Id??0,key:r?.Spec.Key);
            var f=Teams[actor.Side];
            if(r==null||f.Level(Facility.Arsenal)<r.Level)return issuer.Reply(actor,false,"兵工厂等级不足");
            if(f.Queue.Count>=TrialRules.QueueLimit)return issuer.Reply(actor,false,"队列已满");
            if(f.Population<Used(actor.Side)+r.Pop)return issuer.Reply(actor,false,"兵营容量不足");
            if(f.Ore<r.Cost)return issuer.Reply(actor,false,"矿石不足");
            f.Adjust(-r.Cost);f.Queue.Add(r);
            Journal?.Ore(issuer,actor.Side,-r.Cost,"train",post:f.Get(Facility.Arsenal).Id,key:r.Spec.Key);
            return issuer.Reply(actor,true,"排队训练 "+r.Spec.Name);
        }
        public bool CancelTraining(OrderContext actor){
            if(!issuer.CanIssue(actor))return false;
            var f=Teams[actor.Side];int i=f.Queue.Count-1;
            Journal?.Begin(issuer,actor,"cancelTraining",post:f.Get(Facility.Arsenal)?.Id??0,key:i<0?null:f.Queue[i].Spec.Key);
            if(i<0)return issuer.Reply(actor,false,"无排队训练");
            f.Adjust(f.Queue[i].Cost);
            Journal?.Ore(issuer,actor.Side,f.Queue[i].Cost,"cancelTraining",post:f.Get(Facility.Arsenal)?.Id??0,key:f.Queue[i].Spec.Key);
            f.Queue.RemoveAt(i);
            if(i==0)f.Training=0;
            return issuer.Reply(actor,true,"已撤销队尾训练");
        }
        public void Produce(int side,double dt){
            var f=Teams[side];
            if(f.Defeated)return;
            void Credit(Post src,int rate,ref double carry,string cause){
                int amount=f.Gather(rate,dt,ref carry);
                if(amount==0)return;
                Journal?.Ore(issuer,side,amount,cause,post:src.Id);
#if BALANCE
                f.Received+=amount;
#endif
            }
#if BALANCE
            f.Potential+=dt*f.Income/60;
#endif
            bool activeMine=false;
            foreach(var mine in f.Sites)if(mine.Live&&mine.Kind==Facility.Extractor){
                activeMine=true;Credit(mine,f.Rate(mine),ref mine.Remainder,"mine");
            }
            var h=f.Get(Facility.Command);
            if(h==null)return;
            if(!activeMine)Credit(h,TrialRules.EmergencyIncome,ref f.Fraction,"emergency");
            if(f.Rescue>0){
                f.Rescue-=dt;
                if(f.Rescue<=1e-7){
                    var gatePoint=nearest(h.Site.Gate,Roster.worker,16);
                    if(gatePoint.HasValue){
                        f.Rescue=0;
                        var worker=spawn(Roster.worker,gatePoint.Value,PI/2,side);
                        Journal?.Emit("trained",side,"post",h.Id,"unit",worker.Id,"key","worker","at",worker.Position,
                            "heading",worker.Heading,"training",TrialRules.Find("worker").Seconds);
                    }else f.Rescue=.5;
                }
            }
            var factory=f.Get(Facility.Arsenal);
            if(f.Queue.Count==0||factory==null||f.Population<Used(side))return;
            var r=f.Queue[0];
            f.Training+=dt;
            if(f.Training<r.Seconds)return;
            var gate=factory.Site.Gate;
            Place? p=r.Spec.Air?gate:nearest(gate,r.Spec,12);
            if(!p.HasValue)return;
            var trained=spawn(r.Spec,p.Value,PI/2,side);
            Journal?.Emit("trained",side,"post",factory.Id,"unit",trained.Id,"key",r.Spec.Key,"at",trained.Position,
                "heading",trained.Heading,"training",f.Training);
            f.Training=0;f.Queue.RemoveAt(0);
        }
    }
}
