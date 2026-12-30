using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class Landscape
    {
        public readonly List<(Place mine,Place approach)> ExternalMines=new List<(Place,Place)>();

        void DistributeOre(CampPlan plan){
            // Markers do not encode ownership. The station and its entire
            // approach stay free of ruins, trenches, bridges and tree roots.
            int r=TrialRules.Buildings[(int)Facility.Extractor].Half;
            var lanes=new List<Place>();
            foreach(var road in plan.Routes)foreach(var p in road)
                lanes.Add(new Place(p.x,w.Top(p.x,p.z),p.z));
            bool PlaceMine(Place center,bool frontier){
                int range=frontier?39:92;
                var choices=new List<(double score,Place at)>();
                for(int j=-range;j<=range;j+=2)for(int i=-range;i<=range;i+=2){
                    double d=Sqrt(i*i+j*j);
                    if(d>range||d<(frontier?11:48))continue;
                    int x=center.I+i,z=center.J+j;
                    if(!w.Inside(x-r-3,z-r-3)||!w.Inside(x+r+3,z+r+3)||occupied[Index(x,z)]!=0)continue;
                    var at=new Place(x,w.Top(x,z),z);
                    if(Array.Exists(plan.Sites,s=>s.At(w).Distance(at)<(frontier?66:Max(46,d-6))))continue;
                    if(plan.Mines.Exists(m=>m.Distance(at)<(frontier?42:33)))continue;
                    choices.Add((Abs(d-(frontier?20:65))+.38*Abs(at.Y-center.Y)+H(x,z,712)*6,at));
                }
                choices.Sort((p,q)=>p.score!=q.score?p.score.CompareTo(q.score):Index(p.at.I,p.at.J).CompareTo(Index(q.at.I,q.at.J)));
                foreach(var entry in choices){
                    var at=entry.at;
                    int x=at.I,z=at.J;
                    bool good=true;double lo=at.Y,hi=at.Y,total=0;
                    for(int b=z-r-2;b<=z+r+2&&good;b++)for(int a=x-r-2;a<=x+r+2;a++){
                        if(occupied[Index(a,b)]!=0||!Dry(a,b)||army.Map.Protected(a,b)){good=false;break;}
                        if(Abs(a-x)<=r&&Abs(b-z)<=r){
                            double y=w.Top(a,b);
                            total+=y;
                            lo=Min(lo,y);hi=Max(hi,y);
                            if(hi-lo>2){good=false;break;}
                        }
                    }
                    if(!good||hi*(2*r+1)*(2*r+1)-total>TrialRules.MaxFill)continue;
                    Place? path=null;double best=frontier?50:101;
                    foreach(var lane in lanes){
                        double d=lane.Distance(at);
                        if(d>=best||!army.Map.Sweep(lane,at,Roster.worker))continue;
                        best=d;path=lane;
                    }
                    if(!path.HasValue)continue;
                    var start=path.Value;
                    int steps=(int)Ceiling(best);
                    for(int k=0;k<=steps;k++){
                        double t=(double)k/steps;
                        Reserve(Place.Cell(start.X+t*(x-start.X)),Place.Cell(start.Z+t*(z-start.Z)),2,2);
                    }
                    Reserve(x,z,r+3,r+3);
                    var mine=new Place(x,hi,z);
                    plan.Mines.Add(mine);
                    ExternalMines.Add((mine,start));
                    return true;
                }
                return false;
            }
            foreach(var site in plan.Sites)
                if(!PlaceMine(site.At(w),false))throw new InvalidOperationException("无可达外围矿点，请重新选址。");
            foreach(var road in plan.Routes){
                int count=Max(1,road.Length/24);
                for(int i=1;i<=count;i++){
                    var p=road[road.Length*i/(count+1)];
                    PlaceMine(new Place(p.x,w.Top(p.x,p.z),p.z),true);
                }
            }
            plan.Mines.Sort((p,q)=>Index(p.I,p.J).CompareTo(Index(q.I,q.J)));
        }
    }
}
