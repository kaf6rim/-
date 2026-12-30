using UnityEngine;
using static UnityEngine.Mathf;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        void Pit(){
            float h=third?6.8f:5.53f;
            float floor=h*.55f;
            Headframe(-1.81f,-1.63f,h,3.47f);
            B(-1.81f,.05f,-1.63f,2.24f,.16f,1.83f,black);
            B(-1.81f,.16f,-1.63f,1.77f,floor+.23f,1.43f,brick);
            Stripes(-1.81f,floor,-.86f,4);
            B(-1.81f,floor+.29f,-1.63f,1.91f,.14f,1.89f,steel);
            Beam(P(-1.61f,floor*.68f,-1.41f),P(.92f,floor+1.19f,-1.41f),.22f,coal);
            Hopper(2.92f,.27f,2.83f);B(2.92f,0,2.83f,2.09f,.33f,2.16f,steel);
            foreach(int i in new[]{-1,1}){
                B(2.13f+1.16f*i,0,-1.94f,.39f,h*.73f,.42f,steel);
                B(2.13f+1.16f*i,0,.09f,.42f,h*.73f,.42f,steel);
            }
            B(2.11f,floor,-.93f,3.57f,.38f,3.35f,steel);
            Rails(2.11f,floor+.38f,.68f,3.46f,yellow);
            Hopper(2.19f,floor+.38f,-1.29f);
            Belt(P(-1.57f,floor+.44f,-1.26f),P(1.74f,floor+1.71f,-1.26f));
            Belt(P(2.28f,floor,.16f),P(2.94f,2.04f,2.79f));
            Ore(-2.69f,.03f,2.21f);
            if(third){
                B(-1.81f,h-.51f,-1.61f,4.18f,.25f,2.41f,steel);
                Rails(-1.81f,h-.26f,-.51f,4.08f,yellow);
                B(-1.81f,h+1.75f,-1.61f,4.43f,.28f,2.68f,blue);
                foreach(int s in new[]{-1,1}){
                    B(-1.81f+s*1.77f,h-.26f,-1.27f,.19f,2.11f,.19f,steel);
                    B(2.12f+s*1.41f,0,-2.97f,.43f,floor+2.38f,.44f,coal);
                }
                B(-1.84f,0,1.85f,3.97f,3.16f,3.41f,blue);
                Pane(-1.88f,1.03f,3.57f,2.97f,1.22f,4);
                Door(-.91f,3.68f,blue);
                B(-1.84f,3.16f,1.85f,4.27f,.24f,3.69f,steel);
                Vent(-1.83f,3.4f,1.92f,2.71f);
                B(2.12f,floor+2.11f,-2.23f,3.34f,.25f,1.97f,yellow);
            }else{
                B(-.57f,0,2.51f,1.75f,1.81f,2.68f,blue);
                Vent(-.56f,1.81f,2.55f,1.52f);
            }
        }
        void Stores(){
            if(!third){
                Store(-1.17f,-.83f,5.61f,5.87f,4.17f,true);
                B(2.97f,0,-.89f,2.29f,.36f,5.91f,stone);
                for(int j=0;j<3;j++)for(int k=0;k<=j%2+1;k++)Crate(2.94f,.36f+k*1.37f,-2.81f+j*1.77f,1.51f);
                B(-1.1f,.14f,2.98f,5.85f,.29f,1.93f,steel);
                Stripes(-1.23f,.08f,3.96f,11);
                Hopper(2.88f,0,3.02f);Crate(-2.71f,.43f,2.91f,1.48f);
                foreach(int s in new[]{-1,1})B(-1.24f+2.57f*s,.42f,3.55f,.26f,2.78f,.26f,coal);
                B(-1.19f,3.18f,2.99f,5.81f,.23f,2.28f,brick);
                return;
            }
            foreach(int s in new[]{-1,1}){
                Store(s*2.08f,-1.26f,3.99f,5.47f,5.39f,true);
                Pane(s*2.07f,4.39f,1.52f,3.41f,.98f,4);
                B(s*2.08f,0,2.56f,4.09f,.47f,2.54f,stone);
                Stripes(s*2.09f,.11f,3.87f,9);
                B(s*3.84f,.47f,3.53f,.29f,3.29f,.29f,yellow);
                Beam(P(s*3.84f,2.77f,3.56f),P(s*3.84f,3.71f,2.57f),.19f,coal);
                Pane(s*4.09f,3.38f,-1.33f,3.86f,1.16f,4,s*90);
                for(int k=0;k<3;k++)B(s*4.06f,.31f,-3.63f+k*2.31f,.24f,5.44f,.21f,steel);
            }
            B(0,3.73f,2.69f,8.39f,.23f,2.96f,coal);
            B(0,3.96f,2.69f,8.46f,.19f,3.09f,brick);
            B(0,4.09f,4.19f,8.49f,.22f,.14f,ivory);
            Hopper(-2.42f,.48f,2.61f);
            for(int k=0;k<2;k++)Crate(-.41f,.48f+k*1.15f,2.63f,1.28f);
            Crate(2.76f,.48f,2.54f,1.41f);
        }
        void SkyMount(){
            Drum(0,0,0,2.39f,.62f,stone);
            Hoop(0,.62f,0,2.18f,.43f,.23f,steel);
            Drum(0,.61f,0,1.66f,.41f,moss);
            if(third){
                Hoop(0,0,0,2.88f,.72f,1.04f,steel,12,1);
                Hoop(0,1.04f,0,2.88f,.81f,.21f,edge,12,1);
                for(int k=1;k<11;k++){
                    float a=30*k+15;
                    var p=Yaw(a)*P(0,0,2.88f);
                    B(p.x,1.25f,p.z,1.34f,k%3==0?.34f:.69f,.58f,olive,a);
                }
                Drum(0,1,0,1.57f,.81f,steel);
                B(0,1.78f,-.28f,3.39f,1.76f,2.48f,moss);
                B(0,3.54f,-.28f,3.56f,.17f,2.62f,sage);
                Pane(0,2.49f,-1.54f,2.36f,.64f,3,180);
            }else Bags(2.83f,16,3,1);
            float pivot=third?3.57f:2.19f;
            B(0,pivot-.31f,.09f,3.62f,.62f,.78f,steel);
            if(!third){
                B(0,1.02f,-.36f,1.97f,.68f,1.87f,moss);
                B(0,1.69f,-.38f,1.54f,.36f,.98f,coal);
            }
            foreach(int s in new[]{-1,1}){
                B(s*1.47f,1,-.31f,.61f,third?2.7f:1.77f,2.34f,olive);
                Block(P(s*1.23f,third?2.97f:2.27f,1.09f),P(1.01f,1.91f,.32f),Quaternion.Euler(-21,22*s,0),sage);
                B(s*1.48f,third?3.7f:2.77f,-.29f,.68f,.19f,2.38f,ivory);
                B(s*1.84f,pivot-.28f,.09f,.25f,.56f,.56f,khaki);
                B(s*1.96f,pivot-.15f,.09f,.19f,.31f,.29f,coal);
                B(s*1.77f,1.13f,-.71f,.62f,.49f,.85f,steel);
                for(int k=0;k<(third?2:1);k++){
                    var a=P(s*(third?.31f+k*.55f:.53f),third?3.73f:2.44f,.27f);
                    var d=Quaternion.Euler(third?-65:-58,0,0)*Vector3.forward;
                    Beam(a-d*.96f,a+d*.99f,.54f,steel);
                    Beam(a+d*.88f,a+d*3.91f,.28f,coal);
                    for(int j=0;j<3;j++)Beam(a+d*(1.01f+.22f*j),a+d*(1.15f+.22f*j),.39f,olive);
                    Beam(a+d*3.61f,a+d*3.98f,.36f,edge);
                    Beam(a+d*3.98f,a+d*4.03f,.21f,black);
                }
            }
            if(third)Dish(1.58f,3.87f,-1.22f,.82f);
        }
        void Casemate(){
            Drum(0,0,0,3.44f,.54f,stone);
            Hoop(0,0,0,3.65f,.79f,third?1.87f:1.24f,stone,12,2);
            Hoop(0,third?1.87f:1.24f,0,3.65f,.87f,.21f,cement,12,2);
            foreach(int s in new[]{-1,1}){
                B(s*2.31f,.54f,1.27f,1.16f,1.07f,2.97f,olive);
                B(s*2.31f,1.61f,1.27f,1.17f,.19f,3.02f,sage);
                for(int k=0;k<4;k++)B(s*2.31f,1.8f,.27f+k*.63f,1.22f,.11f,.17f,coal);
                if(third)B(s*2.42f,.02f,3.29f,2.41f,2.3f,1.33f,stone);
            }
            Drum(0,.54f,-.82f,1.86f,.61f,coal);
            float h=third?2.97f:2.27f;
            if(third){
                B(0,1.15f,-.84f,4.26f,2.48f,3.96f,moss);
                B(0,3.63f,-.84f,4.41f,.16f,4.05f,olive);
                Drum(-.94f,3.79f,-1.26f,.71f,.37f,steel);
                Vent(.77f,3.79f,-1.48f,1.59f);
                Pane(0,2.41f,-2.84f,2.97f,.62f,3,180);
                for(int s=-1;s<=1;s+=2){
                    B(s*2.54f,.24f,3.94f,1.84f,.35f,.12f,coal);
                    B(s*2.54f,1.52f,3.94f,1.69f,.23f,.12f,steel);
                    Stripes(s*2.54f,.25f,4.01f,4);
                    B(s*2.38f,2.93f,-.61f,.09f,.19f,1.16f,ivory);
                }
                foreach(int s in new[]{-1,1}){
                    Block(P(s*1.62f,2.71f,1.07f),P(1.55f,2.01f,.72f),Quaternion.Euler(-16,28*s,0),olive);
                    B(s*2.17f,1.96f,-.94f,.39f,1.34f,3.21f,sage);
                    B(s*2.45f,2.32f,3.26f,2.51f,.22f,1.43f,cement);
                }
            }else{
                B(0,1.15f,-.72f,2.71f,1.66f,2.85f,olive);
                Vent(0,2.81f,-1.73f,1.52f);
                foreach(int i in new[]{-1,1})B(i*1.42f,3.49f,-.6f,.57f,.14f,3.09f,edge);
                foreach(int s in new[]{-1,1})B(s*1.42f,1.2f,-.6f,.48f,2.29f,2.97f,steel);
            }
            var start=P(0,h,-1.27f);var dir=Quaternion.Euler(third?-21:-16,0,0)*Vector3.forward;
            Beam(start-dir*.93f,start+dir*2.89f,1.42f,steel);
            Beam(start+dir*2.27f,start+dir*5.59f,third?.88f:.68f,moss);
            Beam(start+dir*2.91f,start+dir*3.44f,1.02f,olive);
            Beam(start+dir*4.18f,start+dir*4.47f,.93f,ivory);
            Beam(start+dir*4.88f,start+dir*5.61f,1.12f,coal);
            Beam(start+dir*5.61f,start+dir*5.65f,.72f,black);
        }
        void FieldArray(){
            Drum(0,0,0,2.99f,.49f,navy);
            Hoop(0,.49f,0,2.56f,.21f,.18f,cyan);
            Drum(0,.49f,0,2,.69f,steel);
            Drum(0,1.18f,0,1.59f,.32f,blue);
            int count=third?6:3;
            for(int k=0;k<count;k++){
                var q=Yaw((k+.5f)*360/count);
                var a=q*P(0,.26f,2.89f);var b=q*P(0,2.22f,2.53f);
                var c=q*P(0,third?4.85f:4.19f,2.85f);var d=q*P(0,third?5.87f:4.81f,1.79f);
                Beam(a,b,.85f,navy);Beam(b,c,.71f,blue);Beam(c,d,.63f,ivory);
                Beam(d,d+Vector3.up*.41f,.42f,cyan);
                var raised=q*P(0,0,.37f);
                Beam(b+raised,c+raised,.16f,sky);
            }
            Drum(0,1.5f,0,.81f,.59f,navy);
            if(third){
                for(int k=-3;k<=3;k++)Drum(0,3.74f+k*.38f,0,1.53f-.12f*k*k,.38f,k==0?ivory:cyan);
                Hoop(0,2.17f,0,1.86f,.33f,.21f,cyan);
                Hoop(0,5.49f,0,1.99f,.34f,.41f,steel);
                Hoop(0,5.9f,0,1.94f,.14f,.19f,cyan);
                Hoop(0,6.78f,0,1.32f,.26f,.22f,cyan);
                Drum(0,6.17f,0,.48f,.93f,cyan);
            }else{
                Drum(0,2.09f,0,.69f,1.94f,cyan);
                Hoop(0,3.14f,0,2.04f,.22f,.19f,cyan);
                Hoop(0,4.21f,0,1.41f,.23f,.19f,sky);
                Drum(0,4.03f,0,.99f,.27f,ivory);
            }
        }
    }
}
