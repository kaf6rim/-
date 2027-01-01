using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public interface IHeightQuery { double Top(int x,int z); }
    public sealed partial class VoxelWorld : IHeightQuery
    {
        public CampPlan Camps {get;}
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
            public Site(int x,int z,bool main,int east,int south,int floor,int gunX,int gunZ){
                X=x; Z=z; RadiusX=main?17:14; RadiusZ=main?15:13;
                GunX=gunX;GunZ=gunZ;
                this.east=east; this.south=south;
                House=new Barrier(X+east*9,Z-south*9,9,8,floor,9);
            }
            public Place At(IHeightQuery w,int dx=0,int dz=0){
                int x=X+east*dx,z=Z+south*dz;
                return new Place(x,w.Top(x,z),z);
            }
            public bool Foundation(Column[] cells,int size){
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
        public readonly bool OriginalMap;
        public readonly (int x,int z)[] Road;
        public readonly int First,Last;
        public CampPlan(Site a,Site b,(int,int)[] road,int first,int last,Site[] sites=null,(int,int)[][] routes=null){
            Main=a; Front=b; Road=road; First=first; Last=last;
            OriginalMap=true;
            Strategic=sites!=null;
            Sites=sites??new[]{a,b};Routes=routes??new[]{road};
        }
        public CampPlan(Site a,Site b,(int,int)[] road,int first,int last,Site[] sites,(int,int)[][] routes,bool originalMap)
            :this(a,b,road,first,last,sites,routes){OriginalMap=originalMap;}
        public Place Point(IHeightQuery w,int index){
            var p=Road[index];
            return new Place(p.x,w.Top(p.x,p.z),p.z);
        }

    }
}
