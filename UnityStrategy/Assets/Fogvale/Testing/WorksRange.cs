using System.Collections.Generic;
namespace Fogvale.Testing
{
    // A reproducible field fixture, not a separate planner or build path.
    public static class WorksRange
    {
        public static VoxelWorld Create()
        {
            const int size=128;
            var data=new Column[size*size];
            for(int z=-64;z<64;z++) for(int x=-64;x<64;x++){
                int y=x< -4?0:x>4?3:-5;
                if(x>=19&&x<=26&&z>=-10&&z<=11) y+=9;
                if(x>=-29&&x<=-20&&z>=-9&&z<=14) y=5;
                data[(z+64)*size+x+64]=new Column(y,Block.Grass,Cover.None,y<0?0:Column.Dry);
            }
            return new VoxelWorld(size,512,data);
        }
        public static (Site start,Site end) Points(ProjectKind kind)=>kind switch{
            ProjectKind.Dig=>(new Site(-8,-4),new Site(-5,3)),
            ProjectKind.Fill=>(new Site(-8,-4),new Site(-5,3)),
            ProjectKind.Ramp=>(new Site(-43,-3),new Site(-29,-3)),
            ProjectKind.Bridge=>(new Site(-13,0),new Site(13,0)),
            _=>(new Site(15,0),new Site(30,0))
        };
    }
}
