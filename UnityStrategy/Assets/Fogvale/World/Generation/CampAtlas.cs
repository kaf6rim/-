using System;
using System.Collections.Generic;
using System.Linq;
using static Fogvale.Noise;
using static System.Math;

namespace Fogvale
{
    public sealed partial class MapGenerator
    {
        // Work on the incised 8 m atlas before soil, vegetation and voxel expansion.
        // A short dry path is required between the two sites AND beyond both gates.
        const double MaxDetour=1.38,MaxResidual=.72;
        const int GateSteps=5;
        sealed class Survey
        {
            public Survey alternative;
            public int a,b;
            public int[] path;
            public int[] sites;
            public int[][] routes;
            public double score;
        }
        IEnumerable<Survey> Pairs(){
            var open=new bool[n];
            var dry=new bool[n];
            var scores=new double[n];
            var candidates=new List<int>();
            double style=Hash(41,99,seed);
            int goal=OpposingBases?(size==512?242:414)+(int)(Hash(70,53,seed)*46):(size==512?80:124)+(int)(Hash(70,53,seed)*42);
            double spacing=OpposingBases?Max(96,(size==512?200:350)-Max(0,LayoutPass-2)*24):64;
            for(int i=0;i<n;i++){
                if(Max(Abs(X(i)),Abs(Z(i)))>size/2-12||
                    distance[i]<maxRadius+12||!double.IsNaN(Lake(Probe(X(i),Z(i)))))continue;
                dry[i]=true;
                open[i]=true;
                foreach(var (dx,dz) in Dirs){
                    int j=Neighbor(i,dx,dz);
                    if(Abs(carved[i]-carved[j])>(dx*dz==0?2.7:3.8)||!double.IsNaN(lake[j])){
                        open[i]=false;break;
                    }
                }
            }
            for(int i=0;i<n;i++){
                if(!open[i]||Max(Abs(X(i)),Abs(Z(i)))>size/2-40)continue;
                double lo=carved[i],hi=lo;bool ok=true;
                for(int z=-2;z<=2&&ok;z++)for(int x=-2;x<=2;x++){
                    int j=Neighbor(i,x,z);
                    if(!dry[j]||Max(Abs(x),Abs(z))<2&&!open[j]){ok=false;break;}
                    lo=Min(lo,carved[j]);hi=Max(hi,carved[j]);
                }
                if(!ok||hi-lo>9)continue;
                // Prefer different landforms on different seeds. No preference for
                // sea level or zero slope. Measure the flanks, not just the centre.
                double up=0,down=0,water=size;
                foreach(var (dx,dz) in Dirs){
                    int j=Index(i%width+dx*8,i/width+dz*8);
                    up=Max(up,carved[j]-carved[i]);down=Max(down,carved[i]-carved[j]);
                    water=Min(water,distance[j]);
                }
                double flank=Smooth(8,48,up+down),perch=Smooth(5,38,down);
                double shore=1-Smooth(14,72,water);
                double preference=style<.32?perch+Clip((carved[i]-32)/range)*.6:
                    style<.62?shore+.5*Smooth(6,44,up):style<.84?flank+.45*Smooth(1,6,hi-lo):.6*(1-flank);
                double edge=Smooth(.24,.44,Max(Abs(X(i)),Abs(Z(i)))/size);
                scores[i]=preference+.38*flank+.22*shore-.78*edge+.32*Hash(X(i),Z(i),seed+701);
                candidates.Add(i);
            }
            // Each search uses the true accumulated trail length. Adjacent corners
            // cannot connect across a channel or a narrow ridge.
            var ranked=candidates.OrderByDescending(i=>scores[i]).ToArray();
            if(OpposingBases)return Networks(ranked,open,scores);
            var chosen=new List<int>();
            foreach(int a in ranked){
                if(chosen.Count>=48)break;
                if(chosen.Exists(i=>Dist(i,a)<32))continue;
                chosen.Add(a);
            }
            double Dist(int i,int j)=>Length(X(i)-X(j),Z(i)-Z(j));
            bool Link(int i,int dx,int dz){
                int j=Neighbor(i,dx,dz);
                return j>=0&&open[j]&&(dx*dz==0||open[i+dx]&&open[i+dz*width]);
            }
            int[] Gate(int a,int next,int other){
                int[] best=null;double rating=double.NegativeInfinity;
                foreach(var (dx,dz) in Dirs){
                    int j=a;double loss=0;
                    for(int k=0;k<GateSteps;k++){
                        if(!Link(j,dx,dz)){j=-1;break;}
                        int t=Neighbor(j,dx,dz);loss+=Abs(carved[t]-carved[j]);j=t;
                    }
                    if(j<0||Dist(j,other)<Dist(a,other)||Dist(j,next)<Dist(a,j))continue;
                    double value=(Dist(j,other)-Dist(a,other))/Dist(a,j)-loss*.035;
                    if(value<=rating)continue;
                    rating=value;best=new int[GateSteps];
                    for(int k=1;k<=GateSteps;k++)best[k-1]=a+(dx+dz*width)*k;
                }
                return best;
            }
            var proposals=new List<Survey>();
            foreach(int a in chosen){
                var heap=new Heap();var cost=new double[n];var prev=new int[n];var travel=new double[n];
                Array.Fill(cost,double.PositiveInfinity);cost[a]=0;heap.Add(a,0);
                while(heap.Count>0){
                    var (i,c)=heap.Pop();if(c!=cost[i])continue;
                    foreach(var (dx,dz) in Dirs){
                        if(!Link(i,dx,dz))continue;
                        int j=Neighbor(i,dx,dz);double d=dx*dz==0?Step:Step*Sqrt(2);
                        double value=c+d+Abs(carved[i]-carved[j])*1.7;
                        if(value>=cost[j]||travel[i]+d>goal*1.65)continue;
                        cost[j]=value;prev[j]=i;travel[j]=travel[i]+d;heap.Add(j,value);
                    }
                }
                var local=new List<Survey>();
                foreach(int b in ranked){
                    if(travel[b]<64)continue;
                    double d=Dist(a,b);
                    if(d<spacing||travel[b]>MaxDetour*d||Abs(carved[a]-carved[b])>d*.21)continue;
                    double score=scores[a]+.68*scores[b]-Abs(d-goal)/goal-.8*(travel[b]/d-1);
                    if(local.Count==4&&score<=local[3].score)continue;
                    var path=new List<int>{b};
                    for(int i=b;i!=a;)path.Add(i=prev[i]);
                    path.Reverse();
                    var left=Gate(a,path[1],b);var right=Gate(b,prev[b],a);
                    if(left==null||right==null)continue;
                    Array.Reverse(left);path.InsertRange(0,left);path.AddRange(right);
                    local.Add(new Survey{a=a,b=b,score=score,path=path.ToArray()});
                    local.Sort((p,q)=>p.score!=q.score?q.score.CompareTo(p.score):p.b.CompareTo(q.b));
                    if(local.Count>4)local.RemoveAt(4);
                }
                proposals.AddRange(local);
            }
            return proposals.OrderByDescending(p=>p.score);
        }

