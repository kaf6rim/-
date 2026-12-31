using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fogvale {
    // Derive old pavement, cross streets and low debris from the same village centre.
    // No writes to terrain, roads, routing or the world's list of landmarks.
    public static class StreetPlan {
        static int Pattern(VoxelWorld w, Place p)=>unchecked(p.I*71+p.J*311+w.LandscapeSeed);
        // Positive values lie in the heavily damaged half of the district.
        internal static int Scar(int key,int dx,int dz)=>((key&1)==0?dx:dz)*((key&2)==0?1:-1)+key%9;
        public static Color32 Pavement(VoxelWorld w,Place p,int dx,int dz,int road){
            int key=Pattern(w,p);
            float r=Mathf.Sqrt(dx*dx+dz*dz);
            float damage=Mathf.InverseLerp(-9,10,Scar(key,dx,dz));
            // Age nearby slabs together. Chip the kerbs first and keep the
            // crossing readable even at the most damaged end of the avenue.
            float fleck=Mathf.PerlinNoise((dx+64+(key&127))*.21f,(dz+64+((key>>8)&127))*.21f);
            float core=Mathf.Clamp01((28-r+(fleck-.5f)*6)/8);
            int along=(key&1)==0?dx:dz,across=(key&1)==0?dz:dx;
            float axis=Mathf.Min(Mathf.Abs(across),Mathf.Abs(along)+(across*((key&2)==0?1:-1)<0?0:Mathf.Max(0,Mathf.Abs(across)-8)));
            float boulevard=Mathf.Clamp01(1-axis*.241f)*Mathf.Clamp01((22-r)/5);
            float wear=damage*Mathf.InverseLerp(.37f,.73f,fleck)*Mathf.InverseLerp(3,11,r);
            float lane=Mathf.Max(road/255f,boulevard);
            lane*=1-wear*Mathf.Lerp(.26f,.94f,1-lane);
            bool cross=axis<2.2f&&r>4&&r<7&&wear<.29f;
            return new Color32((byte)(lane*core*255),(byte)(core*255),(byte)(boulevard*255),
                (byte)(cross?(Math.Abs(dx)>Math.Abs(dz)?85:170):0));
        }
        public static IEnumerable<Landmark> Edges(Army army){
            var w=army.World;
            foreach(var centre in army.Scene.Villages){
                int key=Pattern(w,centre);
                var rnd=new System.Random(key);
                var occupied=new HashSet<(int,int)>();
                Landmark? Piece(string id,int x,int z,int turn,int rx,int rz){
                    x+=centre.I;z+=centre.J;
                    if(turn%2!=0)(rx,rz)=(rz,rx);
                    if(!w.Inside(x-rx,z-rz)||!w.Inside(x+rx,z+rz))return null;
                    int y=(int)w.Top(x,z);
                    for(int i=x-rx;i<=x+rx;i++)for(int j=z-rz;j<=z+rz;j++)
                        if(occupied.Contains((i,j))||army.Map.Protected(i,j)||w.Top(i,j)!=y||w.WaterTop(i,j)>y||w.HasEdits(i,j))return null;
                    for(int i=x-rx;i<=x+rx;i++)for(int j=z-rz;j<=z+rz;j++)occupied.Add((i,j));
                    return new Landmark(id=="rubble"?"ruin.rubble":"street_"+id,x,y,z,turn,1,true);
                }
                bool ByStreet(int dx,int dz)=>Pavement(w,centre,dx,dz,0).b>90;
                for(int i=0;i<4;i++){
                    int sx=(i&1)==0?1:-1,sz=(i&2)==0?1:-1;
                    if(i==0&&Piece("cover",sx*2,sz*2,0,1,1) is Landmark cover)yield return cover;
                    if(Piece("cellar",sx*rnd.Next(7,13),sz*rnd.Next(7,12),rnd.Next(4),2,2) is Landmark cellar)yield return cellar;
                    for(int j=5;j<19;j+=3){
                        if(ByStreet(sx*j,sz)&&rnd.Next(4)!=0&&Piece("curb",sx*j,sz*3,sz==1?0:2,1,1) is Landmark curb)yield return curb;
                        if(ByStreet(sx,sz*j)&&rnd.Next(4)!=0&&Piece("curb",sx*3,sz*j,sx==1?3:1,1,1) is Landmark edge)yield return edge;
                    }
                    int lead=rnd.Next(7,15);
                    if(ByStreet(sx*lead,sz)&&Piece("lamp",sx*lead,sz*5,rnd.Next(2)*2,2,1) is Landmark fallen)yield return fallen;
                    else if(ByStreet(sx,sz*lead)&&Piece("lamp",sx*5,sz*lead,rnd.Next(2)*2+1,2,1) is Landmark post)yield return post;
                    // Fragments spill from a missing kerb, leaving the junction
                    // and the through lane open. The quiet side has fewer groups.
                    bool heavy=Scar(key,sx*12,sz*12)>0;
                    int drop=rnd.Next(6,16);
                    for(int j=0;j<(heavy?5:2);j++){
                        int dx=sx*(drop+rnd.Next(-2,4)),dz=sz*rnd.Next(4,9);
                        if((key&1)!=0)(dx,dz)=(dz,dx);
                        if(Piece("scatter",dx,dz,rnd.Next(4),1,1) is Landmark fragments)yield return fragments;
                    }
                }
                // Use the existing lots' facing, without adding new obstacles.
                // Follow one flank out to its first free apron, then fan debris
                // towards the street. No free footing means no decoration.
                foreach(var lot in army.Scene.Objects){
                    if(lot.Small||lot.Tree!=null)continue;
                    int dx=lot.X-centre.I,dz=lot.Z-centre.J;
                    if(dx*dx+dz*dz>27*27||!(lot.Model=="hall"||lot.Model=="forge"||lot.Model=="library"||lot.Model=="hq"))continue;
                    bool heavy=Scar(key,dx,dz)>0;
                    int sx=(lot.Turns&1)==0?0:lot.Turns==1?1:-1;
                    int sz=(lot.Turns&1)!=0?0:lot.Turns==0?1:-1;
                    int edge=1;
                    while(edge<9&&army.Map.Protected(lot.X+sx*edge,lot.Z+sz*edge))edge++;
                    int flank=rnd.Next(2)==0?1:-1;
                    for(int j=0;j<(heavy?7:3);j++){
                        int offset=flank*rnd.Next(2,7),distance=edge+1+rnd.Next(heavy?5:2);
                        int x=dx+sx*distance+sz*offset,z=dz+sz*distance-sx*offset;
                        if(ByStreet(x,z))continue;
                        if(Piece(j<2?"rubble":"scatter",x,z,rnd.Next(4),1,1) is Landmark broken)yield return broken;
                    }
                }
            }
        }
    }
}
