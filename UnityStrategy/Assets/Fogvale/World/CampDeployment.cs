using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Army
    {
        void DeployCamps(CampPlan plan){
            Base=plan.Main.At(World);
            Map.Register(plan.Main.House);
            Map.Register(plan.Front.House);
            foreach(var (spec,site,x,z) in plan.Starts())Spawn(spec,site.At(World,x,z));
            Scene=new Landscape(this);
        }
    }
}
