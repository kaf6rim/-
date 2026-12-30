using UnityEngine;
using static UnityEngine.Mathf;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        void Ore(float x,float y,float z){
            for(int k=0;k<9;k++){
                float a=k*2.4f;
                B(x+.56f*Cos(a),y+(k%3)*.09f,z+.53f*Sin(a),.51f,.44f,.45f,k%3==0?pine:k%2==0?wood:brick,k*21);
            }
            B(x,y+.37f,z,.64f,.52f,.6f,khaki,18);
        }
        void Hopper(float x,float y,float z){
            B(x,y,z,1.96f,.21f,2.05f,coal);
            for(int i=-1;i<=1;i+=2){
                B(x+i*.96f,y,z,.14f,.95f,2.13f,yellow);
                B(x,y,z+i*.99f,1.93f,.84f,.13f,wood);
                B(x,y+.84f,z+i*.99f,2.04f,.16f,.18f,steel);
            }
            Ore(x,y+.59f,z);
        }
        void Headframe(float x,float z,float h,float w){
            foreach(int s in new[]{-1,1}){
                var a=P(x+s*w*.52f,.18f,z-1.26f);
                var b=P(x+s*w*.31f,h,z-.37f);
                var c=P(x+s*w*.31f,h,z+.37f);
                var d=P(x+s*w*.52f,.18f,z+1.26f);
                Beam(a,b,.27f,yellow);Beam(d,c,.27f,yellow);
                for(int k=0;k<3;k++){
                    Vector3 F(int i)=>Vector3.Lerp(d,c,i/3f);
                    Vector3 R(int i)=>Vector3.Lerp(a,b,i/3f);
                    Beam(F(k),R(k),.19f,coal);
                    Beam(k%2==0?F(k):R(k),k%2==0?R(k+1):F(k+1),.16f,steel);
                }
                B(a.x,0,a.z,.63f,.61f,.64f,stone);B(d.x,0,d.z,.63f,.61f,.64f,stone);
            }
            B(x,h-.26f,z,w,.29f,1.45f,coal);Stripes(x,h-.21f,z+.74f,6);
            for(int k=0;k<12;k++){
                float a=k*PI/6;
                Block(P(x+.83f*Sin(a),h+.72f+.83f*Cos(a),z),P(.48f,.23f,.43f),Quaternion.Euler(0,0,-30*k),red);
            }
            for(int i=0;i<3;i++)Block(P(x,h+.72f,z),P(.13f,1.51f,.17f),Quaternion.Euler(0,0,-i*60),steel);
            B(x,h+.54f,z,.42f,.4f,.69f,yellow);
            Beam(P(x-.85f,h+.74f,z),P(x-.85f,.26f,z),.088f,black);
            Beam(P(x+.75f,h+1,z),P(x+2.52f,.7f,z),.088f,black);
            B(x,h+.25f,z-.34f,.41f,.84f,.31f,steel);
            B(x,h+.61f,z-.1f,.21f,.23f,1.17f,coal);
        }
        void Belt(Vector3 a,Vector3 b){
            Beam(a,b,1.19f,coal,.18f);
            var right=Vector3.Cross(Vector3.up,b-a).normalized;
            foreach(int s in new[]{-1,1})Beam(a+right*.61f*s,b+right*.61f*s,.14f,yellow,.28f);
            for(int k=0;k<7;k++){
                var q=Vector3.Lerp(a,b,(k+.5f)/7);
                B(q.x,q.y+.09f,q.z,.47f,.31f,.38f,k%2==1?pine:wood,k*42);
            }
        }
        void Extractor(){
            if(tier>1){Pit();return;}
            Headframe(-1.48f,-.98f,4.65f,3.08f);
            B(-1.48f,.01f,-.98f,2.22f,.15f,1.64f,black);
            B(1.68f,0,-1.37f,2.39f,1.17f,2.09f,steel);
            Vent(1.93f,1.17f,-1.34f,1.49f);
            Hopper(2.14f,0,2.27f);
            Belt(P(-1.61f,.46f,.12f),P(1.78f,1.92f,2.09f));
            B(.53f,0,1.41f,.39f,1.39f,.39f,steel);
            B(-1.63f,0,.11f,1.54f,.42f,1.37f,steel);
            Beam(P(.53f,.26f,1.41f),P(1.67f,1.77f,2.1f),.13f,coal);
            Ore(-2.21f,.03f,2.62f);
        }
        void Store(float x,float z,float w,float d,float h,bool closed){
            B(x,0,z,w,.4f,d,stone);
            B(x,.4f,z-d*.5f+.14f,w,h,.29f,brick);
            foreach(int i in new[]{-1,1}){
                float px=x+i*(w-.28f)*.5f;
                B(px,.4f,z,.25f,h,d,brick);
                B(px,.37f,z+d*.5f,.26f,h,.24f,coal);
                B(px,.37f,z+d*.5f,.33f,.62f,.33f,yellow);
                Beam(P(px,h-.67f,z+d*.5f),P(px,h+.37f,z+d*.5f-1.1f),.19f,pine);
            }
            for(int i=0;i<5;i++){
                float a=w*(1-i*.17f);
                B(x,h+.4f+i*.21f,z,a,.23f,d,wood);
                foreach(int s in new[]{-1,1})B(x+s*(a*.5f-.31f),h+.41f+i*.21f,z,w*.19f,.23f,d+.57f,brick);
            }
            B(x,h+1.45f,z,w*.32f,.17f,d+.6f,red);
            if(closed){
                for(int k=0;k<9;k++)B(x,.4f+k*(h/9),z+d*.5f-.34f,w-.45f,h/9-.025f,.13f,steel);
                Stripes(x,h+.03f,z+d*.5f-.18f,7);
            }else{
                for(int i=-1;i<=1;i++)for(int k=0;k<(i==0?2:3);k++)Crate(x+i*1.25f,.41f+k*1.07f,z+d*.5f-.91f,1.17f);
            }
        }
        void Depot(){
            if(tier>1){Stores();return;}
            Store(-.84f,-1.09f,5.54f,4.35f,3.27f,false);
            B(-.84f,.03f,1.8f,5.74f,.36f,1.56f,wood);
            for(int i=-2;i<=2;i++)B(-.84f+i*1.23f,0,2.54f,.21f,.47f,.22f,coal);
            B(-.82f,0,3.21f,2.21f,.18f,1.17f,stone);
            Hopper(2.81f,0,2.38f);Crate(2.88f,0,.2f,1.39f);Crate(2.88f,0,-1.46f,1.39f);
        }
        void Bags(float r,int count,int rows,int opening){
            for(int i=opening;i<count-opening;i++){
                for(int j=0;j<rows;j++){
                    float a=(i+.35f+.3f*(j%2))*360/count;
                    var q=Yaw(a)*P(0,0,r-.06f*j);
                    B(q.x,.29f*j,q.z,2*r*Tan(PI/count)-.059f,.319f,.61f,(i+j)%3==1?khaki:canvas,a);
                }
            }
        }
        void Flak(){
            if(tier>1){SkyMount();return;}
            Bags(2.78f,16,2,2);
            Drum(0,0,0,1.81f,.37f,steel);Drum(0,.37f,0,1.31f,.37f,moss);
            foreach(int s in new[]{-1,1}){
                B(s*.8f,.74f,0,.29f,1.37f,1.66f,olive);
                B(s*.8f,2.06f,0,.36f,.13f,1.71f,sage);
                B(s*1.27f,.94f,-.46f,.5f,.38f,.65f,coal);
            }
            var mount=P(0,1.79f,0);
            B(0,1.53f,0,2.26f,.49f,.58f,steel);
            foreach(int s in new[]{-1,1}){
                B(s*1.16f,1.58f,0,.19f,.39f,.42f,khaki);
                B(s*.84f,.98f,.88f,.33f,.58f,.16f,edge);
            }
            var dir=Quaternion.Euler(-57,12,0)*Vector3.forward;
            Beam(mount-dir*.98f,mount+dir*.74f,.78f,steel);
            Beam(mount+dir*.66f,mount+dir*3.86f,.31f,coal);
            Beam(mount+dir*1.04f,mount+dir*1.81f,.47f,olive);
            Beam(mount+dir*3.52f,mount+dir*3.91f,.42f,edge);
            Beam(mount+dir*3.91f,mount+dir*3.94f,.24f,black);
            Crate(-1.66f,0,1.63f,.91f);
        }
        void Battery(){
            if(tier>1){Casemate();return;}
            Bags(3.53f,20,3,3);
            Drum(0,0,-.47f,2.13f,.39f,stone);
            Drum(0,.39f,-.47f,1.52f,.46f,coal);
            B(0,.85f,-.68f,2.39f,1.25f,2.64f,olive);
            Vent(0,2.11f,-1.63f,1.67f);
            foreach(int i in new[]{-1,1}){
                Block(P(i*1.11f,1.98f,.36f),P(1.05f,1.82f,.37f),Quaternion.Euler(-14,i*21,0),sage);
                B(i*1.84f,.02f,-.65f,.74f,.82f,2.38f,moss);
                B(i*1.84f,.84f,-.65f,.81f,.11f,2.46f,olive);
                B(i*1.81f,.96f,-.58f,.56f,.23f,.81f,steel);
                B(i*1.83f,.17f,.56f,.43f,.39f,.13f,khaki);
            }
            var b=P(0,1.94f,-.68f);
            var dir=Quaternion.Euler(-13,0,0)*Vector3.forward;
            Beam(b-dir*1.08f,b+dir*1.78f,1.01f,steel);
            Beam(b+dir*1.74f,b+dir*4.64f,.56f,moss);
            Beam(b+dir*3.45f,b+dir*3.67f,.59f,ivory);
            Beam(b+dir*4.07f,b+dir*4.74f,.81f,coal);
            Beam(b+dir*4.74f,b+dir*4.79f,.47f,black);
            for(int i=0;i<3;i++)B(-2.07f+i*.37f,0,1.46f,.29f,.84f,.29f,khaki);
        }
        void Shield(){
            if(tier>1){FieldArray();return;}
            Drum(0,0,0,2.77f,.42f,navy);Hoop(0,.41f,0,2.4f,.15f,.11f,cyan);
            Drum(0,.42f,0,1.48f,.61f,steel);Drum(0,1.03f,0,1.11f,.21f,blue);
            Drum(0,1.24f,0,.51f,1.98f,cyan);
            Hoop(0,2.32f,0,1.12f,.21f,.16f,sky);
            for(int i=0;i<4;i++){
                var q=Yaw(45+90*i);
                var a=q*P(0,.42f,1.91f);var b=q*P(0,2.54f,2.44f);var c=q*P(0,3.34f,1.77f);
                Beam(a,b,.58f,blue);Beam(b,c,.56f,edge);
                Beam(c,c+Vector3.up*.29f,.44f,cyan);
            }
            Drum(0,3.22f,0,.75f,.28f,ivory);Drum(0,3.5f,0,.41f,.26f,blue);
        }
    }
}
