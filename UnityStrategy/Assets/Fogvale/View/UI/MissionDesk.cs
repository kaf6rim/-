using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    // One contextual sheet owns the next click. The simulation owns every accepted order.
    internal sealed partial class RulesDesk
    {
        enum Desk { Map, Ground, Site, Unit, Build, Place, Works, Plan, Book, Grid }
        Desk desk;
        Place marker;
        Unit member;
        Mission tracked,faulted;
        MissionRequest draft;
        int replacing,page;
        bool areaDraw,areaReady,picking,onTarget,amending,nestedBuild;
        Vector2 press;
        readonly bool recordedInput=LaunchOptions.Arg("-fvCommandCheck",null)!=null||
            LaunchOptions.Arg("-fvRulesWindow",null)!=null||LaunchOptions.Arg("-fvFieldCheck",null)!=null;
        bool TaskMode=>options.fieldBuild&&!recordedInput;
        int Side=>session.Game.Active;
        Force Team=>session.Game.Current;
        MissionDirector Director=>session.Troops.Missions;
        IReadOnlyList<Mission> Tasks=>Director.For(Side);
        static readonly string[] labels={"区域驻守","区域侦察","建筑进攻","区域轰炸","工程施工"};
        static readonly string[] phases={"创建","配置","核验","待执行","执行中","完成","失败","中断","取消"};
        static string Label(Mission t)=>labels[(int)t.Kind];
        static string Phase(Mission t)=>phases[(int)t.State];
        bool SeenSite(Post p)=>p!=null&&(p.Side==Side?p.Hp>0||p.Established:
            session.Game.Visible(Side,p.At.I,p.At.J)&&p.Hp>0);
        bool Bombers(){
            foreach(var u in session.Troops.Units)
                if(u.Side==Side&&u.Hp>0&&u.Type?.BombWeapon!=null)return true;
            return false;
        }
        void OpenDesk(Desk next){
            ClearAction();
            desk=next;page=0;member=null;inspect=null;unitOrders.selection.Clear();worksUI.SelectCrew();
            roster=false;
            draft=null;tracked=null;faulted=null;replacing=0;areaDraw=areaReady=picking=onTarget=amending=nestedBuild=false;
            terrainTools.cursor.enabled=terrainTools.hovering=false;
            canvas.panelStart=Time.unscaledTime;
            miniMap.taskShortcuts=true;
        }
        void CloseDesk()=>OpenDesk(Desk.Map);
        void SiteSheet(Post p){
            OpenDesk(Desk.Site);inspect=p;marker=p.At;
            if(p.Side==Side&&p.Hp<=0)strength=p.Grade;
        }
        void OpenBook(Mission item=null){
            OpenDesk(Desk.Book);
            tracked=item??(Tasks.Count>0?Tasks[Tasks.Count-1]:null);
        }
        void EnterPlan(MissionKind kind){
            if(kind==MissionKind.Bomb&&!Bombers()){
                Report("无轰炸单位    /    请先在兵工厂训练具备轰炸能力的部队",true);return;
            }
            int target=inspect?.Id??0;
            OpenDesk(Desk.Plan);
            draft=new MissionRequest{Kind=kind,A=marker,B=marker,TargetPost=kind==MissionKind.Assault?target:0};
            areaReady=kind==MissionKind.Bomb&&target!=0;
        }
        void ShowTools(ProjectKind kind,bool fromMenu=false){
            OpenDesk(Desk.Works);nestedBuild=fromMenu;worksUI.ProjectMode(kind);
        }
        void Blueprint(Facility kind,bool fromMenu=false){
            OpenDesk(Desk.Place);nestedBuild=fromMenu;squads.placing=kind;
        }
        void CancelPane(){
            if(desk==Desk.Plan&&areaDraw){areaDraw=false;areaReady=false;return;}
            if(desk==Desk.Book&&amending){amending=false;return;}
            if(desk==Desk.Plan&&replacing>0){
                foreach(var m in Tasks)if(m.Id==replacing){OpenBook(m);return;}
            }
            if(desk==Desk.Works&&(worksUI.started||worksUI.chosen)){worksUI.ResetSelection();return;}
            if(nestedBuild&&(desk==Desk.Works||desk==Desk.Place)){OpenDesk(Desk.Build);return;}
            CloseDesk();
        }
        bool MapShortcut(Place goal){
            if(!TaskMode)return false;
            if(miniMap.TacticalMapExpanded)miniMap.ToggleTacticalMap();
            marker=goal;session.Rig.Frame(goal.I,goal.J,session.Rig.Span,session.Rig.Heading);
            EnterPlan(MissionKind.Guard);return true;
        }
        // The backdrop is opaque only where a real control group occupies space.
        Rect Sheet(float w,float h){
            const float width=396;
            float height=desk switch{
                Desk.Ground=>128, Desk.Unit=>320, Desk.Grid=>583,
                Desk.Site=>inspect?.Side!=Side?214:inspect?.Kind==Facility.Arsenal?643:412,
                Desk.Build=>537, Desk.Place=>275, Desk.Book=>Tasks.Count==0?239:365+LedgerRows,
                Desk.Plan=>draft?.Kind==MissionKind.Bomb?351+BombRows:462+TeamRows, _=>0
            };
            return new Rect(w-width-16,92,width,Mathf.Min(height,h-108));
        }
        Rect ToolShelf(float w,float h)=>new Rect((w-802)*.5f,h-79,802,63);
        float LabelWidth(Post site)=>site==null||session.Rig.Span<=58||!site.Live?116:24+13*site.Spec.Name.Length;
        bool? ContextHit(float w,float h){
            if(!TaskMode)return null;
            bool hit(Rect r)=>r.Contains(canvas.pointer);
            return WatchHit(canvas.pointer)||hit(new Rect(16,16,w-32,56))||hit(new Rect(16,h-259,219,243))||OnGrid(GridBeacon(w,h),w)||
                (desk==Desk.Works?hit(worksUI.WorkBounds(w))||hit(ToolShelf(w,h)):hit(Sheet(w,h)));
        }
        Post HitSite(Vector2 pos,bool ground,Vector3Int hit){
            var ray=session.mapCamera.ScreenPointToRay(pos);
            Post best=null,tag=null;
            float closest=float.MaxValue,near=float.MaxValue;
            foreach(var p in session.Game.Posts){
                if(!SeenSite(p))continue;
                var lot=p.Site.Lot;
                float height=p.Hp<=0?1:p.Kind==Facility.MachineGun?2.4f:5.6f;
                var point=new Vector3((float)lot.X,(float)lot.Bottom+height,(float)lot.Z);
                var label=session.mapCamera.WorldToScreenPoint(point);
                var d=(pos-(Vector2)label)/canvas.HudScale;
                bool hiddenLabel=desk==Desk.Book&&tracked?.Terminal==false&&p.Side==Side&&p.Kind!=Facility.Command;
                if(!hiddenLabel&&label.z>0&&Mathf.Abs(d.x)<=LabelWidth(p)*.5f&&d.y>=2&&d.y<=24&&(session.Rig.Span<=74||p.Kind==Facility.Command))
                    tag=p; // Same draw order as the labels. The last visible label is on top.
                var bounds=new Bounds(point-Vector3.up*height*.5f,new Vector3((float)lot.HalfX*2,height,(float)lot.HalfZ*2));
                if(label.z<=0||!bounds.IntersectRay(ray,out float dist))continue;
                // Lots include empty corners. At an oblique angle the foreground roof's
                // bounding box can lie across a visible emplacement behind it. Prefer
                // the closest projected base-to-roof axis, using depth only for a tie.
                Vector2 foot=session.mapCamera.WorldToScreenPoint(point-Vector3.up*height);
                Vector2 axis=(Vector2)label-foot;
                float t=Mathf.Clamp01(Vector2.Dot(pos-foot,axis)/Mathf.Max(.0001f,axis.sqrMagnitude));
                float miss=(pos-foot-axis*t).sqrMagnitude;
                if(miss<closest||Mathf.Approximately(miss,closest)&&dist<near){
                    closest=miss;near=dist;best=p;
                }
            }
            return tag??best??(ground?LotAt(hit):null);
        }
        bool TerrainPoint(Vector2 pos,out Vector3Int hit,out Place point){
            point=default;
            if(!session.Rig.Pick(session.mapCamera.ScreenPointToRay(pos),out hit,out _)||!session.World.Inside(hit.x,hit.z))return false;
            point=new Place(hit.x,session.View.ObservedMap.Get(hit.x,hit.y,hit.z).Top(hit.y),hit.z);return true;
        }
        void ReadDesk(Keyboard k,Mouse m,float dt){
            if(canvas.comparison!=0||miniMap.TacticalMapExpanded){
                areaDraw=picking=worksUI.endDrag=false;recheckDraft=true;
                if(k.escapeKey.wasPressedThisFrame&&miniMap.TacticalMapExpanded){miniMap.ToggleTacticalMap();return;}
                if(miniMap.TacticalMapExpanded&&m.rightButton.wasPressedThisFrame&&
                   (desk==Desk.Works||desk==Desk.Plan||desk==Desk.Place)){
                    miniMap.ToggleTacticalMap();Report("已收起地图    /    方案保留，未下令");return;
                }
                if(k.hKey.wasPressedThisFrame){canvas.hidden=!canvas.hidden;miniMap.TacticalMapExpanded=false;}
                bool map=!canvas.hidden&&overlay.HudPointer(m);
                if(!preferences.playerSettings)session.Rig.StrategyInput(dt,!map);
                session.View.Focus(session.mapCamera.transform.position);
                terrainTools.cursor.enabled=terrainTools.hovering=false;return;
            }
            if(desk==Desk.Site&&!SeenSite(inspect)){CloseDesk();Report("目标已脱离观察    /    重新侦察后再确认");}
            if(desk==Desk.Unit&&(member==null||member.Side!=Side||!member.Ready))CloseDesk();
            if(session.Game.Result!=0){
                if(desk!=Desk.Map)CloseDesk();
                bool blocked=!canvas.hidden&&overlay.HudPointer(m);
                session.Rig.StrategyInput(dt,!blocked);return;
            }
            if(k.f2Key.wasPressedThisFrame){Flip();return;}
            if(k.hKey.wasPressedThisFrame){
                canvas.hidden=!canvas.hidden;areaDraw=picking=worksUI.endDrag=false;
            }
            if(k.f6Key.wasPressedThisFrame)lighting.SetProfile((lighting.quality+1)%3);
            if(k.homeKey.wasPressedThisFrame){HomeSide();return;}
            if(k.spaceKey.wasPressedThisFrame)session.paused=!session.paused;
            if(canvas.hidden){session.Rig.StrategyInput(dt,true);terrainTools.cursor.enabled=false;return;}
            if(k.escapeKey.wasPressedThisFrame){CancelPane();return;}
            if(k.tKey.wasPressedThisFrame){if(desk==Desk.Book)CloseDesk();else OpenBook();return;}
            if(k.pKey.wasPressedThisFrame){if(desk==Desk.Works)CloseDesk();else ShowTools(worksUI.request.Kind);return;}
            if(k.mKey.wasPressedThisFrame){Blueprint(Facility.Extractor);return;}
            if(k.bKey.wasPressedThisFrame){
                var site=Team.Sites.Find(p=>p.Kind==Facility.Command);
                if(site!=null)SiteSheet(site);return;
            }
            if(recheckDraft){
                recheckDraft=false;
                if(desk==Desk.Works){
                    var quote=worksUI.preview;worksUI.Replan();
                    if(quote!=null&&(worksUI.preview==null||!quote.Matches(worksUI.preview)))
                        Report("工程报价已变更    /    请核对后再开工",true);
                }
                squads.quote=null;
            }
            bool onWatch=WatchPointer(m);
            if(!onWatch&&m.rightButton.wasPressedThisFrame&&desk!=Desk.Map){
                CancelPane();return;
            }
            bool over=onWatch||!canvas.hidden&&overlay.HudPointer(m);
            if(canvas.settingsOpen||miniMap.TacticalMapExpanded){
                picking=areaDraw=worksUI.endDrag=false;recheckDraft=true;return;
            }
            session.Rig.StrategyInput(dt,!over);
            session.View.Focus(session.mapCamera.transform.position);
            terrainTools.cursor.enabled=terrainTools.hovering=false;
            if(session.Game.Result!=0)return;
            var left=m.leftButton;var pos=m.position.ReadValue();
            if(over&&left.wasReleasedThisFrame){
                if(areaDraw){areaReady=false;Report("圈选已撤销    /    请在战场内松开鼠标",true);}
                areaDraw=picking=worksUI.endDrag=false;
            }
            if(desk==Desk.Works){
                if(!worksUI.projects){CloseDesk();return;}
                if(!over){
                    if(left.wasPressedThisFrame)canvas.messageUntil=showUntil=0;
                    worksUI.ReadProjects(k,m);terrainTools.cursor.enabled=terrainTools.hovering;
                }else worksUI.ProjectKeys(k);
                return;
            }
            if(over||canvas.hidden)return;
            bool ground=TerrainPoint(pos,out var hit,out var at);
            if(desk==Desk.Place){ReadBuilding(ground,hit,left.wasPressedThisFrame);return;}
            if(desk==Desk.Plan){
                if(draft.Kind==MissionKind.Assault){
                    if(left.wasPressedThisFrame){
                        var target=HitSite(pos,ground,hit);
                        if(target==null||target.Side==Side){Report("请点选视野内的敌方建筑",true);return;}
                        draft.TargetPost=target.Id;draft.A=draft.B=marker=target.At;
                    }
                }else{
                    if(left.wasPressedThisFrame&&ground){
                        draft.A=draft.B=at;areaReady=false;areaDraw=true;
                        canvas.messageUntil=showUntil=0;
                    }
                    if(areaDraw&&ground)draft.B=at;
                    if(areaDraw&&left.wasReleasedThisFrame){
                        areaDraw=false;areaReady=ground;
                        if(!ground)Report("圈选终点不在地图内    /    请重选",true);
                    }
                }
                return;
            }
            if(m.rightButton.wasPressedThisFrame){
                var target=HitSite(pos,ground,hit);
                if(target!=null&&target.Side!=Side){SiteSheet(target);EnterPlan(MissionKind.Assault);}
                else if(ground){marker=at;EnterPlan(MissionKind.Guard);}
                return;
            }
            if(left.wasPressedThisFrame){picking=true;press=pos;}
            if(!picking||!left.wasReleasedThisFrame)return;
            picking=false;if((pos-press).sqrMagnitude>36)return;
            var post=HitSite(pos,ground,hit);
            if(post!=null){SiteSheet(post);return;}
            var candidate=unitOrders.PickUnit(pos);
            if(candidate!=null&&candidate.Side==Side&&candidate.Ready){
                if(desk==Desk.Unit&&onTarget&&member!=null){
                    Reply(session.Game.Load(member,candidate),"请选附近可装载的空闲乘员");return;
                }
                OpenDesk(Desk.Unit);member=candidate;unitOrders.selection.Add(member);return;
            }
            if(ground){OpenDesk(Desk.Ground);marker=at;}
        }
        void ReadBuilding(bool ground,Vector3Int hit,bool click){
            var prior=squads.quote;
            squads.quote=null;
            if(!ground||!session.Game.Visible(Side,hit.x,hit.z)){
                if(click)Report("未看清施工区    /    请先派兵侦察",true);
                return;
            }
            var kind=squads.placing.Value;
            if(kind==Facility.Extractor)foreach(var m in session.World.Camps.Mines){
                if(Math.Abs(m.I-hit.x)>5||Math.Abs(m.J-hit.z)>5)continue;
                hit=new Vector3Int(m.I,(int)session.View.ObservedMap.Top(m.I,m.J)-1,m.J);break;
            }
            squads.quote=session.Game.PreviewBuild(kind,hit.x,hit.z,strength);
            terrainTools.brushRadius=TrialRules.Buildings[kind].Half;
            terrainTools.Preview(hit);terrainTools.brushRadius=0;terrainTools.cursor.enabled=true;
            if(!click)return;
            if(prior!=null&&prior.Error==""&&prior.Lot.X==hit.x&&prior.Lot.Z==hit.z&&
               (prior.Cost!=squads.quote.Cost||prior.Fill!=squads.quote.Fill||prior.Seconds!=squads.quote.Seconds)){
                Report("地基或可用人员已变化    /    请复核新报价后再施工",true);return;
            }
            bool ok=session.Game.Build(kind,hit.x,hit.z,strength);
            if(ok){
                var p=LotAt(hit);if(p!=null)SiteSheet(p);else CloseDesk();
            }
            Reply(ok,"请检查工位、视野与库存");
        }
        void Briefing(float w,float h){
            var badge=SquadOrders.SideColor(Side);
            canvas.Casing(new Rect(16,16,w-32,56),badge);
            void Divider(float x)=>canvas.Shade(new Rect(x,26,1,36),line);
            canvas.Symbol(0,31,29,28,gold);
            if(!GridHeader()){
                canvas.Text(70,21,122,25,"雾谷战区",ink,18,true);
                canvas.Text(70,44,126,20,Livery.Label(Side)+"  /  作战席",soft);
            }
            Divider(196);canvas.Shade(new Rect(210,28,4,32),badge);
            canvas.Digits(226,24,TimeSpan.FromSeconds(session.Works.Time).ToString(@"hh\:mm\:ss"),ink);
            canvas.Text(226,44,142,20,session.paused?"暂停下令":session.Game.Result!=0?"战斗结束":"战况实时",session.paused?gold:soft);
            Divider(350);canvas.Symbol(1,368,32,21,gold);
            canvas.Text(399,21,202,25,$"矿石  {Team.Ore} / {Team.Capacity}",ink,16,true);
            canvas.Text(399,44,106,20,$"+{Team.Income}/分"+(Team.Ore>=Team.Capacity?" 满仓":""),gold);
            canvas.Rail(502,52,77,Team.Ore/(float)Math.Max(1,Team.Capacity),gold);
            Divider(598);canvas.Symbol(2,616,32,22,mint);
            int troops=0;foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Hp>0)troops++;
            canvas.Text(651,21,146,25,$"部队  {troops}",ink,16,true);
            canvas.Text(651,44,146,20,$"人口  {session.Game.Used(Side)} / {Team.Population}",soft);
            int current=0;foreach(var t in Tasks)if(!t.Terminal)current++;
            Divider(784);
            if(canvas.ButtonAt(802,26,128,38,$"任务  {current}    T",desk==Desk.Book)&&session.Game.Result==0){
                if(desk==Desk.Book)CloseDesk();else OpenBook();return;
            }
            if(canvas.ButtonAt(w-481,28,81,32,session.paused?"继续":"暂停",session.paused))session.paused=!session.paused;
            for(int i=0;i<4;i++)if(canvas.ButtonAt(w-394+50*i,28,46,32,(1<<i)+"×",session.pace==1<<i))session.pace=1<<i;
            if(session.Game.Result!=0){
                if(canvas.ButtonAt(w-190,28,109,32,"新战区"))overlay.OpenMap();
            }else if(session.commander==null){
                if(canvas.ButtonAt(w-190,28,109,32,"换席  F2"))Flip();
            }else canvas.Text(w-190,29,109,31,$"敌方 {session.commanders.Length} 席",soft,14,true,true);
            preferences.DrawGear(w);overlay.MapPanel(h);
        }
        Vector2 Dot(Place place){
            var v=session.mapCamera.WorldToScreenPoint(new Vector3((float)place.X,(float)place.Y+.45f,(float)place.Z));
            return new Vector2(v.x,Screen.height-v.y)/canvas.HudScale;
        }
        Place Ground(double x,double z){
            int i=Mathf.Clamp(Place.Cell(x),session.World.MinXZ,session.World.MaxXZ);
            int j=Mathf.Clamp(Place.Cell(z),session.World.MinXZ,session.World.MaxXZ);
            return new Place(x,session.View.ObservedMap.Top(i,j),z);
        }
        void Mark(Vector2 p,Color c){
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                canvas.Shade(new Rect(p.x+17*i-(i>0?8:0),p.y+17*j,10,2),c);
                canvas.Shade(new Rect(p.x+17*i,p.y+17*j-(j>0?8:0),2,10),c);
            }
        }
        void DrawOverlay(){
            if(desk==Desk.Site&&SeenSite(inspect))Mark(Dot(inspect.At),inspect.Side==Side?mint:hot);
            if(desk==Desk.Ground||desk==Desk.Build)Mark(Dot(marker),gold);
            if(desk==Desk.Works&&worksUI.started){
                var a=worksUI.request.Start;var start=Dot(new Place(a.X,a.Y,a.Z));Mark(start,gold);
                if(terrainTools.hovering){
                    var b=terrainTools.selected;
                    canvas.Segment(start,Dot(Ground(b.x,b.z)),gold,2,true);
                }
            }
            var request=desk==Desk.Plan?draft:desk==Desk.Book&&tracked!=null?tracked.Request:null;
            if(request==null)return;
            if(request.Kind==MissionKind.Assault){
                Mark(Dot(request.A),hot);return;
            }
            if(desk==Desk.Plan&&!areaReady&&!areaDraw){Mark(Dot(marker),gold);return;}
            var x0=Math.Min(request.A.I,request.B.I)-.5;var x1=Math.Max(request.A.I,request.B.I)+.5;
            var z0=Math.Min(request.A.J,request.B.J)-.5;var z1=Math.Max(request.A.J,request.B.J)+.5;
            var tone=request.Kind==MissionKind.Bomb?hot:request.Kind==MissionKind.Engineering?gold:mint;
            void Edge(double ax,double az,double bx,double bz){
                int n=Mathf.Clamp((int)(Math.Abs(ax-bx)+Math.Abs(az-bz))/3,1,22);
                var last=Dot(Ground(ax,az));
                for(int i=1;i<=n;i++){
                    var p=Dot(Ground(ax+(bx-ax)*i/n,az+(bz-az)*i/n));canvas.Segment(last,p,tone);last=p;
                }
            }
            Edge(x0,z0,x1,z0);Edge(x1,z0,x1,z1);Edge(x1,z1,x0,z1);Edge(x0,z1,x0,z0);
            if(request.Kind!=MissionKind.Bomb)return;
            double radius=0;
            foreach(var u in session.Troops.Units)if(u.Side==Side&&request.UnitIds.Contains(u.Id)&&u.Type.BombWeapon!=null)
                radius=Math.Max(radius,u.Type.BombWeapon.Radius);
            for(int i=0;i<Math.Min(24,request.Ammo);i++){
                var aim=MissionDirector.BombPoint(request,i);
                var previous=Dot(Ground(aim.X+radius,aim.Z));
                for(int k=1;k<=16;k++){
                    double angle=k*Math.PI/8;
                    var p=Dot(Ground(aim.X+Math.Cos(angle)*radius,aim.Z+Math.Sin(angle)*radius));
                    canvas.Segment(previous,p,hot,1.5f);previous=p;
                }
                if(request.Intensity==3)break;
            }
        }
    }
}
