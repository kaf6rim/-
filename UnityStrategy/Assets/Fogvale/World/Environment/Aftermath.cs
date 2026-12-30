using System;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Landscape
    {
        public byte[] Scorch {get;private set;}
        public int Wrecks {get;private set;}
        public int ShellHoles {get;private set;}
        public int BrokenRoad {get;private set;}
        void Aftermath(CampPlan plan){
            Scorch=new byte[w.Size*w.Size];
            void Burn(int cx,int cz,int radius){
                for(int z=cz-radius;z<=cz+radius;z++)for(int x=cx-radius;x<=cx+radius;x++){
                    if(!Dry(x,z))continue;
                    int k=Index(x,z);
                    double dx=x-cx,dz=z-cz;
                    double value=1.45-1.05*Sqrt(dx*dx+dz*dz)/radius-.49*H(x,z,8136);
                    if(value<.35)continue;
                    Scorch[k]=(byte)Max(Scorch[k],Min(255,(int)(255*value)));
                    if(Roads[k]>0&&value>.55){
                        BrokenRoad++;Roads[k]=(byte)(Roads[k]*(1-Min(1,value*H(x,z,678)*1.6)));
                    }
                }
            }
            bool Clear(int x,int z,int rx,int rz){
                if(!w.Inside(x-rx-2,z-rz-2)||!w.Inside(x+rx+2,z+rz+2))return false;
                double y=w.Top(x,z);
                for(int b=z-rz;b<=z+rz;b++)for(int a=x-rx;a<=x+rx;a++){
                    if(!Dry(a,b)||occupied[Index(a,b)]!=0||Abs(w.Top(a,b)-y)>1||field.Map.Protected(a,b))return false;
                }
                return true;
            }
            void Fragment(string model,int x,int z,int turn,int width,int depth,int height){
                int sx=turn%2==0?width:depth,sz=turn%2==0?depth:width;
                if(!Clear(x,z,sx/2+1,sz/2+1))return;
                int y=(int)w.Top(x,z);
                if(height>0){
                    field.Map.Register(new Barrier(x,z,sx,sz,y,height));
                    Wrecks++;
                }
                Objects.Add(new Landmark(model,x,y,z,turn,1,false));
                Reserve(x,z,sx/2+1,sz/2+1);Burn(x,z,Max(sx,sz)+1);
            }
            // Leave quiet stretches between clusters. Craters physically remove
            // one or two layers of soil, with a dry rim and no cut into a route.
            void Cluster(int x,int z,int serial){
                if(!w.Inside(x,z)||Array.Exists(plan.Sites,s=>Abs(s.X-x)+Abs(s.Z-z)<55))return;
                int turn=(int)(H(x,z,509)*4);
                for(int i=0;i<18;i++){
                    double angle=H(x+i,z,305)*2*PI,d=H(x,z+i,306)*18;
                    int a=x+Place.Cell(Cos(angle)*d),b=z+Place.Cell(Sin(angle)*d);
                    if(i<3){
                        if((serial+i)%3==0)Fragment("ruin.house",a,b,turn,7,5,4);
                        else if((serial+i)%3==1)Fragment("ruin.tank",a,b,turn,3,5,2);
                        else Fragment("ruin.truck",a,b,turn,3,5,2);
                    }else if(i<7){
                        int radius=2+(int)(H(a,b,97)*3);
                        if(!Clear(a,b,radius+2,radius+2))continue;
                        ShellHoles++;
                        for(int j=-radius;j<=radius;j++)for(int k=-radius;k<=radius;k++){
                            double f=1-(j*j+k*k)/(double)(radius*radius)+H(a+k,b+j,602)*.36;
                            if(f<=.17)continue;
                            int y=(int)w.Top(a+k,b+j);
                            w.Dig(a+k,y-1,b+j);
                            if(f>.87&&radius>=3)w.Dig(a+k,y-2,b+j);
                        }
                        Reserve(a,b,radius+1,radius+1);Burn(a,b,radius+2);
                    }else if(i<10)Fragment("ruin.wall",a,b,(turn+i)%4,5,1,2);
                    else Fragment("ruin.rubble",a,b,(turn+i)%4,1,1,0);
                }
            }
            int number=0;
            foreach(var path in plan.Routes)for(int j=5;j<path.Length-5;j+=9+(int)(H(j,path.Length,303)*8)){
                var p=path[j];
                if(Array.Exists(plan.Sites,s=>Abs(s.X-p.x)+Abs(s.Z-p.z)<57))continue;
                Burn(p.x,p.z,5);
                int side=H(p.x,p.z,920)>.5?1:-1;
                var q=path[j+1];
                Cluster(p.x+side*Sign(p.z-q.z)*19,p.z+side*Sign(q.x-p.x)*19,number++);
            }
            foreach(var hamlet in Villages)if(H(hamlet.I,hamlet.J,580)<.6)
                Cluster(hamlet.I+20,hamlet.J,number++);
            for(int i=0;i<w.Size*w.Size/37500;i++)
                Cluster(w.MinXZ+29+(int)(H(i,91,464)*(w.Size-58)),w.MinXZ+29+(int)(H(61,i,465)*(w.Size-58)),number++);
            if(ShellHoles>0)w.Water.Settle();
        }
    }
}
