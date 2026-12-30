using UnityEngine;
using static UnityEngine.Mathf;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        void Flag(float x,float y,float z,float h){
            B(x,y,z,.12f,h,.12f,steel);B(x,y+h,z,.18f,.19f,.18f,yellow);
            for(int k=0;k<4;k++){
                float b=y+h-1.02f-.07f*(k%3);
                B(x+.22f+.4f*k,b,z+.11f*(k%3),.42f,.93f,.13f,red);
                B(x+.22f+.4f*k,b+.2f,z+.11f*(k%3),.43f,.14f,.14f,ivory);
            }
        }
        void Dish(float x,float y,float z,float r){
            B(x,y,z,.48f,.85f,.48f,coal);
            var rot=Quaternion.Euler(-41,34,0);
            var o=P(x,y+.95f,z);
            for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++){
                int d=i*i+j*j;if(d>10)continue;
                Block(o+rot*P(i*.28f,j*.28f,d*.031f)*r,P(.281f,.281f,.18f)*r,rot,d>7?edge:ivory);
            }
            Beam(o,o+rot*Vector3.forward*r,.095f,steel);
            Block(o+rot*Vector3.forward*r,P(.29f,.29f,.29f),rot,red);
        }
        void Command(){
            // Radio room, wraparound chart windows and covered briefing steps.
            B(-.5f,0,-.55f,6.4f,3.12f,5.2f,olive);
            B(-.5f,0,-.55f,6.7f,.52f,5.43f,stone);
            foreach(int s in new[]{-1,1}){
                B(-.5f+s*3.12f,.42f,2,.33f,2.66f,.38f,moss);
                Pane(-.5f+s*3.23f,1.23f,-.62f,3.7f,1.13f,4,s*90);
            }
            Pane(-2.12f,1.09f,2.08f,2.14f,1.22f,2);
            Pane(1.73f,1.24f,2.08f,1.1f,.98f,1);
            Door(.13f,2.14f,moss);
            B(-.5f,3,-.54f,6.96f,.25f,5.78f,coal);
            B(-.5f,3.25f,-.54f,6.6f,.27f,5.43f,sage);
            for(int k=0;k<3;k++)B(.1f,0,3.54f-.39f*k,2.59f,.14f*(k+1),.405f,cement);
            foreach(int s in new[]{-1,1})B(.1f+s*1.28f,0,3.4f,.16f,2.62f,.16f,steel);
            B(.1f,2.62f,2.96f,3.13f,.16f,1.71f,khaki);
            B(.1f,2.71f,3.83f,3.2f,.22f,.14f,ivory);
            B(.1f,2.74f,3.89f,1.1f,.48f,.11f,red);
            for(int s=-1;s<=1;s+=2)Beam(P(.1f,3.14f,3.94f),P(.1f+s*.33f,2.86f,3.94f),.096f,ivory);
            B(3.35f,0,-1.5f,1.23f,1.86f,2.68f,steel);
            Vent(3.35f,1.86f,-1.5f,1.16f);
            Crate(-2.75f,0,3.1f);
            if(tier==1){
                Flag(-3,3.52f,.97f,3.6f);
                B(1.28f,3.52f,-1.24f,2.46f,.74f,2.63f,moss);
                B(1.28f,4.26f,-1.24f,2.56f,.17f,2.75f,steel);
                Dish(1.22f,4.43f,-1.27f,1.31f);
                Vent(-2,3.52f,-2,1.25f);
                Rank(-.88f,3.52f,.81f);
            }else CommandTower();
        }
        void Hut(float x,float y,float z,float width,float length,int color){
            // Section through a corrugated barrel vault. Ribs span the whole shelter.
            float r=width*.5f;
            B(x,y,z,width,1.54f,length,color);
            for(int i=0;i<6;i++){
                float a=(i+.5f)/6;
                float span=width*Sqrt(1-a*a);
                B(x,y+1.54f+i*.36f,z,span,.361f,length,color);
                foreach(int s in new[]{-1,1})
                    B(x+s*span*.46f,y+1.54f+i*.36f,z,.09f,.38f,length+.035f,khaki);
            }
            for(int k=0;k<5;k++){
                float d=z+(k-2)*(length-.17f)/4;
                for(int i=0;i<6;i++){
                    float a=(i+.5f)/6;
                    float span=width*Sqrt(1-a*a);
                    foreach(int s in new[]{-1,1}){
                        float px=x+s*(span*.5f-.1f);
                        B(px,y+1.52f+i*.36f,d,.31f,.46f,.145f,moss);
                        if(i==0)B(x+s*r,y,d,.13f,1.64f,.145f,moss);
                        if(i==5)B(x,y+3.69f,d,span,.09f,.145f,moss);
                    }
                }
            }
            Door(x,z+length*.5f+.03f,olive);
            foreach(int s in new[]{-1,1}){
                Pane(x+s*(r-.6f),y+.8f,z+length*.5f,.65f,.59f,1);
                for(int k=-1;k<=1;k++)Pane(x+s*r,y+.64f,z+k*length*.24f,.85f,.61f,2,s*90);
            }
            B(x,y+2.47f,z+length*.5f,1.2f,.51f,.12f,moss);
            for(int k=-1;k<=1;k++)B(x+k*.27f,y+2.57f,z+length*.5f+.08f,.14f,.31f,.06f,ivory);
        }
        void Quarters(){
            if(tier>1){Billets();return;}
            Hut(-.72f,0,-.66f,5.5f,6.45f,canvas);
            B(2.93f,0,-.54f,1.3f,.18f,5.4f,wood);
            for(int k=0;k<3;k++)Crate(2.94f,.19f,-2.54f+k*1.19f);
            B(2.95f,.16f,1.3f,.96f,.44f,2.05f,olive);
            B(2.95f,.6f,1.3f,1.05f,.12f,2.12f,sage);
            B(-.72f,0,3.12f,2,.13f,1.07f,pine);
            Vent(-.72f,3.7f,-1.57f,1.35f);
        }
        void Stack(float x,float z,float h){
            B(x,0,z,1.23f,2.15f,1.23f,brick);
            B(x,2,z,.84f,h-2,.84f,brick);
            for(int k=0;k<2;k++)B(x,h-.93f-k*.73f,z,.87f,.32f,.87f,ivory);
            B(x,h-.3f,z,1,.34f,1,steel);B(x,h+.04f,z,.7f,.012f,.7f,black);
        }
        void Shed(float x,float z,float w,float d,float h,int teeth){
            B(x,0,z,w,h,d,blue);
            B(x,0,z,w+.1f,.53f,d+.1f,stone);
            B(x,h,z,w+.28f,.19f,d+.27f,coal);
            for(int i=0;i<teeth;i++){
                float depth=d/teeth;
                float start=z-d*.5f+i*depth;
                for(int k=0;k<5;k++)
                    B(x,h+.19f,start+depth*(k+.5f)/5,w+.14f,.22f+k*.21f,depth/5+.01f,steel);
                Pane(x,h+.38f,start+depth,w-.2f,.67f,5);
            }
            foreach(int s in new[]{-1,1}){
                for(int k=-1;k<=1;k++)B(x+s*w*.5f,0,z+k*(d-.21f)*.5f,.27f,h,.24f,edge);
                Pane(x+s*w*.5f,h-1.1f,z,d-.7f,.62f,5,s*90);
            }
        }
        void Bay(float x,float z,float h){
            B(x,0,z,3.59f,h,.25f,black);
            for(int k=0;k<4;k++)B(x,h-.22f*(k+1),z+.17f,3.36f,.19f,.18f,edge);
            foreach(int s in new[]{-1,1}){
                B(x+s*1.78f,0,z+.21f,.23f,h,.45f,yellow);
                B(x+s*.96f,.03f,z+1.18f,.15f,.09f,2.28f,steel);
            }
            Stripes(x,h-.1f,z+.39f,10);
            B(x,.04f,z+.73f,2.24f,.38f,1.11f,coal);
            B(x,.42f,z+.73f,1.88f,.47f,.86f,olive);
            Vent(x,.89f,z+.73f,1.43f);
        }
        void Arsenal(){
            if(tier>1){Foundry();return;}
            Shed(-.87f,-.72f,5.65f,5.31f,3.47f,2);
            Bay(-.86f,1.94f,2.85f);
            Stack(3,-2.44f,5.76f);
            B(2.84f,0,.3f,1.55f,1.64f,2.87f,steel);
            Vent(2.85f,1.64f,.39f,1.32f);
            Beam(P(2.77f,1.51f,-.95f),P(2.77f,3.26f,-.95f),.38f,coal);
            Beam(P(2.77f,3.26f,-.95f),P(2.77f,3.26f,-2.17f),.38f,coal);
            Crate(2.72f,0,2.69f,1.29f);
        }
    }
}
