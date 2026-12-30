using UnityEngine;
using static UnityEngine.Mathf;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        bool third=>tier==3;
        void Rank(float x,float y,float z){
            for(int k=-1;k<=1;k++)for(int s=-1;s<=1;s+=2)
                Beam(P(x,y+.06f,z-.24f+k*.46f),P(x+s*.81f,y+.06f,z+.13f+k*.46f),.22f,ivory,.106f);
        }
        void CommandTower(){
            // The field office becomes the podium. The third stage moves operations
            // above the signal room into a glazed lookout spanning the side wings.
            float x=third?.17f:-1.16f,z=third?-.36f:-.95f;
            float w=third?4.41f:3.89f,d=third?3.91f:3.37f,h=third?5.51f:4.12f;
            if(third){
                B(-.24f,3.52f,-.55f,6.9f,1.41f,5.53f,moss);
                foreach(int s in new[]{-1,1}){
                    B(s*3.19f,.29f,.22f,1.94f,4.58f,5.88f,stone);
                    B(s*3.19f,4.8f,.22f,2.04f,.39f,6.14f,olive);
                    Pane(s*3.19f,2.41f,3.22f,1.42f,.77f,2);
                    Pane(s*4.17f,3.26f,.02f,4.8f,.84f,5,90*s);
                    B(s*3.19f,1.34f,3.2f,1.81f,.26f,.26f,red);
                    B(s*3.19f,5.19f,.22f,2.14f,.14f,6.15f,steel);
                }
                B(0,4.93f,-.53f,6.24f,.4f,5.62f,steel);
                Rails(.1f,5.33f,2.25f,5.6f,ivory);
                Flag(-3.67f,5.33f,2.64f,3.05f);
                B(0,2.96f,2.84f,4.72f,.52f,1.88f,moss);
                B(0,3.48f,2.87f,4.8f,.12f,1.96f,ivory);
                B(0,3.14f,3.83f,2.03f,.49f,.14f,red);
                for(int i=-1;i<=1;i++)B(i*.39f,3.22f,3.92f,.21f,.33f,.086f,ivory);
            }else{
                B(3.17f,0,0,1.89f,3.52f,5.68f,moss);
                Pane(3.17f,1.6f,2.86f,1.37f,.85f,2);
                Pane(4.11f,1.63f,0,3.95f,.92f,4,90);
                B(3.17f,3.52f,.03f,2.13f,.24f,5.92f,steel);
                B(1.68f,3.52f,-.97f,1.06f,.24f,3.87f,steel);
                Dish(2.62f,3.76f,-.87f,1.37f);Rails(2.84f,3.76f,2.67f,2.6f,edge);
                Flag(-3.34f,3.52f,1.87f,4.51f);
                Rank(-.32f,3.53f,1.42f);
            }
            B(x,h-.6f,z,w,.84f,d,olive);
            B(x,h,z,w+.49f,.21f,d+.39f,ivory);
            B(x,h+.21f,z,w,1.43f,d,navy);
            foreach(int s in new[]{-1,1}){
                Pane(x,h+.39f,z+s*d*.5f,w-.29f,1.01f,5,s>0?0:180);
                Pane(x+s*w*.5f,h+.39f,z,d-.23f,1.01f,4,s*90);
            }
            B(x,h+1.64f,z,w+.67f,.28f,d+.72f,coal);
            B(x,h+1.92f,z,w+.53f,.18f,d+.53f,red);
            B(x,h+2.1f,z,w+.21f,.12f,d+.21f,olive);
            if(third){
                Dish(3.29f,5.33f,1.45f,1.06f);
                Rank(x,h+2.22f,z+.43f);
                Vent(x,h+2.22f,z-1.17f,1.89f);
                for(int s=-1;s<=1;s+=2){
                    B(x+s*1.84f,h+2.22f,z-1.58f,.11f,.84f,.11f,ivory);
                    B(x+s*1.84f,h+3.06f,z-1.58f,.17f,.19f,.17f,red);
                    B(s*3.21f,.54f,3.21f,1.46f,.37f,.15f,coal);
                    for(int k=-2;k<=2;k++)B(s*3.21f+k*.24f,.57f,3.31f,.11f,.31f,.08f,edge);
                }
            }else Rank(x,h+2.22f,z);
        }
        void Billets(){
            if(!third){
                foreach(int s in new[]{-1,1}){
                    Hut(s*2.09f,0,s*.34f-.61f,3.77f,6.48f,khaki);
                    B(s*2.09f,.04f,3.38f+s*.34f,1.97f,.13f,1.32f,wood);
                    Vent(s*2.09f,3.7f,-1.16f+s*.34f,1.09f);
                }
                B(0,.02f,-1,.49f,2.59f,5.93f,moss);
                Crate(.14f,0,3.01f,1.04f);
                return;
            }
            // Two-storey dormitory and transverse rear wing with an open gallery.
            B(0,0,-2.34f,7.72f,5.38f,3.35f,olive);
            B(-1.25f,0,.68f,5.14f,5.38f,3.21f,sage);
            B(-1.25f,0,.68f,5.29f,.46f,3.42f,stone);
            for(int j=0;j<2;j++){
                float y=.91f+j*2.67f;
                Pane(3.87f,y,-2.38f,2.65f,1.01f,3,90);
                Pane(-3.86f,y,-.8f,5.66f,1.01f,6,-90);
                Pane(1.36f,y,.69f,2.67f,1.01f,3,90);
                Pane(2.59f,y,-.63f,1.96f,1.01f,2);
                Pane(-2.17f,y,2.32f,2.38f,1.01f,3);
            }
            Door(.22f,2.35f,moss);
            B(.26f,2.73f,2.41f,1.39f,2.16f,.16f,moss);
            B(-1.17f,2.53f,3.09f,5.76f,.24f,1.64f,steel);
            Rails(-1.11f,2.77f,3.83f,5.48f,ivory);
            foreach(int i in new[]{-1,0,1})B(-1.21f+2.59f*i,0,3.69f,.19f,5.27f,.19f,moss);
            for(int j=0;j<9;j++){
                float z=3.47f-j*.394f;
                B(2.41f,0,z,1.46f,(j+1)*.308f,.41f,stone);
            }
            Beam(P(3.12f,.96f,3.68f),P(3.12f,3.55f,.03f),.12f,yellow);
            for(int j=0;j<3;j++)B(3.12f,.25f+j*1.19f,3.61f-j*1.69f,.11f,1.01f,.11f,steel);
            B(-1.36f,3.34f,3.89f,1.31f,.59f,.15f,moss);
            for(int k=-1;k<=1;k++)B(-1.36f+k*.29f,3.43f,3.98f,.14f,.39f,.06f,ivory);
            B(1.94f,2.53f,-.01f,2.32f,.24f,1.4f,steel);
            B(1.59f,2.53f,1.54f,.49f,.24f,2.32f,steel);
            B(-1.31f,5.28f,1.49f,5.69f,.24f,5.12f,moss);
            for(int k=0;k<5;k++){
                B(-1.31f,5.5f+.27f*k,1.27f,5.62f-.82f*k,.29f,5.15f,canvas);
                B(0,5.38f+.24f*k,-2.4f,8.23f,.26f,3.95f-.61f*k,khaki);
            }
            B(-1.31f,6.85f,1.24f,1.41f,.12f,5.32f,olive);
            foreach(int i in new[]{-1,1})Vent(-1.28f,6.97f,1.38f+i*1.53f,1.09f);
            Flag(2.1f,6.56f,-2.4f,1.95f);
        }
        void Foundry(){
            float h=third?5.38f:4.16f;
            float span=third?6.36f:5.46f;
            Shed(-.77f,-1.31f,span,5.09f,h,third?3:2);
            Bay(-1.22f,1.25f,h-.56f);
            Stack(3.29f,-3,third?8.41f:6.38f);
            if(third){
                Stack(3.29f,-1.28f,7.74f);
                B(3.14f,0,1.8f,1.77f,3.21f,3.99f,brick);
                Pane(3.12f,1.19f,3.81f,1.32f,.89f,2);
                B(3.09f,3.21f,1.8f,2.02f,.28f,4.28f,steel);
                Vent(3.15f,3.49f,1.74f,1.33f);
                Pane(-1.22f,4.29f,1.55f,4.25f,.64f,5);
                B(1.71f,0,2.06f,.92f,3.93f,1.77f,steel);
            }else{
                B(2.99f,0,-.33f,2.02f,2.87f,3.47f,blue);
                B(2.99f,2.87f,-.33f,2.24f,.17f,3.71f,steel);
                Door(2.99f,1.43f,olive);Crate(3.08f,0,3.17f,1.37f);
            }
            // Project a traveling bridge beyond the loading door.
            foreach(int s in new[]{-1,1}){
                float x=-1.22f+s*2.29f;
                B(x,0,3.72f,.34f,h,.34f,yellow);
                B(x,0,3.72f,.68f,.59f,.7f,stone);
                B(x,h,2.51f,.46f,.29f,3.18f,steel);
                Beam(P(x,h-1,3.72f),P(x,h,2.52f),.23f,yellow);
            }
            B(-1.22f,h,3.58f,5.07f,.49f,.61f,yellow);
            B(-1.69f,h-.24f,3.59f,.94f,.86f,.83f,coal);
            Beam(P(-1.7f,h,3.53f),P(-1.7f,h-1.29f,3.53f),.096f,steel);
            B(-1.7f,h-1.42f,3.53f,.42f,.32f,.38f,red);
            if(third){
                B(-1.19f,h+.49f,3.57f,5.15f,.13f,.96f,steel);
                Rails(-1.19f,h+.62f,3.87f,5.02f,ivory);
                B(.69f,0,-.82f,.67f,5.71f,4.91f,coal);
            }
        }
    }
}
