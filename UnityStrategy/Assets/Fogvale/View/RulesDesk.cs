using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    internal sealed class RulesDesk
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly PlayerSettings preferences;
        readonly SquadOrders squads;
        readonly TacticalMap miniMap;
        readonly FieldHud overlay;
        internal RulesDesk(
            LaunchOptions options, HudCanvas canvas, BattleSession session, FieldStyle lighting,
            MapTools terrainTools, UnitOrders unitOrders, ProjectControls worksUI, PlayerSettings preferences,
            SquadOrders squads, TacticalMap miniMap, FieldHud overlay){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.preferences=preferences;
            this.squads=squads;
            this.miniMap=miniMap;
            this.overlay=overlay;
        }

        static readonly Facility[] defencePalette={Facility.Flak,Facility.Battery,Facility.Shield,Facility.MachineGun,Facility.Watch};
        static readonly (Facility kind,string label)[] basePalette={
            (Facility.Command,"指挥"),(Facility.Quarters,"兵营"),(Facility.Arsenal,"工厂"),(Facility.Extractor,"采集"),(Facility.Depot,"仓库")};
        internal Post inspect {get;private set;}
        Grade strength=Grade.Normal;
        internal static Rect RuleBounds(float w)=>new Rect(w-333,118,317,464);
        internal void HomeSide(){
            worksUI.LeaveMode();unitOrders.selection.Clear();squads.attackWalk=false;squads.placing=null;
            inspect=session.Game.Current.Get(Facility.Command);worksUI.current=null;worksUI.CycleJob();worksUI.SelectCrew();
            var site=session.World.Camps.Sites[session.Game.Active];squads.compact=false;
            session.Rig.Observations=session.View;
            if(options.fieldBuild)session.Rig.FrameHome(site.X,site.Z);else session.Rig.Frame(site.X,site.Z,38,.22f);
            overlay.DrawTerrainMap();unitOrders.feedback=session.commander==null?"选择设施升级   ·   兵工厂训练   ·   F2 切换指挥方":"蓝方指挥   ·   兵工厂训练   ·   空格暂停下令";
        }
        internal void Flip(){if(session.commander==null){session.Game.Switch();HomeSide();}}
        void LookAt(Post p){inspect=p;unitOrders.selection.Clear();session.Rig.Frame(p.At.I,p.At.J,22,session.Rig.Heading);}
        Unit FirstFriendly(){
            foreach(var u in unitOrders.selection)if(u.Type.Seats>0)return u;
            foreach(var u in unitOrders.selection)return u;
            return null;
        }
        void RetreatAll(){
            foreach(var u in unitOrders.selection)session.Game.Retreat(u);
            unitOrders.feedback=session.Game.Message;
        }
        void LoadParty(){
            var v=FirstFriendly();
            if(v==null||v.Type.Seats==0){unitOrders.feedback="框选一辆运输工具和附近乘员";return;}
            foreach(var u in unitOrders.selection)if(u!=v)session.Game.Load(v,u);
            unitOrders.feedback=session.Game.Message;
        }
        Post LotAt(Vector3Int hit){
            foreach(var b in session.Game.Posts)
                if((b.Side==session.Game.Active&&(b.Hp>0||b.Established)||b.Hp>0&&session.Game.Visible(session.Game.Active,b.At.I,b.At.J))&&b.Site.Lot.Contains(hit.x,hit.z,.01))return b;
            return null;
        }
        internal void RulesInput(Keyboard k,Mouse m,float dt){
            unitOrders.selection.RemoveWhere(u=>!u.Ready||u.Side!=session.Game.Active);
            if(miniMap.TacticalMapExpanded&&k.escapeKey.wasPressedThisFrame){miniMap.ToggleTacticalMap();return;}
            if(canvas.comparison!=0||miniMap.TacticalMapExpanded){
                if(k.hKey.wasPressedThisFrame){canvas.hidden=!canvas.hidden;miniMap.TacticalMapExpanded=false;}
                unitOrders.draggingBox=unitOrders.pointOrder=false;
                bool onMap=!canvas.hidden&&overlay.HudPointer(m);
                if(preferences.playerSettings)return;
                session.Rig.StrategyInput(dt,!onMap);
                session.View.Focus(session.mapCamera.transform.position);terrainTools.cursor.enabled=terrainTools.hovering=false;
                return;
            }
            if(inspect!=null&&inspect.Side!=session.Game.Active&&(!inspect.Live||!session.Game.Visible(session.Game.Active,inspect.At.I,inspect.At.J)))inspect=null;
            if(k.f2Key.wasPressedThisFrame){Flip();return;}
            if(k.hKey.wasPressedThisFrame)canvas.hidden=!canvas.hidden;
            if(k.f6Key.wasPressedThisFrame)lighting.SetProfile((lighting.quality+1)%3);
            if(k.homeKey.wasPressedThisFrame)HomeSide();
            if(k.spaceKey.wasPressedThisFrame)session.paused=!session.paused;
            if(k.escapeKey.wasPressedThisFrame){worksUI.LeaveMode();squads.attackWalk=false;squads.placing=null;unitOrders.selection.Clear();inspect=null;return;}
            if(k.pKey.wasPressedThisFrame){squads.placing=null;if(worksUI.projects)worksUI.LeaveMode();else worksUI.ProjectMode(worksUI.request.Kind);}
            bool over=!canvas.hidden&&overlay.HudPointer(m);
            if(preferences.playerSettings)return;
            session.Rig.StrategyInput(dt,!over);
            session.View.Focus(session.mapCamera.transform.position);terrainTools.cursor.enabled=terrainTools.hovering=false;
            if(over||session.Game.Result!=0){
                if(m.leftButton.wasReleasedThisFrame)unitOrders.draggingBox=false;
                if(m.rightButton.wasReleasedThisFrame)unitOrders.pointOrder=false;
                return;
            }
            if(worksUI.projects){if(m.rightButton.wasPressedThisFrame)worksUI.LeaveMode();else worksUI.ReadProjects(k,m);terrainTools.cursor.enabled=terrainTools.hovering;return;}
            if(k.vKey.wasPressedThisFrame||k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){
                if(k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){unitOrders.selection.Clear();foreach(var u in session.Troops.Units)if(u.Ready&&u.Side==session.Game.Active)unitOrders.selection.Add(u);inspect=null;}
                else squads.attackWalk=!squads.attackWalk;
            }
            squads.ReadSquadKeys(k);
            if(k.cKey.wasPressedThisFrame&&unitOrders.selection.Count>0)unitOrders.FocusUnit();
            if(k.zKey.wasPressedThisFrame)unitOrders.StopSelection();
            if(k.rKey.wasPressedThisFrame)RetreatAll();
            if(k.lKey.wasPressedThisFrame)LoadParty();
            if(k.uKey.wasPressedThisFrame){session.Game.Unload(FirstFriendly());unitOrders.feedback=session.Game.Message;}
            var pos=m.position.ReadValue();
            bool ground=session.Rig.Pick(session.mapCamera.ScreenPointToRay(pos),out var hit,out _);
            if(squads.placing.HasValue){
                if(m.rightButton.wasPressedThisFrame){squads.placing=null;return;}
                squads.quote=null;
                if(ground&&session.Game.Visible(session.Game.Active,hit.x,hit.z)){
                    if(squads.placing==Facility.Extractor){
                        foreach(var mine in session.World.Camps.Mines)if(Math.Abs(mine.I-hit.x)<=5&&Math.Abs(mine.J-hit.z)<=5){
                            hit=new Vector3Int(mine.I,(int)session.View.ObservedMap.Top(mine.I,mine.J)-1,mine.J);break;
                        }
                    }
                    worksUI.SelectCrew();squads.quote=session.Game.PreviewBuild(squads.placing.Value,hit.x,hit.z,strength);
                    terrainTools.brushRadius=TrialRules.Buildings[squads.placing.Value].Half;terrainTools.Preview(hit);terrainTools.brushRadius=0;terrainTools.cursor.enabled=true;
                    if(m.leftButton.wasPressedThisFrame){
                        worksUI.SelectCrew();
                        if(session.Game.Build(squads.placing.Value,hit.x,hit.z,strength)){squads.placing=null;inspect=LotAt(hit);unitOrders.selection.Clear();}
                        unitOrders.feedback=session.Game.Message;
                    }
                }
                return;
            }
            if(m.leftButton.wasPressedThisFrame){unitOrders.draggingBox=true;unitOrders.leftStart=pos;}
            if(unitOrders.draggingBox&&m.leftButton.wasReleasedThisFrame){
                unitOrders.draggingBox=false;inspect=null;
                if(!k.shiftKey.isPressed&&!k.ctrlKey.isPressed)unitOrders.selection.Clear();
                if(Vector2.Distance(pos,unitOrders.leftStart)>6){
                    var box=UnitOrders.Box(unitOrders.leftStart,pos);
                    foreach(var u in session.Troops.Units)if(u.Side==session.Game.Active&&u.Ready){
                        var pt=session.mapCamera.WorldToScreenPoint(unitOrders.Center(u));
                        if(pt.z>0&&box.Contains(pt)){if(k.ctrlKey.isPressed)unitOrders.selection.Remove(u);else unitOrders.selection.Add(u);}
                    }
                }else{
                    var u=unitOrders.PickUnit(pos);
                    if(u!=null&&u.Ready&&u.Side==session.Game.Active){if(!unitOrders.selection.Add(u))unitOrders.selection.Remove(u);}
                    else if(ground){inspect=LotAt(hit);if(inspect!=null)squads.compact=false;}
                }
                worksUI.SelectCrew();
            }
            if(m.rightButton.wasPressedThisFrame){unitOrders.pointOrder=true;unitOrders.rightStart=pos;}
            if(unitOrders.pointOrder&&m.rightButton.wasReleasedThisFrame){
                unitOrders.pointOrder=false;
                if(Vector2.Distance(pos,unitOrders.rightStart)>6||unitOrders.selection.Count==0)return;
                var target=unitOrders.PickUnit(pos);var b=ground?LotAt(hit):null;
                if(target!=null&&!session.Game.See(target))target=null;
                if(target!=null&&target.Side!=session.Game.Active||b!=null&&b.Side!=session.Game.Active){
                    var aim=target!=null&&target.Side!=session.Game.Active?new Contact(target):new Contact(b);
                    int accepted=0;foreach(var u in unitOrders.selection)if(session.Game.Attack(u,aim))accepted++;
                    unitOrders.feedback=accepted>0?$"集中攻击 #{aim.RefId}  ·  {accepted}/{unitOrders.selection.Count} 已接令":session.Game.Message;
                }else if(ground){
                    var dest=new Place(hit.x,session.View.ObservedMap.Get(hit.x,hit.y,hit.z).Top(hit.y),hit.z);
                    squads.SquadMove(dest);
                }
            }
        }
        internal void RulesPanel(float w,float h){
            if(canvas.comparison!=0){
                canvas.FrameBox(new Rect(16,16,296,45),HudCanvas.panel,HudCanvas.line);
                canvas.Text(30,18,270,40,canvas.comparison==1?"B　全部已探明    ·    F5 切换":"C　全部未探明    ·    F5 切换",HudCanvas.ink,16,true);
                if(options.fieldBuild)preferences.DrawGear(w);
                overlay.MapPanel(h);
                return;
            }
            var f=session.Game.Current;int side=session.Game.Active;
            var one=FirstFriendly();
            if(!canvas.clicking){
                squads.FieldOrdersHud(w,h);
                void Tag(Place p,float up,float ratio,string text,bool ally,int owner){
                    var v=session.mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y+up,(float)p.Z));
                    if(v.z<0)return;
                    float a=v.x/canvas.HudScale,b=(Screen.height-v.y)/canvas.HudScale;
                    if(a<0||a>w||b<75||b>h-22)return;
                    if(text!=""){
                        canvas.FrameBox(new Rect(a-58,b-24,116,22),HudCanvas.panel,HudCanvas.line);
                        canvas.Text(a-58,b-24,116,22,text,ally?HudCanvas.ink:HudCanvas.enemyInk,12,true,true);
                    }
                    canvas.Shade(new Rect(a-18,b,36,4),HudCanvas.panel);canvas.Shade(new Rect(a-18,b,36*ratio,3),SquadOrders.SideColor(owner));
                }
                foreach(var p in session.Game.Posts){
                    bool ally=p.Side==side;
                    if(ally?!p.Established&&p.Hp==0:!session.Game.Visible(side,p.At.I,p.At.J)||p.Hp==0)continue;
                    Tag(p.At,p.Hp==0?1:p.Kind==Facility.MachineGun?2.4f:5.6f,p.Hp/(float)p.MaxHp,
                        session.Rig.Span>58&&p.Kind!=Facility.Command?"":p.Spec.Name+(p.Hp==0?" · 遗址":p.Building?" · 在建":"  "+p.Level),ally,p.Side);
                }
                foreach(var u in session.Troops.Units)if(session.Game.See(u))Tag(u.Position,(float)u.Spec.Height+.65f,u.Hp/(float)u.Type.Health,
                    unitOrders.selection.Contains(u)&&unitOrders.selection.Count==1?u.Spec.Name:"",u.Side==side,u.Side);
            }
            canvas.FrameBox(new Rect(16,16,w-32,56),HudCanvas.panel,HudCanvas.line);
            canvas.Text(32,17,136,53,"雾谷战区",HudCanvas.ink,21,true);
            canvas.Text(149,18,235,51,Livery.Label(side)+ "   /   A 迷雾  F5   "+TimeSpan.FromSeconds(session.Works.Time).ToString(@"mm\:ss"),SquadOrders.SideColor(side),16,true);
            canvas.Text(397,18,420,51,$"矿石  {f.Ore} / {f.Capacity}   +{f.Income}/分      人口  {session.Game.Used(side)} / {f.Population}",HudCanvas.gold,16,true);
            if(session.commander!=null)canvas.Text(w-605,28,125,32,"对手 "+session.commanders.Length+"  ·  "+DoctrineNames[(int)session.commander.Route],HudCanvas.enemyInk,14,true,true);
            else if(canvas.ButtonAt(w-605,28,125,32,"切换阵营  F2")){Flip();return;}
            if(canvas.ButtonAt(w-470,28,93,32,session.paused?"继续":"暂停",session.paused))session.paused=!session.paused;
            for(int i=0;i<4;i++)if(canvas.ButtonAt(w-365+52*i,28,46,32,(1<<i)+"×",session.pace==(1<<i)))session.pace=1<<i;
            if(canvas.ButtonAt(w-148,28,options.fieldBuild?74:115,32,"生成战区"))overlay.OpenMap();
            if(options.fieldBuild)preferences.DrawGear(w);
            overlay.MapPanel(h);
            if(session.Game.Result!=0){
                canvas.FrameBox(new Rect(w*.5f-210,h*.5f-52,420,104),HudCanvas.panel,HudCanvas.gold);
                canvas.Text(w*.5f-210,h*.5f-44,420,54,session.Game.Result<0?"各方基地失守":session.Game.Result==1?"蓝方胜利":"电脑 "+(session.Game.Result-1)+" 胜利",HudCanvas.gold,25,true,true);
                canvas.Text(w*.5f-210,h*.5f+7,420,30,"指挥基地归零    ·    选择生成战区开始新局",HudCanvas.ink,14,false,true);return;
            }
            float left=260,y=h-190;
            canvas.FrameBox(new Rect(left-14,y-8,w-left-2,182),HudCanvas.panel,HudCanvas.line);
            string desc=one==null?"框选  Shift 加选  Ctrl 减选    ·    Ctrl + 1–9 编队    ·    C 定位   Home 回营":
                $"已选 {unitOrders.selection.Count}     {one.Spec.Name} #{one.Id}    生命 {one.Hp}/{one.Type.Health}    {(one.Retreating?"撤退":unitOrders.states[(int)one.State])}"+
                (one.Type.Seats>0?$"    载量 {one.Load}/{one.Type.Seats}":one.Screen?$"    抗伤 {one.Charge:0}":one.Spec==Roster.bomber?$"    炸弹 {one.Ammo}":"");
            canvas.Text(left,y,725,30,desc,HudCanvas.ink,15,true);
            canvas.Text(left+728,y,w-left-755,30,squads.placing.HasValue?(squads.quote==null?"侦察后选址   ·   右键取消":squads.quote.Error!=""?squads.quote.Error:$"填 {squads.quote.Fill} 格 +{squads.quote.Extra} 矿    合计 {squads.quote.Cost} 矿 / {squads.quote.Seconds:0.#} 秒"):worksUI.projects?worksUI.message:unitOrders.feedback,HudCanvas.gold,14);
            y+=34;
            if(canvas.ButtonAt(left,y,109,32,"攻击移动 V",squads.attackWalk))squads.attackWalk=!squads.attackWalk;
            if(canvas.ButtonAt(left+117,y,94,32,"停止 Z"))unitOrders.StopSelection();
            if(canvas.ButtonAt(left+219,y,94,32,"撤退 R"))RetreatAll();
            if(canvas.ButtonAt(left+321,y,94,32,"装载 L"))LoadParty();
            if(canvas.ButtonAt(left+423,y,94,32,"卸载 U")){session.Game.Unload(one);unitOrders.feedback=session.Game.Message;}
            if(canvas.ButtonAt(left+525,y,95,32,"加速补弹")){session.Game.Boost(one);unitOrders.feedback=session.Game.Message;}
            int residents=0;foreach(var u in session.Troops.Units)if(u.Side==side&&u.Sheltered)residents++;
            if(canvas.ButtonAt(left+628,y,129,32,"出营   驻营 "+residents)){session.Game.DeployResident();unitOrders.feedback=session.Game.Message;}
            if(canvas.ButtonAt(left+765,y,119,32,"建筑强度  "+ProjectControls.StrengthNames[(int)strength]))strength=(Grade)(((int)strength+1)%3);
            if(canvas.ButtonAt(left+892,y,145,32,"工程面板  P",worksUI.projects)){squads.placing=null;if(worksUI.projects)worksUI.LeaveMode();else worksUI.ProjectMode(worksUI.request.Kind);}
            y+=41;canvas.Text(left,y,74,31,"工程",HudCanvas.soft,14,true);
            for(int i=0;i<5;i++)if(canvas.ButtonAt(left+73+95*i,y,87,30,FieldHud.actions[i],worksUI.projects&&worksUI.request.Kind==FieldHud.kinds[i])){squads.placing=null;worksUI.ProjectMode(FieldHud.kinds[i]);}
            canvas.Text(left+565,y,w-left-590,31,worksUI.current==null?"探明施工区，派工程人员到岗。受击穿透保护会停工。":$"工单 #{worksUI.current.Id}   {ProjectControls.States[(int)worksUI.current.State]}   {worksUI.current.Progress:P0}   {worksUI.current.Reason}",HudCanvas.soft);
            y+=38;canvas.Text(left,y,70,32,"设防",HudCanvas.soft,14,true);
            for(int i=0;i<defencePalette.Length;i++){
                var kind=defencePalette[i];var spec=TrialRules.Buildings[kind];
                if(canvas.ButtonAt(left+73+167*i,y,159,31,$"{spec.Name}   {Math.Ceiling(spec.Cost*TrialRules.Strength[(int)strength])}   L{spec.Level}",squads.placing==kind)){
                    worksUI.LeaveMode();squads.placing=kind;
                }
            }
            if(canvas.ButtonAt(left+922,y,151,31,"采集器  M    "+TrialRules.Buildings[Facility.Extractor].Cost,squads.placing==Facility.Extractor)){worksUI.LeaveMode();squads.placing=Facility.Extractor;}
            if(canvas.ButtonAt(left+1054,h-156,91,32,"阵型 "+SquadOrders.formations[squads.formation]))squads.CycleFormation();
            if(!worksUI.projects&&canvas.ButtonAt(w-145,84,129,30,squads.compact?"展开基地  B":"收起基地  B"))squads.compact=!squads.compact;
            if(worksUI.projects){worksUI.WorkPanel(w);return;}
            if(squads.compact)return;
            var box=RuleBounds(w);canvas.FrameBox(box,HudCanvas.panel,HudCanvas.line);
            float x=box.x+12; y=box.y+10;
            var picked=inspect;
            if(picked!=null&&picked.Side!=side&&(!picked.Live||!session.Game.Visible(side,picked.At.I,picked.At.J)))picked=null;
            for(int i=0;i<basePalette.Length;i++){
                var site=f.Sites.Find(q=>q.Kind==basePalette[i].kind);
                if(site!=null&&canvas.ButtonAt(x+i*59,y,55,28,basePalette[i].label,site==picked)){LookAt(site);return;}
            }
            y+=34;
            if(picked!=null){
                string state=picked.Hp==0?"待重建":picked.Busy?(picked.Filling?$"填筑 {picked.Filled}/{picked.FillSteps.Count}":$"剩 {picked.Remaining:0.0} s"):picked.Kind==Facility.Shield?$"抗伤 {picked.Charge:0}":"";
                canvas.Text(x,y,297,25,$"{picked.Spec.Name}  L{picked.Level}    {picked.Hp}/{picked.MaxHp}   {state}",HudCanvas.gold,14,true);
                if(picked.Side==side){
                    if(picked.Busy){
                        if(canvas.ButtonAt(x,y+28,292,28,"中止并退回未完成部分")){session.Game.Cancel(picked);unitOrders.feedback=session.Game.Message;}
                    }else if(picked.Hp<=0){
                        var bill=session.Game.PreviewBuild(picked.Kind,picked.At.I,picked.At.J,strength,picked);
                        if(canvas.ButtonAt(x,y+28,292,28,bill.Error==""?$"重建 L{picked.Level}  {bill.Cost}矿   含填筑{bill.Extra}矿  {bill.Seconds:0}秒":"重建 · "+bill.Error)){
                            worksUI.SelectCrew();session.Game.Build(picked.Kind,picked.At.I,picked.At.J,strength,picked);unitOrders.feedback=session.Game.Message;
                        }
                    }else if(picked.Level<TrialRules.MaxLevel){
                        if(canvas.ButtonAt(x,y+28,292,28,$"升级   {TrialRules.UpgradeCost(picked.Spec,picked.Level)} 矿石   {TrialRules.UpgradeTime(picked.Spec,picked.Level):0} 秒")){
                            session.Game.Upgrade(picked);unitOrders.feedback=session.Game.Message;
                        }
                    }
                }
            }else canvas.Text(x,y,292,52,"选择上方设施定位、升级或重建",HudCanvas.soft);
            y+=66;
            int level=f.Level(Facility.Arsenal);
            canvas.Text(x,y,292,27,$"兵工厂   L{level}     /     训练队列   {f.Queue.Count} / {TrialRules.QueueLimit}",HudCanvas.ink,15,true);
            y+=30;
            for(int i=0;i<TrialRules.Units.Length;i++){
                var t=TrialRules.Units[i];float a=x+149*(i%2),b=y+30*(i/2);
                bool emergency=i==1&&session.Game.NeedsRescue(side);
                if(canvas.ButtonAt(a,b,143,26,emergency?"应急工兵 "+t.Cost+"矿":$"{t.Spec.Name}  {(t.Level>level?"L"+t.Level:t.Cost+"矿")}",false,t.Level>level&&!emergency)){
                    session.Game.Train(t);unitOrders.feedback=session.Game.Message;
                }
            }
            y+=274;
            if(f.Rescue>0)canvas.Text(x,y,290,31,$"总部补充工人   {f.Rescue:F1} 秒",HudCanvas.gold);
            else if(f.Queue.Count>0){
                var r=f.Queue[0];
                canvas.Text(x,y,185,31,$"{r.Spec.Name}  {(level==0||f.Population<session.Game.Used(side)?"暂停":Math.Max(0,r.Seconds-f.Training).ToString("0")+" 秒")}",HudCanvas.gold,14,true);
                if(canvas.ButtonAt(x+190,y,102,30,"撤销队尾")){session.Game.CancelTraining();unitOrders.feedback=session.Game.Message;}
            }else canvas.Text(x,y,289,30,session.commander==null?"双方手动指挥   ·   F2 切换":"人机对战   ·   训练队列空闲",HudCanvas.soft);
        }
        static readonly string[] DoctrineNames={"经济","早压","侦察","工程","装甲","航空"};
        internal static bool BaseFacility(Facility kind)=>Array.Exists(basePalette,entry=>entry.kind==kind);
    }
}
