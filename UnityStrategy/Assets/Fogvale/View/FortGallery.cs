using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        internal Mesh Deck(){
            B(0,-1.1f,0,120,.31f,80,coal);
            for(int k=-12;k<=12;k++){
                B(k*3,-.79f,0,.027f,.015f,68,steel);
                B(0,-.79f,k*3,86,.015f,.027f,steel);
            }
            for(int i=-26;i<=26;i++){
                B(i*.82f,-.786f,7.69f,.066f,.019f,i%5==0?.51f:.23f,i%5==0?khaki:edge);
            }
            return Bake("Survey grid");
        }
    }
    internal sealed partial class ArmyView
    {
        internal const int ExhibitLayer=30;
        Transform stage;
        readonly MeshFilter[] exhibits=new MeshFilter[3];
        readonly Transform[] stands=new Transform[3];
        internal void Catalogue(Facility type,float degrees){
            if(stage==null){
                stage=PartAt(Own(new FortMesh(1).Deck()),new Vector3(0,1250,0),Quaternion.identity,enamel,ExhibitLayer).transform;
                for(int i=0;i<3;i++){
                    var p=stage.position+Vector3.right*((i-1)*14.4f);
                    stands[i]=PartAt(Own(new FortMesh(1).Stand(i+1)),p,Quaternion.identity,enamel,ExhibitLayer).transform;
                    stands[i].SetParent(stage,true);
                    exhibits[i]=PartAt(Design(type,i+1),p,Quaternion.identity,buildingPaint,ExhibitLayer);
                    exhibits[i].transform.SetParent(stands[i],true);
                }
            }
            stage.gameObject.SetActive(true);
            for(int i=0;i<3;i++){
                exhibits[i].sharedMesh=Design(type,i+1);
                stands[i].rotation=Quaternion.Euler(0,degrees,0);
            }
        }
        internal void HideCatalogue()=>stage.gameObject.SetActive(false);
        internal bool BoundsFit(){
            bool ok=true;
            foreach(var f in army.Scene.Facilities)for(int l=1;l<=3;l++){
                var b=Design(f.Type,l).bounds;
                float x=Mathf.Abs(b.center.x)+b.extents.x,z=Mathf.Abs(b.center.z)+b.extents.z;
                if(f.Turns%2==1)(x,z)=(z,x);
                if(x>f.Lot.HalfX+.001||z>f.Lot.HalfZ+.001||b.max.y+.18>f.Lot.Height){
                    Debug.LogError($"Overflow {f.Type} L{l} {x} / {z} / {b.max.y+.18}");ok=false;
                }
            }
            return ok;
        }
    }
    internal sealed class FortGallery
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly UnitOrders unitOrders;
        internal FortGallery(HudCanvas canvas, BattleSession session, UnitOrders unitOrders){
            this.canvas=canvas;
            this.session=session;
            this.unitOrders=unitOrders;
        }

        readonly string[] labels={"指挥基地","兵营","兵工厂","资源采集器","资源仓库","高射炮","对地阵地炮","防空保护罩"};
        readonly string[] captions={
            "野战指挥所    /    通信站    /    联合指挥塔","单拱营房    /    双栋营舍    /    连廊营区",
            "装配工棚    /    吊装车间    /    重型厂房","露天井架    /    高位料斗    /    提升站",
            "储料棚    /    装卸库    /    双跨仓储站","单管炮座    /    双联炮座    /    四联防空台",
            "沙袋炮位    /    环形炮垒    /    装甲炮堡","发射桩    /    三柱环阵    /    悬浮核心"
        };
        internal bool catalogue {get;private set;}
        bool wasPaused,wasHidden;
        internal static readonly Facility[] galleryTypes={Facility.Command,Facility.Quarters,Facility.Arsenal,Facility.Extractor,Facility.Depot,Facility.Flak,Facility.Battery,Facility.Shield};
        internal int currentType;
        int oldMask;
        float oldAngle,oldSize;
        internal float displayAngle {get;private set;}
        Vector3 oldFocus;
        internal void ShowCatalogue(){
            if(!catalogue){
                oldFocus=session.Rig.Focus;oldSize=session.Rig.Span;oldAngle=session.Rig.Heading;oldMask=session.mapCamera.cullingMask;
                wasPaused=session.paused;session.paused=true;wasHidden=canvas.hidden;catalogue=true;
                session.mapCamera.cullingMask=1<<ArmyView.ExhibitLayer;displayAngle=0;
            }
            float span=Mathf.Max(10,22.7f/session.mapCamera.aspect);
            session.Rig.Frame(0,0,span,0);
            float d=Vector3.Distance(session.mapCamera.transform.position,session.Rig.Focus);
            var rot=Quaternion.Euler(32,180,0);
            session.mapCamera.transform.SetPositionAndRotation(new Vector3(0,1252.32f,0)-rot*Vector3.forward*d,rot);
            session.bodies.Catalogue(galleryTypes[currentType],displayAngle-(galleryTypes[currentType]==Facility.Flak||galleryTypes[currentType]==Facility.Battery?52:28));
        }
        internal void EndCatalogue(){
            session.bodies.HideCatalogue();session.mapCamera.cullingMask=oldMask;
            catalogue=false;session.paused=wasPaused;canvas.hidden=wasHidden;
            session.Rig.Frame(oldFocus.x,oldFocus.z,oldSize,oldAngle);
        }
        internal bool ArtInput(Keyboard k,float dt){
            if(session.Troops.Scene?.Facilities.Count==0||session.World.Camps==null)return false;
            if(k.f10Key.wasPressedThisFrame||catalogue&&k.escapeKey.wasPressedThisFrame){
                if(catalogue)EndCatalogue();
                else {ShowCatalogue();canvas.hidden=false;}
                return true;
            }
            if(catalogue){
                if(k.rightArrowKey.wasPressedThisFrame||k.f8Key.wasPressedThisFrame)currentType=(currentType+1)%8;
                if(k.leftArrowKey.wasPressedThisFrame)currentType=(currentType+7)%8;
                displayAngle+=(k.qKey.isPressed?1:k.eKey.isPressed?-1:0)*dt*64;
                ShowCatalogue();return true;
            }
            if(k.f7Key.wasPressedThisFrame){
                session.bodies.TierView(session.bodies.Tier%3+1);
                unitOrders.feedback=$"聚落外观  {session.bodies.Tier} 级     F8 逐栋查看    F10 三级对照";return true;
            }
            if(k.f8Key.wasPressedThisFrame){
                int step=0;
                do{
                    currentType=(currentType+1)%8;
                    var match=session.Troops.Scene.Facilities.Find(f=>f.Type==galleryTypes[currentType]);
                    if(match.Lot.Height==0)continue;
                    session.Rig.Frame((float)match.Lot.X,(float)match.Lot.Z,10,(30+90*match.Turns)*Mathf.Deg2Rad);
                    unitOrders.feedback=labels[currentType]+"    "+session.bodies.Tier+" 级    F10 对照";break;
                }while(++step<8);
                return true;
            }
            return false;
        }
        internal void GalleryHud(){
            float w=Screen.width,h=Screen.height;
            float s=Mathf.Min(w/1440,h/810);
            void Text(string label,float y,int size,Color c){
                var style=new GUIStyle(canvas.hud){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.RoundToInt(size*s)};
                style.normal.textColor=c;
                GUI.Label(new Rect(0,y-size*s,w,2*size*s),label,style);
            }
            Text($"雾谷战区    /    军事设施      {currentType+1:00}    /    08",h*.057f,17,new Color(1,.76f,.39f));
            Text(labels[currentType],h*.124f,37,Color.white);
            var sides=captions[currentType].Split('/');
            for(int j=0;j<3;j++){
                float shift=(j-1)*14.4f*h/(session.Rig.Span*2);
                var style=new GUIStyle(canvas.hud){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.RoundToInt(22*s)};
                style.normal.textColor=new Color(1,.85f,.62f);
                GUI.Label(new Rect(shift,h*.835f-24*s,w,48*s),$"0{j+1}    {sides[j].Trim()}",style);
            }
            Text("←  →  切换建筑          Q  E  旋转          F10  返回战区",h*.938f,18,new Color(.77f,.88f,.92f));
        }
    }
}
