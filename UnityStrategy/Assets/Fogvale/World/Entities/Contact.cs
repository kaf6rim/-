using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public readonly struct Contact
    {
        public readonly Unit U;
        public readonly Post P;
        public Contact(Unit u){U=u;P=null;}
        public Contact(Post p){P=p;U=null;}
        public EntityId Identity=>U!=null?EntityId.Unit(U.Id):P!=null?EntityId.Facility(P.Id):default;
        // Positive unit and negative facility identifiers share one target column.
        public int RefId=>U?.Id??-(P?.Id??0);
        public int Side=>U?.Side??P.Side;
        public bool Live=>U!=null?U.Ready:P!=null&&P.Hp>0;
        public Targets Class=>P!=null?Targets.Buildings:U.Spec.Air?Targets.Aircraft:
            U.Type.Armor==Armor.Personnel?Targets.People:Targets.Vehicles;
        public Place At=>U?.Position??P.At;
        public Place Aim{
            get{var a=At;return new Place(a.X,a.Y+(U!=null?U.Spec.Height*.74:P.Kind==Facility.MachineGun?1.5:2.4),a.Z);}
        }
    }
}
