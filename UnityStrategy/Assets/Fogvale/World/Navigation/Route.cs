using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public readonly struct Leg
    {
        public readonly Place End;
        public readonly List<GridPoint> Cuts;
        public Leg(Place p,List<GridPoint> cuts=null){End=p;Cuts=cuts;}
    }

    // Nodes keep their support height, so two routes can share X/Z without
    // joining on opposite sides of a roof. Each MoveNext expands at most one node.
    public sealed class Route
    {
        readonly Passage ground;
        readonly UnitSpec spec;
        readonly Place from,goal;
        readonly IEnumerator<int> search;
        public readonly List<Leg> Path=new List<Leg>();
        public readonly long Revision;
        public int Expanded {get;private set;}
        public bool Complete {get;private set;}
        public bool Coarse {get;private set;}
        public Route(Passage map,UnitSpec type,Place start,Place end){
            ground=map;spec=type;from=start;goal=end;
            Revision=map.World.Revision;
            search=Search().GetEnumerator();
        }
        public bool Advance(int limit){
            while(!Complete&&limit-->0)Complete=!search.MoveNext();
            return Complete;
        }
        sealed class Node
        {
            public Node Parent;
            public Leg Leg;
            public double G,F;
        }
        readonly List<Node> heap=new List<Node>();
        readonly Dictionary<Place,double> best=new Dictionary<Place,double>();
        void Push(Node parent,Place p,double g,List<GridPoint> cuts=null){
            if(best.TryGetValue(p,out double old)&&old<=g)return;
            best[p]=g;
            var node=new Node{Parent=parent,Leg=new Leg(p,cuts),G=g,F=g+p.Distance(goal)*(Coarse?1.25:1.55)+Abs(p.Y-goal.Y)*.15};
            int i=heap.Count;heap.Add(node);
            while(i>0&&heap[(i-1)/2].F>node.F){heap[i]=heap[(i-1)/2];i=(i-1)/2;}
            heap[i]=node;
        }
        Node Pop(){
            var node=heap[0];int n=heap.Count-1;var last=heap[n];heap.RemoveAt(n);
            if(n==0)return node;
            int i=0;
            while(i*2+1<n){
                int child=i*2+1;
                if(child+1<n&&heap[child+1].F<heap[child].F)child++;
                if(heap[child].F>=last.F)break;
                heap[i]=heap[child];i=child;
            }
            heap[i]=last;
            return node;
        }
        static readonly (int x,int z)[] directions={(1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)};
        double Time(Place a,Place b){
            double d=a.Distance(b),sum=0;
            int n=Max(1,(int)Ceiling(d*4));
            for(int i=0;i<n;i++){
                double t=(i+.5)/n;
                var p=ground.Ground(a.X+(b.X-a.X)*t,a.Z+(b.Z-a.Z)*t,a.Y+(b.Y-a.Y)*t);
                sum+=d/n/ground.Factor(p,spec);
            }
            return sum;
        }
        bool Connect(Node node,Place p){
            var a=node.Leg.End;
            double d=a.Distance(p);
            if(best.TryGetValue(p,out double old)&&old<=node.G+d)return true;
            if(Abs(p.Y-a.Y)>Ceiling(d)*spec.Step+.02||!ground.Link(a,p,spec))return false;
            Push(node,p,node.G+d/ground.Factor(p,spec)+Abs(p.Y-a.Y)*.25);
            return true;
        }
        void Expand(Node node,int stride){
            var a=node.Leg.End;
            foreach(var (dx,dz) in directions){
                int x=a.I+stride*dx,z=a.J+stride*dz;
                if(!ground.World.Inside(x,z))continue;
                var q=ground.Ground(a.X+stride*dx,a.Z+stride*dz,a.Y);
                bool ok=Connect(node,q);
                if(stride==1&&spec.Radius>1.5&&(dx==0||dz==0)&&!ok){
                    // Even-width portals have their centre between two voxel centres.
                    foreach(double shift in new[]{-.5,.5}){
                        var offset=ground.Ground(q.X+dz*shift,q.Z+dx*shift,a.Y);
                        if(ground.World.Inside(offset.I,offset.J))Connect(node,offset);
                    }
                }
                if(a.X==a.I&&a.Z==a.J&&ground.World.HasEdits(x,z)){
                    foreach(double h in ground.World.Surfaces(x,z))
                        if(h!=q.Y&&Abs(h-a.Y)<=stride+.025)Connect(node,new Place(x,h,z));
                }
                if(ok||stride!=1||!spec.Crush)continue;
                int span=2*((int)Floor(spec.Radius+.5)+1);
                var land=ground.Ground(a.I+span*dx,a.J+span*dz,a.Y);
                if(!ground.Stand(land,spec))continue;
                var cuts=ground.Crossing(a,land,spec);
                if(cuts!=null)Push(node,land,node.G+a.Distance(land)+2,cuts);
            }
        }
        // Only for exhausted searches. The remaining fine frontier already
        // owns real parent chains. Grow a coarser search backwards from the
        // destination and verify each edge in the actual direction of travel.
        Node recovered;
        IEnumerable<int> Recover(int step,int extra){
            var frontier=new Dictionary<(int,int),Node>();
            int chunk=0;
            foreach(var node in heap){
                var p=node.Leg.End;
                if(node.G==best[p])frontier[(p.I,p.J)]=node;
                if(++chunk==16){chunk=0;yield return 0;}
            }
            var back=new Queue<Node>();
            var seen=new HashSet<Place>{goal};
            back.Enqueue(new Node{Leg=new Leg(goal)});
            int remain=extra;
            while(back.Count>0&&remain-->0){
                var item=back.Dequeue();var at=item.Leg.End;
                Expanded++;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){
                    if(!frontier.TryGetValue((at.I+dx,at.J+dz),out var forward)||
                       !ground.Link(forward.Leg.End,at,spec))continue;
                    var join=forward;
                    for(var n=item;n!=null;n=n.Parent)if(!join.Leg.End.Equals(n.Leg.End))
                        join=new Node{Leg=n.Leg,Parent=join};
                    recovered=join;
                    yield break;
                }
                foreach(var (dx,dz) in directions){
                    int x=at.I+dx*step,z=at.J+dz*step;
                    if(!ground.World.Inside(x,z))continue;
                    var q=ground.Ground(x,z,at.Y);
                    if(!seen.Contains(q)&&ground.Link(q,at,spec)){
                        seen.Add(q);
                        back.Enqueue(new Node{Leg=new Leg(q),Parent=item});
                    }
                }
                yield return 0;
            }
        }
        IEnumerable<int> Search(){
            if(!spec.Mobile||spec.Air||!ground.Stand(from,spec)||!ground.Stand(goal,spec))yield break;
            double d=from.Distance(goal);
            if(ground.Sweep(from,goal,spec)&&Time(from,goal)<=d*1.04+.0001){Path.Add(new Leg(goal));yield break;}
            var start=ground.Ground(from.I,from.J,from.Y);
            if(!ground.Sweep(from,start,spec))start=from;
            for(int stride=d>14?3:1;stride>0;stride-=2){
                Coarse=stride==3;
                heap.Clear();best.Clear();Push(null,start,0);
                int limit=Coarse?Min(45000,Max(256,(int)(d*d*.25))):45000;
                while(heap.Count>0){
                    Node node;
                    if(limit--<=0){
                        if(Coarse)break;
                        int previous=Expanded;
                        foreach(int tick in Recover(8,3000))yield return tick;
                        // A wide stride may strand a goal in a narrow landing.
                        if(recovered==null&&Expanded-previous<16)
                            foreach(int tick in Recover(5,4000))yield return tick;
                        if(recovered==null)yield break;
                        node=recovered;
                    }else{
                        node=Pop();
                        if(node.G!=best[node.Leg.End])continue;
                        Expanded++;
                    }
                    var p=node.Leg.End;
                    if(p.Equals(goal)){
                        var list=new List<Leg>();
                        for(var t=node;t!=null;t=t.Parent)list.Add(t.Leg);
                        list.Reverse();
                        if(list[0].End.Distance(from)>.001)list.Insert(0,new Leg(from));
                        if(list.Count==1)Path.Add(new Leg(goal));
                        var cost=new double[list.Count];
                        for(int i=1;i<list.Count;i++)cost[i]=cost[i-1]+Time(list[i-1].End,list[i].End);
                        for(int i=0;i<list.Count-1;){
                            int j=i+1;
                            if(list[j].Cuts==null){
                                while(j+1<list.Count&&j-i<(Coarse?20:96)&&list[j+1].Cuts==null)j++;
                                while(j>i+1){
                                    var a=list[i].End;var b=list[j].End;
                                    if(Time(a,b)<=(cost[j]-cost[i])*(Coarse?1.07:1.04)&&ground.Sweep(a,b,spec))break;
                                    j=i+(j-i)/2; yield return 0;
                                }
                            }
                            Path.Add(list[j]); i=j;
                        }
                        yield break;
                    }
                    if(p.Distance(goal)<=(Coarse?5:1.5))Connect(node,goal);
                    Expand(node,stride);
                    yield return 0;
                }
            }
        }
    }
}
