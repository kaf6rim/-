using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public enum EntityKind : byte { None, Unit, Facility }
    public readonly struct EntityId : IEquatable<EntityId> {
        public readonly EntityKind Kind;
        public readonly int Value;
        EntityId(EntityKind kind,int value){
            if(value<=0)throw new ArgumentOutOfRangeException(nameof(value));
            Kind=kind;Value=value;
        }
        public static EntityId Unit(int id)=>new EntityId(EntityKind.Unit,id);
        public static EntityId Facility(int id)=>new EntityId(EntityKind.Facility,id);
        public bool Assigned=>Kind!=EntityKind.None;
        public bool Equals(EntityId other)=>Kind==other.Kind&&Value==other.Value;
        public override bool Equals(object obj)=>obj is EntityId other&&Equals(other);
        public override int GetHashCode()=>unchecked((int)Kind*397^Value);
        public static bool operator ==(EntityId a,EntityId b)=>a.Equals(b);
        public static bool operator !=(EntityId a,EntityId b)=>!a.Equals(b);
    }
}
