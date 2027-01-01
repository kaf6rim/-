using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Fogvale.UtilityKind;

namespace Fogvale
{
    public sealed partial class ArmyView
    {
        sealed class DistrictView
        {
            public readonly List<UtilitySite> Sites=new();
            public readonly uint[] Blocked;
            public uint Shown;
            public MeshFilter Model;
            public DistrictView(int teams){Blocked=new uint[teams];}
        }
        readonly List<DistrictView> districts=new();
        float utilityCheck;
        int utilitySide=-1;

        void InitUtilities(){
            if(army.Scene.Services.Count==0||army.Battle==null)return;
            var paint=Own(new Material(Resources.Load<Shader>("Garrison")));
            paint.SetFloat("_Relic",1);
            for(int n=0;n<army.Scene.Villages.Count;n++){
                var part=new DistrictView(army.Battle.Teams.Length);
                foreach(var s in army.Scene.Services)if(s.District==n)part.Sites.Add(s);
                if(part.Sites.Count==0)continue;
                districts.Add(part);
                var mesh=Own(new FortMesh(1).District(part.Sites,0));
                part.Model=PartAt(mesh,Vector3.zero,Quaternion.identity,paint);
                part.Model.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
        }

        // Keep the last observed obstruction per faction. Never inspect
        // engineering edits or water in undiscovered or remembered columns.
        void DrawUtilities(){
            if(districts.Count==0)return;
            int side=ReconDisplay.Mode==0?army.Battle.Active:-1;
            if(utilitySide==side&&Time.unscaledTime<utilityCheck)return;
            utilitySide=side;utilityCheck=Time.unscaledTime+.3f;
            foreach(var part in districts){
                uint hidden=side<0?0:part.Blocked[side];
                for(int i=0;side>=0&&i<part.Sites.Count;i++){
                    var s=part.Sites[i];
                    if(s.Kind==Cable)continue;
                    bool blocked=false,seen=true;
                    int r=s.Kind==Substation?3:s.Kind==Pylon?2:s.Kind==Feeder?1:0;
                    var a=s.At;var b=s.Kind==Weir||s.Kind==Intake?s.End:a;
                    int x0=System.Math.Min(a.I,b.I)-r,z0=System.Math.Min(a.J,b.J)-r;
                    int x1=System.Math.Max(a.I,b.I)+r,z1=System.Math.Max(a.J,b.J)+r;
                    for(int x=x0;x<=x1&&!blocked;x++)for(int z=z0;z<=z1;z++){
                        if(s.Kind==Intake&&x==a.I&&z==a.J)continue;
                        if(army.Battle.Sight.At(x,z)!=2){seen=false;continue;}
                        if(army.Map.Protected(x,z)||army.World.HasEdits(x,z)||
                           s.Kind!=Weir&&s.Kind!=Intake&&army.World.WaterTop(x,z)>a.Y+.05){blocked=true;break;}
                    }
                    if(blocked)hidden|=1u<<i;
                    else if(seen)hidden&=~(1u<<i);
                }
                if(side>=0)part.Blocked[side]=hidden;
                if(hidden==part.Shown)continue;
                part.Shown=hidden;
                var prior=part.Model.sharedMesh;
                part.Model.sharedMesh=Own(new FortMesh(1).District(part.Sites,hidden));
                owned.Remove(prior);Object.Destroy(prior);
            }
        }
    }

