using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class VoxelWorld
    {
        public bool SolidAt(int x,double y,int z,double dx=0,double dz=0)
        {
            if(!Inside(x,z)) return false;
            if(y<FloorY) return true;
            if(CubeAt(x,(int)Floor(y),z)!=Block.Air) return true;
            if(edits.TryGetValue(Index(x,z),out var map))
                foreach(var a in map){
                    Piece b=a.Value;
                    if(b.Shape!=Shape.Cube&&y>=b.Bottom(a.Key,dx,dz)-.0001&&y<b.Top(a.Key,dx,dz)-.0001) return true;
                }
            return false;
        }
        public (double bottom,double top) FluidRange(int x,int y,int z)
        {
            if(!Inside(x,z)||y<FloorY||CubeAt(x,y,z)!=Block.Air) return (1,0);
            double bottom=0,top=1;
            if(edits.TryGetValue(Index(x,z),out var map))
                foreach(var a in map){
                    Piece b=a.Value;
                    if(b.Shape==Shape.Cube) continue;
                    double lo=b.Bottom(a.Key)-y,hi=b.Top(a.Key)-y;
                    if(lo>=1||hi<=0) continue;
                    if(lo<=0) bottom=Max(bottom,hi); else top=Min(top,lo);
                }
            return (bottom,top);
        }
        public double Top(int x,int z)
        {
            if(!Inside(x,z)) return FloorY;
            if(!HasEdits(x,z)) return columns[Index(x,z)].Base;
            double top=FloorY;
            foreach(double h in Surfaces(x,z)) top=h;
            return top;
        }
        public IEnumerable<double> Surfaces(int x,int z,double dx=0,double dz=0)
        {
            if(!Inside(x,z)) yield break;
            int i=Index(x,z);
            if(!edits.TryGetValue(i,out var map)){yield return columns[i].Base; yield break;}
            var tops=new SortedSet<double>{columns[i].Base};
            foreach(var a in map){
                tops.Add(a.Value.Empty?a.Key:a.Value.Top(a.Key,dx,dz));
                if(a.Value.Shape!=Shape.Cube) tops.Add(a.Key);
            }
            foreach(double h in tops)
                if(h>FloorY&&!SolidAt(x,h+.015,z,dx,dz)&&SolidAt(x,h-.015,z,dx,dz)) yield return h;
        }
        public double GroundAt(int x,int z,double referenceY)
        {
            if(double.IsNaN(referenceY)) return Top(x,z);
            double best=FloorY,delta=double.PositiveInfinity;
            foreach(double h in Surfaces(x,z)){
                double d=Abs(h-referenceY);
                if(d<delta){delta=d; best=h;}
            }
            return best;
        }
    }
}
