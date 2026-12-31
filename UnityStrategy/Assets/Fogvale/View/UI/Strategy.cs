using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    internal sealed class StrategyInput
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly PlayerSettings preferences;
        readonly TacticalMap miniMap;
        readonly FortGallery gallery;
        readonly FieldHud overlay;
        readonly System.Action restartMatch;
        readonly RulesDesk rulesDesk;
        internal Post InspectedSite=>rulesDesk.inspect;
        internal StrategyInput(
            LaunchOptions options, HudCanvas canvas, BattleSession session, FieldStyle lighting,
            MapTools terrainTools, UnitOrders unitOrders, ProjectControls worksUI, PlayerSettings preferences,
            TacticalMap miniMap, FortGallery gallery, FieldHud overlay, RulesDesk rulesDesk,
            System.Action restartMatch){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.preferences=preferences;
            this.miniMap=miniMap;
            this.gallery=gallery;
            this.overlay=overlay;
            this.restartMatch=restartMatch;
            this.rulesDesk=rulesDesk;
        }

        internal void CycleComparison(){
            canvas.comparison=(canvas.comparison+1)%3;
            if(worksUI.additions!=null)worksUI.additions.gameObject.SetActive(canvas.comparison==0);
            if(worksUI.removals!=null)worksUI.removals.gameObject.SetActive(canvas.comparison==0);
            terrainTools.cursor.enabled=false;
            unitOrders.draggingBox=unitOrders.pointOrder=false;
            overlay.DrawTerrainMap();
        }
        internal void CompareKey(Keyboard k){
            if(options.rules&&!canvas.settingsOpen&&k!=null&&k.f5Key.wasPressedThisFrame)CycleComparison();
        }
        internal SummitPlan.Stop[] stations;
        internal int station {get;private set;}
        internal void InitFront(){
            if(options.rules){overlay.ResetFront();session.pace=1;rulesDesk.HomeSide();return;}
            if(session.summit!=null)stations=session.summit.stations;
            else {
                var p=session.Troops.Base;var gun=session.Troops.Units.Find(u=>u.Spec==Roster.artillery).Position;
                var river=NearestWater(p);var grove=TreeAt(p);
                SummitPlan.Stop At(string name,Place a,float size)=>new SummitPlan.Stop{name=name,x=a.I,z=a.J,size=size};
                var plan=session.World.Camps;
                var front=plan?.Front.At(session.World)??grove?.Root??p;
                var centre=plan==null?p:plan.Point(session.World,(plan.First+plan.Last)/2);
                stations=new[]{At("指挥基地",p,23),At("河岸",river,30),At(plan==null?"林地":"前沿营地",front,21),
                    At("炮兵阵地",gun,17),At("驻地总览",centre,Mathf.Max(75,(float)p.Distance(front)*.57f+32)),At("全图",new Place(0,0,0),512)};
                if(plan!=null){
                    Array.Resize(ref stations,7);
                    stations[6]=At("林地",grove?.Root??p,21);
                }
            }
            Station(0);overlay.ResetFront();
            if(session.World.Camps!=null)unitOrders.feedback="F7 切换聚落外观    F8 逐栋查看    F10 三级对照";
        }
        internal void Station(int i){
            station=i;var s=stations[i];
            session.Rig.Frame(s.x,s.z,i==5?session.Rig.Overview:s.size,i==5?0:i==4?-.22f:.49f-(session.summit?.alongZ==true?Mathf.PI*.5f:0));
        }
        Place NearestWater(Place p){
            for(int r=0;r<session.World.Size;r++)for(int u=-r;u<=r;u++){
                for(int j=0;j<4;j++){
                    int x=p.I+(j<2?u:j==2?r:-r),z=p.J+(j>=2?u:j==0?r:-r);
                    if(!session.World.Inside(x,z))continue;
                    double y=session.World.WaterTop(x,z);
                    if(y!=Column.Dry&&y>=session.World.Top(x,z))return new Place(x,y,z);
                }
            }
            return p;
        }
        TreeState TreeAt(Place p){
            TreeState found=null;double best=double.MaxValue;
            foreach(var obj in session.Troops.Scene.Objects){
                if(obj.Tree?.Phase!=TreePhase.Standing)continue;
                double d=obj.Tree.Root.Distance(p);
                if(d<best){best=d;found=obj.Tree;}
            }
            return found;
        }
        internal void RosterKey(int index,bool append,bool keyboard=false){
            var k=Keyboard.current;
            if(keyboard&&(k.ctrlKey.isPressed||k.altKey.isPressed)){
                unitOrders.commandGroups[index]=unitOrders.selection.Count>0?new System.Collections.Generic.HashSet<Unit>(unitOrders.selection):null;
                unitOrders.feedback=unitOrders.selection.Count>0?$"已编入 {index+1} 队":"已恢复默认兵种键";return;
            }
            var group=keyboard?unitOrders.commandGroups[index]:null;
            bool all=true,visible=false;
            Unit first=null;
            foreach(var u in session.Troops.Units){
                if(!(group?.Contains(u)??(u.Spec==Roster.All[index])))continue;
                first??=u;all&=unitOrders.selection.Contains(u);
                var p=session.mapCamera.WorldToScreenPoint(unitOrders.Center(u));
                visible|=p.z>0&&p.x>=0&&p.x<Screen.width&&p.y>175*canvas.HudScale&&p.y<Screen.height-65*canvas.HudScale;
            }
            if(first==null)return;
            worksUI.LeaveMode();if(!append)unitOrders.selection.Clear();
            foreach(var u in session.Troops.Units)if(group?.Contains(u)??(u.Spec==Roster.All[index]))unitOrders.selection.Add(u);
            if(all||!visible)session.Rig.Frame(first.Position.I,first.Position.J,first.Spec.Air?32:Mathf.Min(session.Rig.Span,20),session.Rig.Heading);
        }
        internal void TestEffect(bool tree){
            worksUI.LeaveMode();
            var p=session.Rig.Focus;var here=new Place(p.x,p.y,p.z);
            if(tree){
                var target=TreeAt(here);if(target==null){unitOrders.feedback="此地图没有可倒树木";return;}
                var r=target.Root;
                session.Rig.Frame(r.I,r.J,13,session.Rig.Heading);
                session.bodies.DrawScenery(session.mapCamera);
                session.Troops.Explosion(new Place(r.X-1.1,r.Y+.18,r.Z),1.9f);
                unitOrders.feedback="根部爆炸 · 再按 K 切换下一棵";
            }else{
                var w=NearestWater(here);
                if(session.World.WaterTop(w.I,w.J)==Column.Dry){unitOrders.feedback="当前地图没有水体";return;}
                session.Rig.Frame(w.I,w.J,10,session.Rig.Heading);session.bodies.DrawScenery(session.mapCamera);
                session.Troops.Splash(w,4,8);unitOrders.feedback="涉水反馈 · 按 J 再次触发";
            }
        }
        bool panelLeftHeld;
        internal void ReadStrategy(Keyboard k,Mouse mouse,float dt){
            // A modal closes on press. Its matching release must not complete
            // a dig/fill rectangle begun earlier. Give only that release zero
            // drag distance, leaving shortcuts and the next click untouched.
            var left=mouse.leftButton;
            if(canvas.settingsOpen||miniMap.TacticalMapExpanded)panelLeftHeld=left.isPressed;
            else if(panelLeftHeld&&(!left.isPressed||left.wasPressedThisFrame)){
                panelLeftHeld=false;
                if(left.wasReleasedThisFrame&&!left.wasPressedThisFrame&&worksUI.projects&&worksUI.started&&worksUI.AreaMode)
                    unitOrders.leftStart=mouse.position.ReadValue();
            }
            if(canvas.settingsOpen){
                if(preferences.playerSettings)preferences.ReadPlayerSettings(k,mouse);
                else if(k.escapeKey.wasPressedThisFrame)canvas.settingsOpen=false;
                return;
            }
            if(options.rules){rulesDesk.RulesInput(k,mouse,dt);return;}
            if(gallery.ArtInput(k,dt))return;
            if(k.hKey.wasPressedThisFrame)canvas.hidden=!canvas.hidden;
            if(k.spaceKey.wasPressedThisFrame)session.paused=!session.paused;
            if(k.f6Key.wasPressedThisFrame){lighting.SetProfile((lighting.quality+1)%3);session.Rig.Frame(session.Rig.Focus.x,session.Rig.Focus.z,session.Rig.Span,session.Rig.Heading);unitOrders.feedback=FieldStyle.QualityNames[lighting.quality]+"画质";}
            if(k.f9Key.wasPressedThisFrame){options.range=true;restartMatch();return;}
            if(k.homeKey.wasPressedThisFrame)Station(0);
            if(k.cKey.wasPressedThisFrame)unitOrders.FocusUnit();
            if(k.jKey.wasPressedThisFrame){TestEffect(false);return;}
            if(k.kKey.wasPressedThisFrame){TestEffect(true);return;}
            if(k.tabKey.wasPressedThisFrame){bool value=!terrainTools.edit;worksUI.LeaveMode();terrainTools.edit=value;terrainTools.brushRadius=0;terrainTools.brush=Block.Dirt;}
            if(k.pKey.wasPressedThisFrame){if(worksUI.projects)worksUI.LeaveMode();else worksUI.ProjectMode(worksUI.request.Kind);}
            if(!terrainTools.edit){
                if(k.gKey.wasPressedThisFrame)worksUI.ProjectMode(ProjectKind.Dig);
                if(k.fKey.wasPressedThisFrame)worksUI.ProjectMode(ProjectKind.Fill);
                if(k.bKey.wasPressedThisFrame)worksUI.ProjectMode(ProjectKind.Bridge);
                if(k.rKey.wasPressedThisFrame)worksUI.ProjectMode(ProjectKind.Ramp);
                if(k.tKey.wasPressedThisFrame)worksUI.ProjectMode(ProjectKind.Tunnel);
            }
            if(terrainTools.edit){
                if(k.digit1Key.wasPressedThisFrame)terrainTools.brush=Block.Dirt;
                if(k.digit2Key.wasPressedThisFrame)terrainTools.brush=Block.Stone;
                if(k.digit3Key.wasPressedThisFrame)terrainTools.brush=Block.Grass;
                if(k.bKey.wasPressedThisFrame)terrainTools.brushRadius=1-terrainTools.brushRadius;
            }
            bool over=!canvas.hidden&&overlay.HudPointer(mouse);
            session.Rig.StrategyInput(dt,!over);
            session.View.Focus(session.mapCamera.transform.position);terrainTools.cursor.enabled=terrainTools.hovering=false;
            if(k.escapeKey.wasPressedThisFrame||(worksUI.projects||terrainTools.edit||worksUI.blastMode)&&mouse.rightButton.wasPressedThisFrame){
                if(canvas.moreOpen)canvas.moreOpen=false;
                else if(terrainTools.edit||worksUI.projects||worksUI.blastMode)worksUI.LeaveMode();
                else{unitOrders.selection.Clear();unitOrders.feedback="";unitOrders.draggingBox=unitOrders.pointOrder=false;}
                return;
            }
            if(over){
                if(!worksUI.projects&&!terrainTools.edit&&!worksUI.blastMode)unitOrders.ReadOrders(k,mouse,true);
                if(mouse.leftButton.wasReleasedThisFrame)unitOrders.draggingBox=false;
                if(mouse.rightButton.wasReleasedThisFrame)unitOrders.pointOrder=false;
                return;
            }
            if(worksUI.projects){worksUI.ReadProjects(k,mouse);terrainTools.cursor.enabled=terrainTools.hovering;return;}
            var pos=mouse.position.ReadValue();
            if(!terrainTools.edit&&!worksUI.blastMode)unitOrders.ReadOrders(k,mouse);
            if(!terrainTools.edit&&!worksUI.blastMode&&!k.xKey.wasPressedThisFrame)return;
            if(!session.Rig.Pick(session.mapCamera.ScreenPointToRay(pos),out var hit,out var prior))return;
            bool fill=k.shiftKey.isPressed;
            terrainTools.selected=terrainTools.edit&&fill?prior:hit;terrainTools.Preview(terrainTools.selected);terrainTools.cursor.enabled=terrainTools.hovering=true;
            if(k.xKey.wasPressedThisFrame||worksUI.blastMode&&mouse.leftButton.wasPressedThisFrame){
                int n=session.Troops.Explosion(new Place(hit.x,hit.y+1,hit.z),fill?4.1f:1.8f);
                unitOrders.feedback=terrainTools.notice=$"环境爆炸 · 倒树 {n}";
            }else if(k.iKey.wasPressedThisFrame)session.Troops.Impact(new Place(hit.x,hit.y+1,hit.z),session.World.At(hit.x,hit.y,hit.z,true));
            else if(terrainTools.edit&&mouse.leftButton.wasPressedThisFrame){
                var n=terrainTools.Paint(terrainTools.selected,fill,terrainTools.brushRadius);session.View.Flush();terrainTools.notice=n==0?"受保护或无改动":$"{(fill?"填筑":"挖掘")} {n} 格";
            }
        }
        internal void ReadClassic(Keyboard k,Mouse mouse){
            if(k.f6Key.wasPressedThisFrame)lighting.SetProfile((lighting.quality+1)%3);
            if(k.hKey.wasPressedThisFrame) canvas.hidden=!canvas.hidden;
            if(k.f9Key.wasPressedThisFrame){options.range=!options.range; restartMatch(); return;}
            if(k.pKey.wasPressedThisFrame){worksUI.projects=!worksUI.projects; terrainTools.edit=false; unitOrders.draggingBox=unitOrders.pointOrder=false; worksUI.SelectCrew(); worksUI.ResetSelection();}
            if(k.spaceKey.wasPressedThisFrame) session.fast=!session.fast;
            if(k.tabKey.wasPressedThisFrame){terrainTools.edit=!terrainTools.edit; worksUI.projects=false; worksUI.ResetSelection(); terrainTools.notice="";}
            if(k.escapeKey.wasPressedThisFrame) terrainTools.edit=false;
            if(k.digit1Key.wasPressedThisFrame) terrainTools.brush=Block.Dirt;
            if(k.digit2Key.wasPressedThisFrame) terrainTools.brush=Block.Stone;
            if(k.digit3Key.wasPressedThisFrame) terrainTools.brush=Block.Grass;
            if(k.bKey.wasPressedThisFrame) terrainTools.brushRadius=1-terrainTools.brushRadius;
            if(!worksUI.projects&&!options.range){
            if(k.rKey.wasPressedThisFrame){
                options.seed=BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0).ToString();
                restartMatch();
            }
            if(k.fKey.wasPressedThisFrame){
                options.landscape=LaunchOptions.terrains[(Array.IndexOf(LaunchOptions.terrains,options.landscape)+1)%LaunchOptions.terrains.Length]; restartMatch();
            }
            if(k.mKey.wasPressedThisFrame){options.size=options.size==512?1024:512; restartMatch();}
            if(k.gKey.wasPressedThisFrame){options.heightRange=LaunchOptions.ranges[(Array.IndexOf(LaunchOptions.ranges,options.heightRange)+1)%LaunchOptions.ranges.Length]; restartMatch();}
            }
            session.Rig.ReadInput(Mathf.Min(Time.unscaledDeltaTime,.05f));
            session.View.Focus(session.mapCamera.transform.position);
            terrainTools.hovering=false;
            if(worksUI.projects) worksUI.ReadProjects(k,mouse);
            else if(!terrainTools.edit) unitOrders.ReadOrders(k,mouse);
            if(terrainTools.edit&&session.Rig.Distance<=105&&session.Rig.Pick(session.mapCamera.ScreenPointToRay(mouse.position.ReadValue()),out var hit,out var prior)){
                bool add=k.shiftKey.isPressed;
                terrainTools.selected=add?prior:hit;
                terrainTools.Preview(terrainTools.selected); terrainTools.hovering=true;
                if(k.xKey.wasPressedThisFrame){
                    var point=new Place(hit.x,hit.y+1,hit.z);
                    int trees=session.Troops.Explosion(point,add?4.1f:1.65f);
                    terrainTools.notice=$"环境爆炸 · {trees} 棵树开始倾倒";
                }else if(k.iKey.wasPressedThisFrame){
                    session.Troops.Impact(new Place(hit.x,hit.y+1,hit.z),session.World.At(hit.x,hit.y,hit.z,true));
                    terrainTools.notice="命中反馈";
                }else if(mouse.leftButton.wasPressedThisFrame){
                    int count=terrainTools.Paint(terrainTools.selected,add,terrainTools.brushRadius);
                    session.View.Flush(); terrainTools.notice=$"{(add?"填筑":"挖掘")} {count} 格    更新 {session.View.Rebuilt} 个区块";
                }
            }
            terrainTools.cursor.enabled=terrainTools.hovering;
        }
    }
}
