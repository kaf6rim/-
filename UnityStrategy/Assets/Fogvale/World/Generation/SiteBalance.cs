using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Fogvale
{
    public sealed partial class MapGenerator
    {
        // Both the network choice and the later mineral survey use this per-map switch.
        public bool OriginalMap {get;set;}

        readonly struct Surroundings
        {
            internal readonly int Space,Exits,Banks;
            internal readonly double Relative;
            internal Surroundings(int space,int exits,int banks,double relative){
                Space=space;Exits=exits;Banks=banks;Relative=relative;
            }
        }
        Surroundings Inspect(int point,bool[] open){
            int space=0,exits=0,banks=0;
            double sum=0,weight=0;
            for(int dz=-14;dz<=14;dz++)for(int dx=-14;dx<=14;dx++){
                int j=Neighbor(point,dx,dz);
                int r2=dx*dx+dz*dz;
                if(j<0||r2==0||r2>196)continue;
                if(r2<=25){if(open[j])space++;continue;}
                double w=1/(1+Sqrt(r2)/14);
                sum+=(carved[point]-carved[j])*w;
                weight+=w;
            }
            foreach(var (dx,dz) in Dirs){
                bool usable=true;
                for(int k=1;k<=5;k++){
                    int j=Neighbor(point,k*dx,k*dz);
                    if(j<0||!open[j]){usable=false;break;}
                }
                if(usable)exits++;
                int far=Neighbor(point,dx*9,dz*9);
                if(far>=0&&(distance[far]<=maxRadius||!double.IsNaN(lake[far])||
                    Abs(carved[far]-carved[point])>Step*9*Roster.worker.Slope))banks++;
            }
            return new Surroundings(space,exits,banks,sum/Max(1,weight));
        }
        // Compare whole layouts. Never trade away separation, usable approaches or
        // the weakest building envelope to buy a lower spread. Keep all fallbacks.
        IEnumerable<Survey> PreferSites(List<Survey> plans,bool[] open,double goal){
            if(plans.Count<2)return plans;
            var cache=new Dictionary<int,Surroundings>();
            Surroundings At(int i){
                if(!cache.TryGetValue(i,out var value))cache[i]=value=Inspect(i,open);
                return value;
            }
            (double gap,int ways,int space,int spread,int stacked) Compare(Survey p){
                double gap=goal;int ways=8,space=int.MaxValue,high=0,stacked=0;
                foreach(int i in p.sites){
                    var a=At(i);ways=Min(ways,a.Exits);space=Min(space,a.Space);high=Max(high,a.Space);
                    foreach(int j in p.sites)if(i!=j){
                        gap=Min(gap,Noise.Length(X(i)-X(j),Z(i)-Z(j)));
                        var b=At(j);
                        if(a.Relative>b.Relative&&a.Banks>b.Banks&&a.Exits>=b.Exits&&a.Space>=b.Space)stacked++;
                    }
                }
                return (gap,ways,space,high-space,stacked);
            }
            int pick=0;
            var best=Compare(plans[0]);
            if(best.ways>=Dirs.Length/2&&best.stacked==0)return plans;
            for(int k=1;k<plans.Count;k++){
                var test=Compare(plans[k]);
                if(test.gap<best.gap||test.ways<best.ways||test.space<best.space||
                   test.spread>best.spread||test.stacked>best.stacked)continue;
                if(test.ways>best.ways||test.stacked<best.stacked){
                    pick=k;best=test;
                }
            }
            if(pick!=0)plans[0].alternative=plans[pick];
            return plans;
        }

        // An open atlas cell can still hide a step or a badly placed HQ.
        // Check the weakest seat again against the expanded, real surfaces.
        static bool ImprovesAccess(VoxelWorld current,VoxelWorld candidate){
            (int ways,int lots,int spread) Measure(VoxelWorld w){
                var map=new Passage(w);
                foreach(var s in w.Camps.Sites)map.Register(s.House);
                int minWays=16,minLots=int.MaxValue,maxLots=0;
                bool Lot(int x,int z){
                    int lo=int.MaxValue,hi=int.MinValue,sum=0;
                    int r=TrialRules.Buildings[Facility.Extractor].Half;
                    for(int u=x-r;u<=x+r;u++)for(int v=z-r;v<=z+r;v++){
                        if(!w.Inside(u,v)||w.WaterTop(u,v)!=Column.Dry||map.Protected(u,v))return false;
                        int y=(int)w.Top(u,v);
                        lo=Min(lo,y);hi=Max(hi,y);sum+=y;
                        if(hi-lo>TrialRules.MaxRelief)return false;
                    }
                    return hi*(2*r+1)*(2*r+1)-sum<=TrialRules.MaxFill;
                }
                foreach(var s in w.Camps.Sites){
                    int ways=0,lots=0;
                    for(int k=0;k<16;k++){
                        var p=s.At(w,(int)Round(24*Cos(k*PI/8)),(int)Round(24*Sin(k*PI/8)));
                        if(map.Sweep(s.At(w),p,Roster.tank))ways++;
                    }
                    for(int z=-40;z<=40;z+=4)for(int x=-40;x<=40;x+=4)
                        if(x*x+z*z<=1600&&Lot(s.X+x,s.Z+z))lots++;
                    minWays=Min(minWays,ways);minLots=Min(minLots,lots);maxLots=Max(maxLots,lots);
                }
                return (minWays,minLots,maxLots-minLots);
            }
            var a=Measure(current);var b=Measure(candidate);
            return b.ways>=a.ways&&b.lots>=a.lots&&b.spread<=a.spread&&
                (b.ways>a.ways||b.lots>a.lots||b.spread<a.spread);
        }
    }
}
