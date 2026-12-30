using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public readonly struct Place : IEquatable<Place>
    {
        public readonly double X,Y,Z;
        public Place(double x,double y,double z){X=x; Y=y; Z=z;}
        public int I=>Cell(X);
        public int J=>Cell(Z);
        public static int Cell(double x)=>(int)Floor(x+.5);
        public double Distance(Place q){double x=X-q.X,z=Z-q.Z; return Sqrt(x*x+z*z);}
        public bool Equals(Place q)=>X==q.X&&Y==q.Y&&Z==q.Z;
        public override int GetHashCode()=>unchecked((I*73856093)^(J*19349663)^Y.GetHashCode());
        public override string ToString()=>FormattableString.Invariant($"({X:F2},{Y:F2},{Z:F2})");
        public bool Overlaps(int x,int z,double radius){
            double dx=Max(0,Abs(X-x)-.5),dz=Max(0,Abs(Z-z)-.5);
            return dx*dx+dz*dz<radius*radius;
        }
    }
    public readonly struct Barrier
    {
        public readonly double X,Z,HalfX,HalfZ,Bottom,Height;
        public Barrier(double x,double z,double width,double length,double y,double height){
            X=x; Z=z; HalfX=width/2; HalfZ=length/2; Bottom=y; Height=height;
        }
        public bool Contains(double x,double z,double r){
            double dx=Max(0,Abs(x-X)-HalfX),dz=Max(0,Abs(z-Z)-HalfZ);
            return dx*dx+dz*dz<r*r;
        }
    }
}
