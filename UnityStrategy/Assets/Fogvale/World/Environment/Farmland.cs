using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public readonly struct FarmPlot
    {
        public readonly int District,X,Z,HalfX,HalfZ,WaterDistance;
        public readonly Place Gate;
        internal FarmPlot(int district,int x,int z,int rx,int rz,int water,Place gate){
            District=district;X=x;Z=z;HalfX=rx;HalfZ=rz;WaterDistance=water;Gate=gate;
        }
    }
    public sealed partial class Landscape
    {
        readonly List<FarmPlot> plots=new();
        public IReadOnlyList<FarmPlot> Plots=>plots;
        // 1/2 are rows along Z/X, 3 is tilled soil, 4 is a headland.
        public byte[] Crops {get;private set;}
        public byte[] Burn {get;}
        public event Action<int> BurnChanged;

        // Called before the crater cuts the surface. Height matters, including
        // explosions inside a tunnel. There is no second damage or physics pass.
        public void ScorchBlast(Place p,float radius){
            if(!(radius>0))return;
            radius=Min(radius,12);
            int r=(int)Ceiling(radius);
            for(int z=p.J-r;z<=p.J+r;z++)for(int x=p.I-r;x<=p.I+r;x++){
                if(!w.Inside(x,z))continue;
                double y=w.Top(x,z);
                if(w.WaterTop(x,z)>y+1.05)continue;
                double dx=x-p.X,dz=z-p.Z,dy=y-p.Y;
                double f=1-(dx*dx+dz*dz+dy*dy)/(radius*radius);
                if(f<=0)continue;
                int k=Index(x,z);
                if(Burn[k]==255)continue;
                int heat=(int)(f*(244+47*H(x,z,2087)));
                if(heat<1)continue;
                Burn[k]=(byte)Min(255,Burn[k]+heat);
                BurnChanged?.Invoke(k);
            }
        }

        void Farms(){
            Crops=new byte[Roads.Length];
            if(Villages.Count==0)return;
            // Distance in metres along the grid to the nearest surface water.
            int n=w.Size;
            var shore=new byte[Crops.Length];
            for(int i=0;i<shore.Length;i++){
                if(w.WaterTop(i%n+w.MinXZ,i/n+w.MinXZ)!=Column.Dry)continue;
                int d=120;
                if(i%n>0)d=Min(d,1+shore[i-1]);
                if(i>=n)d=Min(d,1+shore[i-n]);
                shore[i]=(byte)d;
            }
            for(int i=shore.Length-1;i>=0;i--){
                int d=shore[i];
                if(i%n<n-1)d=Min(d,1+shore[i+1]);
                if(i+n<shore.Length)d=Min(d,1+shore[i+n]);
                shore[i]=(byte)d;
            }
            for(int i=0;i<Villages.Count;i++)Allot(i,shore);
        }
        void Allot(int district,byte[] shore){
            var town=Villages[district];
            int cx=town.I,cz=town.J;
            var barn=town;
            foreach(var b in Objects)if(b.Model=="valley_barn"){
                var p=new Place(b.X,b.Y,b.Z);
                if(p.Distance(town)<49&&p.Distance(town)>barn.Distance(town))barn=p;
            }
            const int R=74,N=R*2+1;
            int X(int i)=>cx+i%N-R;
            int Z(int i)=>cz+i/N-R;
            int Id(int x,int z)=>(z-cz+R)*N+x-cx+R;
            int[] step={1,-1,N,-N};
            var parent=new int[N*N];var distance=new int[N*N];
            var queue=new Queue<int>();
            // Grow only from the road component of this square. No path
            // through a field, a public installation, a cliff or a river.
            void Reach(bool road){
                while(queue.Count!=0){
                    int i=queue.Dequeue(),x=X(i),z=Z(i);
                    if(Abs(x-cx)>=R||Abs(z-cz)>=R)continue;
                    foreach(int delta in step){
                        int j=i+delta;
                        if(parent[j]>=0)continue;
                        int a=X(j),b=Z(j);
                        if(!Dry(a,b))continue;
                        int k=Index(a,b);
                        if((road?Roads[k]<45:occupied[k]!=0)||Crops[k]!=0||
                           w.HasEdits(a,b)||field.Map.Protected(a,b)||Abs(w.Top(a,b)-w.Top(x,z))>1)continue;
                        parent[j]=road?j:i;distance[j]=road?0:distance[i]+1;
                        queue.Enqueue(j);
                    }
                }
            }
            int limit=barn.Distance(town)>0?3:2;
            var parcels=new[]{(11,7),(7,11),(8,5),(5,8),(6,4),(4,6),(5,3),(3,5),(4,3),(3,4),(4,2),(2,4)};
            var level=new int[N*N];
            var run=new int[N*N];
            for(int parcel=0;parcel<limit;parcel++){
                Array.Fill(parent,-1);
                int root=Id(cx,cz);
                parent[root]=root;queue.Enqueue(root);Reach(true);
                for(int i=0;i<parent.Length;i++)if(parent[i]>=0)queue.Enqueue(i);
                Reach(false);
                // A run ends at this cell and contains only contiguous, equally
                // high, cultivable soil. Scan each possible centre, even narrow
                // natural benches between successive contour steps.
                Array.Clear(run,0,run.Length);
                for(int j=N+1;j<parent.Length-N;j++){
                    if(parent[j]<0)continue;
                    int a=X(j),b=Z(j),cell=Index(a,b);
                    var col=w.Original(a,b);
                    if(occupied[cell]!=0||Roads[cell]>20||Scorch[cell]>53||col.Forest>207||
                       col.Skin==Block.Stone||col.Skin==Block.Gravel||col.Skin==Block.Sand||
                       col.Skin==Block.Path||col.Skin==Block.Clay||w.Top(a,b)!=col.Base)continue;
                    level[j]=col.Base;
                    run[j]=1+(j%N!=0&&level[j-1]==level[j]?run[j-1]:0);
                }
                double best=double.NegativeInfinity;
                int gx=0,gz=0,hx=0,hz=0,path=-1;
                for(int z=cz-62;z<=cz+62;z++)for(int x=cx-62;x<=cx+62;x++){
                    int centre=Id(x,z);
                    if(run[centre]==0||!w.Inside(x-12,z-12)||!w.Inside(x+12,z+12))continue;
                    int k=Index(x,z),d=shore[k];
                    if(d>58||Abs(x-cx)+Abs(z-cz)<35||occupied[k]!=0||w.Original(x,z).Forest>176)continue;
                    double score=20-.50*d-.37*(Abs(x-barn.I)+Abs(z-barn.J))-w.Original(x,z).Forest*.08+H(x,z,414)*3;
                    if(parcel>0){
                        var last=plots[plots.Count-1];
                        score-=.66*(Abs(x-last.X)+Abs(z-last.Z));
                    }
                    foreach(var (rx,rz) in parcels){
                        double value=score+rx*rz*.52;
                        if(value<=best)break;
                        int y=level[centre],nearest=999,entry=-1;
                        bool ok=true;
                        for(int b=-rz;b<=rz;b++){
                            int end=centre+b*N+rx;
                            if(run[end]<rx*2+1||level[end]!=y){ok=false;break;}
                        }
                        if(!ok)continue;
                        // The first point reached by the flood lies on the
                        // perimeter. Its approach cannot cut across this plot.
                        for(int b=-rz;b<=rz;b++)for(int a=-rx;a<=rx;a+=Abs(b)==rz?1:rx*2){
                            int j=centre+b*N+a;
                            if(distance[j]>nearest)continue;
                            if(distance[j]<nearest){nearest=distance[j];entry=-1;}
                            int join=parent[j];
                            if(entry<0&&w.Top(X(join),Z(join))==y)entry=join;
                        }
                        value-=nearest*1.45;
                        if(nearest>32||entry<0||value<=best)continue;
                        best=value;gx=x;gz=z;hx=rx;hz=rz;path=entry;
                    }
                }
                if(path<0)return;
                for(int i=path;;i=parent[i]){
                    int x=X(i),z=Z(i),k=Index(x,z);
                    Roads[k]=Max(Roads[k],(byte)194);
                    if(parent[i]==i)break;
                }
                var gate=new Place(X(path),w.Top(X(path),Z(path)),Z(path));
                plots.Add(new FarmPlot(district,gx,gz,hx,hz,shore[Index(gx,gz)],gate));
                Reserve(gx,gz,hx+1,hz+1);
                for(int b=-hz;b<=hz;b++)for(int a=-hx;a<=hx;a++){
                    int cross=hx>hz?b:a;
                    int edge=Min(hx-Abs(a),hz-Abs(b));
                    bool tilled=parcel==2||cross>=Min(hx,hz)-3&&Min(hx,hz)>=6;
                    Crops[Index(gx+a,gz+b)]=(byte)(edge==0?4:tilled?3:hx>hz?2:1);
                }
            }
        }
    }
}
