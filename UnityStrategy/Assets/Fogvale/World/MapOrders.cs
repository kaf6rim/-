using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    // Sandbox editing belongs to the simulation. The renderer only provides the picked cell.
    public static class MapOrders {
        public static int Paint(this Army owner,int cx,int cy,int cz,bool add,int radius,Block brush){
            int count=0;
            for(int dz=-radius;dz<=radius;dz++) for(int dx=-radius;dx<=radius;dx++){
                int x=cx+dx,z=cz+dz;
                if(owner.Protected(x,z))continue;
                if(add&&owner.Units.Exists(u=>!u.Spec.Air&&u.Position.Overlaps(x,z,u.Spec.Radius+.04)&&
                    u.Position.Y<cy+1&&u.Position.Y+u.Spec.Height>cy))continue;
                if(add?owner.World.Fill(x,cy,z,brush):owner.World.Dig(x,cy,z)) count++;
            }
            return count;
        }
    }
}
