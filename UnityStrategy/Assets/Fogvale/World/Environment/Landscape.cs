using System;
using System.Collections.Generic;
using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    public readonly struct Landmark
    {
        public readonly string Model;
        public readonly int X,Z,Y,Turns;
        public readonly float Scale;
        public readonly bool Small;
        public readonly TreeState Tree;
        public Landmark(string model,int x,int y,int z,int turns,float scale,bool small,TreeState tree=null){Tree=tree;
            Model=model; X=x; Y=y; Z=z; Turns=turns; Scale=scale; Small=small;
        }
    }
    // Layout and obstruction are authored together. No flattening or change
    // to the atlas, sparse voxel edits, water cells or the spawn sequence.
    public sealed partial class Landscape
    {
        public readonly List<Landmark> Objects=new List<Landmark>();
        public readonly List<Place> Villages=new List<Place>();
        public readonly byte[] Roads;
        public int TreeCount,Buildings;
        readonly LandscapeInputs field;
        readonly VoxelWorld w;
        readonly int seed;
        readonly byte[] occupied;
        int Index(int x,int z)=>(z-w.MinXZ)*w.Size+x-w.MinXZ;
        double H(int x,int z,int salt)=>Hash(x,z,unchecked(seed+salt));
        public Landscape(LandscapeInputs a,bool garden=false){
            field=a; w=a.World; seed=w.LandscapeSeed;
            Roads=field.Map.Roads=new byte[w.Size*w.Size];occupied=new byte[Roads.Length];
            Burn=new byte[Roads.Length];
            int bx=a.Base.I,bz=a.Base.J;
            if(a.Summit!=null){
                var cells=a.Summit.surface;
                for(int i=0;i<cells.Length;i+=5){
                    int k=Index(cells[i],cells[i+1]);
                    Reserve(cells[i],cells[i+1],2,2);
                    if(cells[i+4]!=0)Roads[k]=(byte)(cells[i+3]==9?225:cells[i+3]==1?166:91);
                }
                foreach(var site in a.Summit.sites)Reserve((int)site.x,(int)site.z,(int)(site.w/2)+2,(int)(site.d/2)+2);
                Buildings=a.Summit.sites.Length;
            }else{
            var plan=w.Camps;
            if(plan!=null){
                CampRoads(plan);
                Garrison(plan);
                if(plan.Strategic&&field.Register!=null){
                    DistributeOre(plan);
                    SurveyShortcuts(plan);
                }
            }else{
                Reserve(bx,bz,17,15);
                Lane(bx-19,bz,bx+18,bz,1.9);
                Lane(bx+3,bz-10,bx+3,bz,1.25);
                Lane(bx-6,bz,bx-9,bz+10,1.4);
                Village(bx,bz,true);
            }
            if(plan?.Strategic!=true||field.Register==null)LegacyHamlets(a,plan);
            }
            if(garden){
                // Keep the meadow sightline, forest lens and fall corridor clear.
                Reserve(-22,19,13,16);Reserve(17,-6,5,6);Reserve(-9,51,11,10);
            }
            if(w.Camps?.Strategic==true&&a.Register!=null){
                Aftermath(w.Camps);
                Townships(w.Camps);
                Utilities(w.Camps);
                Farms();
            }
            Plants();
            w.RootSupport=(x,y,z)=>roots.TryGetValue((x,z),out var tree)&&y==tree.Root.Y-1;
        }
        void LegacyHamlets(LandscapeInputs a,CampPlan plan){
            for(int i=0;i<w.Size*w.Size/5700;i++){
                int x=w.MinXZ+32+(int)(H(i,436,15)*(w.Size-64));
                int z=w.MinXZ+32+(int)(H(i,662,16)*(w.Size-64));
                if(w.WaterTop(x,z)!=Column.Dry||w.Original(x,z).Forest>155)continue;
                var p=new Place(x,w.Top(x,z),z);
                if(a.Base.Distance(p)<90||plan!=null&&Array.Exists(plan.Sites,s=>s.At(w).Distance(p)<75)||
                   Villages.Exists(v=>v.Distance(p)<113))continue;
                Village(x,z,false);
            }
            for(int i=0;i<Villages.Count;i++){
                var p=Villages[i];var q=a.Base;
                if(plan!=null)foreach(var s in plan.Sites)if(p.Distance(s.At(w))<p.Distance(q))q=s.At(w);
                for(int j=0;j<i;j++)if(p.Distance(Villages[j])<p.Distance(q))q=Villages[j];
                if(p.Distance(q)<213)Lane(p.I,p.J,q.I,q.J,1.38);
            }
        }
        void CampRoads(CampPlan plan){
            foreach(var site in plan.Sites){
                Reserve(site.X,site.Z,site.RadiusX,site.RadiusZ);
                Lane(site.X-12,site.Z,site.X+12,site.Z,1.7);
            }
            Buildings=plan.Sites.Length;
            // Infantry do not get a road bonus. Keep their natural direct
            // footpaths free of trunks without painting a second vehicle road.
            foreach(var u in field.Units){
                if(u.Spec!=Roster.worker)continue;
                var from=u.Position;
                var to=from.Distance(field.Base)<18?plan.Front.At(w):field.Base;
                if(!field.Map.Sweep(from,to,u.Spec))continue;
                int steps=(int)Ceiling(from.Distance(to));
                for(int k=0;k<=steps;k++){
                    double t=(double)k/steps;
                    Reserve(RoundJS(Mix(from.X,to.X,t)),RoundJS(Mix(from.Z,to.Z,t)),1,1);
                }
            }
            // Reserve the surveyed centreline before villages and tree trunks.
            foreach(var trail in plan.Routes)for(int i=1;i<trail.Length;i++){
                var p=trail[i-1];var q=trail[i];
                for(int k=0;k<=8;k++){
                    int x=p.x+(q.x-p.x)*k/8,z=p.z+(q.z-p.z)*k/8;
                    Reserve(x,z,4,4);
                    for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++){
                        double d=Length(dx,dz);
                        if(d>2.4)continue;
                        int index=Index(x+dx,z+dz);
                        Roads[index]=Max(Roads[index],(byte)(d<1.6?211:96));
                    }
                }
            }
        }
        void Reserve(int x,int z,int rx,int rz){
            for(int j=z-rz;j<=z+rz;j++)for(int i=x-rx;i<=x+rx;i++)if(w.Inside(i,j))occupied[Index(i,j)]=1;
        }
        bool Dry(int x,int z)=>w.Inside(x,z)&&w.WaterTop(x,z)==Column.Dry;
        void Lane(int x,int z,int x1,int z1,double width){
            double dx=x1-x,dz=z1-z,d=Length(dx,dz);
            if(d<.1)return;
            double bend=(H(x,z,1305)-.5)*Min(22,d*.26);
            for(double step=0;step<=d;step+=.45){
                double t=step/d,b=Sin(PI*t)*bend+Sin(PI*t*4)*Min(1.2,d*.011);
                double cx=x+dx*t-b*dz/d,cz=z+dz*t+b*dx/d;
                int u=RoundJS(cx),v=RoundJS(cz);
                if(!Dry(u,v)||field.Map.Protected(u,v))continue;
                double h=w.Top(u,v);
                if(Abs(w.Top(u+1,v)-h)>1||Abs(w.Top(u,v+1)-h)>1)continue;
                for(int j=v-3;j<=v+3;j++)for(int i=u-3;i<=u+3;i++){
                    if(!Dry(i,j)||Abs(w.Top(i,j)-h)>1||field.Map.Protected(i,j))continue;
                    double radius=Length(i-cx,j-cz)+(H(i,j,470)-.5)*.42;
                    double amount=(1-Smooth(width-.42,width+.72,radius))*(1-.19*(1-Smooth(.08,.48,radius)));
                    int k=Index(i,j);
                    Roads[k]=Max(Roads[k],(byte)(255*amount));
                }
            }
        }
        void Village(int cx,int cz,bool camp){
            int count=0,max=camp?5:3+(int)(H(cx,cz,452)*5);
            double heading=H(cx,cz,403)*6.283;
            for(int k=0;k<46&&count<max;k++){
                double theta=heading+k*2.39996,d=(camp?23:10)+H(cx+k,cz,300)*(camp?16:14);
                int x=RoundJS(cx+Cos(theta)*d),z=RoundJS(cz+Sin(theta)*d);
                if(!Dry(x,z)||Abs(w.Top(cx,cz)-w.Top(x,z))>4)continue;
                int t=Abs(x-cx)>Abs(z-cz)?(x>cx?3:1):(z>cz?2:0);
                var kind=(int)(H(x,z,662)*4);
                var (model,wide,tall,deep)=kind switch{
                    0=>("forge",8,8,11),1=>("hall",9,9,12),2=>("library",12,9,12),_=>("hq",9,9,8)
                };
                int sx=t%2==0?wide:deep,sz=t%2==0?deep:wide;
                int y=(int)w.Top(x,z);
                bool ok=true;
                for(int j=z-sz/2-1;j<=z+sz/2+1&&ok;j++)for(int i=x-sx/2-1;i<=x+sx/2+1;i++){
                    if(!Dry(i,j)||occupied[Index(i,j)]!=0||Roads[Index(i,j)]>=128||w.Top(i,j)!=y){ok=false;break;}
                }
                if(!ok)continue;
                Reserve(x,z,sx/2+2,sz/2+2);
                field.Map.Register(new Barrier(x,z,sx,sz,y,tall));
                Objects.Add(new Landmark(model,x,y,z,t,1,false));count++;Buildings++;
                Lane(x,z,cx,cz,1.08);
            }
            if(count!=0)Villages.Add(new Place(cx,w.Top(cx,cz),cz));
        }
        // A dry centre alone can sit on a single voxel between two channels.
        bool DryRoots(int x,int z){
            for(int j=z-1;j<=z+1;j++)for(int i=x-1;i<=x+1;i++)
                if(!Dry(i,j))return false;
            return true;
        }
        void Plants(){
            for(int z=w.MinXZ+3;z<=w.MaxXZ-3;z++)for(int x=w.MinXZ+3;x<=w.MaxXZ-3;x++){
                int k=Index(x,z); double pick=H(x,z,9122);
                if(pick>.134||Roads[k]>20||Crops?[k]>0||Scorch!=null&&Scorch[k]>80||!Dry(x,z))continue;
                var c=w.Original(x,z);int y=c.Base;
                double wood=c.Forest/255.0,wet=c.Humidity/255.0;
                bool bank=!Dry(x+2,z)||!Dry(x-2,z)||!Dry(x,z+2)||!Dry(x,z-2);
                bool rock=c.Skin==Block.Stone||c.Skin==Block.Gravel;
                bool scrub=c.Skin==Block.CoarseDirt||c.Skin==Block.Podzol;
                double grove=Smooth(-.08,.28,Field(x,z,seed,42,641,2));
                double share=Max(wood,grove*(.22+wet*.58));
                int turn=(int)(H(x,z,279)*4);
                bool flat=Abs(y-w.Top(x-1,z))<=1&&Abs(y-w.Top(x+1,z))<=1&&Abs(y-w.Top(x,z-1))<=1&&Abs(y-w.Top(x,z+1))<=1;
                if(occupied[k]==0&&flat&&!rock&&c.Skin!=Block.Sand&&c.Skin!=Block.Clay&&
                    pick<.0012+.047*share*share+(bank?.018:0)&&DryRoots(x,z)){
                    bool pine=y>84||wet<.34||Field(x,z,seed,63,420,2)<-.18;
                    string model=pine?"pine":H(x,z,72)<.27?"birch":"oak";
                    float scale=(float)(.66+.53*H(x,z,74));
                    int height=pine?12:model=="oak"?8:9;
                    Reserve(x,z,2,2);
                    var barrier=new Barrier(x,z,scale,scale,y,scale*height);
                    field.Map.Register(barrier);
                    var tree=roots[(x,z)]=new TreeState(barrier);
                    Objects.Add(new Landmark(model,x,y,z,turn,scale,false,tree));
                    TreeCount++;
                }else if(!field.Map.Protected(x,z)){
                    string tag=bank&&pick<.128?"reeds":rock&&pick<.045?"scree":
                        !rock&&pick<.005+.043*share+(scrub?.013:0)?"bush":
                        !rock&&pick<.021+.07*grove?"tuft":null;
                    if(tag!=null)Objects.Add(new Landmark(tag,x,y,z,turn,(float)(.6+H(x,z,306)*.52),true));
                }
            }
        }
    }
}
