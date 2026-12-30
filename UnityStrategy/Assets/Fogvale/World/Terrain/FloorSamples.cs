using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    // Avoid allocating a set of all surfaces for every wheel sample. Test the
    // original skin and candidate boundaries of the same sparse edits as Surfaces.
    public sealed partial class VoxelWorld
    {
        public double NearestFloor(int x,int z,double dx,double dz,double hint,double ceiling=double.PositiveInfinity){
            if(!Inside(x,z))return FloorY;
            int i=Index(x,z),h=columns[i].Base;
            if(!edits.TryGetValue(i,out var map))return h<=ceiling?h:FloorY;
            double best=FloorY,d=double.PositiveInfinity;
            void Consider(double y){
                if(y>ceiling||Abs(y-hint)>d||y<=FloorY)return;
                if(!SolidAt(x,y-.015,z,dx,dz)||SolidAt(x,y+.015,z,dx,dz))return;
                if(Abs(y-hint)==d&&y>best)return;
                best=y;d=Abs(y-hint);
            }
            Consider(h);
            foreach(var a in map){
                if(a.Value.Empty||a.Value.Shape!=Shape.Cube)Consider(a.Key);
                if(!a.Value.Empty)Consider(a.Value.Top(a.Key,dx,dz));
            }
            return best;
        }
        public Piece Plane(int x,int z,double y,double dx,double dz){
            if(edits.TryGetValue(Index(x,z),out var map))
                foreach(var a in map)if(a.Value.Shape!=Shape.Cube&&Abs(a.Value.Top(a.Key,dx,dz)-y)<.025)return a.Value;
            return Piece.Air;
        }
        public bool Obstructed(int x,int z,double dx,double dz,double lo,double hi){
            if(!edits.TryGetValue(Index(x,z),out var map))return columns[Index(x,z)].Base>lo;
            for(int y=(int)Floor(lo);y<hi-.0001;y++)if(CubeAt(x,y,z)!=Block.Air)return true;
            foreach(var a in map)if(a.Value.Shape!=Shape.Cube&&a.Value.Bottom(a.Key,dx,dz)<hi-.0001&&a.Value.Top(a.Key,dx,dz)>lo+.0001)return true;
            return false;
        }
    }
}
