using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static Fogvale.Noise;

namespace Fogvale
{
    public sealed partial class MapGenerator
    {
        // Match path-heap.js even for equal priorities. Different tie handling
        // diverts entire branches across a filled depression.
        sealed class Heap
        {
            readonly List<(int id,double f)> data=new List<(int,double)>();
            public int Count=>data.Count;
            public void Add(int id,double f)
            {
                int i=Count;
                data.Add(default);
                while(i>0){
                    int parent=(i-1)>>1;
                    if(data[parent].f<=f) break;
                    data[i]=data[parent]; i=parent;
                }
                data[i]=(id,f);
            }
            public (int id,double f) Pop()
            {
                var first=data[0]; var last=data[Count-1]; data.RemoveAt(Count-1);
                int i=0;
                while(2*i+1<Count){
                    int j=2*i+1;
                    if(j+1<Count&&data[j+1].f<data[j].f) j++;
                    if(data[j].f>=last.f) break;
                    data[i]=data[j]; i=j;
                }
                if(Count!=0) data[i]=last;
                return first;
            }
        }
        static readonly (int dx,int dz)[] Dirs={(1,0),(-1,0),(0,1),(0,-1),(1,1),(-1,-1),(1,-1),(-1,1)};
        int Neighbor(int i,int dx,int dz)
        {
            int x=i%width+dx,z=i/width+dz;
            return (uint)x<width&&(uint)z<width?z*width+x:-1;
        }
        sealed class Basin
        {
            public int root;
            public double volume,level;
            public readonly List<int> cells=new List<int>();
        }
        List<Basin> Basins(float[] filled,int[] root)
        {
            var seen=new bool[n];
            var found=new List<Basin>();
            for(int start=0;start<n;start++){
                if(seen[start]||(double)filled[start]-raw[start]<2) continue;
                var b=new Basin{root=root[start],level=filled[start]};
                seen[start]=true; b.cells.Add(start);
                double deepest=0;
                for(int k=0;k<b.cells.Count;k++){
                    int i=b.cells[k];
                    double depth=(double)filled[i]-raw[i];
                    b.volume+=depth; deepest=Max(deepest,depth);
                    foreach(var (dx,dz) in Dirs){
                        int j=Neighbor(i,dx,dz);
                        if(j<0||seen[j]||(double)filled[j]-raw[j]<1||Abs(filled[j]-b.level)>.05) continue;
                        seen[j]=true; b.cells.Add(j);
                    }
                }
                if(b.cells.Count*Step*Step>=Max(4096,size*size*.004)&&b.cells.Count<n*.13&&deepest>=4) found.Add(b);
            }
            return found.OrderByDescending(b=>b.volume).ToList();
        }
        double[] distance,lake;
        int[] nearest;
        double maxRadius;
        // Protect both the original basin and its interpolated shoreline. A deep
        // valley cut on a nearby branch must not punch through the lake rim.
        float[] ShoreLimits(float[] level,float[] radius,float[] filled)
        {
            if(LakeCount==0)return null;
            var queue=new Queue<int>();
            var limit=new float[n];
            Array.Fill(limit,float.PositiveInfinity);
            for(int i=0;i<n;i++)if(!double.IsNaN(lake[i])){
                limit[i]=0;
                queue.Enqueue(i);
            }
            while(queue.Count>0){
                int i=queue.Dequeue();
                float distance=limit[i];
                foreach(var (dx,dz) in Dirs){
                    int j=Neighbor(i,dx,dz);
                    if(j<0||!float.IsPositiveInfinity(limit[j]))continue;
                    limit[j]=distance+Step;
                    queue.Enqueue(j);
                }
                // One atlas cell for the lake footprint and one for interpolation.
                // Beyond that, allow one metre of incision per two metres inland.
                limit[i]=Max(0,distance-2*Step)*.5f;
                if(radius[i]>0&&distance>0)level[i]=Max(level[i],filled[i]-limit[i]);
            }
            return limit;
        }
        void Drainage()
        {
            RiverNodes=LakeCount=0; maxRadius=0;
            var filled=(float[])raw.Clone();
            var parent=new int[n]; var root=new int[n]; var order=new List<int>(n);
            Array.Fill(parent,-1); Array.Fill(root,-1);
            var queue=new Heap();
            void Edge(int i){
                if(root[i]>=0) return;
                root[i]=i; queue.Add(i,filled[i]);
            }
            for(int x=0;x<width;x++){Edge(x); Edge(n-width+x);}
            for(int z=0;z<width;z++){Edge(z*width); Edge((z+1)*width-1);}
            while(queue.Count>0){
                int i=queue.Pop().id; order.Add(i);
                foreach(var (dx,dz) in Dirs){
                    int j=Neighbor(i,dx,dz);
                    if(j<0||root[j]>=0) continue;
                    parent[j]=i; root[j]=root[i];
                    filled[j]=Max(raw[j],filled[i]); queue.Add(j,filled[j]);
                }
            }
            var flow=new int[n]; Array.Fill(flow,1);
            for(int k=n-1;k>=0;k--){
                int i=order[k];
                if(parent[i]>=0) flow[parent[i]]+=flow[i];
            }
            var basins=Basins(filled,root);
            int outlet=0;
            for(int i=0;i<n;i++) if(parent[i]<0&&flow[i]>flow[outlet]) outlet=i;
            if(landscape=="lake"&&basins.Count>0) outlet=basins[0].root;
            int mass=flow[outlet], threshold=Max(12,RoundJS(mass*.025));
            var level=new float[n]; var radius=new float[n];
            distance=new double[n]; nearest=new int[n]; lake=new double[n];
            Array.Fill(distance,double.PositiveInfinity); Array.Fill(nearest,-1); Array.Fill(lake,double.NaN);
            foreach(int i in order){
                if(root[i]!=outlet||flow[i]<threshold) continue;
                int p=parent[i];
                double floor=Max(6,filled[i]-range*profile.incision);
                level[i]=(float)(p>=0&&radius[p]>0?Max(floor,level[p]+.002*Step):floor);
                radius[i]=(float)((Max(3,size/440.0)+Sqrt((double)flow[i]/mass)*size/150)*
                    (.96+.24*Field(X(i),Z(i),seed,150,9101,2)));
                RiverNodes++; maxRadius=Max(maxRadius,radius[i]);
                distance[i]=0; nearest[i]=i; queue.Add(i,0);
            }
            while(queue.Count>0){
                var (i,f)=queue.Pop();
                if(f!=distance[i]) continue;
                foreach(var (dx,dz) in Dirs){
                    int j=Neighbor(i,dx,dz);
                    if(j<0) continue;
                    double next=f+Length(dx,dz)*Step;
                    if(next>=distance[j]||next>size*.22) continue;
                    distance[j]=next; nearest[j]=nearest[i]; queue.Add(j,next);
                }
            }
            for(int i=0;i<n;i++) if(nearest[i]<0) distance[i]=size;
            foreach(var b in basins){
                if(LakeCount==profile.lakes) break;
                if(b.root!=outlet||!b.cells.Any(i=>radius[i]>0)) continue;
                LakeCount++;
                foreach(int i in b.cells){
                    lake[i]=b.level;
                    if(radius[i]>0) level[i]=(float)b.level;
                }
            }
            var cutLimit=ShoreLimits(level,radius,filled);
            foreach(int i in order){
                int p=parent[i];
                if(radius[i]>0&&double.IsNaN(lake[i])&&p>=0&&radius[p]>0)
                    level[i]=(float)Max(level[i],level[p]+.002*Step);
            }
            MakeCurves(parent,level,radius,flow,mass);
            Shallows();
            Carve(cutLimit);
        }
    }
}