        // One terrain survey per candidate hub. Every site has a dry fallback
        // route, so destroying a shortcut never disconnects the entire battle.
        IEnumerable<Survey> Networks(int[] ranked,bool[] open,double[] scores){
            var heads=new List<int>();
            var proposals=new List<Survey>();
            double D(int i,int j)=>Length(X(i)-X(j),Z(i)-Z(j));
            double goal=size*(Factions==2?.64:Factions==3?.44:Factions==4?.34:.265);
            double limit=Max(112,goal*(LayoutPass<4?.8:LayoutPass<8?.68:.52));
            foreach(int a in ranked){
                if(heads.Count==52)break;
                if(heads.Exists(h=>D(a,h)<32))continue;
                heads.Add(a);
                var queue=new Heap();var cost=new double[n];var prev=new int[n];
                Array.Fill(cost,double.PositiveInfinity);cost[a]=0;queue.Add(a,0);
                while(queue.Count>0){
                    var(i,c)=queue.Pop();if(cost[i]!=c)continue;
                    foreach(var(dx,dz) in Dirs){
                        int j=Neighbor(i,dx,dz);
                        if(j<0||!open[j]||dx*dz!=0&&(!open[i+dx]||!open[i+dz*width]))continue;
                        var value=c+Step*(dx*dz==0?1:Sqrt(2))+1.7*Abs(carved[i]-carved[j]);
                        if(value>=cost[j])continue;
                        cost[j]=value;prev[j]=i;queue.Add(j,value);
                    }
                }
                var sites=new List<int>{a};
                var routes=new List<int[]>();
                double worst=size,quality=scores[a];
                while(sites.Count<Factions){
                    int best=-1;double bestScore=double.NegativeInfinity,gap=0;
                    foreach(int i in ranked){
                        if(double.IsInfinity(cost[i])||cost[i]>D(a,i)*2.1)continue;
                        double d=size*2;
                        foreach(int existing in sites)d=Min(d,D(existing,i));
                        if(d<limit)continue;
                        double score=Min(d,goal*1.15)/goal+.08*scores[i]-.07*cost[i]/D(a,i);
                        if(score>bestScore){best=i;bestScore=score;gap=d;}
                    }
                    if(best<0)break;
                    worst=Min(worst,gap);sites.Add(best);quality+=scores[best];
                    var trail=new List<int>{best};
                    for(int i=best;i!=a;)trail.Add(i=prev[i]);
                    trail.Reverse();routes.Add(trail.ToArray());
                }
                if(sites.Count!=Factions)continue;
                proposals.Add(new Survey{a=a,b=sites[1],path=routes[0],sites=sites.ToArray(),routes=routes.ToArray(),
                    score=Min(1.16,worst/goal)+.16*quality/Factions});
            }
            var ordered=proposals.OrderByDescending(p=>p.score);
            if(OriginalMap)return ordered;
            return PreferSites(ordered.ToList(),open,goal);
        }

