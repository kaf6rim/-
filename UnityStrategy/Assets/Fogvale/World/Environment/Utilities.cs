using System;
using System.Collections.Generic;
using static System.Math;
using static Fogvale.UtilityKind;

namespace Fogvale
{
    public enum UtilityKind { Pylon, Substation, Feeder, Cable, Lamp, Intake, Weir }

    // At and End are ground contacts, including both ends of a span.
    // For a support End gives the direction of the line, for a lamp its street.
    public readonly struct UtilitySite
    {
        public readonly UtilityKind Kind;
        public readonly Place At,End;
        public readonly int District;
        internal UtilitySite(UtilityKind kind,Place at,Place end,int district){
            Kind=kind;At=at;End=end;District=district;
        }
    }
    public sealed partial class Landscape
    {
        readonly List<UtilitySite> services=new();
        public IReadOnlyList<UtilitySite> Services=>services;

        // Reserve scenery space only. This survey never writes terrain, path
        // costs, buildings, water levels or gameplay barriers.
        void Utilities(CampPlan plan){
            for(int district=0;district<Villages.Count;district++){
                Place hub=Villages[district],load=hub;
                int lots=0,priority=0;
                foreach(var item in Objects){
                    var p=new Place(item.X,item.Y,item.Z);
                    if(item.Small||item.Model.StartsWith("ruin.")||p.Distance(hub)>52)continue;
                    int score=item.Model switch{
                        "valley_pump"=>4,"valley_mill"=>3,"forge" or "valley_tower"=>2,"valley_barn"=>1,_=>0
                    };
                    if(score>priority){load=p;priority=score;}
                    if(score==4)PumpIntake(item,district);
                    lots++;
                }
                if(lots==0)continue;
                var shoulders=new List<(Place at,Place road)>();
                // Probe out from the paved centre to the first clear verge.
                for(int z=hub.J-45;z<=hub.J+45;z+=2)
                for(int x=hub.I-45;x<=hub.I+45;x+=2){
                    if(!w.Inside(x,z)||Roads[Index(x,z)]<102)continue;
                    var road=new Place(x,w.Top(x,z),z);
                    if(road.Distance(hub)>46)continue;
                    for(int d=0;d<4;d++){
                        int dx=d<2?2*d-1:0,dz=d<2?0:2*d-5;
                        for(int t=2;t<=7;t++){
                            int i=x+dx*t,j=z+dz*t;
                            if(!Dry(i,j)||Abs(w.Top(i,j)-road.Y)>1)break;
                            if(Roads[Index(i,j)]>26||occupied[Index(i,j)]!=0)continue;
                            if(field.Map.Protected(i,j)||w.HasEdits(i,j))break;
                            shoulders.Add((new Place(i,w.Top(i,j),j),road));
                            break;
                        }
                    }
                }
                if(lots>=3)GridLine(plan,district,load,shoulders);
                int lights=Min(14,lots+3);
                shoulders.Sort((a,b)=>a.at.Distance(hub).CompareTo(b.at.Distance(hub)));
                foreach(var (at,road) in shoulders){
                    if(occupied[Index(at.I,at.J)]!=0||at.Distance(road)>5||
                       services.Exists(s=>s.Kind==Lamp&&s.At.Distance(at)<11))continue;
                    services.Add(new UtilitySite(Lamp,at,road,district));
                    Reserve(at.I,at.J,1,1);
                    if(--lights==0)break;
                }
            }
            if(Villages.Count!=0)SurveyWeir(plan);
        }

        bool ServicePad(int x,int z,int r,out Place at){
            at=default;
            double hi=double.MinValue,lo=double.MaxValue;
            for(int j=z-r;j<=z+r;j++)for(int i=x-r;i<=x+r;i++){
                if(!Dry(i,j)||occupied[Index(i,j)]!=0||Roads[Index(i,j)]>26||
                   w.HasEdits(i,j)||field.Map.Protected(i,j))return false;
                double h=w.Top(i,j);
                hi=Max(hi,h);lo=Min(lo,h);
                if(hi-lo>1)return false;
            }
            at=new Place(x,hi,z);
            return true;
        }

