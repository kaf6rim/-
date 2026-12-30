using UnityEngine;
using static UnityEngine.Mathf;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        static readonly int[] hand={-1,1};
        void Nest(){
            Drum(0,.02f,0,1.6f,.19f,moss);
            for(int row=0;row<2+tier;row++)for(int k=-5;k<=5;k++){
                float a=k*23+(row%2)*7,r=1.91f-row*.045f;
                B(r*Sin(a*Deg2Rad),row*.23f,r*Cos(a*Deg2Rad),.73f,.227f,.48f,(k+row)%2==0?khaki:canvas,a);
            }
            Crate(-1.33f,0,-1.51f,.7f);
            foreach(int i in hand){
                Beam(P(i*.75f,.21f,.55f),P(0,1.03f,0),.14f,steel);
                B(i*.41f,1.04f,.46f,.54f,.58f,.1f,tier==1?moss:olive);
                B(i*.45f,1.43f,.46f,.19f,.05f,.12f,ivory);
            }
            Beam(P(0,.21f,-.87f),P(0,1.03f,0),.15f,coal);
            Drum(0,.95f,0,.35f,.18f,steel);
            B(0,1.13f,0,.31f,.35f,1.25f,coal);
            B(-.35f,1.08f,-.12f,.4f,.39f,.39f,olive);
            for(int j=0;j<5;j++)B(-.33f+j*.07f,1.47f,-.19f,.04f,.04f,.17f,yellow);
            B(0,1.49f,-.14f,.09f,.13f,.18f,steel);
            for(int j=0;j<(tier==3?2:1);j++){
                float x=j*.24f;B(x,1.28f,1.19f,.13f,.13f,1.71f,black);
                B(x,1.25f,2.05f,.19f,.19f,.28f,steel);
                for(int k=0;k<5;k++)B(x,1.263f,.66f+k*.115f,.17f,.17f,.063f,steel);
            }
            if(tier>1)foreach(int s in hand)B(s*1.45f,.1f,-1.74f,.18f,1.62f,.19f,steel);
        }
        void Lookout(){
            float h=3.56f+tier*.68f;
            foreach(int s in hand){
                foreach(int j in hand){
                    B(1.38f*s,0,1.38f*j,.58f,.58f,.58f,cement);
                    B(1.38f*s,.52f,1.38f*j,.24f,h-.5f,.24f,tier>1?steel:wood);
                    Beam(P(s*1.38f,.64f,j*1.38f),P(-s*1.38f,h-.12f,j*1.38f),.13f,moss);
                    if(s==1)Beam(P(s*1.38f,.59f,j*1.38f),P(s*1.38f,h-.12f,-j*1.38f),.15f,steel);
                }
                B(s*.34f,0,-1.66f,.078f,h+.56f,.11f,edge);
            }
            for(float y=.3f;y<h+.5f;y+=.38f)B(0,y,-1.68f,.73f,.076f,.1f,steel);
            B(0,h,0,4.25f,.3f,4.25f,coal);
            B(0,h+.3f,0,3.42f,.91f,3.18f,olive);
            for(int k=0;k<4;k++){
                float a=k*90;var p=Yaw(a)*P(0,0,1.52f);
                Pane(p.x,h+1.14f,p.z,3.14f,.82f,4,a);
                B(p.x,h+.57f,p.z,3.49f,.12f,.39f,ivory,a);
            }
            B(0,h+1.95f,0,4.1f,.26f,4.1f,moss);B(0,h+2.21f,0,3.64f,.15f,3.64f,olive);
            B(1.38f,h+2.24f,-.94f,.12f,tier+1,.12f,steel);
            for(int i=0;i<tier;i++)B(1.38f,h+3.05f+i*.69f,-.94f,1.38f,.074f,.11f,edge);
            B(1.38f,h+3.24f+tier,-.94f,.18f,.16f,.18f,red);
            Drum(0,h+2.3f,0,.54f,.26f,steel);
            foreach(int i in hand){
                B(i*.23f,h+2.55f,.1f,.39f,.39f,.92f,navy);
                B(i*.23f,h+2.61f,.58f,.28f,.26f,.1f,sky);
            }
        }
        void Soldier(string key,float x,float z){
            bool elite=key=="special",scout=key=="scout",rocket=key=="lancer"&&x<=0;
            int coat=elite?navy:scout?khaki:olive,helmet=elite?coal:scout?sage:moss;
            B(x,.7f,z,.48f,.68f,.35f,coat);
            B(x,.77f,z-.235f,.4f,.53f,.2f,helmet);
            B(x,1.23f,z-.25f,.49f,.12f,.16f,khaki);
            B(x,1.38f,z,.37f,.35f,.37f,0xbd895d);
            B(x,1.64f,z,.46f,.17f,.49f,helmet);
            B(x,1.81f,z,.33f,.065f,.35f,coat);
            B(x,1.603f,z+.08f,scout?.62f:.49f,.061f,scout?.57f:.46f,helmet);
            B(x,1.49f,z+.196f,.38f,.09f,.045f,elite?sky:black);
            B(x,1.33f,z+.13f,.38f,.12f,.17f,helmet);
            if(scout||elite)B(x-.2f,1.21f,z-.3f,.03f,.87f,.03f,black);
            foreach(int d in hand){
                B(x+d*.135f,.86f,z+.193f,.19f,.26f,.11f,helmet);
                B(x+d*.135f,1.09f,z+.198f,.18f,.05f,.113f,scout?ivory:khaki);
                Beam(P(x+d*.24f,1.28f,z),P(x+d*.18f,1.09f,z+.33f),.16f,coat);
                B(x+d*.19f,1.05f,z+.32f,.14f,.15f,.17f,coal);
            }
            if(rocket){
                B(x+.26f,1.39f,z,.23f,.22f,1.52f,moss);
                B(x+.26f,1.35f,z-.72f,.31f,.31f,.17f,steel);
                B(x+.26f,1.365f,z+.56f,.27f,.27f,.12f,yellow);
                B(x+.15f,1.56f,z+.23f,.16f,.16f,.29f,coal);
            }else{
                B(x,1.15f,z+.32f,.15f,.16f,.58f,black);
                B(x,1.18f,z+.69f,.074f,.07f,scout?.23f:.41f,steel);
                B(x,.99f,z+.41f,.09f,.18f,.13f,coal);
                if(elite)B(x,1.31f,z+.34f,.09f,.09f,.18f,sky);
            }
        }
        void Truck(string key){
            B(0,.55f,0,2.25f,.74f,5.35f,moss);
            B(0,1.22f,0,2.51f,.15f,5.46f,olive);
            B(0,1.35f,1.77f,2.25f,.47f,1.73f,olive);
            B(0,1.81f,1.57f,2.12f,.52f,1.17f,glass);
            B(0,1.8f,2.16f,.125f,.53f,.11f,moss);
            B(0,2.32f,1.59f,2.34f,.15f,1.38f,sage);
            B(0,.65f,2.73f,2.44f,.24f,.23f,steel);
            for(int k=0;k<5;k++)B(0,.98f+k*.117f,2.69f,1.16f,.071f,.16f,coal);
            foreach(int i in hand){
                B(i*.92f,1.28f,2.68f,.34f,.2f,.12f,ivory);
                B(i*.99f,.91f,-2.71f,.24f,.18f,.1f,red);
                B(i*1.14f,1.41f,.59f,.2f,.54f,.64f,khaki);
            }
            if(key=="carrier"){
                B(0,1.37f,-.94f,2.28f,1.12f,3.34f,khaki);
                B(0,2.48f,-.94f,1.84f,.26f,3.34f,canvas);
                B(0,1.36f,-2.64f,1.71f,1.03f,.1f,moss);
                B(0,1.36f,-2.7f,.1f,1.02f,.1f,steel);
                for(int k=0;k<4;k++){
                    B(0,2.72f,.51f-k*.96f,1.99f,.065f,.12f,moss);
                    foreach(int i in hand)B(i*1.14f,1.38f,.51f-k*.96f,.09f,1.16f,.13f,moss);
                }
                B(.8f,2.44f,1.48f,.15f,.41f,.17f,steel);B(.8f,2.81f,1.86f,.13f,.12f,1.18f,coal);
            }else if(key=="aa"){
                Drum(0,1.34f,-1,1.13f,.48f,steel);
                B(0,1.82f,-1,1.55f,.82f,1.43f,olive);
                foreach(int i in hand){
                    B(.88f*i,1.88f,-1.29f,.41f,.95f,1.36f,moss);
                    for(int j=0;j<2;j++){
                        float x=i*(.4f+.28f*j);
                        Beam(P(x,2.36f,-1.13f),P(x,4.28f,.63f),.15f,coal);
                        Beam(P(x,2.36f,-1.13f),P(x,3.23f,-.32f),.21f,steel);
                    }
                }
                B(0,2.53f,-1.69f,.18f,1.02f,.17f,steel);
                B(0,3.43f,-1.69f,1.35f,.49f,.18f,edge,24);
            }else{
                bool dome=key=="aegis";int light=dome?cyan:yellow;
                B(0,1.36f,-.96f,2.14f,.51f,3.16f,navy);
                for(int i=0;i<5;i++)foreach(int j in hand)B(j*1.1f,1.43f,i*.47f-1.96f,.11f,.32f,.28f,i==2?light:steel);
                Drum(0,1.82f,-.99f,.9f,.33f,steel);
                if(dome){
                    for(int k=0;k<4;k++)Drum(0,2.15f+k*.22f,-.99f,.76f-k*.13f,.22f,k==1?cyan:ivory);
                    Hoop(0,2.36f,-.99f,1.14f,.1f,.13f,sky);
                }else{
                    foreach(int j in hand){
                        B(.91f*j,1.84f,-1,.23f,1.38f,1.64f,steel);
                        for(int k=0;k<3;k++)B(.94f*j,2.1f+k*.37f,-1,.25f,.12f,1.34f,light);
                    }
                    Drum(0,2.14f,-1,.36f,.83f,khaki);
                }
            }
        }
        void Airframe(bool cargo){
            float l=cargo?9.9f:6.47f,w=cargo?2.23f:1.13f;
            B(0,-w*.39f,0,w,w*.78f,l,edge);
            B(0,-w*.49f,.4f,w*.7f,w*.98f,l*.91f,navy);
            B(0,-.26f,l*.51f,w*.7f,.52f,1.18f,steel);
            B(0,.29f*w,l*.29f,w*.8f,.46f,l*.22f,glass);
            B(0,.29f*w+.45f,l*.28f,w*.61f,.08f,l*.16f,sky);
            B(0,.36f,-l*.44f,.22f,cargo?2.15f:1.22f,l*.19f,navy);
            B(0,cargo?2.38f:1.46f,-l*.44f,.24f,.18f,l*.16f,red);
            foreach(int s in hand){
                int n=cargo?10:7;
                for(int k=0;k<n;k++){
                    float x=s*(w*.5f+k*.61f);
                    B(x,cargo?.48f:-.06f,.52f-k*(cargo?.05f:.33f),.65f,.23f,3.57f-k*.21f,k==n-1?brick:k==n-3?ivory:steel);
                }
                B(s*1.39f,.41f,-l*.425f,2.64f,.18f,1.13f,edge,s*14);
                if(cargo){
                    for(int k=0;k<6;k++)B(s*1.12f,.04f,1.84f-k*.75f,.06f,.33f,.39f,glass);
                    foreach(int j in new[]{3,5}){
                        B(s*j,-.21f,.62f,.77f,.79f,2.85f,moss);B(s*j,-.14f,2.1f,.64f,.64f,.15f,yellow);
                    }
                }else{
                    B(s*.64f,-.37f,-1.24f,.63f,.76f,3.99f,steel);
                    B(s*.64f,-.31f,-3.32f,.53f,.53f,.28f,coal);
                    B(s*1.51f,-.29f,.66f,.15f,.19f,2.48f,coal);
                }
            }
        }
        internal Mesh Asset(string key){
            switch(key){
                case "rifle":case "scout":Soldier(key,0,0);break;
                case "special":Soldier(key,0,.38f);Soldier(key,-.53f,-.31f);Soldier(key,.53f,-.31f);break;
                case "lancer":Soldier(key,-.34f,.18f);Soldier(key,.34f,-.14f);break;
                case "fighter":case "airlift":Airframe(key=="airlift");break;
                case "leg":B(0,-.63f,0,.2f,.63f,.24f,moss);B(0,-.73f,.05f,.22f,.21f,.34f,coal);break;
                case "wheel":
                    for(int i=0;i<6;i++)Block(Vector3.zero,P(.41f,1.02f,.28f),Quaternion.Euler(30*i,0,0),black);
                    B(0,-.28f,0,.45f,.56f,.56f,steel);B(0,-.12f,0,.49f,.24f,.24f,olive);break;
                case "prop":B(0,-1.13f,0,.14f,2.26f,.085f,coal);B(0,-.07f,0,2.26f,.14f,.085f,coal);break;
                case "chute":
                    for(int k=-4;k<=4;k++)B(k*.58f,5.6f-.085f*k*k,0,.59f,.32f,4.4f-k*k*.14f,k%2==0?canvas:olive);
                    foreach(int i in hand)foreach(int j in hand)Beam(P(2.31f*i,4.38f,j),P(.31f*i,1.1f,j*.32f),.04f,ivory);break;
                default:Truck(key);break;
            }
            return Bake(key);
        }
    }
}
