using System;
using System.Collections.Generic;
namespace Fogvale {
    // Persistence codes are part of FVR2. Declaration and display order are unrelated.
    public enum Facility {
        Command=0, Quarters=1, Arsenal=2, Extractor=3, Depot=4,
        Flak=5, Battery=6, Shield=7, MachineGun=8, Watch=9
    }
    public enum WorkKind : byte { None, Terrain, Building }
    public readonly struct WorkId : IEquatable<WorkId> {
        public readonly WorkKind Kind;
        public readonly int Id;
        WorkId(WorkKind kind,int id) {
            if(id<1)throw new ArgumentOutOfRangeException(nameof(id));
            Kind=kind;Id=id;
        }
        public static WorkId None=>default;
        public static WorkId Terrain(int id)=>new WorkId(WorkKind.Terrain,id);
        public static WorkId Building(int id)=>new WorkId(WorkKind.Building,id);
        public bool Assigned=>Kind!=WorkKind.None;
        public bool IsTerrain=>Kind==WorkKind.Terrain;
        public bool Equals(WorkId other)=>Kind==other.Kind&&Id==other.Id;
        public override bool Equals(object obj)=>obj is WorkId other&&Equals(other);
        public override int GetHashCode()=>unchecked(Id*397^(int)Kind);
        public static bool operator ==(WorkId a,WorkId b)=>a.Equals(b);
        public static bool operator !=(WorkId a,WorkId b)=>!a.Equals(b);
    }
    // Dispatch synchronously, before damage is applied. Job owners decide how to stop.
    public interface IWorkInterrupt {
        void Interrupt(WorkId id);
    }
    // Side and selected workers travel with the order. Empty means any available crew.
    public readonly struct OrderContext {
        public readonly int Side;
        readonly int[] crew;
        public OrderContext(int side,ICollection<int> workers=null) {
            if(side<0)throw new ArgumentOutOfRangeException(nameof(side));
            Side=side;
            crew=workers==null||workers.Count==0?null:new int[workers.Count];
            if(crew!=null)workers.CopyTo(crew,0);
        }
        public bool Allows(int id)=>crew==null||Array.IndexOf(crew,id)>=0;
        public string CrewIds=>crew==null?"":string.Join(",",crew);
    }
}