        // Find a short service track to an actual street. Paint only the
        // surveyed dry corridor after all the other supports have passed.
        bool StationAccess(Place sub,List<(Place at,Place road)> shoulders){
            Place road=default;
            double best=24;
            var start=new Place(sub.I,w.Top(sub.I,sub.J),sub.J);
            foreach(var option in shoulders){
                var to=option.road;
                if(Abs(to.X-sub.X)>=best||Abs(to.Z-sub.Z)>=best)continue;
                double d=sub.Distance(to);
                if(d>=best||Abs(to.Y-sub.Y)>3)continue;
                int n=(int)Ceiling(d*1.5);
                double h=sub.Y;
                bool clear=true;
                for(int j=1;j<=n;j++){
                    int x=Place.Cell(sub.X+(to.X-sub.X)*j/n),z=Place.Cell(sub.Z+(to.Z-sub.Z)*j/n);
                    int index=Index(x,z);
                    if(!Dry(x,z)||w.HasEdits(x,z)||field.Map.Protected(x,z)||
                       Abs(w.Top(x,z)-h)>1||occupied[index]!=0&&Roads[index]<32){clear=false;break;}
                    h=w.Top(x,z);
                }
                if(!clear||!field.Map.Sweep(start,to,Roster.worker))continue;
                road=to;best=d;
            }
            if(best>=24)return false;
            int steps=(int)Ceiling(best*1.5);
            for(int j=1;j<=steps;j++){
                int x=Place.Cell(sub.X+(road.X-sub.X)*j/steps),z=Place.Cell(sub.Z+(road.Z-sub.Z)*j/steps);
                if(Abs(x-sub.I)<=3&&Abs(z-sub.J)<=3)continue;
                int index=Index(x,z);
                Roads[index]=Max(Roads[index],(byte)177);
                Reserve(x,z,1,1);
            }
            return true;
        }

        // A substation at the edge of town feeds a transformer at the
        // industrial street. Reject the whole line unless every mast fits.
        void GridLine(CampPlan plan,int district,Place load,List<(Place at,Place road)> shoulders){
            shoulders.Sort((a,b)=>a.at.Distance(load).CompareTo(b.at.Distance(load)));
            var hub=Villages[district];
            int tries=0;
            var tested=new HashSet<Place>();
            foreach(var (end,_) in shoulders){
                if(!tested.Add(end))continue;
                if(!ServicePad(end.I,end.J,1,out var feeder))continue;
                if(++tries>20)break;
                double start=Atan2(end.Z-hub.Z,end.X-hub.X);
                for(int k=0;k<32;k++){
                    double a=start+(k%2==0?1:-1)*(k/2)*PI/16;
                    double dx=Cos(a),dz=Sin(a);
                    for(int gap=20;gap>=11;gap-=3){
                        bool Pad(int i,int r,out Place at)=>ServicePad(Place.Cell(feeder.X+i*gap*dx),Place.Cell(feeder.Z+i*gap*dz),r,out at);
                        if(!Pad(3,3,out var sub)||!Pad(1,2,out var p1)||!Pad(2,2,out var p2))continue;
                        if(sub.Distance(hub)>73||Array.Exists(plan.Sites,s=>s.At(w).Distance(sub)<58))continue;
                        var route=new[]{feeder,p1,p2,sub};
                        bool clear=true;
                        for(int i=0;i<3&&clear;i++){
                            var u=route[i];var v=route[i+1];
                            if(Abs(u.Y-v.Y)>7){clear=false;break;}
                            for(int m=0;m<=gap&&clear;m++){
                                double t=(double)m/gap;
                                for(int side=-2;side<=2;side++){
                                    int x=Place.Cell(u.X+(v.X-u.X)*t+side*dz),z=Place.Cell(u.Z+(v.Z-u.Z)*t-side*dx);
                                    if(!w.Inside(x,z)||Max(w.Top(x,z),w.WaterTop(x,z))>u.Y+(v.Y-u.Y)*t+2||
                                       field.Map.Protected(x,z)||w.HasEdits(x,z)){clear=false;break;}
                                }
                            }
                        }
                        if(!clear||!StationAccess(sub,shoulders))continue;
                        services.Add(new UtilitySite(Feeder,feeder,p1,district));
                        services.Add(new UtilitySite(Pylon,p1,p2,district));
                        services.Add(new UtilitySite(Pylon,p2,sub,district));
                        services.Add(new UtilitySite(Substation,sub,p2,district));
                        for(int i=0;i<3;i++)services.Add(new UtilitySite(Cable,route[i],route[i+1],district));
                        for(int i=0;i<=gap*3;i++)Reserve(Place.Cell(feeder.X+i*dx),Place.Cell(feeder.Z+i*dz),3,3);
                        return;
                    }
                }
            }
        }

