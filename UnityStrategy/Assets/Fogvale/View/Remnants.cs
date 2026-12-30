using UnityEngine;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        // Mesh dimensions match the static hulls in Aftermath.Fragment.
        internal Mesh Remnant(string model){
            const int ash=0x393431,oxide=0x88422a,soot=0x272627,plaster=0xb1a38a;
            if(model=="ruin.house"||model=="ruin.wall"){
                bool house=model=="ruin.house";
                float z=house?-2:0;
                if(house){
                    B(0,-1,0,6.9f,1.16f,4.9f,ash);
                    B(-3,.12f,0,.64f,2.24f,4.38f,brick);
                    B(-3,2.36f,-1,.63f,1.76f,2,plaster);
                    B(-1.8f,.12f,2,2.9f,.88f,.78f,brick);
                    B(2.69f,.14f,.6f,.82f,.82f,3.1f,stone);
                    B(-2.6f,4.05f,-1.4f,.64f,.86f,.68f,ash);
                    Beam(P(-3.2f,4.2f,-1.8f),P(1.86f,.11f,.95f),.27f,soot);
                    Beam(P(-2.6f,2.5f,1.16f),P(2.8f,.41f,1.6f),.22f,wood);
                    Beam(P(-1.4f,.21f,.42f),P(1.86f,.25f,1.35f),.33f,soot);
                }
                int r=house?3:2;
                for(int i=-r;i<=r;i++){
                    int rows=house?(i==0?1:i<0?8+i%2:5-i):1+(i+3)*3%5;
                    for(int k=0;k<rows;k++){
                        if(house&&i==-2&&(k==3||k==4))continue;
                        B(i,.45f*k,z,.99f,.44f,.72f,k==rows-1?ash:k%3==2?brick:plaster);
                    }
                    if(!house)B(i,-1,z,.98f,1,.74f,stone);
                }
            }else if(model=="ruin.tank"){
                B(0,.31f,0,2.64f,.94f,4.8f,moss);
                B(0,1.25f,0,2.4f,.22f,3.72f,oxide);
                foreach(int s in new[]{-1,1}){
                    B(s*1.16f,-.24f,0,.6f,1.22f,4.81f,soot);
                    for(int i=-2;i<=2;i++)B(s*1.43f,.12f,i*.86f,.18f,.58f,.52f,ash);
                    B(s*1.18f,1,-.62f,.59f,.1f,3.34f,oxide);
                }
                B(-.19f,1.38f,.24f,1.74f,.56f,1.97f,ash,22);
                B(-.26f,1.94f,.46f,.97f,.07f,.91f,soot,22);
                Beam(P(0,1.79f,.6f),P(1,1.28f,2.7f),.29f,coal);
                for(int j=-2;j<=2;j++)B(j*.33f,1.46f,-1.31f,.19f,.052f,.84f,soot);
            }else if(model=="ruin.truck"){
                B(0,.35f,0,2.46f,.56f,4.8f,soot);
                B(0,.91f,1.38f,2.41f,.45f,1.94f,oxide);
                B(0,1.36f,1.45f,2.16f,.6f,1.46f,ash);
                B(0,1.96f,1.39f,2.4f,.13f,1.69f,oxide,-11);
                foreach(int s in new[]{-1,1}){
                    B(s*1.1f,.91f,-1.04f,.16f,.52f,2.72f,wood);
                    foreach(int j in new[]{-1,1})B(s*1.18f,-.18f,j*1.49f,.5f,.98f,1,black);
                    Beam(P(s*1.1f,1.02f,-1.8f),P(s*.58f,1.96f,-1.3f),.14f,soot);
                }
            }else{
                B(.1f,0,0,.78f,.44f,.56f,stone,20);
                B(-.45f,0,-.2f,.46f,.32f,.46f,brick,-23);
                B(.42f,0,.36f,.43f,.25f,.39f,plaster);
                B(.13f,.41f,0,.52f,.15f,.37f,ash,-32);
            }
            return Bake(model);
        }
    }
}