    internal sealed partial class FortMesh
    {
        // One static mesh per district. All geometry is in world metres.
        internal Mesh District(List<UtilitySite> sites,uint hidden){
            Vector3 Point(Place at)=>P((float)at.X,(float)at.Y,(float)at.Z);
            var up=Vector3.up;
            Vector3 right=Vector3.right;
            foreach(var s in sites)if(s.Kind==Feeder)right=Vector3.Cross(up,Point(s.End)-Point(s.At)).normalized;
            int Anchor(Place at){
                for(int k=0;k<sites.Count;k++)if((hidden&(1u<<k))==0&&sites[k].At.Equals(at)&&
                    (sites[k].Kind==Pylon||sites[k].Kind==Feeder||sites[k].Kind==Substation))return k;
                return -1;
            }
            // Conductors and ceramic strings use exactly the same socket.
            Vector3 Socket(UtilitySite s,int phase){
                float reach=s.Kind==Pylon?2.6f:s.Kind==Substation?1.7f:.96f;
                float y=s.Kind==Pylon?13.4f:s.Kind==Substation?7.5f:6.45f;
                return Point(s.At)+up*y+right*(phase*reach);
            }
            for(int i=0;i<sites.Count;i++){
                if((hidden&(1u<<i))!=0)continue;
                var s=sites[i];
                var a=Point(s.At);var b=Point(s.End);
                Vector3 dir=Vector3.ProjectOnPlane(b-a,up).normalized;
                switch(s.Kind){
                    case Lamp:
                        B(a.x,a.y,a.z,.43f,.75f,.43f,coal);
                        Beam(a+up*.65f,a+up*4.7f,.16f,steel);
                        Beam(a+up*4.5f,a+up*4.75f+dir*1.23f,.15f,edge);
                        Beam(a+up*3.83f,a+up*4.63f+dir*.75f,.095f,steel);
                        var lamp=a+dir*1.15f;
                        B(lamp.x,lamp.y+4.53f,lamp.z,.69f,.26f,.69f,steel);
                        B(lamp.x,lamp.y+4.38f,lamp.z,.56f,.16f,.56f,ivory);
                        break;
                    case Intake:
                        var port=b+up*.48f;
                        Beam(a+up*1.1f,port,.56f,steel);
                        Beam(port,b-up*.9f,.65f,blue);
                        B(b.x,b.y+.37f,b.z,1.05f,.28f,1.05f,edge);
                        B(b.x,b.y+.65f,b.z,.43f,.33f,.43f,brick);
                        for(int j=-2;j<=2;j++)B(b.x+j*.24f,b.y-.65f,b.z,.09f,.74f,1.08f,coal);
                        break;
                    case Weir:
                        float deck=Mathf.Max(a.y,b.y)+.68f;
                        float length=Vector3.Dot(b-a,dir);
                        var cross=Vector3.Cross(up,dir);
                        for(float t=0;t<=length;t+=1){
                            var q=a+dir*t;bool pier=t==0||t==length||t==(int)(length/2);
                            float top=pier?deck:deck-1.5f;
                            B(q.x,deck-5,q.z,1+Mathf.Abs(cross.x),top-deck+5,1+Mathf.Abs(cross.z),pier?cement:stone);
                            var cap=P(q.x,deck,q.z);
                            if(pier){
                                B(q.x,deck,q.z,1.18f,.28f,1.18f,brick);
                                B(q.x,deck+.28f,q.z,.83f,1.04f,.83f,blue);
                                B(q.x,deck+1.32f,q.z,1.02f,.17f,1.02f,edge);
                                B(q.x,deck+.83f,q.z,.88f,.19f,.88f,yellow);
                            }else{
                                // Slats and hoist chains on the abandoned sluice.
                                Beam(cap-up*.3f,cap-up*1.52f,.13f,steel);
                                Beam(cap-up*1.42f-dir*.5f,cap-up*1.42f+dir*.5f,.19f,edge);
                            }
                            for(int sign=-1;sign<=1;sign+=2){
                                var foot=cap+cross*(sign*.59f);
                                Beam(foot,foot+up*1.04f,.093f,steel);
                            }
                        }
                        var head=P(a.x,deck,a.z);
                        Beam(head,head+dir*length,1.32f,steel,.25f);
                        for(int sign=-1;sign<=1;sign+=2){
                            var rail=head+cross*(sign*.59f);
                            Beam(rail+up*1.04f,rail+dir*length+up*1.04f,.12f,yellow);
                            Beam(rail+up*.57f,rail+dir*length+up*.57f,.08f,steel);
                            Beam(rail-up*.17f,rail+dir*length-up*.17f,.28f,edge);
                        }
                        break;
                    case Cable:
                        int from=Anchor(s.At),to=Anchor(s.End);
                        if(from<0||to<0)break;
                        for(int phase=-1;phase<=1;phase++){
                            Vector3 u=Socket(sites[from],phase),v=Socket(sites[to],phase),last=u;
                            for(int j=1;j<=8;j++){
                                float t=j/8f;
                                var next=Vector3.Lerp(u,v,t)-up*(4*t*(1-t)*Vector3.Distance(u,v)*.057f);
                                Beam(last,next,.099f,coal);last=next;
                            }
                        }
                        break;
                    default:
                        if(s.Kind==Pylon)PowerMast(a);
                        else if(s.Kind==Substation){
                            B(a.x,a.y-1.09f,a.z,6.7f,1.31f,6.7f,stone);
                            B(a.x,a.y+.22f,a.z,3.6f,2.42f,3.6f,blue);
                            B(a.x,a.y+2.64f,a.z,3.95f,.28f,3.95f,edge);
                            for(int j=-3;j<=3;j++)for(int k=-1;k<=1;k+=2){
                                B(a.x+j*.46f,a.y+.45f,a.z+k*1.94f,.19f,1.83f,.38f,steel);
                                B(a.x+k*1.94f,a.y+.45f,a.z+j*.46f,.38f,1.83f,.19f,steel);
                            }
                            for(int j=-1;j<=1;j+=2){
                                var leg=a+right*j*2.5f;
                                Beam(leg,leg+up*6.8f,.34f,steel);
                                B(leg.x,leg.y+.25f,leg.z,.68f,1.21f,.68f,cement);
                                B(leg.x,leg.y+1.46f,leg.z,.56f,.4f,.56f,yellow);
                            }
                        }else{
                            B(a.x,a.y-1.05f,a.z,2.22f,1.3f,2.22f,stone);
                            Beam(a,a+up*5.88f,.37f,wood);
                            B(a.x,a.y+.24f,a.z,1.56f,2.46f,1.56f,moss);
                            B(a.x,a.y+2.7f,a.z,1.68f,.2f,1.68f,steel);
                        }
                        var bar=Socket(s,0)-up*.78f;
                        float arm=s.Kind==Pylon?2.98f:s.Kind==Substation?2.77f:1.26f;
                        Beam(bar-right*arm,bar+right*arm,.32f,steel);
                        for(int phase=-1;phase<=1;phase++){
                            Vector3 q=Socket(s,phase);
                            Beam(q-up*.77f,q,.16f,edge);
                            for(int h=1;h<=3;h++)B(q.x,q.y-h*.19f,q.z,.32f,.115f,.32f,ivory);
                            if(s.Kind!=Pylon)Beam(q-up*.83f,a+right*(phase*.87f)+up*2.86f,.11f,coal);
                            else if(phase!=0)Beam(a+up*10.4f,q-up*.78f,.2f,steel);
                        }
                        break;
                }
            }
            return Bake("Valley services");
        }

        void PowerMast(Vector3 a){
            for(int side=0;side<4;side++){
                var u=Yaw(side*90)*P(1,0,1);var v=Yaw(side*90)*P(1,0,-1);
                Vector3 Leg(Vector3 corner,int level)=>a+Vector3.up*(level*3.16f)+corner*(1.59f-level*.285f);
                var foot=Leg(u,0);
                B(foot.x,foot.y-1.1f,foot.z,.82f,1.6f,.82f,cement);
                Beam(foot,Leg(u,4),.24f,steel);
                for(int j=0;j<4;j++){
                    Beam(Leg(u,j),Leg(v,j+1),.128f,edge);
                    Beam(Leg(v,j),Leg(u,j+1),.128f,steel);
                    Beam(Leg(u,j+1),Leg(v,j+1),.17f,j==3?brick:steel);
                }
            }
        }
    }
}
