using System.Collections.Generic;

namespace Fogvale
{
    public enum MissionKind { Guard, Patrol, Assault, Bomb, Engineering }
    public enum MissionState { Created, Configuring, Validating, Waiting, Running, Completed, Failed, Interrupted, Cancelled }

    // Player-owned draft. Never retain mutable selections after a command is submitted.
    public sealed class MissionRequest
    {
        public MissionKind Kind;
        public Place A,B;
        public bool Concentrated;
        public Dictionary<Troop,int> Counts=new Dictionary<Troop,int>();
        public List<Facility> Priorities=new List<Facility>();
        public List<int> UnitIds=new List<int>();
        public int TargetPost,Intensity=2,Ammo=1;
        public MissionRequest Copy(){
            var copy=(MissionRequest)MemberwiseClone();
            copy.Counts=new Dictionary<Troop,int>(Counts);
            copy.Priorities=new List<Facility>(Priorities);
            copy.UnitIds=new List<int>(UnitIds);
            return copy;
        }
    }

    public sealed partial class Mission
    {
        public int Id {get;internal set;}
        public int Side {get;internal set;}
        public double Created {get;internal set;}
        internal MissionRequest Draft;
        public MissionRequest Request=>Draft.Copy();
        public MissionKind Kind=>Draft.Kind;
        public MissionState State {get;internal set;}
        public string Status {get;internal set;}="";
        public string Reason {get;internal set;}="";
        public string Result {get;internal set;}="";
        public WorkId Work {get;internal set;}
        public int SpentAmmo {get;internal set;}
        internal readonly List<int> Members=new List<int>();
        public IReadOnlyList<int> Units {get;}
        internal Mission(){Units=Members.AsReadOnly();}
        public bool Terminal=>State>=MissionState.Completed;
    }
}
