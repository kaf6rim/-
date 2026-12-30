using System;
namespace Fogvale
{
    // Fixed reference deployment, produced by tools/unity/rts-assets.mjs.
    [Serializable] public sealed class SummitPlan
    {
        [Serializable] public struct Stop { public string name; public float x,z,size; }
        [Serializable] public struct SiteBox {public float x,y,z,w,d,h;}
        [Serializable] public struct Start {public string key;public int x,z;}
        public int[] surface,voxel;
        public float[] boxes;
        public Stop[] stations;
        public SiteBox[] sites;
        public Start[] starters;
        public bool alongZ;
        public float heading;
        public void Grade(Column[] cells,int size){
            for(int i=0;i<surface.Length;i+=5){
                int k=(surface[i+1]+size/2)*size+surface[i]+size/2;
                var c=cells[k];int y=surface[i+2];
                cells[k]=new Column(y,(Block)surface[i+3],Cover.None,c.Water>y?c.Water:Column.Dry,0,c.Humidity);
            }
        }
        public void Crossing(VoxelWorld world){
            for(int i=0;i<voxel.Length;i+=4){
                int x=voxel[i],y=voxel[i+1],z=voxel[i+2];
                Block b=(Block)voxel[i+3];
                world.Set(x,y,z,b==Block.Cobble?new Piece(b,kind:ProjectKind.Bridge,hp:240,role:Part.Support):
                    new Piece(b,kind:ProjectKind.Bridge,hp:240,shape:Shape.Slab,low:y+1,high:y+1,thickness:b==Block.Iron?.8:.4,role:Part.Deck));
            }
        }
    }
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
