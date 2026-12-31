using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale {
    public sealed partial class Landscape {
        // The old level lots mark the historic centre. Survey its dry, connected
        // terraces AFTER bridges, mines, approach corridors and shell holes.
        // A district adds real landmarks, never a second pathfinding map.
        void Townships(CampPlan plan){
            // Sparse or very broken maps can have no hamlets. Look again on dry
            // terraces near a valley road or a shoreline, without forcing a pad.
            int goal=Max(1,w.Size*w.Size/67000);
            if(Villages.Count<goal){
                var options=new List<(int score,int x,int z)>();
                for(int x=w.MinXZ+52;x<w.MaxXZ-52;x+=13)
                for(int z=w.MinXZ+52;z<w.MaxXZ-52;z+=13){
                    if(!Dry(x,z)||occupied[Index(x,z)]!=0||w.Original(x,z).Forest>180)continue;
                    int level=0,edge=0,y=(int)w.Top(x,z);
                    for(int i=-24;i<=24;i+=6)for(int j=-24;j<=24;j+=6){
                        if(!Dry(x+i,z+j))edge++;
                        else if(Abs(w.Top(x+i,z+j)-y)<=1)level++;
                        if(Roads[Index(x+i,z+j)]>80)edge+=4;
                    }
                    if(level>=24)options.Add((level+Min(21,edge*2),x,z));
                }
                options.Sort((a,b)=>a.score!=b.score?b.score.CompareTo(a.score):Index(a.x,a.z).CompareTo(Index(b.x,b.z)));
                foreach(var (_,x,z) in options){
                    if(Villages.Count>=goal)break;
                    var p=new Place(x,w.Top(x,z),z);
                    if(Villages.Exists(v=>v.Distance(p)<115)||Array.Exists(plan.Sites,a=>a.At(w).Distance(p)<99))continue;
                    Village(x,z,false);
                }
            }
            if(Villages.Count>0)Waterfront(plan);
            foreach(var hub in Villages)ExpandTown(plan,hub);
        }

        // A waterworks needs an actual intake bank. Starting every search at a
        // dry village misses most shores. Work inland from the water instead.
        void Waterfront(CampPlan plan){
            int budget=Max(1,w.Size*w.Size/450000);
            var banks=new List<(double rank,int x,int z,int t,int lo,int hi,int cx,int cz)>();
            int[] east={0,1,0,-1},north={1,0,-1,0};
            for(int x=w.MinXZ+14;x<w.MaxXZ-14;x+=2)
            for(int z=w.MinXZ+14;z<w.MaxXZ-14;z+=2){
                if(!Dry(x,z)||occupied[Index(x,z)]!=0)continue;
                for(int t=0;t<4;t++){
                    int u=east[t],v=north[t];
                    int d=4;
                    while(d<=13&&Dry(x+u*d,z+v*d))d++;
                    if(d>13||Abs(w.Top(x,z)-w.WaterTop(x+u*d,z+v*d))>5)continue;
                    int cx=x-u*21,cz=z-v*21;
                    if(!w.Inside(cx-30,cz-30)||!w.Inside(cx+30,cz+30)||!Dry(cx,cz))continue;
                    var centre=new Place(cx,w.Top(cx,cz),cz);
                    if(Villages.Exists(p=>p.Distance(centre)<98)||Array.Exists(plan.Sites,p=>p.At(w).Distance(centre)<93))continue;
                    int lo=(int)w.Top(x,z),hi=lo;
                    bool ok=true;
                    for(int a=-4;a<=4&&ok;a++)for(int b=-3;b<=3;b++){
                        int i=x+v*a+u*b,j=z-u*a+v*b;
                        if(!Dry(i,j)||occupied[Index(i,j)]!=0||Roads[Index(i,j)]>40||field.Map.Protected(i,j)||w.HasEdits(i,j)){ok=false;break;}
                        lo=Min(lo,(int)w.Top(i,j));hi=Max(hi,(int)w.Top(i,j));
                        if(hi-lo>1){ok=false;break;}
                    }
                    if(!ok)continue;
                    for(int b=4;b<=21;b++){
                        int i=x-u*b,j=z-v*b;
                        if(!Dry(i,j)||w.HasEdits(i,j)||field.Map.Protected(i,j)||Abs(w.Top(i,j)-w.Top(i+u,j+v))>1){ok=false;break;}
                    }
                    if(!ok||occupied[Index(cx,cz)]!=0)continue;
                    int plain=0;
                    for(int i=-18;i<=18;i+=6)for(int j=-18;j<=18;j+=6)
                        if(Dry(cx+i,cz+j)&&Abs(w.Top(cx+i,cz+j)-centre.Y)<=2)plain++;
                    if(plain>=18)banks.Add((plain-d*2-H(x,z,178)*4-Abs(hi-centre.Y)*1.65,x,z,t,lo,hi,cx,cz));
                }
            }
            banks.Sort((a,b)=>a.rank!=b.rank?b.rank.CompareTo(a.rank):a.x!=b.x?a.x.CompareTo(b.x):a.z!=b.z?a.z.CompareTo(b.z):a.t.CompareTo(b.t));
            foreach(var b in banks){
                var hub=new Place(b.cx,w.Top(b.cx,b.cz),b.cz);
                if(Villages.Exists(p=>p.Distance(hub)<98))continue;
                int u=east[b.t],v=north[b.t];
                field.Map.Register(new Barrier(b.x,b.z,u==0?9:7,u==0?7:9,b.lo,9+b.hi-b.lo));
                Objects.Add(new Landmark("valley_pump",b.x,b.hi,b.z,b.t,1,false));Buildings++;
                Reserve(b.x,b.z,u==0?6:5,u==0?5:6);
                for(int i=4;i<=21;i++)for(int a=-1;a<=1;a++){
                    int x=b.x-u*i+v*a,z=b.z-v*i-u*a;
                    if(!Dry(x,z)||field.Map.Protected(x,z)||Abs(w.Top(x,z)-w.Top(x-v*a,z+u*a))>1)continue;
                    int k=Index(x,z);Roads[k]=Max(Roads[k],(byte)(a==0?232:137));
                }
                Villages.Add(hub);
                if(--budget<=0)break;
            }
        }

        void ExpandTown(CampPlan plan,Place hub){
            int cx=hub.I,cz=hub.J,pattern=unchecked(cx*71+cz*311+w.LandscapeSeed);
            int extent=37+(int)(H(cx,cz,816)*11);
            const int R=51,N=2*R+1;
            int Id(int x,int z)=>(z-cz+R)*N+x-cx+R;
            int X(int i)=>cx+i%N-R;
            int Z(int i)=>cz+i/N-R;
            // Trace parcels back to the square along dry steps. Reuse a painted
            // connection where possible instead of paving a whole square grid.
            var parent=new int[N*N];
            Array.Fill(parent,-1);
            int start=Id(cx,cz);
            if(!Dry(cx,cz)||field.Map.Protected(cx,cz))return;
            parent[start]=start;
            var queue=new Queue<int>();
            queue.Enqueue(start);
            int[] step=(pattern&1)==0?new[]{1,-1,N,-N}:new[]{N,-N,1,-1};
            while(queue.Count>0){
                int i=queue.Dequeue(),x=X(i),z=Z(i);
                foreach(int delta in step){
                    int j=i+delta;
                    if(parent[j]>=0)continue;
                    int a=X(j),b=Z(j);
                    if(Abs(a-cx)>R-1||Abs(b-cz)>R-1||!Dry(a,b)||Abs(w.Top(a,b)-w.Top(x,z))>1||
                        w.HasEdits(a,b)||field.Map.Protected(a,b)||Scorch[Index(a,b)]>213)continue;
                    parent[j]=i;queue.Enqueue(j);
                }
            }

            void Paint(int x,int z,int strength){
                if(!Dry(x,z)||w.HasEdits(x,z)||field.Map.Protected(x,z))return;
                int k=Index(x,z);
                int age=(int)(strength*(1-Scorch[k]/330.0)*(.85+.15*H(x,z,767)));
                Roads[k]=Max(Roads[k],(byte)age);
            }
            // Hard surface breaks off at the waterline and at changes of level.
            for(int dz=-7;dz<=7;dz++)for(int dx=-7;dx<=7;dx++){
                int x=cx+dx,z=cz+dz;
                if(parent[Id(x,z)]<0||w.Top(x,z)!=hub.Y||Abs(dx)+Abs(dz)>12)continue;
                Paint(x,z,Max(Abs(dx),Abs(dz))<7?230:128);
            }
            bool Access(int i,bool draw){
                for(;i!=start;i=parent[i]){
                    int x=X(i),z=Z(i);
                    if(field.Map.Protected(x,z))return false;
                    if(!draw)continue;
                    Paint(x,z,255);
                    foreach(int d in step){
                        int a=X(i+d),b=Z(i+d);
                        if(parent[i+d]>=0&&Abs(w.Top(a,b)-w.Top(x,z))<=1)Paint(a,b,174);
                    }
                }
                return true;
            }
            // Find a compact footprint on one terrace. Buildings with masonry
            // retaining courses can straddle one step, vehicle wrecks cannot.
            bool PlaceLot(string name,int width,int depth,int height,int targetX,int targetZ,int spread,int minR,int maxR){
                bool pump=name=="pump",gun=name=="battery",tank=name=="tank",square=name=="fountain";
                double best=double.MaxValue;
                int px=0,pz=0,py=0,pt=0,door=-1,baseY=0;
                int stride=spread>14?2:1;
                for(int dz=Max(-extent,targetZ-spread);dz<=Min(extent,targetZ+spread);dz+=stride)
                for(int dx=Max(-extent,targetX-spread);dx<=Min(extent,targetX+spread);dx+=stride){
                    int x=cx+dx,z=cz+dz;
                    double r=Sqrt(dx*dx+dz*dz);
                    if(r<minR||r>maxR||parent[Id(x,z)]<0||occupied[Index(x,z)]!=0)continue;
                    if(!square&&Roads[Index(x,z)]>30)continue;
                    if(Array.Exists(plan.Sites,s=>Abs(s.X-x)+Abs(s.Z-z)<63))continue;
                    int t=Abs(dx)>Abs(dz)?(dx>0?3:1):(dz>0?2:0);
                    int shore=99;
                    if(pump){
                        for(int j=0;j<4;j++)for(int d=4;d<=13;d++){
                            int a=x+(j==1?d:j==3?-d:0),b=z+(j==0?d:j==2?-d:0);
                            if(!w.Inside(a,b)||w.WaterTop(a,b)==Column.Dry)continue;
                            if(d<shore&&Abs(w.WaterTop(a,b)-w.Top(x,z))<=4){shore=d;t=j;}
                            break;
                        }
                        if(shore==99)continue;
                    }
                    int rx=(t%2==0?width:depth)/2,rz=(t%2==0?depth:width)/2;
                    int gateX=x+(t==1?1:t==3?-1:0)*(rx+2)*(pump?-1:1);
                    int gateZ=z+(t==0?1:t==2?-1:0)*(rz+2)*(pump?-1:1);
                    if(Abs(gateX-cx)>=R||Abs(gateZ-cz)>=R)continue;
                    int entry=Id(gateX,gateZ);
                    if(parent[entry]<0)continue;
                    int lo=(int)w.Top(x,z),hi=lo;
                    bool ok=true;
                    for(int a=x-rx;a<=x+rx&&ok;a++)for(int b=z-rz;b<=z+rz;b++){
                        if(!Dry(a,b)||occupied[Index(a,b)]!=0||w.HasEdits(a,b)||field.Map.Protected(a,b)||
                            !square&&Roads[Index(a,b)]>45){ok=false;break;}
                        int y=(int)w.Top(a,b);lo=Min(lo,y);hi=Max(hi,y);
                        if(hi-lo>(tank?0:1)){ok=false;break;}
                    }
                    if(!ok||Abs(hi-w.Top(gateX,gateZ))>1||!Access(entry,false))continue;
                    if(square&&Abs(hi-hub.Y)>1)continue;
                    // Do not sever the surveyed approach with its own new building.
                    for(int i=entry;i!=start;i=parent[i])
                        if(Abs(X(i)-x)<=rx&&Abs(Z(i)-z)<=rz){ok=false;break;}
                    if(!ok)continue;
                    double score=H(x,z,439)*3+(hi-lo)*3.2;
                    if(pump)score+=shore*2+.125*r;
                    else if(name=="tower"||gun)score+=Abs(r-(gun?extent-5:24))-Min(6,hi-hub.Y)*1.82;
                    else score+=Abs(dx-targetX)+Abs(dz-targetZ);
                    if(score>=best)continue;
                    best=score;px=x;pz=z;py=hi;pt=t;door=entry;baseY=lo;
                }
                if(door<0)return false;
                if(gun)pt=(pt+2)%4;
                int sx=pt%2==0?width:depth,sz=pt%2==0?depth:width;
                int damage=((pattern&1)==0?px-cx:pz-cz)*((pattern&2)==0?1:-1)+pattern%9;
                if(name=="tenement"&&damage>0){name="breach";height=10;}
                if(name=="tenement"&&H(px,pz,266)<.48){name="arcade";height=8;}
                if(name=="breach"&&H(px,pz,517)<.52){name="mill";height=7;}
                if(name=="cottage"&&H(px,pz,583)<.46){name="barn";height=5;}
                string id=tank?"ruin.tank":"valley_"+name;
                field.Map.Register(new Barrier(px,pz,sx,sz,baseY,height+py-baseY));
                Objects.Add(new Landmark(id,px,py,pz,pt,1,false));
                if(tank)Wrecks++;else Buildings++;
                Reserve(px,pz,sx/2+2,sz/2+2);
                Access(door,true);
                // Old paths connect the entrances instead of dying on grass.
                if(!square&&!tank)for(int side=-sx/2-1;side<=sx/2+1;side++)for(int n=-sz/2-1;n<=sz/2+1;n++){
                    if(Abs(side)<=sx/2&&Abs(n)<=sz/2)continue;
                    int a=px+side,b=pz+n;
                    if(!Dry(a,b)||Abs(w.Top(a,b)-py)>1)continue;
                    bool front=pt==0?n>sz/2:pt==2?n< -sz/2:pt==1?side>sx/2:side< -sx/2;
                    Paint(a,b,front?186:68);
                }
                // Blast staining fans out from the facade, fading before
                // the next lot. No extra digging, resources or speed modifiers.
                if(tank||gun||name=="breach"||name=="mill"||(name=="cottage"||name=="barn")&&damage>0){
                    int radius=tank?6:9;
                    for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                        int a=px+i+(pt==1?2:pt==3?-2:0),b=pz+j+(pt==0?2:pt==2?-2:0);
                        if(!Dry(a,b))continue;
                        double f=1.29-Sqrt(i*i+j*j)/radius-.36*H(a,b,529);
                        int k=Index(a,b);
                        Scorch[k]=Max(Scorch[k],(byte)(Min(1,Max(0,f))*(tank?245:210)));
                    }
                }
                return true;
            }
            // Keep a lane across the square. Waterfront and ridge sites are
            // optional. Rows along the busier axis thin into outlying cottages.
            int sign=(pattern&2)==0?1:-1;
            PlaceLot("fountain",5,5,3,4*sign,4,6,4,7);
            if(!Objects.Exists(o=>o.Model=="valley_pump"&&Abs(cx-o.X)+Abs(cz-o.Z)<50))
                PlaceLot("pump",9,7,9,0,0,extent,12,extent);
            if((pattern&24)!=24)PlaceLot("tower",5,5,12,0,0,31,16,30);
            int count=0,limit=5+(int)(H(cx,cz,308)*4);
            foreach(int d in new[]{13,25,36})foreach(int u in new[]{-1,1})foreach(int v in new[]{1,-1}){
                int x=sign*u*d,z=v*(d==25?17:10);
                if((pattern&1)!=0)(x,z)=(z,x);
                if(count<limit&&PlaceLot("tenement",11,7,12,x,z,8,11,extent-3))count++;
            }
            if((pattern&4)==0||count>=7)PlaceLot("battery",7,7,3,0,0,extent,27,extent);
            if((pattern&32)!=0||count>=6)PlaceLot("tank",3,5,2,sign*11,-9,14,8,25);
            int homes=0;
            for(int j=0;j<14&&homes<Max(4,11-count);j++){
                double angle=j*2.39996+H(cx,cz,178)*6.28;
                int r=j%3==0?21:extent-6;
                if(PlaceLot("cottage",8,5,6,Place.Cell(r*Cos(angle)),Place.Cell(r*Sin(angle)),8,16,extent))homes++;
            }
        }
    }
}
