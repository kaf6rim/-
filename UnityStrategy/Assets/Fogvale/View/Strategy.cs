using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        SummitPlan.Stop[] stations;
        int station;
        void InitFront(){
            if(rules){ResetFront();pace=1;HomeSide();return;}
            if(summit!=null)stations=summit.stations;
            else {
                var p=Troops.Base;var gun=Troops.Units.Find(u=>u.Spec==Roster.artillery).Position;
                var river=NearestWater(p);var grove=TreeAt(p);
                SummitPlan.Stop At(string name,Place a,float size)=>new SummitPlan.Stop{name=name,x=a.I,z=a.J,size=size};
                var plan=World.Camps;
                var front=plan?.Front.At(World)??grove?.Root??p;
                var centre=plan==null?p:plan.Point(World,(plan.First+plan.Last)/2);
                stations=new[]{At("指挥基地",p,23),At("河岸",river,30),At(plan==null?"林地":"前沿营地",front,21),
                    At("炮兵阵地",gun,17),At("驻地总览",centre,Mathf.Max(75,(float)p.Distance(front)*.57f+32)),At("全图",new Place(0,0,0),512)};
                if(plan!=null){
                    Array.Resize(ref stations,7);
                    stations[6]=At("林地",grove?.Root??p,21);
                }
            }
            Station(0);ResetFront();
            if(World.Camps!=null)feedback="F7 切换聚落外观    F8 逐栋查看    F10 三级对照";
        }
        void Station(int i){
            station=i;var s=stations[i];
            Rig.Frame(s.x,s.z,i==5?Rig.Overview:s.size,i==5?0:i==4?-.22f:.49f-(summit?.alongZ==true?Mathf.PI*.5f:0));
        }
        Place NearestWater(Place p){
            for(int r=0;r<World.Size;r++)for(int u=-r;u<=r;u++){
                for(int j=0;j<4;j++){
                    int x=p.I+(j<2?u:j==2?r:-r),z=p.J+(j>=2?u:j==0?r:-r);
                    if(!World.Inside(x,z))continue;
                    double y=World.WaterTop(x,z);
                    if(y!=Column.Dry&&y>=World.Top(x,z))return new Place(x,y,z);
                }
            }
            return p;
        }
        TreeState TreeAt(Place p){
            TreeState found=null;double best=double.MaxValue;
            foreach(var obj in Troops.Scene.Objects){
                if(obj.Tree?.Phase!=TreePhase.Standing)continue;
                double d=obj.Tree.Root.Distance(p);
                if(d<best){best=d;found=obj.Tree;}
            }
            return found;
        }
        readonly System.Collections.Generic.HashSet<Unit>[] commandGroups=new System.Collections.Generic.HashSet<Unit>[9];
        void RosterKey(int index,bool append,bool keyboard=false){
            var k=Keyboard.current;
            if(keyboard&&(k.ctrlKey.isPressed||k.altKey.isPressed)){
                commandGroups[index]=selection.Count>0?new System.Collections.Generic.HashSet<Unit>(selection):null;
                feedback=selection.Count>0?$"已编入 {index+1} 队":"已恢复默认兵种键";return;
            }
            var group=keyboard?commandGroups[index]:null;
            bool all=true,visible=false;
            Unit first=null;
            foreach(var u in Troops.Units){
                if(!(group?.Contains(u)??(u.Spec==Roster.All[index])))continue;
                first??=u;all&=selection.Contains(u);
                var p=mapCamera.WorldToScreenPoint(Center(u));
                visible|=p.z>0&&p.x>=0&&p.x<Screen.width&&p.y>175*HudScale&&p.y<Screen.height-65*HudScale;
            }
            if(first==null)return;
            LeaveMode();if(!append)selection.Clear();
            foreach(var u in Troops.Units)if(group?.Contains(u)??(u.Spec==Roster.All[index]))selection.Add(u);
            if(all||!visible)Rig.Frame(first.Position.I,first.Position.J,first.Spec.Air?32:Mathf.Min(Rig.Span,20),Rig.Heading);
        }
        void StopSelection(){
            int stopped=0;
            foreach(var u in selection)if(Troops.Stop(u))stopped++;
            feedback=stopped>0?$"{stopped} 个单位停止，飞机就近盘旋":"施工中请先取消工单";
        }
        void LeaveMode(){
            edit=projects=blastMode=draggingBox=pointOrder=false;
            ResetSelection();cursor.enabled=hovering=false;feedback=notice="";
        }
        void ProjectMode(ProjectKind kind){
            LeaveMode();projects=true;SelectCrew();SelectKind(kind);
        }
        void TestEffect(bool tree){
            LeaveMode();
            var p=Rig.Focus;var here=new Place(p.x,p.y,p.z);
            if(tree){
                var target=TreeAt(here);if(target==null){feedback="此地图没有可倒树木";return;}
                var r=target.Root;
                Rig.Frame(r.I,r.J,13,Rig.Heading);
                bodies.DrawScenery(mapCamera);
                Troops.Explosion(new Place(r.X-1.1,r.Y+.18,r.Z),1.9f);
                feedback="根部爆炸 · 再按 K 切换下一棵";
            }else{
                var w=NearestWater(here);
                if(World.WaterTop(w.I,w.J)==Column.Dry){feedback="当前地图没有水体";return;}
                Rig.Frame(w.I,w.J,10,Rig.Heading);bodies.DrawScenery(mapCamera);
                Troops.Splash(w,4,8);feedback="涉水反馈 · 按 J 再次触发";
            }
        }
        bool blastMode,panelLeftHeld;
        void ReadStrategy(Keyboard k,Mouse mouse,float dt){
            // A modal closes on press. Its matching release must not complete
            // a dig/fill rectangle begun earlier. Give only that release zero
            // drag distance, leaving shortcuts and the next click untouched.
            var left=mouse.leftButton;
            if(settingsOpen||TacticalMapExpanded)panelLeftHeld=left.isPressed;
            else if(panelLeftHeld&&(!left.isPressed||left.wasPressedThisFrame)){
                panelLeftHeld=false;
                if(left.wasReleasedThisFrame&&!left.wasPressedThisFrame&&projects&&started&&AreaMode)
                    leftStart=mouse.position.ReadValue();
            }
            if(settingsOpen){
                if(playerSettings)ReadPlayerSettings(k,mouse);
                else if(k.escapeKey.wasPressedThisFrame)settingsOpen=false;
                return;
            }
            if(rules){RulesInput(k,mouse,dt);return;}
            if(ArtInput(k,dt))return;
            if(k.hKey.wasPressedThisFrame)hidden=!hidden;
            if(k.spaceKey.wasPressedThisFrame)paused=!paused;
            if(k.f6Key.wasPressedThisFrame){SetProfile((quality+1)%3);Rig.Frame(Rig.Focus.x,Rig.Focus.z,Rig.Span,Rig.Heading);feedback=QualityNames[quality]+"画质";}
            if(k.f9Key.wasPressedThisFrame){range=true;NewWorld();return;}
            if(k.homeKey.wasPressedThisFrame)Station(0);
            if(k.cKey.wasPressedThisFrame)FocusUnit();
            if(k.jKey.wasPressedThisFrame){TestEffect(false);return;}
            if(k.kKey.wasPressedThisFrame){TestEffect(true);return;}
            if(k.tabKey.wasPressedThisFrame){bool value=!edit;LeaveMode();edit=value;brushRadius=0;brush=Block.Dirt;}
            if(k.pKey.wasPressedThisFrame){if(projects)LeaveMode();else ProjectMode(request.Kind);}
            if(!edit){
                if(k.gKey.wasPressedThisFrame)ProjectMode(ProjectKind.Dig);
                if(k.fKey.wasPressedThisFrame)ProjectMode(ProjectKind.Fill);
                if(k.bKey.wasPressedThisFrame)ProjectMode(ProjectKind.Bridge);
                if(k.rKey.wasPressedThisFrame)ProjectMode(ProjectKind.Ramp);
                if(k.tKey.wasPressedThisFrame)ProjectMode(ProjectKind.Tunnel);
            }
            if(edit){
                if(k.digit1Key.wasPressedThisFrame)brush=Block.Dirt;
                if(k.digit2Key.wasPressedThisFrame)brush=Block.Stone;
                if(k.digit3Key.wasPressedThisFrame)brush=Block.Grass;
                if(k.bKey.wasPressedThisFrame)brushRadius=1-brushRadius;
            }
            bool over=!hidden&&HudPointer(mouse);
            Rig.StrategyInput(dt,!over);
            View.Focus(mapCamera.transform.position);cursor.enabled=hovering=false;
            if(k.escapeKey.wasPressedThisFrame||(projects||edit||blastMode)&&mouse.rightButton.wasPressedThisFrame){
                if(moreOpen)moreOpen=false;
                else if(edit||projects||blastMode)LeaveMode();
                else{selection.Clear();feedback="";draggingBox=pointOrder=false;}
                return;
            }
            if(over){
                if(!projects&&!edit&&!blastMode)ReadOrders(k,mouse,true);
                if(mouse.leftButton.wasReleasedThisFrame)draggingBox=false;
                if(mouse.rightButton.wasReleasedThisFrame)pointOrder=false;
                return;
            }
            if(projects){ReadProjects(k,mouse);cursor.enabled=hovering;return;}
            var pos=mouse.position.ReadValue();
            if(!edit&&!blastMode)ReadOrders(k,mouse);
            if(!edit&&!blastMode&&!k.xKey.wasPressedThisFrame)return;
            if(!Rig.Pick(mapCamera.ScreenPointToRay(pos),out var hit,out var prior))return;
            bool fill=k.shiftKey.isPressed;
            selected=edit&&fill?prior:hit;Preview(selected);cursor.enabled=hovering=true;
            if(k.xKey.wasPressedThisFrame||blastMode&&mouse.leftButton.wasPressedThisFrame){
                int n=Troops.Explosion(new Place(hit.x,hit.y+1,hit.z),fill?4.1f:1.8f);
                feedback=notice=$"环境爆炸 · 倒树 {n}";
            }else if(k.iKey.wasPressedThisFrame)Troops.Impact(new Place(hit.x,hit.y+1,hit.z),World.At(hit.x,hit.y,hit.z,true));
            else if(edit&&mouse.leftButton.wasPressedThisFrame){
                var n=Paint(selected,fill,brushRadius);View.Flush();notice=n==0?"受保护或无改动":$"{(fill?"填筑":"挖掘")} {n} 格";
            }
        }
    }
}