        // Dampen short-wavelength curvature, retaining the hillside's first
        // derivative. Never adjust a stream, lake, or the foot of a steep wall.
        CampPlan Shape(Survey s,float[] original){
            var weight=new float[n];
            var footprint=s.routes==null?s.path:s.routes.SelectMany(r=>r).Distinct().ToArray();
            foreach(int i in footprint){
                bool camp=s.sites==null?i==s.a||i==s.b:Array.IndexOf(s.sites,i)>=0;
                int r=camp?5:2;
                for(int z=-r;z<=r;z++)for(int x=-r;x<=r;x++){
                    int j=Neighbor(i,x,z);if(j<0)continue;
                    weight[j]=Max(weight[j],(float)(1-Smooth(camp?1.6:0,r,Length(x,z))));
                }
            }
            for(int i=0;i<n;i++){
                if(weight[i]<=0||distance[i]<maxRadius+20||!double.IsNaN(Lake(Probe(X(i),Z(i)))))continue;
                double mean=0,steep=0;
                foreach(var (dx,dz) in Dirs){
                    double h=original[Neighbor(i,dx,dz)];
                    mean+=h/8;steep=Max(steep,Abs(h-original[i]));
                }
                double delta=Clip((mean-original[i])*.86,-MaxResidual,MaxResidual);
                carved[i]=(float)(original[i]+delta*weight[i]*(1-Smooth(3,6,steep)));
            }
            CampPlan.Site Orient(int i,bool main){
                CampPlan.Site best=null;int least=int.MaxValue;
                foreach(int east in new[]{1,-1})foreach(int south in new[]{1,-1}){
                    int cx=X(i)+east*9,cz=Z(i)-south*9;
                    // A foot patrol may take a direct line rather than the vehicle
                    // track. Keep the initial approach clear of both buildings.
                    int other=i==s.a?s.b:s.a;
                    double vx=X(other)-X(i),vz=Z(other)-Z(i);
                    double t=Clip(((cx-X(i))*vx+(cz-Z(i))*vz)/(vx*vx+vz*vz));
                    if(!OpposingBases&&Length(cx-X(i)-t*vx,cz-Z(i)-t*vz)<8.5)continue;
                    bool clear=true;
                    foreach(int j in footprint){
                        if(Length(cx-X(j),cz-Z(j))<10){clear=false;break;}
                    }
                    if(!clear)continue;
                    int y=RoundJS(Probe(cx,cz).At(carved)),changes=0;
                    for(int z=cz-5;z<=cz+5&&clear;z++)for(int x=cx-5;x<=cx+5;x++){
                        var p=Probe(x,z);
                        if(Abs(RoundJS(p.At(carved))-y)>1||Abs(RoundJS(p.At(original))-y)>1){clear=false;break;}
                        changes+=Abs(RoundJS(p.At(original))-y);
                    }
                    if(!clear||changes>=least)continue;
                    // Fit the fixed mount to a natural tread, without grading it.
                    int gunX=0,gunZ=0;
                    for(int dz=8;dz<=11&&gunZ==0;dz++)for(int dx=main?11:-3;dx<=(main?14:3);dx++){
                        int gx=X(i)+dx*east,gz=Z(i)+dz*south;
                        int baseY=RoundJS(Probe(gx,gz).At(carved));
                        bool flat=true;
                        for(int z=gz-1;z<=gz+1;z++)for(int x=gx-1;x<=gx+1;x++)
                            if(RoundJS(Probe(x,z).At(carved))!=baseY)flat=false;
                        if(flat){gunX=dx;gunZ=dz;break;}
                    }
                    if(gunZ==0&&!OpposingBases)continue;
                    // Keep a second 7 x 7 construction area beside the vehicle park.
                    double minH=double.MaxValue,maxH=double.MinValue;
                    for(int z=cz-3;z<=cz+3;z++)for(int x=X(i)-east*10-3;x<=X(i)-east*10+3;x++){
                        int h=RoundJS(Probe(x,z).At(carved));minH=Min(h,minH);maxH=Max(h,maxH);
                    }
                    if(maxH-minH>2)continue;
                    least=changes;best=new CampPlan.Site(X(i),Z(i),main,east,south,y,gunX,gunZ);
                }
                return best;
            }
            if(s.sites!=null){
                var sites=new CampPlan.Site[s.sites.Length];
                for(int k=0;k<sites.Length;k++){
                    sites[k]=Orient(s.sites[k],true);if(sites[k]==null)return null;
                }
                var routes=Array.ConvertAll(s.routes,r=>Array.ConvertAll(r,i=>(X(i),Z(i))));
                return new CampPlan(sites[0],sites[1],routes[0],0,routes[0].Length-1,sites,routes,OriginalMap);
            }
            var a=Orient(s.a,true);if(a==null)return null;
            var b=Orient(s.b,false);if(b==null)return null;
            return new CampPlan(a,b,Array.ConvertAll(s.path,i=>(X(i),Z(i))),GateSteps,s.path.Length-GateSteps-1);
        }
    }
}
