using UnityEngine;
namespace Fogvale
{
    internal sealed partial class ArmyView
    {
        internal static bool CheckRoutes(){
            var a=new Strand{order=(default,1L),length=30};
            var b=new Strand{order=(default,1L),length=30};
            for(int i=0;i<Samples;i++)a.samples[i]=b.samples[i]=new Vector3(i*3,0,0);
            b.samples[4]+=Vector3.forward*6;
            if(Similar(a,b,8))return false;
            b.samples[4]=a.samples[4]+Vector3.up*3;
            if(Similar(a,b,8))return false;
            for(int i=0;i<Samples;i++)b.samples[i]=a.samples[i]+Vector3.forward*8.25f;
            return !Similar(a,b,8)&&Similar(a,b,8*1.24f);
        }
    }
}
