using System;
using System.Collections.Generic;
using static Fogvale.Noise;
using static System.Math;

namespace Fogvale
{
    public sealed partial class MapGenerator
    {
        sealed class Node
        {
            public double x,z,level,radius,depth,confinement,bend;
            public Node Blend(Node b,double t) => new Node {
                x=Mix(x,b.x,t),z=Mix(z,b.z,t),level=Mix(level,b.level,t),
                radius=Mix(radius,b.radius,t),depth=Mix(depth,b.depth,t),
                confinement=Mix(confinement,b.confinement,t)
            };
            public double Dist(Node b)=>Length(b.x-x,b.z-z);
        }
        sealed class Reach
        {
            public Node a,b;
            public double dx,dz,len2,len;
            public Reach(Node a,Node b){
                this.a=a; this.b=b; dx=b.x-a.x; dz=b.z-a.z; len2=dx*dx+dz*dz; len=Sqrt(len2);
            }
            public double Project(double x,double z,out double t)
            {
                x-=a.x; z-=a.z; t=Clip((x*dx+z*dz)/len2);
                return Length(x-dx*t,z-dz*t);
            }
        }
        List<Reach>[] bins;
        readonly List<Reach> reaches=new List<Reach>();
        void MakeCurves(int[] parent,float[] level,float[] radius,int[] flow,int mass)
        {
            bins=new List<Reach>[n]; reaches.Clear();
            var children=new int[n];
            for(int i=0;i<n;i++) if(radius[i]>0&&parent[i]>=0&&radius[parent[i]]>0) children[parent[i]]++;
            Node Point(int i)
            {
                int x=X(i),z=Z(i);
                double rock=Smooth(.3,1.1,Slope(raw,x,z,Step));
                return new Node{x=x,z=z,level=level[i],confinement=rock,
                    radius=radius[i]*(children[i]>1?1.08:1)*(1-.13*rock),
                    depth=(3+Sqrt((double)flow[i]/mass)*5)*(.93+.15*Field(x,z,seed,190,9102,2))};
            }
            for(int start=0;start<n;start++){
                if(radius[start]==0||children[start]==1||parent[start]<0) continue;
                int j=start;
                var line=new List<Node>{Point(j)};
                while(parent[j]>=0&&radius[parent[j]]>0){
                    j=parent[j]; line.Add(Point(j)); if(children[j]!=1) break;
                }
                if(line.Count>1) Subdivide(line);
            }
        }
        void Subdivide(List<Node> line)
        {
            var points=new List<Node>{line[0]};
            double spacing=Step*3, remaining=spacing;
            for(int k=1;k<line.Count;k++){
                Node a=line[k-1],b=line[k];
                double len=a.Dist(b);
                while(len>=remaining&&len>0){
                    a=a.Blend(b,remaining/len); points.Add(a); len=a.Dist(b); remaining=spacing;
                }
                remaining-=len;
            }
            points.Add(line[line.Count-1]);
            var before=points.ToArray();
            for(int k=1;k<points.Count-1;k++){
                Node p=before[k],a=before[k-1],b=before[k+1];
                double length=a.Dist(b); if(length==0) length=1;
                double fade=Smooth(0,2,k)*Smooth(0,2,points.Count-1-k);
                double offset=Field(p.x,p.z,seed,190,9103,2)*Min(Step*1.1,p.radius*1.5)*(1-p.confinement)*fade;
                Node q=p.Blend(p,0); q.x-=(b.z-a.z)/length*offset; q.z+=(b.x-a.x)/length*offset;
                points[k]=q;
            }
            for(int pass=0;pass<3;pass++){
                var smooth=new List<Node>{points[0]};
                for(int k=1;k<points.Count;k++){
                    smooth.Add(points[k-1].Blend(points[k],.25));
                    smooth.Add(points[k-1].Blend(points[k],.75));
                }
                smooth.Add(points[points.Count-1]); points=smooth;
            }
            for(int k=1;k<points.Count-1;k++){
                Node a=points[k-1],p=points[k],b=points[k+1];
                double ax=p.x-a.x,az=p.z-a.z,bx=b.x-p.x,bz=b.z-p.z;
                double len=p.Dist(a)+p.Dist(b);
                p.bend=Clip(Atan2(ax*bz-az*bx,ax*bx+az*bz)*150/(len==0?1:len),-1,1);
            }
            for(int k=1;k<points.Count;k++){
                Node a=points[k-1],b=points[k];
                if(a.Dist(b)<.01) continue;
                var reach=new Reach(a,b); reaches.Add(reach);
                foreach(int i in Bounds(a,b,Step*2)) (bins[i]??=new List<Reach>()).Add(reach);
            }
        }
        IEnumerable<int> Bounds(Node a,Node b,double r)
        {
            int x0=Bound(Grid(Min(a.x,b.x)-r)),z0=Bound(Grid(Min(a.z,b.z)-r));
            int x1=Bound((int)Ceiling((Max(a.x,b.x)+r-min)/Step));
            int z1=Bound((int)Ceiling((Max(a.z,b.z)+r-min)/Step));
            for(int z=z0;z<=z1;z++) for(int x=x0;x<=x1;x++) yield return z*width+x;
        }
        void Shallows()
        {
            double best=double.PositiveInfinity,cx=0,cz=0,h=0;
            foreach(var s in reaches){
                var m=s.a.Blend(s.b,.5);
                int i=RoundJS((m.z-min)/Step)*width+RoundJS((m.x-min)/Step);
                if(s.len<.05||Abs(s.a.level-s.b.level)/s.len>.008||Abs(m.level-RoundJS(m.level))>.08||
                   Abs(m.x)>size/2-100||Abs(m.z)>size/2-100||!double.IsNaN(lake[i])||belt[i]>.25) continue;
                double score=raw[i]-m.level+Length(m.x,m.z)*.002;
                if(score<best){best=score; cx=m.x; cz=m.z; h=RoundJS(m.level);}
            }
            if(double.IsInfinity(best)) return;
            var seen=new HashSet<Node>();
            void Adjust(Node p){
                if(!seen.Add(p))return;
                double delta=p.level-h;
                if(Abs(delta)<.4) p.level=h+delta*Smooth(.15,.4,Abs(delta));
                p.depth+=(.8-p.depth)*(1-Smooth(32,64,Length(p.x-cx,p.z-cz)));
            }
            foreach(var s in reaches){Adjust(s.a); Adjust(s.b);}
        }
        void Carve(float[] cutLimit)
        {
            double span=size*profile.valley,extent=span*2.5;
            var cut=new float[n];
            var bank=new float[n];
            Array.Fill(bank,float.NegativeInfinity);
            foreach(var s in reaches){
                Node a=s.a,b=s.b;
                double depth=Max(8,((Probe(a.x,a.z).At(raw)-a.level)+(Probe(b.x,b.z).At(raw)-b.level))*.65);
                foreach(int i in Bounds(a,b,extent+Max(a.radius,b.radius))){
                    double dist=s.Project(X(i),Z(i),out double t),d=Max(0,dist-Mix(a.radius,b.radius,t));
                    if(d>=extent) continue;
                    // A lower reach can cut a valley across the bank of a higher
                    // one. Keep the local shoulder and taper it into the valley.
                    double level=Mix(a.level,b.level,t);
                    bank[i]=Max(bank[i],(float)(level-Max(0,d-Step)*.5));
                    double cap=level+1.5+LuantiTerrain.Rise(d,span,depth);
                    cut[i]=(float)Max(cut[i],Max(0,raw[i]-cap)*(1-Smooth(span*1.5,extent,d)));
                }
            }
            for(int i=0;i<n;i++){
                float drop=cutLimit==null?cut[i]:Min(cut[i],cutLimit[i]);
                carved[i]=Max(raw[i]-drop,Min(raw[i],bank[i]));
            }
        }

