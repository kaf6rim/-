using System;
using static System.Math;

namespace Fogvale
{
    public enum ProjectKind { None,Dig,Fill,Ramp,Bridge,Tunnel,Road }
    public enum Grade { Light=0,Normal=1,Reinforced=2 }
    public enum Stock { Wood,Stone,Metal }
    public enum Shape { Cube,Slab,Ramp }
    public enum Part { None,Deck,Support }
    public readonly struct GridPoint : IEquatable<GridPoint>
    {
        public readonly int X,Y,Z;
        public GridPoint(int x,int y,int z){ X=x; Y=y; Z=z; }
        public bool Equals(GridPoint p)=>X==p.X&&Y==p.Y&&Z==p.Z;
        public override bool Equals(object obj)=>obj is GridPoint p&&Equals(p);
        public override int GetHashCode()=>unchecked((X*73856093)^(Y*19349663)^(Z*83492791));
    }

    // The storage row is an anchor. A slab can lie below that row, and a ramp
    // can cross it. Collision, clearance, water and the mesh use these planes.
    public readonly struct Piece
    {
        public readonly Block Material;
        public readonly Shape Shape;
        public readonly bool AlongX,Natural;
        public readonly double Low,High,Thickness;
        public readonly Grade Grade;
        public readonly ProjectKind Kind;
        public readonly Part Role;
        public readonly int Hp;
        public bool Empty=>Material==Block.Air;
        public static readonly Piece Air=new Piece(Block.Air);
        public Piece(Block material,bool natural=false,ProjectKind kind=ProjectKind.None,
            Grade grade=Grade.Normal,int hp=0,Shape shape=Shape.Cube,bool alongX=true,
            double low=0,double high=0,double thickness=0,Part role=Part.None){
            Material=material; Natural=natural; Kind=kind; Grade=grade; Hp=hp; Shape=shape;
            AlongX=alongX; Low=low; High=high; Thickness=thickness; Role=role;
        }
        public double Top(int row,double dx=0,double dz=0)=>Shape==Shape.Cube?row+1:
            Low+(High-Low)*((AlongX?dx:dz)+.5);
        public double Bottom(int row,double dx=0,double dz=0)=>Thickness>0?Top(row,dx,dz)-Thickness:row;
        public double MinY(int row)=>Thickness>0?Min(Low,High)-Thickness:row;
        public double MaxY(int row)=>Shape==Shape.Cube?row+1:Max(Low,High);
        // Distance to the extruded cross section. A high end of a ramp must
        // not make a blast in empty air over its low end count as a hit.
        public bool InBlast(GridPoint cell,Place p,double radius){
            double dx=p.X-cell.X,dz=p.Z-cell.Z;
            double side=Max(0,Abs(AlongX?dz:dx)-.5),x=AlongX?dx:dz;
            double budget=radius*radius-side*side;
            if(budget<0||Abs(x)>radius+.5)return false;
            double t=Min(1,Max(0,x+.5));
            double a=Shape==Shape.Cube?cell.Y+1:Low,b=Shape==Shape.Cube?a:High;
            double c=Thickness>0?a-Thickness:cell.Y,d=Thickness>0?b-Thickness:cell.Y;
            if(p.Y>=c+t*(d-c)&&p.Y<=a+t*(b-a)){
                double gap=x+.5-t;return gap*gap<=budget;
            }
            bool Near(double left,double right){
                double slope=right-left;
                double u=Min(1,Max(0,(x+.5+(p.Y-left)*slope)/(1+slope*slope)));
                double hx=x+.5-u,hy=p.Y-left-slope*u;
                return hx*hx+hy*hy<=budget;
            }
            return Near(a,b)||Near(c,d);
        }
        // Same geometric signature as engineering.js. Grade and HP do not
        // make an otherwise identical cell a second paid construction.
        public bool Matches(Piece b)=>Material==b.Material&&Shape==b.Shape&&Kind==b.Kind&&
            Role==b.Role&&Low==b.Low&&High==b.High&&Thickness==b.Thickness&&
            (Shape!=Shape.Ramp||AlongX==b.AlongX);
    }
}
