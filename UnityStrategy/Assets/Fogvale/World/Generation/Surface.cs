using System;
using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    public sealed partial class MapGenerator
    {
        float[] ground,slope,land,moisture,soil,moss,bankWidth,continuity,margin,riverDistance;
        float[] exposure,talus,canopy,density,gap;
        void PlanSurface()
        {
            ground=new float[n]; slope=new float[n]; land=new float[n]; moisture=new float[n];
            soil=new float[n]; moss=new float[n]; bankWidth=new float[n]; continuity=new float[n];
            margin=new float[n]; riverDistance=new float[n]; canopy=new float[n]; density=new float[n]; gap=new float[n];
            var wet=new bool[n];
            for(int i=0;i<n;i++){
                int x=X(i),z=Z(i),d=Step/2;
                var p=Probe(x,z); var r=Closest(p,x,z);
                double basin=Lake(p),h=Terrain(p,r,basin);
                ground[i]=(float)h; wet[i]=!double.IsNaN(Water(r,basin,h));
                slope[i]=(float)(Length(Relief(x+d,z)-Relief(x-d,z),Relief(x,z+d)-Relief(x,z-d))/(2*d));
                land[i]=(float)Slope(carved,x,z,d);
                riverDistance[i]=double.IsInfinity(r.dist)?size:(float)(r.dist-r.radius);
                moisture[i]=(float)Field(x,z,seed,size*.22,2718);
                soil[i]=(float)Field(x,z,seed,size*.14,1921,2);
                moss[i]=(float)Field(x,z,seed,size*.12,1931,2);
                bankWidth[i]=(float)(1+Smooth(-.6,.6,Field(x,z,seed,110,2713,2))*9);
                continuity[i]=(float)Field(x,z,seed,165,2714,2);
                margin[i]=double.IsNaN(basin)?0:1;

                double Habitat(int span,int salt)=>Field(x,z,seed,span,salt,3,.48);
                double region=Field(x+Habitat(135,8011)*24,z+Habitat(135,8012)*24,seed,size*.18,803,3,.48);
                double edge=Habitat(83,8021)*.13+Habitat(29,8022)*.055;
                double habitat=wet[i]?0:(1-Smooth(.28,.65,land[i]))*Smooth(-.52,-.08,moisture[i]);
                double open=Smooth(.28,.66,Habitat(71,8051)),cover=Smooth(-.08,.32,region+edge)*habitat;
                canopy[i]=(float)cover; gap[i]=(float)open;
                density[i]=(float)(cover*cover*(1-open*.97)*(.46+.54*Smooth(-.5,.5,Habitat(47,8061))));
            }
            Geology(wet);
        }
        void Geology(bool[] wet)
        {
            exposure=new float[n]; talus=new float[n]; var position=new float[n];
            for(int i=0;i<n;i++){
                int x=i%width,z=i/width;
                double relative=ground[i]-((double)ground[Index(x-3,z)]+ground[Index(x+3,z)]+
                    ground[Index(x,z-3)]+ground[Index(x,z+3)])/4;
                position[i]=(float)relative;
                exposure[i]=(float)(Smooth(.44,.98,land[i])*(.88+.12*Smooth(-5,12,relative)));
            }
            for(int i=0;i<n;i++){
                if(exposure[i]<.55) continue;
                int at=i;
                for(int k=0;k<3;k++){
                    int next=at; double best=0;
                    for(int dz=-1;dz<=1;dz++) for(int dx=-1;dx<=1;dx++){
                        int j=Neighbor(at,dx,dz);
                        if(j<0||j==at) continue;
                        double fall=((double)ground[at]-ground[j])/Length(dx,dz);
                        if(fall>best){best=fall; next=j;}
                    }
                    if(next==at||wet[next]) break;
                    at=next;
                    if(land[at]<.38&&position[at]<-2) talus[at]=(float)Min(1,talus[at]+exposure[i]*(1-k*.2));
                }
            }
        }
        static int Cell(int x,int z,int rot,bool flipX,bool flipZ,int ox,int oz)
        {
            x=((x+ox)%6+6)%6; z=((z+oz)%6+6)%6;
            if(flipX) x=5-x;
            if(flipZ) z=5-z;
            for(int i=0;i<rot;i++) (x,z)=(5-z,x);
            return z*6+x;
        }
        double Composition(int template,int x,int z)
        {
            int u=(int)Floor(x/6.0),v=(int)Floor(z/6.0);
            double H(int salt)=>Hash(u,v,seed+salt);
            int rot=(int)(H(13)*4),ox=(int)(H(16)*6),oz=(int)(H(17)*6),secondary=0;
            bool fx=H(14)>.5,fz=H(15)>.5;
            for(int dz=-1;dz<=1;dz++) for(int dx=-1;dx<=1;dx++){
                int cell=Cell(x+dx,z+dz,rot,fx,fz,ox,oz);
                if(Baseline.Rows[template][cell]!=(template==4?'p':'g')) secondary++;
            }
            return (secondary/9.0-.35)*.04;
        }
        Block Skin(int x,int z,Sample p,River r,double basin,double h,bool wet)
        {
            double grade=p.At(land),s=p.At(soil),rock=p.At(exposure),damp=0;
            if(rock>.58) return Block.Stone;
            if(p.At(riverDistance)<=24+Step||p.At(margin)>=.01){
                if(wet) return s>.55?Block.Gravel:s<-.55?Block.Clay:Block.Sand;
                double above=h-(double.IsNaN(basin)?r.level:basin);
                double w=p.At(bankWidth)+Max(0,r.inner)*r.radius*.5;
                double dist=double.IsNaN(basin)?Max(0,r.dist-r.radius):Max(0,above)*3;
                double sand=(1-Smooth(w*.25,w,dist))*(1-Smooth(.9,2.4,above))*
                    Smooth(-.35,.22,p.At(continuity))*(1-Smooth(.25,.5,grade));
                if(sand>.28) return s<-.58?Block.Clay:Block.Sand;
                damp=(1-Smooth(w*.5,w+10,dist))*(1-Smooth(1.1,4.2,above))*(1-Smooth(.3,.55,grade));
            }
            double m=p.At(moss),humidity=p.At(moisture);
            if(damp>.62&&humidity>.18&&m>.12) return Block.Moss;
            if(damp>.58&&s>.35) return Block.Dirt;
            if(p.At(talus)>.55&&grade<.4) return Block.Gravel;
            if(rock>.38&&grade>.48&&humidity<-.2&&s>.18) return Block.CoarseDirt;
            double c=p.At(canopy),local=p.At(density)/(c*c+.001);
            double floor=(c-.25)*1.4+(local-.5)*.35-p.At(gap)*.8;
            if(floor>.64||floor>.5&&s>.38+Composition(4,x,z)) return Block.Podzol;
            if(humidity>.38&&m>.39&&m+(m<.45?Composition(3,x,z):0)>.42) return Block.Moss;
            if(c<.18&&s>.67&&s+(s<.73?Composition(2,x,z):0)>.7) return m>.3?Block.CoarseDirt:Block.Dirt;
            return Block.Grass;
        }
        Cover Decoration(int x,int z,Sample p,Block mat)
        {
            if((int)mat>=5||p.At(slope)>.45||Hash(x,z,seed+100)<.68) return Cover.None;
            double c=p.At(canopy);
            int t=c>.28&&p.At(gap)<.35?4:p.At(moisture)>.3?1:0;
            int u=(int)Floor(x/6.0),v=(int)Floor(z/6.0);
            int index=Cell(x,z,(int)(Hash(u,v,seed)*4),Hash(u,v,seed+1)>.5,false,(int)(Hash(u,v,seed+2)*6),0);
            switch(Baseline.Covers[t][index]){
                case '.':return Cover.None;
                case 'l':return c>.28&&c<.8&&Hash(x,z,seed+102)>.4?Cover.Fern:Cover.Litter;
                case '*':return (Cover)((int)Cover.Dandelion+(int)(Hash(x,z,seed+103)*4));
                case 'G':return Cover.Tall;
                case 'f':return Cover.Fern;
                default:return Cover.Short;
            }
        }
        // A sloping channel is rounded independently at each metre. Patch only
        // small notches in its 1.5 m shoulder, never dam a natural drop.
        void ShapeBanks(Column[] cells)
        {
            for(int i=0;i<cells.Length;i++){
                var c=cells[i];
                if(c.Water>c.Base)continue;
                int h=c.Base;
                if(i%size>0)h=Max(h,cells[i-1].Water);
                if(i%size<size-1)h=Max(h,cells[i+1].Water);
                if(i>=size)h=Max(h,cells[i-size].Water);
                if(i<cells.Length-size)h=Max(h,cells[i+size].Water);
                if(h<=c.Base||h-c.Base>2)continue;
                cells[i]=new Column(h,c.Skin==Block.Stone?Block.Stone:Block.Gravel,humidity:c.Humidity);
            }
        }
        Column Expand(int x,int z)
        {
            var p=Probe(x,z); var r=Closest(p,x,z);
            double basin=Lake(p),h=Terrain(p,r,basin),w=Water(r,basin,h);
            int y=RoundJS(h),water=double.IsNaN(w)?Column.Dry:RoundJS(w);
            Block mat=Skin(x,z,p,r,basin,h,!double.IsNaN(w));
            return new Column(y,mat,Decoration(x,z,p,mat),water>y?water:Column.Dry,
                (byte)(255*Clip(p.At(density)*.78+p.At(canopy)*.22)),
                (byte)(255*Clip(.5+p.At(moisture)*.65)));
        }
    }
}
