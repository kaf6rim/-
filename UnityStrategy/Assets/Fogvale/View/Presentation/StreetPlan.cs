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
            int x=p.I+dx,z=p.J+dz;
            var col=w.Original(x,z);
            if(col.Water!=Column.Dry)return default;
            float square=Mathf.Max(Mathf.Abs(across),Mathf.Abs(along));
            float apron=Mathf.Clamp01((7.5f-square)*.86f)*Mathf.Clamp01((13-Mathf.Abs(across)-Mathf.Abs(along))*.8f);
            if(col.Base!=(int)p.Y)apron=0;
            float boulevard=Mathf.Max(apron*.9f,.83f*Mathf.Clamp01((road-90)/96f)*Mathf.Clamp01((r-6)*.65f));
            float wear=damage*Mathf.InverseLerp(.37f,.73f,fleck)*Mathf.InverseLerp(3,11,r);
            float lane=Mathf.Max(road/255f,boulevard);
            // Chipped shoulders and paving only on road-connected dry ground.
            // Keep the square legible, with a warmer, weedier surface at its edges.
            if(road>0&&square>7)lane=Mathf.Max(lane,Mathf.SmoothStep(0,.71f,road/150f));
            lane*=1-wear*Mathf.Lerp(.26f,.94f,1-lane);
            bool cross=Math.Min(Math.Abs(dx),Math.Abs(dz))<=2&&square==7&&road>90&&wear<.29f;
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
                    return new Landmark(id=="rubble"?"ruin.rubble":id=="yard"?"valley_yard":"street_"+id,x,y,z,turn,1,true);
                }
                bool ByStreet(int dx,int dz){
                    int x=centre.I+dx,z=centre.J+dz;
                    return w.Inside(x,z)&&army.Scene.Roads[(z-w.MinXZ)*w.Size+x-w.MinXZ]>76;
                }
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
                    if(dx*dx+dz*dz>48*48||!(lot.Model.StartsWith("valley_")||lot.Model=="hall"||lot.Model=="forge"||lot.Model=="library"||lot.Model=="hq"))continue;
                    bool heavy=Scar(key,dx,dz)>0;
                    if(lot.Model=="valley_fountain")continue;
                    int sx=(lot.Turns&1)==0?0:lot.Turns==1?1:-1;
                    int sz=(lot.Turns&1)!=0?0:lot.Turns==0?1:-1;
                    int edge=1;
                    while(edge<9&&army.Map.Protected(lot.X+sx*edge,lot.Z+sz*edge))edge++;
                    int flank=rnd.Next(2)==0?1:-1;
                    // Broken fences and limestone flags at the rear of the row.
                    if(lot.Model.StartsWith("valley_")){
                        int d=4;
                        while(d<9&&army.Map.Protected(lot.X-sx*d,lot.Z-sz*d))d++;
                        int x=dx-sx*(d+1),z=dz-sz*(d+1);
                        if(rnd.Next(3)!=0&&!ByStreet(x,z)&&Piece("yard",x,z,lot.Turns,2,1) is Landmark yard)yield return yard;
                    }
                    // Spill material along the failed wall and back into the verge.
                    // Small terrace shelves get fragments instead of an entire flat yard.
                    if(lot.Model.StartsWith("valley_")){
                        for(int j=0;j<(heavy?10:4);j++){
                            int along=rnd.Next(-4,6),offset=flank*(5+rnd.Next(4));
                            int x=dx+sx*along+sz*offset,z=dz+sz*along-sx*offset;
                            if(ByStreet(x,z))continue;
                            if(Piece(j<3?"rubble":"scatter",x,z,rnd.Next(4),1,1) is Landmark spill)yield return spill;
                        }
                    }
                    for(int j=0;j<(heavy?7:3);j++){
                        int offset=flank*rnd.Next(2,7),distance=edge+1+rnd.Next(heavy?5:2);
                        int x=dx+sx*distance+sz*offset,z=dz+sz*distance-sx*offset;
                        if(ByStreet(x,z)&&j>=2)continue;
                        if(Piece(j<2?"rubble":"scatter",x,z,rnd.Next(4),1,1) is Landmark broken)yield return broken;
                    }
                }
            }
        }
    }
}
