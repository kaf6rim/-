using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    // A separate deterministic study landscape. No modifications to campaign seeds.
    public static class ArtGarden
    {
        public const int Level=9;
        public static double River(double z)=>4*Sin(z*.075)+.13*z;
        public static VoxelWorld Create(){
            const int size=192,seed=7823;
            var cells=new Column[size*size];
            for(int z=-96;z<96;z++)for(int x=-96;x<96;x++){
                double d=Abs(x-River(z)),edge=6+2*Sin(.132*z)+2.3*Field(x,z,seed,9,824,2);
                double hills=Field(x,z,seed,34,729,3),mass=Smooth(37,92,Max(Abs(x),Abs(z)));
                double stream=d-edge,bank=Smooth(1,17,stream);
                int h=stream<0?Level-1-(int)Min(4,-stream*.66):
                    Level+(int)Floor(.8+Smooth(0,3,stream)*1.19+bank*Max(0,hills*6)+mass*(10+22*(hills+.42)));
                if(x>=-46&&x<=-12&&Abs(z+14)<18)h=11;
                double forest=Clip(.12+Smooth(8,24,x)*.81+Smooth(27,52,z)*.84+Smooth(46,72,-x)*.58+hills*.52);
                Block skin=h>=29&&hills>.1?Block.Stone:stream<1.05?Block.Sand:forest>.7&&hills>.17?Block.Podzol:Block.Grass;
                bool glade=Abs(x+22)<13&&Abs(z-18)<15;
                if(glade){
                    forest*=.22;
                    double r=Max(Abs(x+22)/12.0,Abs(z-18)/14.0);
                    h=(int)Round(11+(h-11)*Smooth(.44,1,r));
                }
                var cover=skin==Block.Grass&&Hash(x,z,932)<.12?Cover.Short:Cover.None;
                if(glade&&skin==Block.Grass&&Hash(x,z,714)<.19+.38*Field(x,z,seed,4,68,2))cover=Cover.Daisy;
                cells[(z+96)*size+x+96]=new Column(h,skin,cover,h<Level?Level:Column.Dry,
                    (byte)(forest*255),(byte)(147+81*(1-bank)));
            }
            return new VoxelWorld(size,512,cells,seed);
        }
    }
}
