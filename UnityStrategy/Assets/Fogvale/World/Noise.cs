// C# adaptation of vendor/luanti-noise.js (BSD-2-Clause), and the layout
// stream in deepslate-worldgen.js (MIT). See StreamingAssets/Notices.
using static System.Math;

namespace Fogvale
{
    internal static class Noise
    {
        public static double Clip(double x, double lo=0, double hi=1) => Max(lo,Min(hi,x));
        public static double Smooth(double a,double b,double x)
        {
            double t=Clip((x-a)/(b-a));
            return t*t*(3-2*t);
        }
        public static double Length(double x,double z) => Sqrt(x*x+z*z);
        public static int RoundJS(double x) => (int)Floor(x+.5);
        public static double Mix(double a,double b,double t) => a+(b-a)*t;

        static ulong Rotate(ulong n,int shift) => (n<<shift)|(n>>(64-shift));
        static ulong Stafford(ulong x)
        {
            unchecked {
                x=(x^(x>>30))*0xbf58476d1ce4e5b9UL;
                x=(x^(x>>27))*0x94d049bb133111ebUL;
                return x^(x>>31);
            }
        }
        public static double LayoutAngle(long seed)
        {
            unchecked {
                ulong s=(ulong)seed ^ 7640891576956012809UL;
                ulong lo=Stafford(s),hi=Stafford(s+0x9e3779b97f4a7c15UL);
                ulong Next()
                {
                    ulong result=Rotate(lo+hi,17)+lo;
                    hi^=lo;
                    lo=Rotate(lo,49)^hi^(hi<<21);
                    hi=Rotate(hi,28);
                    return result;
                }
                ulong a=Next()^Baseline.LayoutLo,b=Next()^Baseline.LayoutHi;
                lo=a; hi=b;
                return (Next()>>11)*(1.0/9007199254740992.0)*PI*2;
            }
        }
        public static double Hash(int x,int z,int seed)
        {
            unchecked {
                uint h=(uint)(x*374761393 ^ z*668265263 ^ seed*1274126177);
                h=(h^(h>>13))*1274126177;
                return (h^(h>>16))/4294967296.0;
            }
        }
        static double Lattice(int n)
        {
            unchecked {
                n&=0x7fffffff;
                n^=n>>13;
                n=(n*(n*n*60493+19990303)+1376312589)&0x7fffffff;
                return 1-n/1073741824.0;
            }
        }
        static double Ease(double t) => t*t*t*(t*(6*t-15)+10);
        static double Plane(int k,double u,double v) =>
            Mix(Mix(Lattice(k),Lattice(k+1619),u),Mix(Lattice(k+31337),Lattice(k+32956),u),v);
        public static double Field(double x,double z,int seed,double spread,int salt,int octaves=3,double persist=.45)
        {
            double sum=0,g=1;
            x/=spread; z/=spread;
            for(int i=0;i<octaves;i++,x*=2,z*=2,g*=persist)
            {
                int ix=(int)Floor(x), iz=(int)Floor(z);
                int k=unchecked(1619*ix+31337*iz+1013*(seed+salt+i));
                sum+=g*Plane(k,Ease(x-ix),Ease(z-iz));
            }
            return sum;
        }
        public static double Variation(double x,double y,double z,int seed,int octaves)
        {
            x/=499; y/=499; z/=499;
            double sum=0,g=1;
            for(int i=0;i<octaves;i++,x*=2,y*=2,z*=2,g*=.55)
            {
                int ix=(int)Floor(x), iy=(int)Floor(y), iz=(int)Floor(z);
                int k=unchecked(1619*ix+31337*iy+52591*iz+1013*(seed+2490+i));
                double u=x-ix,v=y-iy;
                sum+=g*Mix(Plane(k,u,v),Plane(k+52591,u,v),z-iz);
            }
            return sum;
        }
    }
}
