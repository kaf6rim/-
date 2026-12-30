using UnityEngine;
using static System.Math;

namespace Fogvale
{
    internal sealed class WaterMesh : SurfaceMesh
    {
        WaterSimulation water;
        // Gather in a fixed global order on both sides of a chunk boundary.
        // Small differences share a waterline; a drop larger than a block
        // gets a vertical sheet. No smoothed values go back to the simulation.
        float Corner(int x,int z,double level)
        {
            // A 0/1/2 staircase used to average 0+1 and 0+1+2
            // independently. All columns in the same connected band need
            // one corner, including the cells on the next chunk.
            System.Span<double> tops=stackalloc double[4];
            for(int i=0;i<4;i++)tops[i]=water.Top(x+(i&1),z+(i>>1));
            double lo=level,hi=level;
            for(int pass=0;pass<3;pass++){
                double a=lo,b=hi;
                for(int i=0;i<4;i++){
                    double h=tops[i];
                    if(h<lo-1.001||h>hi+1.001)continue;
                    lo=Min(lo,h);hi=Max(hi,h);
                }
                if(a==lo&&b==hi)break;
            }
            double sum=0,minimum=lo;
            int count=0;
            for(int i=0;i<4;i++){
                double top=tops[i];
                if(top<lo||top>hi)continue;
                sum+=top;count++;
                // Keep shallow wet vertices above their own solid bed.
                if(top<=lo+.01)continue;
                int u=x+(i&1),v=z+(i>>1),row=(int)Ceiling(top)-1;
                var cell=water.Get(u,row,v);
                if(cell.Bottom>0||!water.Get(u,row-1,v).Wet)
                    minimum=Max(minimum,Min(top,row+cell.Bottom+.035));
            }
            return count==0?(float)level:(float)Max(minimum,sum/count);
        }
        public Mesh Build(VoxelWorld world,int id)
        {
            water=world.Water;
            int n=VoxelWorld.ChunkSize;
            int x0=world.MinXZ+id%world.Across*n,z0=world.MinXZ+id/world.Across*n;
            for(int z=z0;z<z0+n;z++) for(int x=x0;x<x0+n;x++){
                if(water.Top(x,z)==Column.Dry) continue;
                foreach(var pair in water.Cells(x,z)){
                    int y=pair.Key;
                    WaterCell cell=pair.Value;
                    if(water.Get(x,y+1,z).Wet&&cell.Height>=.999) continue;
                    double level=y+cell.Height,bottom=y+cell.Bottom;
                    for(int k=y-1;k>=VoxelWorld.FloorY&&bottom<=k+1.001;k--){
                        var lower=water.Get(x,k,z);
                        if(!lower.Wet||lower.Height<.999) break;
                        bottom=k+lower.Bottom;
                    }
                    bool upper=level==water.Top(x,z);
                    float H(int i,int j)=>upper?Corner(i,j,level):(float)level;
                    var a=new Vector3(x-.5f,H(x-1,z-1),z-.5f);
                    var b=new Vector3(x-.5f,H(x-1,z),z+.5f);
                    var c=new Vector3(x+.5f,H(x,z),z+.5f);
                    var d=new Vector3(x+.5f,H(x,z-1),z-.5f);
                    var data=new Vector3((float)(level-bottom),cell.Dx,cell.Dz);
                    Quad(a,b,c,d,data,data,data,data);
                    void Drop(int dx,int dz,Vector3 start,Vector3 end){
                        int u=x+dx,v=z+dz;
                        double beside=water.Top(u,v);
                        if(upper&&beside!=Column.Dry&&beside>=level-1.001) return;
                        if(world.SolidAt(u,level-.025,v)) return;
                        float floor=(float)Max(bottom,beside);
                        if(floor>=Max(start.y,end.y)) return;
                        Vector3 left=start,right=end;
                        left.y=Min(start.y,floor); right.y=Min(end.y,floor);
                        Quad(left,right,end,start,data,data,data,data);
                    }
                    Drop(-1,0,a,b); Drop(0,1,b,c); Drop(1,0,c,d); Drop(0,-1,d,a);
                }
            }
            return Finish("Water");
        }
    }
}
