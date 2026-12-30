using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fogvale {
    // Derive old pavement, cross streets and low debris from the same village centre.
    // No writes to terrain, roads, routing or the world's list of landmarks.
    internal static class StreetPlan {
        static int Pattern(VoxelWorld w, Place p)=>unchecked(p.I*71+p.J*311+w.LandscapeSeed);
        internal static Color32 Pavement(VoxelWorld w,Place p,int dx,int dz,int road){
            int key=Pattern(w,p);
            float r=Mathf.Sqrt(dx*dx+dz*dz);
            float core=Mathf.Clamp01((29-r)/7);
            int along=(key&1)==0?dx:dz,across=(key&1)==0?dz:dx;
            float axis=Mathf.Min(Mathf.Abs(across),Mathf.Abs(along)+(across*((key&2)==0?1:-1)<0?0:Mathf.Max(0,Mathf.Abs(across)-8)));
            float boulevard=Mathf.Clamp01(1-axis*.241f)*Mathf.Clamp01((22-r)/5);
            float lane=Mathf.Max(road*.00392f,boulevard);
            bool cross=axis<2.2f&&r>4&&r<7;
            return new Color32((byte)(lane*core*255),(byte)(core*255),(byte)(boulevard*255),
                (byte)(cross?(Math.Abs(dx)>Math.Abs(dz)?85:170):0));
        }
        internal static IEnumerable<Landmark> Edges(Army army){
            var w=army.World;
            foreach(var centre in army.Scene.Villages){
                var rnd=new System.Random(Pattern(w,centre));
                var occupied=new HashSet<(int,int)>();
                Landmark? Piece(string id,int x,int z,int turn,int rx,int rz){
                    x+=centre.I;z+=centre.J;
                    if(turn%2!=0)(rx,rz)=(rz,rx);
                    if(!w.Inside(x-rx,z-rz)||!w.Inside(x+rx,z+rz))return null;
                    int y=(int)w.Top(x,z);
                    for(int i=x-rx;i<=x+rx;i++)for(int j=z-rz;j<=z+rz;j++)
                        if(occupied.Contains((i,j))||army.Map.Protected(i,j)||w.Top(i,j)!=y||w.WaterTop(i,j)>y)return null;
                    for(int i=x-rx;i<=x+rx;i++)for(int j=z-rz;j<=z+rz;j++)occupied.Add((i,j));
                    return new Landmark("street_"+id,x,y,z,turn,1,true);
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
                    for(int j=0;j<9;j++)if(Piece("scatter",sx*rnd.Next(1,19),sz*rnd.Next(1,18),rnd.Next(4),1,1) is Landmark fragments)yield return fragments;
                }
            }
        }
    }
}
