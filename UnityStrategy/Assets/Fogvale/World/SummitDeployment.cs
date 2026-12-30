using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Army
    {
        public SummitPlan Summit {get;private set;}
        public void DeploySummit(SummitPlan plan){
            Summit=plan;
            var p=plan.stations[0];
            Base=new Place(p.x,World.Top((int)p.x,(int)p.z),p.z);
            foreach(var b in plan.sites)Map.Register(new Barrier(b.x,b.z,b.w,b.d,b.y,b.h));
            foreach(var start in plan.starters){
                var type=Array.Find(Roster.All,u=>u.Key==start.key);
                Spawn(type,new Place(start.x,World.Top(start.x,start.z),start.z),plan.heading);
            }
            Scene=new Landscape(this);
        }
    }
}
