using System;
using static System.Math;

namespace Fogvale {
    public sealed partial class Landscape {
        // Join both approaches of each surveyed crossing and the new squares
        // to the nearest older road. A dry four-connected search never jumps
        // a channel or a cliff. Each successful branch becomes a new trunk.
        void LinkTowns(){
            RidgePass();
            var trunk=new bool[Roads.Length];
            for(int k=0;k<Roads.Length;k++)if(Roads[k]>151&&occupied[k]!=0)trunk[k]=true;
            // Reuse a bounded queue. Zero is unseen, 1..4 point backwards,
            // 5 denotes the root. Permanently invalid cells stay marked.
            var queue=new int[95000];
            var trace=new byte[Roads.Length];
            int tail=0;
            int X(int i)=>i%w.Size+w.MinXZ;
            int Z(int i)=>i/w.Size+w.MinXZ;
            int[] steps={1,-1,w.Size,-w.Size};
            void Surface(int x,int z){
                int k=Index(x,z);trunk[k]=true;
                Roads[k]=Max(Roads[k],(byte)228);
                foreach(int d in steps){
                    int a=X(k+d),b=Z(k+d);
                    if(!Dry(a,b)||w.HasEdits(a,b)||field.Map.Protected(a,b)||Abs(w.Top(a,b)-w.Top(x,z))>1)continue;
                    Roads[k+d]=Max(Roads[k+d],(byte)140);
                }
            }
            void Join(Place root){
                int start=Index(root.I,root.J);
                if(!Dry(root.I,root.J)||trunk[start]||field.Map.Protected(root.I,root.J))return;
                for(int i=0;i<tail;i++)trace[queue[i]]=0;
                trace[start]=5;queue[0]=start;tail=1;
                for(int head=0;head<tail&&tail<=queue.Length-4;head++){
                    int k=queue[head],x=X(k),z=Z(k);
                    if(x<=w.MinXZ+1||x>=w.MaxXZ-1||z<=w.MinXZ+1||z>=w.MaxXZ-1)continue;
                    double y=w.Top(x,z);
                    for(int dir=0;dir<steps.Length;dir++){
                        int j=k+steps[dir];
                        if(trace[j]!=0)continue;
                        int a=X(j),b=Z(j);
                        if(!Dry(a,b)||w.HasEdits(a,b)||field.Map.Protected(a,b)){trace[j]=6;continue;}
                        if(Abs(w.Top(a,b)-y)>1)continue;
                        if(trunk[j]){
                            for(int i=k;;i-=steps[trace[i]-1]){
                                Surface(X(i),Z(i));
                                if(i==start)return;
                            }
                        }
                        trace[j]=(byte)(dir+1);queue[tail++]=j;
                    }
                }
                // Disconnected valleys can still share a local road.
                Surface(root.I,root.J);
            }
            foreach(var p in Villages)Join(p);
            foreach(var span in Spans){
                Join(span.start);Join(span.end);
                int dx=Sign(span.end.I-span.start.I),dz=Sign(span.end.J-span.start.J);
                for(int j=1;j<=2;j++){
                    Surface(span.start.I+j*dx,span.start.J+j*dz);
                    Surface(span.end.I-j*dx,span.end.J-j*dz);
                }
            }
        }

        // A tunnel is only useful across a narrow ridge between two inhabited
        // terraces. Require dry portals, gentle grades and real overhead rock.
        // The engineering planner and both sweeps must agree before committing.
        void RidgePass(){
            foreach(var hub in Villages)foreach(int dx in new[]{1,-1}){
                foreach(bool across in new[]{false,true}){
                    int u=across?0:dx,v=across?dx:0;
                    for(int offset=-40;offset<=40;offset+=4)for(int d=32;d<=96;d+=2){
                        int x=hub.I+d*u+offset*v,z=hub.J+d*v+offset*u;
                        if(!Dry(x,z)||occupied[Index(x,z)]!=0)continue;
                        double y=w.Top(x,z);
                        if(!Dry(x+u*12,z+v*12)||w.Top(x+u*12,z+v*12)<y+3)continue;
                        for(int len=18;len<=64;len+=2){
                            int ex=x+len*u,ez=z+len*v;
                            if(!Dry(ex,ez)||Abs(w.Top(ex,ez)-y)>len*.1)continue;
                            double to=w.Top(ex,ez);
                            bool connected=false;
                            foreach(var other in Villages)if(other.Distance(new Place(ex,to,ez))<99&&
                                (other.I-ex)*u+(other.J-ez)*v>0){connected=true;break;}
                            for(int i=4;i<=74&&!connected;i+=2)
                                if(w.Inside(ex+i*u,ez+i*v)&&Roads[Index(ex+i*u,ez+i*v)]>90)connected=true;
                            if(!connected)continue;
                            int roof=0;
                            bool free=true;
                            for(int i=-4;i<=len+4&&free;i++){
                                int a=x+i*u,b=z+i*v;
                                if(!w.Inside(a,b)){free=false;break;}
                                double level=y+(to-y)*Max(0,Min(len,i))/len;
                                if(w.Top(a,b)>=level+5)roof++;
                                for(int j=-4;j<=4;j++){
                                    int m=a+j*v,n=b+j*u;
                                    if(!Dry(m,n)||occupied[Index(m,n)]!=0||w.HasEdits(m,n)||field.Map.Protected(m,n)||
                                        Abs(j)<=2&&(w.Top(m,n)<level-1||((i<=0||i>=len)&&Abs(w.Top(m,n)-level)>1))){free=false;break;}
                                }
                            }
                            if(!free||roof<len/4)continue;
                            var a0=new Place(x-u*3,w.Top(x-u*3,z-v*3),z-v*3);
                            var b0=new Place(ex+u*3,w.Top(ex+u*3,ez+v*3),ez+v*3);
                            ProjectPlan bore;
                            try{
                                bore=Engineering.Plan(w,new ProjectRequest{Kind=ProjectKind.Tunnel,
                                    Start=new Site(x,z,y),End=new Site(ex,ez,to),Material=Stock.Stone,Width=5,Thickness=1},true);
                            }catch(ArgumentException){continue;}
                            if(!TryCrossing(w,bore,field.Map,a0,b0))continue;
                            Spans.Add((ProjectKind.Tunnel,a0,b0));
                            for(int i=-4;i<=len+4;i++)Reserve(x+i*u,z+i*v,4,4);
                            w.Water.Settle();
                            return;
                        }
                    }
                }
            }
        }
    }
}
