using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    public sealed partial class ArmyView
    {
        // Rendering belongs to this match and follows the same live sight gate as the HQ.
        sealed class HomeRig
        {
            public MeshRenderer Shell;
            public MeshFilter Bus;
            public GameObject Rubble;
            public readonly MaterialPropertyBlock Ink=new();
        }
        HomeRig[] homeRigs;
        Mesh homeSkin,relayPair,spentRelays;
        Material homePaint,friendlyPaint;
        static readonly int BusPower=Shader.PropertyToID("_BusPower");
        static readonly int TeamTint=Shader.PropertyToID("_TeamTint");

        void InitHomeCanopies(){
            homeRigs=new HomeRig[army.Battle.Teams.Length];
            homePaint=Own(new Material(Resources.Load<Shader>("HomeCanopy")));
            // Render our own perimeter after ValleyMist. Keep enemy fields behind the mist.
            friendlyPaint=Own(new Material(homePaint){renderQueue=3405});
            friendlyPaint.SetInt("_Depth",(int)CompareFunction.Always);
            homeSkin=Own(new FortMesh(1).FieldShell());
            relayPair=Own(new FortMesh(1).RelayBus(false));
            spentRelays=Own(new FortMesh(1).RelayBus(true));
        }

        HomeRig RaiseCanopy(Post hq,HomeField field){
            var origin=V(field.Center);
            var turn=Quaternion.Euler(0,90*hq.Site.Turns,0);
            var shell=PartAt(homeSkin,origin+Vector3.up*.3f,Quaternion.identity,homePaint);
            shell.transform.localScale=new Vector3(1,.62f,1)*(float)field.Radius;
            var rig=new HomeRig{Shell=shell.GetComponent<MeshRenderer>(),
                Bus=PartAt(relayPair,origin+Vector3.up*.18f,turn,enamel),
                Rubble=new GameObject("Tripped bus")};
            rig.Shell.shadowCastingMode=ShadowCastingMode.Off;
            rig.Shell.receiveShadows=false;
            rig.Ink.SetVector(TeamTint,Livery.ColorFor(hq.Side).linear);
            rig.Rubble.transform.SetParent(rig.Bus.transform,false);
            for(int s=-1;s<=1;s+=2){
                var body=ModelCatalog.WorkshopModel(s<0?"ruin_rubble0":"ruin_rubble1").transform.Find("body");
                var debris=PartAt(body.GetComponent<MeshFilter>().sharedMesh,Vector3.zero,Quaternion.identity,
                    body.GetComponent<MeshRenderer>().sharedMaterial);
                debris.transform.SetParent(rig.Rubble.transform,false);
                debris.transform.localPosition=new Vector3(3.21f*s,.12f,-3.96f);
                debris.transform.localScale=new Vector3(1.85f,1.4f,.94f);
            }
            return rig;
        }
        void DrawHomeCanopy(Post hq,bool show,bool local){
            int side=hq.Side;
            var rig=homeRigs[side];
            if(!show){
                if(rig!=null){
                    rig.Shell.enabled=false;
                    rig.Bus.gameObject.SetActive(false);
                }
                return;
            }
            var field=army.Battle.HomeField(side);
            if(field.Radius<=0)return;
            if(rig==null)rig=homeRigs[side]=RaiseCanopy(hq,field);
            rig.Bus.gameObject.SetActive(true);
            bool live=field.Strength>0;
            rig.Shell.enabled=live;
            var bus=live?relayPair:spentRelays;
            if(rig.Bus.sharedMesh!=bus)rig.Bus.sharedMesh=bus;
            rig.Rubble.SetActive(!live);
            if(!live)return;
            var paint=local?friendlyPaint:homePaint;
            if(rig.Shell.sharedMaterial!=paint)rig.Shell.sharedMaterial=paint;
            rig.Ink.SetVector(BusPower,new Vector4((float)field.Strength,(float)army.Works.Time,local?1:0,0));
            rig.Shell.SetPropertyBlock(rig.Ink);
        }
    }

    internal sealed partial class FortMesh
    {
        // Rounded shoulders above the last foundation corners, then a short skirt
        // under grade. The depth buffer clips it to hills, cuts and terraces.
        internal Mesh FieldShell(){
            const int sides=96,rows=24;
            for(int j=-1;j<rows;j++){
                float angle=Mathf.Max(0,j)*Mathf.PI/(2*rows);
                float r=Mathf.Sqrt(Mathf.Cos(angle));
                float h=j<0?-.3f:Mathf.Sin(angle);
                for(int i=0;i<sides;i++){
                    float a=i*(2*Mathf.PI/sides);
                    p.Add(P(r*Mathf.Cos(a),h,r*Mathf.Sin(a)));
                    if(j<0)continue;
                    int b=p.Count-1,c=i==0?b+sides-1:b-1;
                    indices.Add(c-sides);indices.Add(c);indices.Add(b);
                    indices.Add(c-sides);indices.Add(b);indices.Add(b-sides);
                }
            }
            int tip=p.Count;
            for(int i=0;i<sides;i++){
                indices.Add(tip-sides+i);indices.Add(tip);indices.Add(tip-sides+(i+1)%sides);
            }
            p.Add(Vector3.up);
            var mesh=new Mesh{name="Emergency field"};
            mesh.SetVertices(p);mesh.SetTriangles(indices,0);mesh.UploadMeshData(true);
            return mesh;
        }

        // Both circuit paths use the same porcelain-bushing endpoints as the
        // towers. Keep the feet in the free rear strip of the Command 1–3 slab.
        internal Mesh RelayBus(bool burnt){
            const float x=3.47f,z=-3.96f;
            const int charred=0x382f2a,rust=0x894429;
            for(int s=-1;s<=1;s+=2){
                float at=x*s;
                B(at,0,z,1.55f,.37f,1,stone);
                B(at,.37f,z,1.36f,.15f,.9f,burnt?charred:steel);
                if(burnt){
                    Beam(P(at,.43f,z),P(at-s*.54f,1.06f,z-.15f),.3f,charred);
                    Beam(P(at+s*.5f,.39f,z),P(at+s*.32f,1.39f,z+.13f),.13f,rust);
                    Beam(P(at+s*.26f,.88f,z),P(at-s*1.22f,.27f,z+.22f),.16f,steel);
                    Beam(P(at-s*.86f,.65f,z-.12f),P(at-s*1.85f,.13f,z),.13f,rust);
                    continue;
                }
                B(at,.5f,z,1.21f,1.48f,.8f,olive);
                Stripes(at,.62f,z+.36f,3);
                for(int i=0;i<4;i++)B(at,1.03f+.18f*i,z-.41f,.91f,.095f,.08f,coal);
                B(at,1.88f,z,1.45f,.19f,.96f,edge);
                for(int b=-1;b<=1;b+=2){
                    float track=z+.3f*b;
                    for(int i=0;i<4;i++){
                        float w=.58f-.09f*i,y=2+i*1.46f;
                        Beam(P(at+w*b,y,track),P(at+(w-.09f)*b,y+1.46f,track),.135f,steel);
                        Beam(P(at-w*b,y,track),P(at-(w-.09f)*b,y+1.46f,track),.135f,steel);
                        Beam(P(at-w*b,y,track),P(at+(w-.09f)*b,y+1.46f,track),.085f,i==0?rust:edge);
                        if(b==1)B(at,y,z,w*2+.18f,.1f,.8f,steel);
                    }
                    for(int k=0;k<4;k++)Drum(at,8+.11f*k,track,.15f,.09f,ivory);
                    Drum(at,8.43f,track,.085f,.15f,coal);
                }
                B(at,7.78f,z,1.13f,.23f,.94f,coal);
                B(at,8,z,.29f,.81f,.27f,steel);
                Drum(at,8.8f,z,.34f,.18f,yellow);
                Drum(at,8.98f,z,.25f,.49f,cyan);
                Drum(at,9.47f,z,.29f,.11f,steel);
            }
            if(!burnt)for(int b=-1;b<=1;b+=2){
                Vector3 Wire(float t)=>P(x*t,8.51f-(1-t*t)*(1.09f+.12f*b),z+.3f*b);
                for(int i=-6;i<6;i++)Beam(Wire(i/6f),Wire((i+1)/6f),.083f,black);
            }
            return Bake(burnt?"Fused relays":"Emergency bus");
        }
    }
}