        struct River
        {
            public double dist,level,radius,depth,inner;
        }
        River Closest(Sample p,int x,int z)
        {
            var r=new River{dist=double.PositiveInfinity,level=double.NaN};
            int a=nearest[p.i],b=nearest[p.i+1],c=nearest[p.i+width],d=nearest[p.i+width+1];
            void Check(int id){
                if(id<0||bins[id]==null) return;
                foreach(var s in bins[id]){
                    double dist=s.Project(x,z,out double t);
                    if(dist>=r.dist) continue;
                    r.dist=dist; r.level=Mix(s.a.level,s.b.level,t);
                    r.radius=Mix(s.a.radius,s.b.radius,t); r.depth=Mix(s.a.depth,s.b.depth,t);
                    r.inner=Mix(s.a.bend,s.b.bend,t)*Sign(s.dx*(z-s.a.z)-s.dz*(x-s.a.x));
                }
            }
            Check(a); if(b!=a) Check(b); if(c!=a&&c!=b) Check(c); if(d!=a&&d!=b&&d!=c) Check(d);
            return r;
        }
        double Lake(Sample p)
        {
            int i=p.i;
            if(!double.IsNaN(lake[i])) return lake[i];
            if(!double.IsNaN(lake[i+1])) return lake[i+1];
            return !double.IsNaN(lake[i+width])?lake[i+width]:lake[i+width+1];
        }
        double Terrain(Sample p,River r,double basin)
        {
            double h=p.At(carved),d=r.dist-r.radius,collar=Max(4,r.radius*(.6+r.inner*.25));
            if(d<=0) h=r.level-LuantiTerrain.Bed(r.dist,r.radius,r.depth);
            else if(d<collar) h=Mix(h,r.level+1.5*(d/collar),1-Smooth(0,1,d/collar));
            if(!double.IsNaN(basin)&&p.At(raw)<basin) h=Min(h,p.At(raw));
            return h;
        }
        double Relief(int x,int z)
        {
            var p=Probe(x,z);
            var r=p.At(distance)<maxRadius+Step*2+Max(4,maxRadius*.6)?Closest(p,x,z):new River{dist=double.PositiveInfinity};
            return Terrain(p,r,Lake(p));
        }
        static double Water(River r,double basin,double h) =>
            h<basin-.02?basin:r.dist<=r.radius&&h<r.level-.02?r.level:double.NaN;
    }
}
