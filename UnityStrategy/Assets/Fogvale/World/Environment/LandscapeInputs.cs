using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class LandscapeInputs {
        public readonly Passage Map;
        public VoxelWorld World=>Map.World;
        public readonly IReadOnlyList<Unit> Units;
        public readonly Place Base;
        public readonly SummitPlan Summit;
        public readonly Action<int,Compound> Register;
        public readonly Action<Cue,Place,Block,float> Emit;
        public readonly Action<Place,double,double> Splash;
        public LandscapeInputs(Passage map,IReadOnlyList<Unit> units,Place origin,SummitPlan summit,
            Action<int,Compound> register,Action<Cue,Place,Block,float> emit,Action<Place,double,double> splash){
            Map=map;Units=units;Base=origin;Summit=summit;Register=register;Emit=emit;Splash=splash;
        }
    }
}
