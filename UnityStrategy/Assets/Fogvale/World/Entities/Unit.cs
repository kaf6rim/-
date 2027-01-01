using System;
using System.Collections.Generic;
using static System.Math;
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.World")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Combat")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Probes")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Movement")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Construction")]
namespace Fogvale
{
    public enum Activity { Idle,Planning,Moving,Turning,Blocked,Falling,Stranded,Working,Patrol,Guarding }
    public sealed class Unit
    {
        public readonly int Id;
        public readonly UnitSpec Spec;
        public int Hp {get;internal set;}=100;
        internal int GridSpent;
        public int Ammo;
        public int MissionId {get;internal set;}
        public bool BombRun {get;internal set;}
        public WorkId Job {get;internal set;}
        public Place Position {get;internal set;}
        public Place Previous {get;internal set;}
        public double Heading,Speed,Acceleration,YawRate,Travel,Vertical,Depth,Pitch,Bank;
        public Activity State;
        public Place? Target {get;internal set;}
        public readonly List<Leg> Path=new List<Leg>();
        public string Reason="";
        internal Route Search;
        internal int Attempts;
        internal long Checked=-1,Support=-1;
        internal double Retry;
        internal Place Origin;
        public int Plans {get;internal set;}
        public long CommandId {get;internal set;}
        public bool Arrived=>State==Activity.Idle||State==Activity.Working;
        internal Unit(int id,UnitSpec spec,Place p,double yaw){
            Id=id; Spec=spec; Ammo=spec.Ammo; Position=Previous=p; Heading=yaw;
            State=spec.Mobile?Activity.Idle:Activity.Guarding;
        }
        public int Side {get;internal set;}
        public Troop Type {get;internal set;}
        public Unit Transport;
        public bool Sheltered,Retreating;
        public double Drop,Charge,Recharge,Reload,Boost,Cooldown,Secondary;
        public Place Landing;
        public readonly List<Unit> Cargo=new List<Unit>();
        public bool Ready=>Hp>0&&Transport==null&&!Sheltered&&Drop<=0;
        public bool Screen=>Spec.Key=="aegis"||Spec.Key=="escort";
        public int Load {get{int n=0;foreach(var u in Cargo)n+=u.Type.Load;return n;}}
        public Contact? Focus {get;internal set;}
        public bool Attacking=>Focus.HasValue||Assault.HasValue;
        public Place? Assault {get;internal set;}
        public double Reorder {get;internal set;}
        internal void ResetOrders(){Focus=null;Assault=null;Retreating=false;Reorder=0;}
    }
}
