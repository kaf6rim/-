using System;
using System.Threading.Tasks;
using static System.Math;
using static Fogvale.Noise;
namespace Fogvale
{
    // One generator per map. 8 m atlas, then independent 1 m samples.
    public sealed partial class MapGenerator
    {
        const int Step=8;
        readonly int size, range, min, width, n, seed;
        readonly string landscape;
        public bool OpposingBases;
        public int Factions=2;
        public int MaxFactions=>size==512?4:6;
        readonly (double gain,double lowland,double incision,double valley,int lakes) profile;
        readonly float[] raw, belt, carved;
        public double Angle {get;private set;}
        public int LayoutPass {get;private set;}
        readonly double initialAngle;
        public int LakeCount { get; private set; }
        public int RiverNodes { get; private set; }
        public MapGenerator(long worldSeed,string landscape="mixed",int size=512,int heightRange=320)
        {
            if(size!=512&&size!=1024) throw new ArgumentOutOfRangeException(nameof(size));
            if(heightRange!=256&&heightRange!=320&&heightRange!=480&&heightRange!=640)
                throw new ArgumentOutOfRangeException(nameof(heightRange));
            this.size=size; range=heightRange; this.landscape=landscape;
            profile=Baseline.Profile(landscape);
            initialAngle=Angle=LayoutAngle(worldSeed); seed=unchecked((int)(worldSeed^(worldSeed>>32)));
            min=-size/2; width=size/Step+1; n=width*width;
            raw=new float[n]; belt=new float[n]; carved=new float[n];
        }
        readonly ParallelOptions workers=new ParallelOptions {MaxDegreeOfParallelism=Min(8,Environment.ProcessorCount)};
        public VoxelWorld Generate(SummitPlan deployment=null)
        {
            if(deployment!=null)return Reference(deployment);
            if(OpposingBases&&(Factions<2||Factions>MaxFactions))
                throw new ArgumentOutOfRangeException(nameof(Factions),$"{size} 地图支持 2–{MaxFactions} 方，5、6 方请选择 1024 地图。");
            // Keep the seed and noise fields. If the watershed is fragmented,
            // vary the bearing, then move the broad belt before routing rivers.
            for(LayoutPass=0;LayoutPass<12;LayoutPass++){
                Angle=initialAngle+(LayoutPass%4)*PI*.5;
                Uplift();
                ConnectShoulders();
                Drainage();
                var original=(float[])carved.Clone();
                VoxelWorld Validate(Survey pair){
                    Array.Copy(original,carved,n);
                    var camps=Shape(pair,original);
                    if(camps==null)return null;
                    var result=ExpandWorld(null,camps);
                    return result!=null&&camps.Fits(result)?result:null;
                }
                foreach(var pair in Pairs()){
                    var result=Validate(pair);
                    if(result==null)continue;
                    if(pair.alternative!=null){
                        var test=Validate(pair.alternative);
                        if(test!=null&&ImprovesAccess(result,test))return test;
                    }
                    return result;
                }
            }
            throw new InvalidOperationException($"当前地形无法容纳 {Factions} 个相互连通的营地，请更换种子或扩大地图。");
        }
        public VoxelWorld Reference(SummitPlan deployment=null)
        {
            LayoutPass=0;Angle=initialAngle;
            Uplift();
            ConnectShoulders();
            Drainage();
            return ExpandWorld(deployment,null);
        }
        VoxelWorld ExpandWorld(SummitPlan deployment,CampPlan camps)
        {
            PlanSurface();
            var columns=new Column[size*size];
            Parallel.For(0,size,workers,z=>{
                for(int x=0;x<size;x++) columns[z*size+x]=Expand(x+min,z+min);
            });
            ShapeBanks(columns);
            deployment?.Grade(columns,size);
            if(camps!=null)foreach(var site in camps.Sites)if(!site.Foundation(columns,size))return null;
            var result=new VoxelWorld(size,range+192,columns,seed,camps);
            deployment?.Crossing(result);
            return result;
        }
        int X(int i)=>min+i%width*Step;
        int Z(int i)=>min+i/width*Step;
        int Bound(int v)=>Max(0,Min(width-1,v));
        int Index(int x,int z)=>Bound(z)*width+Bound(x);
        int Grid(double x)=>(int)Floor((x-min)/Step);
        readonly struct Sample
        {
            public readonly int i,w;
            readonly double u,v;
            public Sample(double x,double z,int min,int width)
            {
                w=width;
                double fx=Clip((x-min)/Step,0,w-1),fz=Clip((z-min)/Step,0,w-1);
                int ix=Min(w-2,(int)fx),iz=Min(w-2,(int)fz);
                i=iz*w+ix; u=fx-ix; v=fz-iz;
            }
            public double At(float[] a)=>(a[i]*(1-u)+a[i+1]*u)*(1-v)+(a[i+w]*(1-u)+a[i+w+1]*u)*v;
            public double At(double[] a)=>(a[i]*(1-u)+a[i+1]*u)*(1-v)+(a[i+w]*(1-u)+a[i+w+1]*u)*v;
        }
        Sample Probe(double x,double z)=>new Sample(x,z,min,width);
        double Slope(float[] field,double x,double z,double d) =>
            Length(Probe(x+d,z).At(field)-Probe(x-d,z).At(field),
                   Probe(x,z+d).At(field)-Probe(x,z-d).At(field))/(2*d);
        void Uplift()
        {
            double cos=Cos(Angle),sin=Sin(Angle);
            Parallel.For(0,width,workers,row=>{
                for(int i=row*width;i<(row+1)*width;i++)
                {
                    int x=X(i),z=Z(i);
                    double u=(x*cos-z*sin)/size-(LayoutPass/4)*.12,v=(x*sin+z*cos)/size;
                    double native=LuantiTerrain.Peak(x,z,seed,2), medium=LuantiTerrain.Peak(x,z,seed,4);
                    double broad=Field(x,z,seed,size*.65,1981,2,.35);
                    double band=Smooth(profile.lowland-.54,profile.lowland-.08,u+broad*.11);
                    double mass=range*profile.gain*(1-Exp(-Max(0,native-9)/135));
                    double uplift=range*.22*(.9+.1*broad);
                    double h=32+LuantiTerrain.Base(x,z,seed)*.045+(v+.5)*range*.055+
                        (uplift+mass)*band+Clip((medium-native)/25,-1,1)*Min(5,range*.008)*band;
                    if(landscape=="canyon") h+=range*.36*Smooth(-.42,-.08,u);
                    if(landscape=="lake"){
                        // On fragmented lake maps the secondary ridges can occupy
                        // the entire low shore even after shifting the main belt.
                        double shore=LayoutPass<4?1:Mix(LayoutPass<8?.65:.32,1,band);
                        h+=range*.10*Tanh(native/65)*shore;
                    }
                    raw[i]=(float)(32+range*Tanh((h-32)/range));
                    belt[i]=(float)band;
                }
            });
        }
        void ConnectShoulders()
        {
            float[] Filter(float[] source,bool high)
            {
                var result=new float[n];
                for(int i=0;i<n;i++)
                {
                    float h=source[i];
                    for(int dz=-2;dz<=2;dz++) for(int dx=-2;dx<=2;dx++){
                        if(dx*dx+dz*dz>4) continue;
                        float v=source[Index(i%width+dx,i/width+dz)];
                        h=high?Max(v,h):Min(v,h);
                    }
                    result[i]=h;
                }
                return result;
            }
            var closed=Filter(Filter(raw,true),false);
            for(int i=0;i<n;i++)
            {
                int x=i%width,z=i/width;
                double edge=Smooth(0,3,Min(Min(x,z),width-1-Max(x,z)));
                double amount=Min(Min(16,range*.024),Max(0,(double)closed[i]-raw[i]))*Smooth(.22,.65,belt[i])*edge;
                raw[i]=(float)(raw[i]+amount);
            }
        }
    }
}
