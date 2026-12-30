using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public static class Survey
    {
        public static IEnumerable<(UnitSpec spec,CampPlan.Site site,int x,int z)> Starts(this CampPlan camp){
            // Muster around the road centre, clear of the far corner of the HQ.
            foreach(int i in new[]{-3,0,3})yield return (Roster.worker,camp.Main,i,4);
            yield return (Roster.worker,camp.Front,-3,5);
            yield return (Roster.car,camp.Main,8,0);
            yield return (Roster.apc,camp.Main,0,-8);
            yield return (Roster.tank,camp.Main,-6,0);
            yield return (Roster.dozer,camp.Main,-7,6);
            yield return (Roster.mg,camp.Front,camp.Front.GunX,camp.Front.GunZ);
            yield return (Roster.artillery,camp.Main,camp.Main.GunX,camp.Main.GunZ);
            yield return (Roster.car,camp.Front,6,0);
            yield return (Roster.spotter,camp.Main,-12,-18);
            yield return (Roster.bomber,camp.Main,18,24);
        }
        public static bool Fits(this CampPlan camp,VoxelWorld w){
            var map=new Passage(w);
            foreach(var site in camp.Sites){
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
            if(camp.Strategic){
                foreach(var site in camp.Sites)for(int x=-4;x<=4;x+=2){
                    var p=site.At(w,x,4);
                    if(!map.Sweep(p,site.At(w),Roster.worker))return false;
                }
            }else foreach(var (spec,site,x,z) in camp.Starts()){
                if(spec.Air)continue;
                var p=site.At(w,x,z);
                if(!map.Stand(p,spec)||!map.Sweep(p,site.At(w),spec.Mobile?spec:Roster.worker))return false;
            }
            foreach(var route in camp.Routes)for(int i=1;i<route.Length;i++){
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
}
