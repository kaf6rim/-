using System;
using System.Collections.Generic;
using static System.Math;
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.World")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Construction")]
namespace Fogvale
{
    public sealed class Force
    {
#if BALANCE
        public int Received,LostStock;
        public double Potential;
#endif
        public int Ore {get;internal set;}=TrialRules.StartOre;
        // Refunds may exceed current capacity. Capacity limits mining only.
        internal void Adjust(int delta){
            if(delta < -Ore)throw new InvalidOperationException("Insufficient ore");
            Ore+=delta;
        }
        internal int Gather(int rate,double dt,ref double carry){
            if(Ore>=Capacity)return 0;
            carry+=dt*rate/60;
            int amount=(int)carry;
            if(amount==0)return 0;
            carry-=amount;
            amount=Min(amount,Capacity-Ore);
            Adjust(amount);
            return amount;
        }
        public Place Mine;
        public bool Defeated;
        public double Rescue,LastAirHit=-1000;
        public bool Starter(Post p)=>p.At.I==Mine.I&&p.At.J==Mine.J;
        public int Rate(Post p)=>Starter(p)?TrialRules.Income[p.Level-1]:TrialRules.FrontIncome[p.Level-1];
        public double Fraction,Training;
        public readonly List<Troop> Queue=new List<Troop>();
        public readonly List<Post> Sites=new List<Post>();
        public Post Get(Facility kind)=>Sites.Find(p=>p.Live&&p.Kind==kind);
        public int Level(Facility kind)=>Get(kind)?.Level??0;
        public int Population=>Level(Facility.Quarters)>0?TrialRules.Population[Level(Facility.Quarters)-1]:0;
        public int Capacity=>Level(Facility.Depot)>0?TrialRules.Cap[Level(Facility.Depot)-1]:TrialRules.ReserveCapacity;
        public int Income{
            get{
                if(Defeated)return 0;
                int total=0;
                foreach(var p in Sites)if(p.Live&&p.Kind==Facility.Extractor)total+=Rate(p);
                return total==0?TrialRules.EmergencyIncome:total;
            }
        }
    }
}
