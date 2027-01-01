using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    internal sealed partial class RulesDesk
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
            overlay.contextHit=ContextHit;
            miniMap.taskAt=MapShortcut;
            overlay.productionArea=ProductionArea;
            overlay.acknowledge=()=>{
                if(interrupted!=null)acknowledged.Add(interrupted);
                else if(TaskMode&&faulted!=null)OpenBook(faulted);
            };
            worksUI.report=(text,error)=>{lastContact=null;Report(text,error);};
            squads.report=(text,error)=>{lastContact=null;Report(text,error);};
        }

        static readonly Facility[] defencePalette={Facility.Flak,Facility.Battery,Facility.Shield,Facility.MachineGun,Facility.Watch};
        static readonly (Facility kind,string label)[] basePalette={
            (Facility.Command,"指挥"),(Facility.Quarters,"兵营"),(Facility.Arsenal,"工厂"),(Facility.Extractor,"采集"),(Facility.Depot,"仓库")};
        internal Post inspect {get;private set;}
        Grade strength=Grade.Normal;

        internal void HomeSide(){
            if(reportSession!=session.Game){reportSession=session.Game;acknowledged.Clear();reviewed.Clear();strength=Grade.Normal;}
            interrupted=null;canvas.readButton=default;recheckDraft=false;
            ClearAction();fullRoster=false;canvas.faultBottom=0;unitOrders.selection.Clear();
            inspect=session.Game.Current.Get(Facility.Command);worksUI.current=null;worksUI.CycleJob();worksUI.SelectCrew();
            var site=session.World.Camps.Sites[session.Game.Active];squads.compact=false;
            if(TaskMode){
                marker=default;strength=Grade.Normal;canvas.hidden=false;CloseDesk();
                worksUI.request.Area=null;worksUI.request.Start=worksUI.request.End=default;
                worksUI.request.Kind=ProjectKind.Bridge;worksUI.request.Width=4;
                worksUI.request.Thickness=2;worksUI.request.Depth=1;
                worksUI.request.Material=Stock.Wood;worksUI.request.Grade=Grade.Normal;
            }
            session.Rig.Observations=session.View;
            if(options.fieldBuild)session.Rig.FrameHome(site.X,site.Z);else session.Rig.Frame(site.X,site.Z,38,.22f);
            var grid=session.Game.HomeField(Side);
            if(TaskMode&&grid.Strength>0)
                session.Rig.Frame(grid.Center.I,grid.Center.J,(float)grid.Radius*1.21f,session.Rig.Heading);
            overlay.DrawTerrainMap();unitOrders.feedback=session.commander==null?"选择设施升级   ·   兵工厂训练   ·   F2 切换指挥方":"蓝方指挥   ·   兵工厂训练   ·   空格暂停下令";
        }
        internal void Flip(){if(session.commander==null){session.Game.Switch();HomeSide();}}
        void LookAt(Post p){ClearAction();inspect=p;unitOrders.selection.Clear();session.Rig.Frame(p.At.I,p.At.J,22,session.Rig.Heading);}
        Unit FirstFriendly(){
            foreach(var u in unitOrders.selection)if(u.Type.Seats>0)return u;
            foreach(var u in unitOrders.selection)return u;
            return null;
        }
        float showFrom;
        void Reply(bool ok,string next){
            lastContact=null;
            Report(ok?session.Game.Message:session.Game.Message+"   /   "+next,!ok);
        }
        void StopParty(){
            ClearAction();
            if(unitOrders.selection.Count==0){Report("请先点选需要停止的部队",true);return;}
            unitOrders.StopSelection();Report(unitOrders.feedback,unitOrders.feedback.StartsWith("施工"));
        }
        void Unload(){ClearAction();Reply(session.Game.Unload(FirstFriendly()),"选中载具，靠近空地");}
        void RetreatAll(){
            ClearAction();int n=0;
            foreach(var u in unitOrders.selection)if(session.Game.Retreat(u))n++;
            int total=unitOrders.selection.Count;
            Report(total==0?"请先选中要撤退的部队":$"撤回兵营  {n}/{total}"+(n<total?"   /   检查兵营、占用与入口":""),n<total||n==0);
        }
        void LoadParty(){
            ClearAction();var v=FirstFriendly();
            if(v==null||v.Type.Seats==0||unitOrders.selection.Count<2){Report("请框选一辆运输工具和附近乘员",true);return;}
            int n=0;
            foreach(var u in unitOrders.selection)if(u!=v&&session.Game.Load(v,u))n++;
            bool shortfall=n<unitOrders.selection.Count-1;
            Report($"装载  {n}/{unitOrders.selection.Count-1}"+(shortfall?"   /   检查距离与空位":""),shortfall);
        }
        readonly System.Collections.Generic.HashSet<Project> acknowledged=new System.Collections.Generic.HashSet<Project>();
        Engagement reportSession;
        Project interrupted;
        void AlertStrip(float w){
            interrupted=null;faulted=null;canvas.readButton=default;
            // Derive each blocking issue from its owner every repaint. Normal receipts
            // cannot acknowledge it, and the previous side's jobs are never cached.
            float x=w*.5f-260,y=132;
            int row=0;
            void Line(string text){
                if(row++>2)return;
                canvas.FrameBox(new Rect(x,y,520,31),HudCanvas.panel,HudCanvas.hot);
                canvas.Symbol(6,x+10,y+7,16,HudCanvas.hot);
                canvas.Text(x+36,y,478,31,text,HudCanvas.ink,14,true);
                y+=33;
            }
            if(!string.IsNullOrEmpty(canvas.recordFault))Line(canvas.recordFault);
            var f=session.Game.Current;
            if(f.Queue.Count>0&&(f.Level(Facility.Arsenal)==0||f.Population<session.Game.Used(session.Game.Active)))
                Line("训练暂停    /    检查兵工厂及人口上限");
            int stopped=0,unread=0;
            foreach(var j in session.Works.Jobs){
                if(j.Side!=session.Game.Active)continue;
                if(j.State==ProjectState.Failed&&!acknowledged.Contains(j)){
                    unread++;interrupted??=j;
                }
                if(j.State!=ProjectState.Blocked&&j.State!=ProjectState.WaitingClear)continue;
                if(++stopped==1)Line($"工单 #{j.Id}   {ProjectControls.States[(int)j.State]}   {j.Reason}    /    P 查看，N 切换");
            }
            if(stopped>1){
                string extra=$"共 {stopped} 处施工受阻    /    P 查看，N 逐单检查";
                if(row<3)Line(extra);
                else{
                    canvas.FrameBox(new Rect(x,y,520,31),HudCanvas.panel,HudCanvas.hot);
                    canvas.Text(x+14,y,490,31,extra,HudCanvas.ink,14,true);y+=33;
                }
            }
            if(interrupted!=null){
                // Acknowledging one terminal failure does not dismiss other incidents.
                var hit=new Rect(x+435,y+2,79,28);
                canvas.FrameBox(new Rect(x,y,520,31),HudCanvas.panel,HudCanvas.hot);
                canvas.Text(x+14,y,415,31,$"工单 #{interrupted.Id}   {interrupted.Reason}   /   重新派工   ({unread})",HudCanvas.ink,14,true);
                canvas.ButtonAt(hit.x,hit.y,hit.width,hit.height,"已读");
                canvas.readButton=hit;y+=33;row++;
            }
            if(TaskMode&&interrupted==null){
                int n=0;
                foreach(var item in Tasks){
                    if(item.Kind==MissionKind.Engineering&&item.Work.IsTerrain)continue;
                    bool failure=item.State==MissionState.Interrupted||item.State==MissionState.Failed;
                    if(failure?!reviewed.Contains(item.Id):!item.Terminal&&!string.IsNullOrEmpty(item.Reason)){
                        n++;faulted??=item;
                    }
                }
                if(faulted!=null){
                    var rect=new Rect(x+435,y+2,79,28);
                    canvas.FrameBox(new Rect(x,y,520,31),HudCanvas.panel,HudCanvas.hot);
                    canvas.Text(x+14,y,407,31,$"异常 {n}   /   #{faulted.Id}  {Label(faulted)}   {faulted.Reason}",HudCanvas.ink,14,true);
                    canvas.ButtonAt(rect.x,rect.y,rect.width,rect.height,"查看");
                    canvas.readButton=rect;y+=33;row++;
                }
            }
            canvas.faultBottom=row==0?0:y;
        }
        Post LotAt(Vector3Int hit){
            foreach(var b in session.Game.Posts)
                if((b.Side==session.Game.Active&&(b.Hp>0||b.Established)||b.Hp>0&&session.Game.Visible(session.Game.Active,b.At.I,b.At.J))&&b.Site.Lot.Contains(hit.x,hit.z,.01))return b;
            return null;
        }
        bool focusFire,recheckDraft;
        Contact? lastContact;
        float showUntil;
        string receipt="";
        bool alert;
        void Report(string text,bool warning=false){
            if(alert&&warning&&receipt==text&&Time.unscaledTime<showUntil-.35f)return;
            showFrom=Time.unscaledTime;receipt=unitOrders.feedback=text;alert=warning;
            if(warning&&canvas.sound)canvas.strike?.Invoke(true);
            canvas.messageUntil=showUntil=Time.unscaledTime+(warning?4.5f:2.8f);

        }
        void ClearAction(){
            lastContact=null;canvas.messageUntil=showUntil=0;
            focusFire=false;squads.defence=false;squads.attackWalk=false;squads.placing=null;squads.quote=null;
            unitOrders.draggingBox=unitOrders.pointOrder=false;
            if(worksUI.projects)worksUI.LeaveMode();
        }
        void ArmFocus(){
            bool on=!focusFire;
            ClearAction();lastContact=null;
            if(unitOrders.selection.Count==0){Report("尚未选择部队    /    左键选兵或拖框，再集火",true);return;}
            focusFire=on;
            Report(on?"左击可见敌军    /    右键或 Esc 取消":"集火选点已取消");
        }
        void ToggleMarch(){
            bool on=!squads.attackWalk;
            ClearAction();squads.attackWalk=on;
            Report(on?"攻击移动    /    右击目的地":"已退出攻击移动");
        }
        void ToggleProject(){
            bool open=!worksUI.projects;ClearAction();
            if(open){canvas.panelStart=Time.unscaledTime;worksUI.ProjectMode(worksUI.request.Kind);}
        }
        void PlaceStructure(Facility kind){ClearAction();squads.placing=kind;squads.defence=kind!=Facility.Extractor;}
        bool Observed(Contact t)=>t.U!=null?session.Game.See(t.U):
            t.P!=null&&session.Game.Visible(session.Game.Active,t.P.At.I,t.P.At.J)&&t.P.Hp>0;
        bool TryAttack(Vector2 pos,bool ground,Vector3Int hit){
            var u=unitOrders.PickUnit(pos);
            if(u!=null&&!session.Game.See(u))u=null;
            var aim=u!=null?new Contact(u):new Contact(ground?LotAt(hit):null);
            if(!Observed(aim)||aim.Side==session.Game.Active){
                if(focusFire)Report("此处没有可见敌军    /    重新点选或按 Esc 取消",true);
                return focusFire;
            }
            int n=0;
            foreach(var member in unitOrders.selection)if(session.Game.Attack(member,aim))n++;
            string count=$"{n}/{unitOrders.selection.Count}";
            ClearAction();lastContact=n>0?aim:(Contact?)null;
            Report(n==0?$"集火 {count}    /    查看视野与武器适用目标":
                $"集火 {count}"+(n<unitOrders.selection.Count?"  其余未接令":" 已接令"),n==0);
            return true;
        }
        void ContactReadout(float w){
            if(canvas.clicking||canvas.settingsOpen||miniMap.TacticalMapExpanded)return;
            AlertStrip(w);
            bool recent=Time.unscaledTime<showUntil;
            string target="";
            if(lastContact.HasValue&&recent){
                var t=lastContact.Value;
                if(!Observed(t))target="目标脱离观察";
                else {
                    var p=t.Aim;
                    var v=session.mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y,(float)p.Z));
                    var x=v.x/canvas.HudScale;var y=(Screen.height-v.y)/canvas.HudScale;
                    if(v.z>0){
                        float span=21+Mathf.Clamp01((showUntil-Time.unscaledTime-2.6f)*5)*7;
                        for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                            canvas.Shade(new Rect(x+span*i-(i>0?9:0),y+span*j,11,2),HudCanvas.enemyInk);
                            canvas.Shade(new Rect(x+span*i,y+span*j-(j>0?9:0),2,11),HudCanvas.enemyInk);
                        }
                    }
                    target=t.U!=null?$"{t.U.Spec.Name}  {t.U.Hp}/{t.U.Type.Health}":$"{t.P.Spec.Name}  {t.P.Hp}/{t.P.MaxHp}";
                }
            }
            if(!recent)return;
            bool lost=lastContact.HasValue&&!Observed(lastContact.Value);
            string label=lost?"目标已脱离观察    /    需重新确认":receipt;
            if(!lost&&target!="")label+="    ·    "+target;
            float dt=Time.unscaledTime-showFrom;
            var box=canvas.Notice(w);
            box.y-=Mathf.Round(5*(1-Mathf.SmoothStep(0,1,dt/.095f)));
            var tone=alert?HudCanvas.hot:HudCanvas.gold;
            var prior=GUI.contentColor;
            canvas.opacity=Mathf.SmoothStep(0,1,(showUntil-Time.unscaledTime)/.25f);
            canvas.FrameBox(box,HudCanvas.panel,tone);
            canvas.Shade(new Rect(box.x,box.y,5,box.height),tone);
            canvas.Symbol(alert?6:5,box.x+15,box.y+11,16,tone);
            canvas.Text(box.x+41,box.y,468,box.height,label,HudCanvas.ink,label.Length>28?14:16,true);
            canvas.opacity=1;GUI.contentColor=prior;
        }
        internal void RulesInput(Keyboard k,Mouse m,float dt){
            if(TaskMode){ReadDesk(k,m,dt);return;}
            unitOrders.selection.RemoveWhere(u=>!u.Ready||u.Side!=session.Game.Active);
            if(lastContact.HasValue&&(!Observed(lastContact.Value)||Time.unscaledTime>=showUntil)){
                if(Time.unscaledTime<showUntil)Report("目标已脱离观察    /    需重新确认");
                lastContact=null;
            }
            if(miniMap.TacticalMapExpanded)recheckDraft=true;
            if(miniMap.TacticalMapExpanded&&canvas.comparison==0&&m.rightButton.wasPressedThisFrame&&(focusFire||worksUI.projects||squads.placing.HasValue)){
                ClearAction();miniMap.ToggleTacticalMap();Report("已取消选点    /    部队未移动");return;
            }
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
            if(recheckDraft){
                recheckDraft=false;
                if(worksUI.projects&&worksUI.chosen){
                    var plan=worksUI.preview;
                    worksUI.Replan();
                    if(plan?.Cost!=worksUI.preview?.Cost)Report("地块已变化    /    请复核工程报价",true);
                }
                squads.quote=null;
            }
            bool aiming=squads.defence||worksUI.projects||squads.placing.HasValue||focusFire;
            if(k.escapeKey.wasPressedThisFrame){
                if(!aiming&&!squads.attackWalk){unitOrders.selection.Clear();inspect=null;}
                ClearAction();showUntil=0;lastContact=null;unitOrders.feedback="";return;
            }
            if(aiming&&m.rightButton.wasPressedThisFrame){
                ClearAction();Report("选点已取消   /   保留当前部队");return;
            }
            if(k.pKey.wasPressedThisFrame)ToggleProject();
            else if(k.mKey.wasPressedThisFrame)PlaceStructure(Facility.Extractor);
            else if(k.vKey.wasPressedThisFrame)ToggleMarch();
            bool over=!canvas.hidden&&overlay.HudPointer(m);
            if(canvas.settingsOpen){recheckDraft=true;return;}
            session.Rig.StrategyInput(dt,!over);
            session.View.Focus(session.mapCamera.transform.position);terrainTools.cursor.enabled=terrainTools.hovering=false;
            if(over){
                if(m.leftButton.wasReleasedThisFrame){unitOrders.draggingBox=false;worksUI.endDrag=false;}
                if(m.rightButton.wasReleasedThisFrame)unitOrders.pointOrder=false;
            }
            if(session.Game.Result!=0||canvas.settingsOpen||miniMap.TacticalMapExpanded)return;
            if(k.zKey.wasPressedThisFrame){StopParty();return;}
            if(k.rKey.wasPressedThisFrame){RetreatAll();return;}
            if(worksUI.projects){
                if(!over&&m.leftButton.wasPressedThisFrame){canvas.messageUntil=showUntil=0;lastContact=null;}
                if(!over){worksUI.ReadProjects(k,m);terrainTools.cursor.enabled=terrainTools.hovering;}
                else worksUI.ProjectKeys(k);
                return;
            }
            if(k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){
                unitOrders.selection.Clear();foreach(var u in session.Troops.Units)if(u.Ready&&u.Side==session.Game.Active)unitOrders.selection.Add(u);
                inspect=null;worksUI.SelectCrew();
            }
            squads.ReadSquadKeys(k);
            if(k.cKey.wasPressedThisFrame&&unitOrders.selection.Count>0)unitOrders.FocusUnit();

            if(k.lKey.wasPressedThisFrame){LoadParty();return;}
            if(k.uKey.wasPressedThisFrame){Unload();return;}
            if(over)return;
            var pos=m.position.ReadValue();
            bool ground=session.Rig.Pick(session.mapCamera.ScreenPointToRay(pos),out var hit,out _);
            if(focusFire){
                if(unitOrders.selection.Count==0){ClearAction();Report("选区已失效   /   请重新选兵",true);return;}
                if(m.leftButton.wasPressedThisFrame)TryAttack(pos,ground,hit);
                return;
            }
            if(squads.placing.HasValue){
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
                        bool ok=session.Game.Build(squads.placing.Value,hit.x,hit.z,strength);
                        if(ok){squads.defence=false;squads.placing=null;inspect=LotAt(hit);unitOrders.selection.Clear();}
                        Reply(ok,"请更换位置或检查资源");
                    }
                }else if(m.leftButton.wasPressedThisFrame)Report("地块不可见   /   请先派兵侦察",true);
                return;
            }
            if(m.leftButton.wasPressedThisFrame){squads.defence=false;lastContact=null;canvas.messageUntil=showUntil=0;unitOrders.draggingBox=true;unitOrders.leftStart=pos;}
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
                if(!TryAttack(pos,ground,hit)&&ground){
                    var dest=new Place(hit.x,session.View.ObservedMap.Get(hit.x,hit.y,hit.z).Top(hit.y),hit.z);
                    lastContact=null;canvas.messageUntil=showUntil=0;squads.SquadMove(dest);
                }
            }
        }
        internal void RulesPanel(float w,float h){
            if(!canvas.clicking)canvas.BeginControls();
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
                int routeMission=TaskMode&&desk==Desk.Book&&tracked?.Terminal==false?tracked.Id:0;
                if(routeMission==0)squads.FieldOrdersHud(w,h);
                var field=session.Game.HomeField(side);
                void Tag(Place p,float up,float ratio,string text,bool ally,int owner,Contact entity){
                    var v=session.mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y+up,(float)p.Z));
                    if(v.z<0)return;
                    float a=v.x/canvas.HudScale,b=(Screen.height-v.y)/canvas.HudScale;
                    if(a<0||a>w||b<75||b>h-22)return;
                    if(text!=""){
                        float width=LabelWidth(entity.P);
                        canvas.FrameBox(new Rect(a-width/2,b-24,width,22),HudCanvas.panel,HudCanvas.line);
                        canvas.Text(a-width/2,b-24,width,22,text,ally?HudCanvas.ink:HudCanvas.enemyInk,12,true,true);
                    }
                    if(focusFire&&!ally){
                        for(int sign=-1;sign<=1;sign+=2){
                            float edge=a+sign*22;
                            canvas.Shade(new Rect(edge-2,b-3,5,16),HudCanvas.panel);
                            canvas.Shade(new Rect(edge-1,b-2,3,14),HudCanvas.gold);
                            canvas.Shade(new Rect(edge-(sign>0?7:0),b-2,8,3),HudCanvas.gold);
                        }
                    }
                    canvas.Shade(new Rect(a-18,b,36,4),HudCanvas.panel);canvas.Shade(new Rect(a-18,b,36*ratio,3),SquadOrders.SideColor(owner));
                    if(ally&&field.Strength>0){
                        int buffer=field.Buffer(entity);
                        if(buffer>0)canvas.Shade(new Rect(a-18,b+4,36f*buffer/(entity.P?.MaxHp??entity.U.Type.Health),2),HudCanvas.gold);
                    }
                }
                foreach(var p in session.Game.Posts){
                    bool ally=p.Side==side;
                    if(ally?!p.Established&&p.Hp==0:!session.Game.Visible(side,p.At.I,p.At.J)||p.Hp==0)continue;
                    Tag(p.At,p.Hp==0?1:p.Kind==Facility.MachineGun?2.4f:5.6f,p.Hp/(float)p.MaxHp,
                        (session.Rig.Span>74||routeMission!=0&&ally)&&p.Kind!=Facility.Command?"":p.Spec.Name+(p.Hp==0?" · 遗址":p.Building?" · 在建":"  "+p.Level),ally,p.Side,new Contact(p));
                }
                foreach(var u in session.Troops.Units)if(session.Game.See(u))Tag(u.Position,(float)u.Spec.Height+.65f,u.Hp/(float)u.Type.Health,
                    unitOrders.selection.Contains(u)&&unitOrders.selection.Count==1?u.Spec.Name:"",u.Side==side,u.Side,new Contact(u));
                if(routeMission!=0)squads.FieldOrdersHud(w,h,routeMission);
            }
            if(TaskMode){
                if(!canvas.clicking)DrawOverlay();
                PaintBeacon(w,h);
                Briefing(w,h);
            }else StatusRail(w);
            if(session.Game.Result!=0){
                canvas.FrameBox(new Rect(w*.5f-210,h*.5f-52,420,104),HudCanvas.panel,HudCanvas.gold);
                canvas.Text(w*.5f-210,h*.5f-44,420,54,session.Game.Result<0?"各方基地失守":session.Game.Result==1?"蓝方胜利":"电脑 "+(session.Game.Result-1)+" 胜利",HudCanvas.gold,25,true,true);
                canvas.Text(w*.5f-210,h*.5f+7,420,30,"指挥基地归零    ·    选择生成战区开始新局",HudCanvas.ink,14,false,true);return;
            }
            if(TaskMode){
                DrawDesk(w,h);ContactReadout(w);DrawWatch();return;
            }
            ContactReadout(w);
            CommandBank(w,h,one);
            if(worksUI.projects){worksUI.WorkPanel(w);return;}
            if(squads.compact)return;
            var box=ProductionArea(w);canvas.Casing(box,HudCanvas.mint);
            float x=box.x+12,y=box.y+10;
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
                        if(canvas.ButtonAt(x,y+28,292,28,"中止并退回未完成部分")){Reply(session.Game.Cancel(picked),"查看当前施工状态");}
                    }else if(picked.Hp<=0){
                        var bill=session.Game.PreviewBuild(picked.Kind,picked.At.I,picked.At.J,strength,picked);
                        if(canvas.ButtonAt(x,y+28,292,28,bill.Error==""?$"重建 L{picked.Level}  {bill.Cost}矿   含填筑{bill.Extra}矿  {bill.Seconds:0}秒":"重建 · "+bill.Error)){
                            worksUI.SelectCrew();Reply(session.Game.Build(picked.Kind,picked.At.I,picked.At.J,strength,picked),"调整强度或检查派工");
                        }
                    }else if(picked.Level<TrialRules.MaxLevel){
                        if(canvas.ButtonAt(x,y+28,292,28,$"升级   {TrialRules.UpgradeCost(picked.Spec,picked.Level)} 矿石   {TrialRules.UpgradeTime(picked.Spec,picked.Level):0} 秒")){
                            Reply(session.Game.Upgrade(picked),"检查设施与库存");
                        }
                    }
                }
            }else canvas.Text(x,y,292,52,"选择上方设施定位、升级或重建",HudCanvas.soft);
            y+=66;
            int level=f.Level(Facility.Arsenal);
            canvas.Shade(new Rect(x-1,y-3,294,1),HudCanvas.line);
            canvas.Symbol(4,x+2,y+4,17,HudCanvas.gold);
            canvas.Text(x+25,y,175,27,$"兵工厂 L{level}   训练 {f.Queue.Count}/{TrialRules.QueueLimit}",HudCanvas.ink,14,true);
            if(canvas.ButtonAt(x+200,y,92,26,fullRoster?"收起图鉴":"全部兵种",fullRoster)){fullRoster=!fullRoster;canvas.panelStart=Time.unscaledTime;return;}
            int shown=0;
            y+=30;
            for(int i=0;i<TrialRules.Units.Length;i++){
                var t=TrialRules.Units[i];
                bool emergency=t.Spec.Key=="worker"&&session.Game.NeedsRescue(side);
                if(!fullRoster&&t.Level>level&&!emergency)continue;
                float a=x+149*(shown%2),b=y+30*(shown/2);shown++;
                if(canvas.ButtonAt(a,b,143,26,emergency?"应急工兵 "+t.Cost+"矿":$"{t.Spec.Name}  {(t.Level>level?"L"+t.Level:t.Cost+"矿")}",false,t.Level>level&&!emergency)){
                    Reply(session.Game.Train(t),t.Level>level?"先升级兵工厂":"检查人口与矿石");
                }
            }
            y+=4+30*((shown+1)/2);
            if(f.Rescue>0)canvas.Text(x,y,290,31,$"总部补充工人   {f.Rescue:F1} 秒",HudCanvas.gold);
            else if(f.Queue.Count>0){
                var r=f.Queue[0];
                canvas.Rail(x,y+30,180,(float)(f.Training/Math.Max(.01,r.Seconds)),HudCanvas.mint);
                canvas.Text(x,y,185,31,$"{r.Spec.Name}  {(level==0||f.Population<session.Game.Used(side)?"暂停":Math.Max(0,r.Seconds-f.Training).ToString("0")+" 秒")}",HudCanvas.gold,14,true);
                if(canvas.ButtonAt(x+190,y,102,30,"撤销队尾")){Reply(session.Game.CancelTraining(),"检查队列");}
            }else canvas.Text(x,y,289,30,session.commander==null?"双方手动指挥   ·   F2 切换":"人机对战   ·   训练队列空闲",HudCanvas.soft);
        }
        static readonly string[] DoctrineNames={"经济","早压","侦察","工程","装甲","航空"};
        internal static bool BaseFacility(Facility kind)=>Array.Exists(basePalette,entry=>entry.kind==kind);
    }
}
