using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed class UnitSpec
    {
        public string Key,Name;
        internal UnitSpec Copy()=>(UnitSpec)MemberwiseClone();
        public bool Mobile,Air,Guard,Crush;
        public double Speed,Width,Length,Height,Radius,Step,Slope,Water,Wade,Acceleration,Turn,Offroad,
            Wheelbase,Track,Offset,Altitude,Reach,Rate,Range,Cooldown,Damage;
        public int Ammo,Cost;
    }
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

    // Avoid allocating a set of all surfaces for every wheel sample. Test the
    // original skin and candidate boundaries of the same sparse edits as Surfaces.
    public sealed partial class VoxelWorld
    {
        internal double NearestFloor(int x,int z,double dx,double dz,double hint,double ceiling=double.PositiveInfinity){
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
        internal Piece Plane(int x,int z,double y,double dx,double dz){
            if(edits.TryGetValue(Index(x,z),out var map))
                foreach(var a in map)if(a.Value.Shape!=Shape.Cube&&Abs(a.Value.Top(a.Key,dx,dz)-y)<.025)return a.Value;
            return Piece.Air;
        }
        internal bool Obstructed(int x,int z,double dx,double dz,double lo,double hi){
            if(!edits.TryGetValue(Index(x,z),out var map))return columns[Index(x,z)].Base>lo;
            for(int y=(int)Floor(lo);y<hi-.0001;y++)if(CubeAt(x,y,z)!=Block.Air)return true;
            foreach(var a in map)if(a.Value.Shape!=Shape.Cube&&a.Value.Bottom(a.Key,dx,dz)<hi-.0001&&a.Value.Top(a.Key,dx,dz)>lo+.0001)return true;
            return false;
        }
    }

    // The planning view may contain prospective cuts. Only CommitContact writes them.
    public sealed class Passage
    {
        public readonly VoxelWorld World;
        readonly List<Barrier> barriers=new List<Barrier>();
        public IReadOnlyList<Barrier> Barriers=>barriers;
        internal event Action<Barrier,bool> BarrierChanged;
        // Index static trunk/building footprints once. Query only the local
        // 8 m bin. Padding includes the largest grounded unit and its clearance.
        readonly Dictionary<(int,int),List<Barrier>> bins=new Dictionary<(int,int),List<Barrier>>();
        internal byte[] Roads;
        internal void Register(Barrier b){
            barriers.Add(b);
            BarrierChanged?.Invoke(b,true);
            for(int j=(int)Floor(b.Z-b.HalfZ-3)>>3;j<=(int)Ceiling(b.Z+b.HalfZ+3)>>3;j++)
            for(int i=(int)Floor(b.X-b.HalfX-3)>>3;i<=(int)Ceiling(b.X+b.HalfX+3)>>3;i++){
                if(!bins.TryGetValue((i,j),out var list))bins[(i,j)]=list=new List<Barrier>();
                list.Add(b);
            }
        }
        internal void RemoveTree(Barrier b)=>Unregister(b);
        internal void Unregister(Barrier b){
            if(!barriers.Remove(b))throw new InvalidOperationException("Missing footprint");
            BarrierChanged?.Invoke(b,false);
            for(int j=(int)Floor(b.Z-b.HalfZ-3)>>3;j<=(int)Ceiling(b.Z+b.HalfZ+3)>>3;j++)
            for(int i=(int)Floor(b.X-b.HalfX-3)>>3;i<=(int)Ceiling(b.X+b.HalfX+3)>>3;i++)
                if(bins.TryGetValue((i,j),out var list))list.Remove(b);
            for(int z=(int)Ceiling(b.Z-b.HalfZ);z<=b.Z+b.HalfZ;z++)
                for(int x=(int)Ceiling(b.X-b.HalfX);x<=b.X+b.HalfX;x++)if(World.Inside(x,z))World.Touch(x,z,true);
        }
        internal bool BlocksShot(Place p,Barrier? from,Barrier? to){
            if(bins.TryGetValue((p.I>>3,p.J>>3),out var list))foreach(var b in list)
                if(b.Contains(p.X,p.Z,.01)&&p.Y>=b.Bottom&&p.Y<=b.Bottom+b.Height&&
                   (!from.HasValue||!from.Value.Equals(b))&&(!to.HasValue||!to.Value.Equals(b)))return true;
            return false;
        }
        public double Roof(double x,double z,double h){
            if(bins.TryGetValue((Place.Cell(x)>>3,Place.Cell(z)>>3),out var list))
                foreach(var b in list)if(b.Contains(x,z,.01))h=Max(h,b.Bottom+b.Height);
            return h;
        }
        public void Add(Barrier b){
            Register(b);
            for(int z=(int)Floor(b.Z-b.HalfZ);z<=b.Z+b.HalfZ+1;z++)
                for(int x=(int)Floor(b.X-b.HalfX);x<=b.X+b.HalfX+1;x++)if(World.Inside(x,z))World.Touch(x,z,true);
        }
        public bool Protected(int x,int z){
            if(bins.TryGetValue((x>>3,z>>3),out var list))foreach(var b in list)if(b.Contains(x,z,.01))return true;
            return false;
        }
        public Passage(VoxelWorld w){ World=w; }
        static double Clamp(double v,double a,double b)=>Max(a,Min(b,v));
        public Place Ground(double x,double z,double hint,List<GridPoint> cuts=null){
            int i=Place.Cell(x),j=Place.Cell(z);
            if(cuts!=null)foreach(var c in cuts)if(c.X==i&&c.Z==j)return new Place(x,c.Y,z);
            double h=World.NearestFloor(i,j,x-i,z-j,hint);
            // A thin approach over the bank may leave a shallow air gap. The
            // lower face cannot support a body there. Take the reachable upper face.
            if(World.HasEdits(i,j)&&World.Obstructed(i,j,x-i,z-j,h+.02,h+1.02)){
                double top=World.NearestFloor(i,j,x-i,z-j,h+1.02,h+1.02);
                if(top>h+.01)h=top;
            }
            return new Place(x,h,z);
        }
        public double Factor(Place p,UnitSpec spec){
            if(World.Water.Depth(p.I,p.J,p.Y)>.04)return spec.Wade;
            // Roads are visual. Only wading changes speed on a supported surface.
            return 1;
        }
        static readonly (double x,double z)[] probes={(1,0),(-1,0),(0,1),(0,-1),(.7,.7),(-.7,.7),(.7,-.7),(-.7,-.7)};
        bool Connected(Place p,double x,double z,double level,UnitSpec s,List<GridPoint> cuts){
            double d=p.Distance(new Place(x,level,z));
            if(s.Wheelbase==0||d<=1)return false;
            int count=(int)Ceiling(d*5);
            double y=p.Y;
            for(int i=1;i<=count;i++){
                double h=Ground(p.X+(x-p.X)*i/count,p.Z+(z-p.Z)*i/count,y,cuts).Y;
                if(Abs(h-y)>s.Step+.015)return false;
                y=h;
            }
            return Abs(y-level)<.02;
        }
        public bool Stand(Place p,UnitSpec s,List<GridPoint> cuts=null){
            double r=s.Radius,x=p.X,z=p.Z,y=p.Y;
            if(x-r<World.MinXZ-.5||x+r>World.MaxXZ+.5||z-r<World.MinXZ-.5||z+r>World.MaxXZ+.5||y<=VoxelWorld.FloorY)return false;
            if(Abs(Ground(x,z,y,cuts).Y-y)>.04||World.Water.Depth(p.I,p.J,y)>s.Water+.015)return false;
            if(bins.TryGetValue((p.I>>3,p.J>>3),out var near))
                foreach(var b in near)if(y<b.Bottom+b.Height&&y+s.Height>b.Bottom+.05&&b.Contains(x,z,r+.015))return false;
            var plane=World.Plane(p.I,p.J,y,x-p.I,z-p.J);
            double rise=plane.High-plane.Low;
            if(Abs(rise)>s.Slope+.001||plane.Kind==ProjectKind.Bridge&&World.Water.DesignLevel(p.I,p.J)>=Min(plane.Low,plane.High)-.001)return false;
            // Sweep the whole disc against the interval above each contact, including tunnel ceilings.
            for(int j=(int)Ceiling(z-r-.5);j<=Floor(z+r+.5);j++)
                for(int i=(int)Ceiling(x-r-.5);i<=Floor(x+r+.5);i++){
                    if(!p.Overlaps(i,j,r+.0001))continue;
                    if(!World.Inside(i,j))return false;
                    double a=Clamp(x-i,-.4999,.4999),b=Clamp(z-j,-.4999,.4999);
                    double d=Max(s.Step,s.Slope*Sqrt((i+a-x)*(i+a-x)+(j+b-z)*(j+b-z)))+.03;
                    double level=Ground(i+a,j+b,y,cuts).Y;
                    if(level>y+d&&!Connected(p,i+a,j+b,level,s,cuts))return false;
                    if(!World.HasEdits(i,j))continue;
                    // A simulated lip is already absent in this planning view.
                    // Loose() requires a single exposed surface without a roof.
                    if(cuts!=null&&cuts.Contains(new GridPoint(i,(int)level,j)))continue;
                    double foot=Max(level,y);
                    if(World.Obstructed(i,j,a,b,foot+.08,foot+s.Height-.03))return false;
                }
            int count=1;bool axle=s.Wheelbase==0;
            foreach(var (a,b) in probes){
                double expected=y+rise*r*(plane.AlongX?a:b);
                double h=Ground(x+a*r,z+b*r,expected,cuts).Y;
                if(Abs(h-y)<=Max(s.Step,s.Slope*r)+.03){
                    count++; if(Abs(h-y)<.95)axle=true;
                }
            }
            return count>=5&&axle;
        }
        // Build only visited connections. An edge may cross a region boundary,
        // so check all 32 m sectors under its swept bounds before reusing it.
        readonly Dictionary<(UnitSpec,Place,Place),(long revision,bool open)> links=
            new Dictionary<(UnitSpec,Place,Place),(long,bool)>();
        public bool Changed(Place a,Place b,long since){
            if(since==World.Revision)return false;
            int x0=Max(World.MinXZ,Min(a.I,b.I)-3),x1=Min(World.MaxXZ,Max(a.I,b.I)+3);
            int z0=Max(World.MinXZ,Min(a.J,b.J)-3),z1=Min(World.MaxXZ,Max(a.J,b.J)+3);
            int start=World.ChunkAt(x0,z0),end=World.ChunkAt(x1,z1),n=World.Across;
            for(int j=start/n;j<=end/n;j++)for(int i=start%n;i<=end%n;i++)
                if(World.Version(j*n+i)>since)return true;
            return false;
        }
        public bool Link(Place a,Place b,UnitSpec s){
            var key=(s,a,b);
            if(links.TryGetValue(key,out var edge)&&!Changed(a,b,edge.revision))return edge.open;
            bool ok=Sweep(a,b,s);
            if(links.Count>=50000)links.Clear();
            links[key]=(World.Revision,ok);
            return ok;
        }
        public bool Sweep(Place a,Place b,UnitSpec s,List<GridPoint> cuts=null){
            int n=Max(1,(int)Ceiling(a.Distance(b)*4));double last=a.Y;
            for(int k=0;k<=n;k++){
                double t=(double)k/n;
                var p=Ground(a.X+(b.X-a.X)*t,a.Z+(b.Z-a.Z)*t,a.Y+(b.Y-a.Y)*t,cuts);
                if(Abs(p.Y-last)>s.Step+.02||!Stand(p,s,cuts))return false;
                last=p.Y;
            }
            return Abs(last-b.Y)<.04;
        }
        public Place? Nearest(Place p,UnitSpec s,int limit,Predicate<Place> allowed=null){
            for(int r=0;r<=limit;r++){
                Place? best=null;double score=double.PositiveInfinity;
                for(int x=p.I-r;x<=p.I+r;x++)for(int z=p.J-r;z<=p.J+r;z+=Abs(x-p.I)==r?1:2*r){
                    if(!World.Inside(x,z))continue;
                    foreach(double h in World.Surfaces(x,z)){
                        var q=new Place(x,h,z);
                        double d=p.Distance(q)+Abs(h-p.Y)*2;
                        if(d>=score||allowed!=null&&!allowed(q)||!Stand(q,s))continue;
                        score=d;best=q;
                    }
                }
                if(best.HasValue)return best;
            }
            return null;
        }
        bool Loose(int i,int j,int h){
            if(Protected(i,j)||!World.Inside(i,j)||World.Top(i,j)!=h||!World.SolidAt(i,h-1.01,j))return false;
            var b=World.Get(i,h-1,j);
            if(b.Kind!=ProjectKind.None||b.Shape!=Shape.Cube)return false;
            int count=0;foreach(double level in World.Surfaces(i,j))count++;
            return count==1&&(b.Material==Block.Grass||b.Material==Block.Dirt||b.Material==Block.Sand||b.Material==Block.Gravel||b.Material==Block.CoarseDirt);
        }
        public List<GridPoint> Crossing(Place a,Place b,UnitSpec s){
            if(!s.Crush)return null;
            var cuts=new List<GridPoint>();var prev=a;
            int n=(int)Ceiling(a.Distance(b)*4);
            for(int k=1;k<=n;k++){
                int x=Place.Cell(a.X+(b.X-a.X)*k/n),z=Place.Cell(a.Z+(b.Z-a.Z)*k/n);
                if(x==prev.I&&z==prev.J)continue;
                var q=Ground(x,z,prev.Y);double change=Abs(q.Y-prev.Y);
                if(change>2.001)return null;
                if(Abs(change-2)<.001){
                    var lip=q.Y>prev.Y?q:prev;
                    int h=(int)lip.Y;
                    if(lip.Y!=h||!Loose(lip.I,lip.J,h))return null;
                    for(int i=lip.I-3;i<=lip.I+3;i++)for(int j=lip.J-3;j<=lip.J+3;j++){
                        double dx=b.X-a.X,dz=b.Z-a.Z,t=Clamp(((i-a.X)*dx+(j-a.Z)*dz)/(dx*dx+dz*dz),0,1);
                        if(!new Place(a.X+t*dx,0,a.Z+t*dz).Overlaps(i,j,s.Radius+.002)||!Loose(i,j,h))continue;
                        bool rim=false;
                        for(int u=i-1;u<=i+1;u++)for(int v=j-1;v<=j+1;v++)if(World.Top(u,v)==h-2)rim=true;
                        var cut=new GridPoint(i,h-1,j);if(rim&&!cuts.Contains(cut))cuts.Add(cut);
                    }
                }
                prev=q;
            }
            return cuts.Count>0&&Sweep(a,b,s,cuts)?cuts:null;
        }
        public bool Recheck(Place a,Place b,UnitSpec s,List<GridPoint> cuts){
            if(cuts!=null)foreach(var c in cuts)
                if(World.Top(c.X,c.Z)!=c.Y&&!Loose(c.X,c.Z,c.Y+1))return false;
            return Sweep(a,b,s,cuts);
        }
        public void CommitContact(Place next,UnitSpec s,List<GridPoint> cuts){
            if(!s.Crush||cuts==null)return;
            foreach(var c in cuts)if(next.Overlaps(c.X,c.Z,s.Radius+.03)&&Loose(c.X,c.Z,c.Y+1))World.Dig(c.X,c.Y,c.Z);
        }
    }
}
