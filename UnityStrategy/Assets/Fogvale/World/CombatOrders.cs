using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Engagement : ICombatField {
        readonly FireControl weapons;
        public IReadOnlyList<Round> Rounds=>weapons.Rounds;
        ICombatLog ICombatField.Log=>Journal;
        readonly IWorkInterrupt interrupts;
        IWorkInterrupt ICombatField.Interrupt=>interrupts;
        IReadOnlyList<Unit> ICombatField.Units=>army.Units;
        IReadOnlyList<Post> ICombatField.Posts=>Posts;
        IReadOnlyList<Post> ICombatField.Sites(int side)=>Teams[side].Sites;
        int ICombatField.Sides=>Teams.Length;
        bool ICombatField.Protected(int x,int z)=>army.Protected(x,z);
        bool ICombatField.MoveInternal(Unit unit,Place goal)=>army.MoveInternal(unit,goal);
        bool ICombatField.StopInternal(Unit unit)=>army.StopInternal(unit);
        void ICombatField.AirHit(int side)=>Teams[side].LastAirHit=army.Works.Time;
        void ICombatField.Impact(Place p,Block material)=>army.Impact(p,material);
        void ICombatField.Explosion(Place p,float radius)=>army.Explosion(p,radius);
        void ICombatField.Destroyed(Unit u){army.ReleaseOrder(u,"destroyed");logistics.Unload(u,true);}
        void ICombatField.Destroyed(Post p){
            army.Map.Unregister(p.Site.Lot);
            Journal?.Site(p,"destroyed",p.Side);
#if BALANCE
            if(p.Kind==Facility.Depot)Teams[p.Side].LostStock+=Teams[p.Side].Ore;
#endif
            if(p.Kind==Facility.Depot){
                int lost=Teams[p.Side].Ore;
                Teams[p.Side].Adjust(-lost);
                Journal?.Ore(this,p.Side,-lost,"stockLoss",post:p.Id,key:p.Kind.ToString());
            }
            if(p.Kind==Facility.Quarters)foreach(var v in army.Units)if(v.Side==p.Side&&v.Retreating)army.StopInternal(v);
        }
#if BALANCE
        void ICombatField.Shot(){
            Shots++;if(FirstShot<0)FirstShot=army.Works.Time;
        }
        void ICombatField.ImpactMetrics(Contact t,int damage){
            Impacts++;if(FirstHit<0)FirstHit=army.Works.Time;
            Track(Min(damage,t.U?.Hp??t.P.Hp));
            if(t.P!=null&&Threat[t.Side]<0)Threat[t.Side]=army.Works.Time;
            if(t.P!=null&&t.P.Kind==Facility.Command&&BaseHit[t.Side]<0)BaseHit[t.Side]=army.Works.Time;
        }
#endif
        public static double Net(Fire type,double raw,Contact t)=>FireControl.Net(type,raw,t);
        internal void Hit(Contact t,Fire type,double raw,bool air)=>weapons.Hit(t,type,raw,air);
        internal void Bomb(Place point,double damage,double radius)=>weapons.Bomb(point,damage,radius);
        internal bool Seen(int side,Contact t)=>weapons.Seen(side,t);
        public bool Attack(Unit u,Contact t)=>Publish(Attack(Player,u,t));
        public bool Attack(OrderContext actor, Unit u,Contact t){
            if(!CanIssue(actor))return false;
            Journal?.Begin(this,actor,"attack",unit:u?.Id??0,at:u?.Position,target:t.RefId,goal:Seen(actor.Side,t)?t.At:(Place?)null);
            if(!logistics.Control(actor,u)||u.Type.Gun==null||!Seen(u.Side,t)||(u.Type.Gun.Targets&t.Class)==0)return Reply(actor,false,"目标不可见或武器不适用");
            army.Stop(actor,u);u.Focus=t;weapons.Pursue(u,t);return Reply(actor,true,"指定目标");
        }
        public bool March(Unit u,Place goal)=>Publish(March(Player,u,goal));
        public bool March(OrderContext actor, Unit u,Place goal){
            if(!CanIssue(actor))return false;
            Journal?.Begin(this,actor,"march",unit:u?.Id??0,at:u?.Position,goal:goal);
            if(!logistics.Control(actor,u)||!army.Move(actor,u,goal))return Reply(actor,false,"目标不可达");
            u.Assault=goal;return Reply(actor,true,"攻击移动");
        }
    }
}
