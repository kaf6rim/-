using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class VoxelWorld
    {
        public CampPlan Camps {get; internal set;}
    }

    // Initial layout only. Once deployed, ordinary obstacles and the live world
    // govern traversal. The route here is a survey, never an order to a unit.
    public sealed class CampPlan
    {
        public sealed class Site
        {
            public readonly int X,Z,RadiusX,RadiusZ,GunX,GunZ;
            readonly int east,south;
            public readonly Barrier House;
            internal Site(int x,int z,bool main,int east,int south,int floor,int gunX,int gunZ){
                X=x; Z=z; RadiusX=main?17:14; RadiusZ=main?15:13;
                GunX=gunX;GunZ=gunZ;
                this.east=east; this.south=south;
                House=new Barrier(X+east*9,Z-south*9,9,8,floor,9);
            }
            public Place At(VoxelWorld w,int dx=0,int dz=0){
                int x=X+east*dx,z=Z+south*dz;
                return new Place(x,w.Top(x,z),z);
            }
            internal bool Foundation(Column[] cells,int size){
                for(int z=(int)House.Z-4;z<=House.Z+4;z++)
                for(int x=(int)House.X-4;x<=House.X+4;x++){
                    int k=(z+size/2)*size+x+size/2;
                    var c=cells[k];
                    if(c.Water!=Column.Dry||Abs(c.Base-House.Bottom)>1)return false;
                    cells[k]=new Column((int)House.Bottom,c.Skin,Cover.None,c.Water,0,c.Humidity);
                }
                return true;
            }
        }
        public readonly Site Main,Front;
        public readonly Site[] Sites;
        public readonly List<Place> Mines=new List<Place>();
        public readonly (int x,int z)[][] Routes;
        public readonly bool Strategic;
        public readonly (int x,int z)[] Road;
        public readonly int First,Last;
        internal CampPlan(Site a,Site b,(int,int)[] road,int first,int last,Site[] sites=null,(int,int)[][] routes=null){
            Main=a; Front=b; Road=road; First=first; Last=last;
            Strategic=sites!=null;
            Sites=sites??new[]{a,b};Routes=routes??new[]{road};
        }
        public Place Point(VoxelWorld w,int index){
            var p=Road[index];
            return new Place(p.x,w.Top(p.x,p.z),p.z);
        }
        internal IEnumerable<(UnitSpec spec,Site site,int x,int z)> Starts(){
            // Muster around the road centre, clear of the far corner of the HQ.
            foreach(int i in new[]{-3,0,3})yield return (Roster.worker,Main,i,4);
            yield return (Roster.worker,Front,-3,5);
            yield return (Roster.car,Main,8,0);
            yield return (Roster.apc,Main,0,-8);
            yield return (Roster.tank,Main,-6,0);
            yield return (Roster.dozer,Main,-7,6);
            yield return (Roster.mg,Front,Front.GunX,Front.GunZ);
            yield return (Roster.artillery,Main,Main.GunX,Main.GunZ);
            yield return (Roster.car,Front,6,0);
            yield return (Roster.spotter,Main,-12,-18);
            yield return (Roster.bomber,Main,18,24);
        }
        internal bool Fits(VoxelWorld w){
            var map=new Passage(w);
            foreach(var site in Sites){
                map.Register(site.House);
                int low=int.MaxValue,high=int.MinValue;
                for(int z=site.Z-site.RadiusZ;z<=site.Z+site.RadiusZ;z++)
                for(int x=site.X-site.RadiusX;x<=site.X+site.RadiusX;x++){
                    if(w.WaterTop(x,z)!=Column.Dry)return false;
                    int h=w.Original(x,z).Base;
                    low=Min(low,h); high=Max(high,h);
                    if(high-low>9||x>site.X-site.RadiusX&&Abs(h-w.Top(x-1,z))>1||
                        z>site.Z-site.RadiusZ&&Abs(h-w.Top(x,z-1))>1)return false;
                }
            }
            if(Strategic){
                foreach(var site in Sites)for(int x=-4;x<=4;x+=2){
                    var p=site.At(w,x,4);
                    if(!map.Sweep(p,site.At(w),Roster.worker))return false;
                }
            }else foreach(var (spec,site,x,z) in Starts()){
                if(spec.Air)continue;
                var p=site.At(w,x,z);
                if(!map.Stand(p,spec)||!map.Sweep(p,site.At(w),spec.Mobile?spec:Roster.worker))return false;
            }
            foreach(var route in Routes)for(int i=1;i<route.Length;i++){
                Place Center((int x,int z) pt)=>new Place(pt.x,w.Top(pt.x,pt.z),pt.z);
                var a=Center(route[i-1]);var b=Center(route[i]);
                for(int k=0;k<=8;k++){
                    int x=a.I+(b.I-a.I)*k/8,z=a.J+(b.J-a.J)*k/8;
                    for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)
                        if(w.WaterTop(x+dx,z+dz)!=Column.Dry||map.Protected(x+dx,z+dz))return false;
                }
                if(!map.Sweep(a,b,Roster.tank)||!map.Sweep(a,b,Roster.car)||!map.Sweep(a,b,Roster.worker)||
                   !map.Sweep(a,b,Roster.apc)||!map.Sweep(a,b,Roster.dozer))return false;
            }
            return true;
        }
    }
    public sealed partial class Army
    {
        void DeployCamps(CampPlan plan){
            Base=plan.Main.At(World);
            Map.Register(plan.Main.House);
            Map.Register(plan.Front.House);
            foreach(var (spec,site,x,z) in plan.Starts())Spawn(spec,site.At(World,x,z));
            Scene=new Landscape(this);
        }
    }
}
