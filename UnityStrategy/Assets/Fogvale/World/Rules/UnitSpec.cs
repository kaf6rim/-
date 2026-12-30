using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class UnitSpec
    {
        public string Key,Name;
        internal UnitSpec Copy()=>(UnitSpec)MemberwiseClone();
        public bool Mobile,Air,Guard,Crush;
        public double Speed,Width,Length,Height,Radius,Step,Slope,Water,Wade,Acceleration,Turn,Offroad,
            Wheelbase,Track,Offset,Altitude,Reach,Rate,Range,Cooldown,Damage;
        public int Ammo,Cost;
    }
}
