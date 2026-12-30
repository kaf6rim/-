// SPDX-License-Identifier: LGPL-2.1-or-later
// 2026 C# port of Fogvale's Luanti adaptation (code/vendor/luanti-terrain.js).
// Carpathian: Copyright 2017-2019 Vaughan Lapsley (vlapsley), paramat.
// Valleys: Copyright 2016-2019 Duane Robertson, paramat; based on Gael de Sailly.
// V7: Copyright kwolekr / paramat and Luanti contributors.
// Retained crystalized parameters, 2/4 octave passes and binary refinement.
// Source revision b9f2853b39cef24b8c10b419a831c2819728486d.
using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    internal static class LuantiTerrain
    {
        public static double Peak(double x,double z,int seed,int limit)
        {
            double N(int spread,int salt,double persist=.5) => Field(x,z,seed,spread,salt,limit,persist);
            double h=N(257,6604)*3, r=N(743,5520,.7)*12, v=N(509,2590,.6)*8;
            double k=Floor(v/.5), f=(v-k*.5)/.5;
            double hills=Pow(Abs(1+N(1301,1692)),3)*h*h;
            double ridge=Pow(Abs(1+N(1889,3568)),3)*(1-Abs(r));
            double steps=Pow(Abs(1+N(1889,4157)),3)*(k+Min(2*f,1))*.5;
            double a=N(251,9613)*5,b=N(383,1949)*5,c=N(509,3211)*5,d=N(631,1583)*5;
            bool Solid(double y)
            {
                double m=Variation(x,y,z,seed,limit);
                double scale=Max(Min(Mix(a,b,m),Mix(c,d,m)),Min(Mix(c,b,m),Mix(a,d,m)));
                return 12+(hills+ridge+steps)*scale+1-2*y>0;
            }
            double upper=1024, lower=-256;
            while(Solid(upper)&&upper<8192) upper*=2;
            for(double y=upper-16;y>=-256;y-=16)
            {
                if(Solid(y)){lower=y; break;}
                upper=y;
            }
            if(lower==-256) return lower;
            for(int pass=0;pass<7;pass++)
            {
                double mid=(lower+upper)/2;
                if(Solid(mid)) lower=mid; else upper=mid;
            }
            return (lower+upper)/2;
        }
        public static double Base(double x,double z,int seed)
        {
            double select=Clip(-8+16*Field(x,z,seed,500,4213,6,.7));
            double persist=.6+.1*Field(x,z,seed,2000,539,3,.6);
            double a=4+70*Field(x,z,seed,600,82341,5,persist);
            double b=4+25*Field(x,z,seed,600,5934,5,persist);
            return b>a?b:a*select+b*(1-select);
        }
        public static double Rise(double distance,double width,double depth)
        {
            double t=Max(distance/width,0);
            return depth*(1-Exp(-t*t));
        }
        public static double Bed(double distance,double radius,double depth)
        {
            double t=Clip(distance/radius);
            return depth*Sqrt(Max(0,1-t*t));
        }
    }
}
