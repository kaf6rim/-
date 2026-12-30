using System;
using System.Collections.Generic;
using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    public enum Facility { Command, Quarters, Arsenal, Extractor, Depot, Flak, Battery, Shield, MachineGun, Watch }

    // One immutable envelope for every appearance. Access is surveyed on the live terrain.
    public readonly struct Compound
    {
        public readonly Facility Type;
        public readonly Barrier Lot;
        public readonly int Turns;
        public readonly Place Gate,Link;
        public Compound(Facility type,Barrier lot,int turns,Place gate,Place link){
            Type=type;Lot=lot;Turns=turns;Gate=gate;Link=link;
        }
    }
    public sealed partial class Landscape
    {
        public readonly List<Compound> Facilities=new List<Compound>();
        void Garrison(CampPlan plan){
            if(army.Battle==null){PlaceSide(plan.Main,plan.Front,0);return;}
            plan.Mines.Clear();
            for(int team=0;team<plan.Sites.Length;team++){
                var home=plan.Sites[team];
                var other=team==0?plan.Front:plan.Main;
                foreach(var site in plan.Sites)if(site!=home&&home.At(w).Distance(site.At(w))<home.At(w).Distance(other.At(w)))other=site;
                PlaceSide(home,other,team);
            }
        }
        void PlaceSide(CampPlan.Site main,CampPlan.Site front,int team){
            int first=Facilities.Count;
            Place Ground(int x,int z)=>new Place(x,w.Top(x,z),z);
            void Path(Place a,Place b){
                int n=Max(1,(int)Ceiling(a.Distance(b)*2));
                for(int k=0;k<=n;k++){
                    double t=(double)k/n;
                    int x=RoundJS(Mix(a.X,b.X,t)),z=RoundJS(Mix(a.Z,b.Z,t));
                    Reserve(x,z,2,2);
                    for(int j=z-1;j<=z+1;j++)for(int i=x-1;i<=x+1;i++){
                        if(!Dry(i,j)||army.Map.Protected(i,j)||Abs(w.Top(x,z)-w.Top(i,j))>1)continue;
                        int index=Index(i,j);
                        Roads[index]=Max(Roads[index],(byte)(x==i&&z==j?182:88));
                    }
                }
            }
            void Anchor(CampPlan.Site site,Facility type){
                var door=site.At(w,9,-3);
                var hub=site.At(w);
                Facilities.Add(new Compound(type,site.House,site.House.Z<site.Z?0:2,door,hub));
                Path(door,hub);
            }
            Anchor(main,Facility.Command);
            var home=main.At(w);
            int cx=home.I,cz=home.J;
            int wing=main.House.X>cx?1:-1;
            int back=main.House.Z>cz?1:-1;
            var axis=front.At(w);
            double dirX=(axis.X-cx)/home.Distance(axis),dirZ=(axis.Z-cz)/home.Distance(axis);
            var links=new List<Place>{home};
            foreach(var p in new[]{main.At(w,11),main.At(w,-11),main.At(w,0,10),main.At(w,0,-10)}){
                if(army.Map.Sweep(p,home,Roster.worker))links.Add(p);
            }
            // Evaluate the entire highest-tier footprint, including all supports.
            bool Survey(int x,int z,int r,int limit,out int high,out int relief){
                high=int.MinValue;int low=int.MaxValue;relief=0;
                if(!w.Inside(x-r-2,z-r-2)||!w.Inside(x+r+2,z+r+2))return false;
                for(int j=z-r;j<=z+r;j++)for(int i=x-r;i<=x+r;i++){
                    if(occupied[Index(i,j)]!=0||!Dry(i,j))return false;
                    int y=w.Original(i,j).Base;low=Min(low,y);high=Max(high,y);relief=high-low;
                    if(relief>limit||i>x-r&&Abs(y-w.Top(i-1,j))>1||j>z-r&&Abs(y-w.Top(i,j-1))>1)return false;
                }
                return true;
            }
            Place Add(Facility kind,double targetX,double targetZ,Place? pair=null){
                bool gun=kind==Facility.Battery||kind==Facility.Flak||kind==Facility.MachineGun;
                int r=TrialRules.Buildings[(int)kind].Half;
                for(int pass=0;pass<3;pass++){
                    int range=pass==0?35:pass==1?51:76;
                    double best=double.MaxValue;
                    Compound chosen=default;
                    for(int j=-range;j<=range;j++)for(int i=-range;i<=range;i++){
                        int x=cx+i,z=cz+j;
                        if(!w.Inside(x,z)||occupied[Index(x,z)]!=0)continue;
                        var p=Ground(x,z);
                        double score=Length(i-targetX,j-targetZ)*.78+.4*p.Distance(home)+H(x,z,707)*2;
                        if(pair.HasValue)score+=3.8*pair.Value.Distance(p);
                        if(gun)score-=Min(4,p.Y-home.Y)*1.6;
                        if(score>=best||!Survey(x,z,r,pass==0?2:pass+2,out int y,out int relief))continue;
                        score+=relief*3+Abs(y-home.Y)*.42;
                        // Don't put the first hall of a pair in a dead end.
                        if(kind==Facility.Quarters||kind==Facility.Depot){
                            if(!Survey(x-13,z,r,2,out _,out _)&&!Survey(x+13,z,r,2,out _,out _)&&
                               !Survey(x,z-13,r,2,out _,out _)&&!Survey(x,z+13,r,2,out _,out _))score+=12;
                        }
                        if(score>=best)continue;
                        foreach(var link in links){
                            int dx=link.I-x,dz=link.J-z;
                            int t=Abs(dx)>Abs(dz)?dx>0?1:3:dz>0?0:2;
                            var gate=Ground(x+(t%2==1?Sign(dx)*(r+1):0),z+(t%2==0?Sign(dz)*(r+1):0));
                            double fit=score+.33*gate.Distance(link)+.8*Abs(gate.Y-y);
                            if(fit>=best||Abs(gate.Y-y)>pass+1||!Dry(gate.I,gate.J)||
                               !army.Map.Sweep(gate,link,Roster.worker))continue;
                            best=fit;
                            chosen=new Compound(kind,new Barrier(x,z,r*2+1,r*2+1,y,10),gun?(t+2)%4:t,gate,link);
                        }
                    }
                    if(best==double.MaxValue)continue;
                    var b=chosen.Lot;
                    army.Map.Register(b);
                    Reserve((int)b.X,(int)b.Z,r+3,r+3);
                    Path(chosen.Gate,chosen.Link);
                    Facilities.Add(chosen);Buildings++;
                    links.Add(chosen.Gate);
                    return new Place(b.X,b.Bottom,b.Z);
                }
                // Never force a pad over a cliff, water or a protected route.
                return home;
            }
            var barracks=Add(Facility.Quarters,wing*5,back*21);
            Add(Facility.Arsenal,wing*18,back*19,barracks);
            var depot=Add(Facility.Depot,-wing*21,back*8);
            var mine=Add(Facility.Extractor,-wing*23,-back*7,depot);
            if(army.Battle!=null)w.Camps.Mines.Add(mine);
            if(army.Battle!=null){
                foreach(int flank in new[]{1,-1})Add(Facility.MachineGun,dirX*23-flank*dirZ*12,dirZ*23+flank*dirX*12);
                for(int i=first;i<Facilities.Count;i++)army.Battle.Register(team,Facilities[i]);
                return;
            }
            Add(Facility.Shield,wing*20,back*6);
            Add(Facility.Battery,dirX*26-dirZ*10,dirZ*26+dirX*10);
            Add(Facility.Flak,-wing*7,-back*21);
            Anchor(front,Facility.Flak);
        }
    }
}