        void PumpIntake(Landmark pump,int district){
            int dx=pump.Turns==1?1:pump.Turns==3?-1:0,dz=pump.Turns==0?1:pump.Turns==2?-1:0;
            for(int i=4;i<=14;i++){
                int x=pump.X+dx*i,z=pump.Z+dz*i;
                if(!w.Inside(x,z)||w.HasEdits(x,z)||field.Map.Protected(x,z))return;
                if(Dry(x,z))continue;
                var at=new Place(pump.X+dx*3,pump.Y,pump.Z+dz*3);
                services.Add(new UtilitySite(Intake,at,new Place(x,w.WaterTop(x,z),z),district));
                for(int j=4;j<=i;j++)Reserve(pump.X+dx*j,pump.Z+dz*j,1,1);
                return;
            }
        }

        // A disused, open spillway at the throat of an existing pool.
        // The water must continue both ways and broaden on one side.
        void SurveyWeir(CampPlan plan){
            double best=0;
            UtilitySite choice=default;
            for(int district=0;district<Villages.Count;district++){
                var hub=Villages[district];
                for(int x=hub.I-75;x<=hub.I+75;x+=2)
                for(int z=hub.J-75;z<=hub.J+75;z+=2){
                    if(!w.Inside(x-18,z-18)||!w.Inside(x+18,z+18)||Dry(x,z))continue;
                    double level=w.WaterTop(x,z);
                    for(int dx=0;dx<=1;dx++){
                        int dz=1-dx;
                        bool Wet(int i,int j)=>Abs(w.WaterTop(x+dx*i+dz*j,z+dz*i+dx*j)-level)<=1;
                        int l=0,r=0;
                        while(l>-11&&Wet(l,0))l--;
                        while(r<11&&Wet(r,0))r++;
                        int len=r-l;
                        if(len<5||len>11||!Wet(0,-5)||!Wet(0,5))continue;
                        int a=x+dx*l,b=z+dz*l,c=x+dx*r,d=z+dz*r;
                        if(!Dry(a,b)||!Dry(c,d)||Min(w.Top(a,b),w.Top(c,d))<level||
                           Max(w.Top(a,b),w.Top(c,d))>level+3)continue;
                        var near=new Place(a,w.Top(a,b),b);var far=new Place(c,w.Top(c,d),d);
                        int shoulders=0;
                        foreach(int sign in new[]{-1,1}){
                            int width=0;
                            for(int i=-len;i<=len;i++)if(Wet(i,6*sign)&&Wet(i,8*sign))width++;
                            shoulders=Max(shoulders,width);
                        }
                        if(shoulders<len+1)continue;
                        double score=shoulders-len+13-near.Distance(hub)*.11;
                        if(score<=best||Spans.Exists(s=>s.start.Distance(near)<26||s.end.Distance(near)<26)||
                           Array.Exists(plan.Sites,s=>s.At(w).Distance(near)<47))continue;
                        bool clear=true;
                        for(int i=-1;i<=len+1&&clear;i++)for(int j=-1;j<=1;j++){
                            int u=a+dx*i+dz*j,v=b+dz*i+dx*j;
                            if(occupied[Index(u,v)]!=0||Roads[Index(u,v)]>0||w.HasEdits(u,v)||field.Map.Protected(u,v)){
                                clear=false;break;
                            }
                        }
                        if(!clear)continue;
                        best=score;
                        choice=new UtilitySite(Weir,near,far,district);
                    }
                }
            }
            if(best<=0)return;
            services.Add(choice);
            Reserve((choice.At.I+choice.End.I)/2,(choice.At.J+choice.End.J)/2,
                2+Abs(choice.At.I-choice.End.I)/2,2+Abs(choice.At.J-choice.End.J)/2);
        }
    }
}
