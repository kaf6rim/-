using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    // One immutable envelope for every appearance. Access is surveyed on the live terrain.
    public readonly struct Compound
    {
        public readonly Facility Type;
        public readonly Barrier Lot;
        public readonly int Turns;
        public readonly Place Gate,Link;
        public Compound(Facility type,Barrier lot,int turns,Place gate,Place link){
            Type=type;Lot=lot;Turns=turns;Gate=gate;Link=link;
        }
    }
    public sealed class Post
    {
        public readonly int Side,Id;
        public Compound Site;
        public Facility Kind=>Site.Type;
        public FacilitySpec Spec=>TrialRules.Buildings[Kind];
        public Place At=>new Place(Site.Lot.X,Site.Lot.Bottom,Site.Lot.Z);
        public int Level {get;internal set;}=1;
        public int Hp {get;internal set;}
        public bool OpeningSite {get;internal set;}
        internal int GridSpent;
        internal double GridFraction;
        public int Cost;
        public Grade Grade=Grade.Normal;
        public double Remaining,Duration,Cooldown,Charge,Recharge,Remainder;
        public readonly List<GridPoint> FillSteps=new List<GridPoint>();
        public int Filled,FillCost;
        public double FillSeconds;
        public bool Filling=>Building&&Filled<FillSteps.Count;
        public bool Building,Established;
        public bool WasCancelled {get;internal set;}
        public bool Live=>Hp>0&&!Building;
        public bool Busy=>Remaining>0;
        public int MaxHp=>(int)Ceiling(Spec.Health*TrialRules.HealthBonus(Kind,Level)*TrialRules.Strength(Grade));
        public Post(int side,int id,Compound site){Side=side;Id=id;Site=site;Established=true;Hp=MaxHp;
            if(Kind==Facility.Shield)Charge=TrialRules.ShieldMax(1);}
    }
}
