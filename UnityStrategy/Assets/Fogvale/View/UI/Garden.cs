using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class ArtGardenView
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly System.Action restartMatch;
        internal ArtGardenView(
            HudCanvas canvas, BattleSession session, FieldStyle lighting, MapTools terrainTools,
            System.Action restartMatch){
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.restartMatch=restartMatch;
        }

        internal int gardenView=1;
        internal TreeState specimen;
        readonly string[] stops={"自由观察","曲水河岸","山麓花甸","林下蕨丛","树木破坏","装备涂装","地表细节","水花近景","峡谷远眺","车辆试驶"};
        internal void GardenLens(int index){
            gardenView=index; session.Rig.Elevation=0;
            switch(index){
                case 1:session.Rig.Slope=19;session.Rig.Snap(-1,8,24,23);break;
                case 2:session.Rig.Elevation=1.3f;session.Rig.Slope=6;session.Rig.Snap(-22,18,11,3);break;
                case 3:session.Rig.Elevation=.8f;session.Rig.Slope=18;session.Rig.Snap(22,1,10,40);break;
                case 4:
                    specimen=null;double best=double.MaxValue;
                    foreach(var item in session.Troops.Scene.Objects){
                        if(item.Tree==null||item.Tree.Phase!=TreePhase.Standing||item.Model=="pine")continue;
                        double score=item.Tree.Root.Distance(new Place(-16,11,24));
                        if(score<best){best=score;specimen=item.Tree;}
                    }
                    if(specimen==null){terrainTools.notice="按 R 恢复树木";return;}
                    session.Rig.Elevation=2.4f;session.Rig.Slope=20;session.Rig.Snap(specimen.Root.I+3,specimen.Root.J,23,180);break;
                case 5:
                    var p=session.Troops.Units.Find(u=>u.Spec==Roster.tank).Position;
                    session.Rig.Slope=19;session.Rig.Elevation=1.24f;session.Rig.Snap(p.I,p.J,9,66);break;
                case 6:session.Rig.Slope=22;session.Rig.Snap(-18,14,5,68);break;
                case 7:session.Rig.Slope=17;session.Rig.Snap(3,8,8,21);break;
                case 8:session.Rig.Slope=12;session.Rig.Elevation=14;session.Rig.Snap(1,14,58,2);break;
                case 9:session.Rig.Slope=24;session.Rig.Snap(session.Troops.Base.I,session.Troops.Base.J,28,153);break;
            }
        }
        internal void ReadGarden(Keyboard k,Mouse m,float dt){
            if(k.hKey.wasPressedThisFrame)canvas.hidden=!canvas.hidden;
            if(k.rKey.wasPressedThisFrame){
                int site=gardenView;bool particles=session.bodies.EffectsOn;restartMatch();GardenLens(site);session.bodies.EffectsOn=particles;
                terrainTools.notice="场地已恢复";return;
            }
            if(k.f6Key.wasPressedThisFrame)lighting.SetProfile((lighting.quality+1)%3);
            if(k.f1Key.wasPressedThisFrame)lighting.wind=!lighting.wind;
            if(k.f2Key.wasPressedThisFrame)lighting.reflections=!lighting.reflections;
            if(k.f3Key.wasPressedThisFrame)session.bodies.EffectsOn=!session.bodies.EffectsOn;
            if(k.f4Key.wasPressedThisFrame){
                var sun=RenderSettings.sun;
                bool late=sun.transform.eulerAngles.x>28;
                sun.transform.rotation=Quaternion.Euler(late?17:34,late?123:-38,0);
                sun.color=late?new Color(1,.735f,.47f):new Color(1,.935f,.812f);
                sun.intensity=late?1.58f:1.53f;
            }
            lighting.GardenGlobals();
            for(int i=1;i<=8;i++)if(k[(Key)((int)Key.Digit1+i-1)].wasPressedThisFrame){GardenLens(i);terrainTools.notice="";}
            session.Rig.ReadInput(dt);session.View.Focus(session.mapCamera.transform.position);
            terrainTools.cursor.enabled=false;
            if(k.bKey.wasPressedThisFrame)terrainTools.brush=terrainTools.brush==Block.Dirt?Block.Stone:terrainTools.brush==Block.Stone?Block.Sand:Block.Dirt;
            if(k.tKey.wasPressedThisFrame){
                if(gardenView!=4||specimen?.Phase!=TreePhase.Standing)GardenLens(4);
                if(specimen!=null){
                    var r=specimen.Root;
                    session.Troops.Explosion(new Place(r.X-1.1,r.Y+.18,r.Z),1.9f);
                    terrainTools.notice="根部爆炸   ·   再按 T 观察下一棵";
                }
                return;
            }
            if(k.cKey.wasPressedThisFrame){
                int z=Mathf.Clamp(Mathf.RoundToInt(session.Rig.Focus.z),-67,67);
                int x=Mathf.RoundToInt((float)ArtGarden.River(z));
                if((gardenView!=7&&gardenView!=1)||Math.Abs(session.Rig.Focus.x-x)>7){GardenLens(7);z=8;x=3;}
                session.Troops.Splash(new Place(x,ArtGarden.Level+.02,z),k.shiftKey.isPressed?4:1.7,7);
                terrainTools.notice="水花   ·   Shift 增强";return;
            }
            if(k.vKey.wasPressedThisFrame){
                var car=session.Troops.Units.Find(u=>u.Spec==Roster.car);
                var goal=session.Troops.Map.Nearest(new Place(session.Troops.Base.X-8,session.Troops.Base.Y,session.Troops.Base.Z+2),car.Spec,7);
                if(car.Position.Distance(goal??car.Position)<3)goal=session.Troops.Map.Nearest(new Place(session.Troops.Base.X+8,session.Troops.Base.Y,session.Troops.Base.Z),car.Spec,7);
                if(goal.HasValue)session.Troops.Move(car,goal.Value);
                GardenLens(9);terrainTools.notice="侦察车试驶";return;
            }
            if(!session.Rig.Pick(session.mapCamera.ScreenPointToRay(m.position.ReadValue()),out var hit,out var prior))return;
            bool fill=k.shiftKey.isPressed;
            if(k.xKey.wasPressedThisFrame){
                int fallen=session.Troops.Explosion(new Place(hit.x,hit.y+1,hit.z),fill?4.2f:1.9f);
                terrainTools.notice=$"环境爆炸   ·   倒树 {fallen}";
            }else if(m.leftButton.wasPressedThisFrame){
                int n=terrainTools.Paint(fill?prior:hit,fill,0);session.View.Flush();
                terrainTools.notice=n==0?"此处有结构或树根保护":fill?"已填筑":"已开挖";
            }
        }
        internal void GardenOverlay(){
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/760f),.62f,1.55f);
            var original=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float sw=Screen.width/scale,sh=Screen.height/scale;
            void Box(float x,float y,float w,float h){
                GUI.color=new Color(.042f,.087f,.088f,.89f);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
                GUI.color=new Color(.86f,.726f,.394f);GUI.DrawTexture(new Rect(x,y,3,h),Texture2D.whiteTexture);GUI.color=Color.white;
            }
            string Flag(bool active)=>active?"开":"关";
            Box(20,20,342,69);GUI.Label(new Rect(37,26,312,28),"雾谷战区    /    光影试验场     "+stops[gardenView],canvas.hud);
            GUI.Label(new Rect(37,54,315,24),$"F6  {FieldStyle.QualityNames[lighting.quality]}     {session.Rig.Distance:0.0} m     {terrainTools.notice}",canvas.caption);
            Box(sw-403,20,382,39);GUI.Label(new Rect(sw-389,27,368,25),$"F1 风 {Flag(lighting.wind)}   F2 反射 {Flag(lighting.reflections&&lighting.quality>0)}   F3 特效 {Flag(session.bodies.EffectsOn)}   F4 日照",canvas.caption);
            float w=970,y=sh-110,l=(sw-w)/2;Box(l,y,w,90);
            GUI.Label(new Rect(l+19,y+6,w-20,25),"1 河岸    2 花甸    3 林间    4 倒树    5 装备    6 地表    7 水花    8 远眺       WASD 平移    右拖 环视    滚轮 缩放    Q E 旋转",canvas.hud);
            string mat=terrainTools.brush==Block.Stone?"石":terrainTools.brush==Block.Sand?"沙":"土";
            GUI.Label(new Rect(l+19,y+33,w-20,25),$"左键 开挖   Shift + 左键 填筑   B 材料〔{mat}〕    X 爆炸   C 水花   Shift 增强    T 倒树    V 车辆试驶    R 恢复场地",canvas.caption);
            GUI.Label(new Rect(l+19,y+57,w-20,25),"U / J 升降    中键拖动平移    Page Up / Down 俯仰    Shift 加速移动    H 隐藏或显示面板    Alt + F4 退出",canvas.caption);
            GUI.matrix=original;
        }
    }
}
