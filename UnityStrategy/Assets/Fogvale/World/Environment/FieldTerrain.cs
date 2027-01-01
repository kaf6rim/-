using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Fogvale
{
    public sealed partial class Landscape
    {
        public readonly List<(Place mine,Place approach)> ExternalMines=new List<(Place,Place)>();

        void DistributeOre(CampPlan plan){
            // Markers do not encode ownership. The station and its entire
            // approach stay free of ruins, trenches, bridges and tree roots.
            int r=TrialRules.Buildings[Facility.Extractor].Half;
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
                // Preserve the original ordering and lazy fallback. Survey real
                // foundation work before committing any land to a candidate.
                IEnumerable<(Place at,int fill,double height)> Pads(){
                  foreach(var entry in choices){
                    var at=entry.at;
                    int x=at.I,z=at.J;
                    bool good=true;double lo=at.Y,hi=at.Y,total=0;
                    for(int b=z-r-2;b<=z+r+2&&good;b++)for(int a=x-r-2;a<=x+r+2;a++){
                        if(occupied[Index(a,b)]!=0||!Dry(a,b)||field.Map.Protected(a,b)){good=false;break;}
                        if(Abs(a-x)<=r&&Abs(b-z)<=r){
                            double y=w.Top(a,b);
                            total+=y;
                            lo=Min(lo,y);hi=Max(hi,y);
                            if(hi-lo>2){good=false;break;}
                        }
                    }
                    if(!good||hi*(2*r+1)*(2*r+1)-total>TrialRules.MaxFill)continue;
                    int fill=(int)(hi*(2*r+1)*(2*r+1)-total);
                    yield return (at,fill,hi);
                  }
                }
                var ordered=plan.OriginalMap?Pads():RankPads(Pads(),center,frontier);
                foreach(var entry in ordered){
                    var at=entry.at;
                    int x=at.I,z=at.J;
                    Place? path=null;double best=frontier?50:101;
                    foreach(var lane in lanes){
                        double d=lane.Distance(at);
                        if(d>=best||!field.Map.Sweep(lane,at,Roster.worker))continue;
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
                    var mine=new Place(x,entry.height,z);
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

        const int SurveyLimit=128,TargetFill=36;
        IEnumerable<(Place at,int fill,double height)> RankPads(
            IEnumerable<(Place at,int fill,double height)> source,Place center,bool frontier){
            // Time equivalent of a fill voxel: two standard workers and the
            // extra purchase, recovered at the level-one external mine rate.
            double seconds=TrialRules.FoundationSeconds/2+60.0*TrialRules.FoundationOre/TrialRules.FrontIncome[0];
            double target=frontier?20:65;
            var spec=Roster.worker;
            double Travel(Place at){
                double duration=0;
                var route=new Route(field.Map,spec,center,at);
                if(!route.Advance(1600)||route.Path.Count==0)return double.PositiveInfinity;
                var a=center;
                foreach(var leg in route.Path){
                    var b=leg.End;
                    double distance=a.Distance(b);
                    int samples=Max(1,(int)Ceiling(distance*2));
                    for(int i=0;i<samples;i++){
                        double f=(i+.5)/samples;
                        var p=field.Map.Ground(a.X+f*(b.X-a.X),a.Z+f*(b.Z-a.Z),a.Y+f*(b.Y-a.Y));
                        duration+=distance/(samples*spec.Speed*field.Map.Factor(p,spec));
                    }
                    a=b;
                }
                return duration;
            }
            using var pads=source.GetEnumerator();
            var pool=new List<(Place at,int fill,double height)>();
            while(pool.Count<SurveyLimit&&pads.MoveNext())pool.Add(pads.Current);
            // Never forbid the fallback when a bounded search times out. The
            // subsequent swept worker spur to the certified dry network is mandatory.
            var candidates=pool.OrderBy(p=>Abs(p.fill-TargetFill)*seconds+Abs(center.Distance(p.at)-target)/spec.Speed);
            var best=candidates.Take(6).Select(p=>(pad:p,walk:Travel(p.at)))
                .OrderBy(e=>Abs((e.pad.fill-TargetFill)*seconds+e.walk-target/spec.Speed));
            foreach(var e in best)yield return e.pad;
            foreach(var e in candidates.Skip(6))yield return e;
            while(pads.MoveNext())yield return pads.Current;
        }
    }
}
