using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug=UnityEngine.Debug;

namespace Fogvale
{
    // Opt-in only. Tests activate the player's normal UI via WindowInput.
    // Additional units for isolated battle and stress samples precede the FVR2 header.
    internal sealed partial class CommandProbe
    {
        static string Section=>LaunchOptions.Arg("-fvMissionSection","front");
        internal static void PrepareMission(Army army){
            var b=army.Battle;
            if(Section=="village"){PrepareValley(army);}
            else if(Section=="sites"){PrepareSites(army);}
            else if(Section=="strike"){
                var point=b.Teams[1].Get(Facility.Command).At;
                army.Spawn(Roster.spotter,point);
                army.Spawn(Roster.bomber,new Place(point.X+24,point.Y,point.Z));
                for(int i=0;i<3;i++){
                    var t=TrialRules.Find("rifle");
                    var cell=army.Map.Nearest(new Place(point.X+30,point.Y,point.Z+i*2),t.Spec,22);
                    if(cell.HasValue)army.Spawn(t.Spec,cell.Value);
                }
            }else if(Section=="stress"){
                var hub=b.Teams[0].Get(Facility.Command).At;
                for(int i=0;i<120;i++){
                    var spec=TrialRules.Find(i<12?"scout":i%4==1?"special":"rifle").Spec;
                    int side=i>=80?1:0;
                    var p=new Place(hub.X+(side==0?-14:17)+(i%6),hub.Y,hub.Z+i/6-10);
                    var ground=army.Map.Nearest(p,spec,24);
                    if(ground.HasValue)army.Spawn(spec,ground.Value,0,side);
                }
            }
            b.Observe();
        }

        MissionDirector Director=>session.Troops.Missions;
        Mission Latest=>Director.For(0).LastOrDefault();
        bool Has(string text)=>canvas.FindControl(text).width>0;
        Vector2 ButtonPoint(string label){
            var box=canvas.FindControl(label);
            if(box.width<=0)throw new Exception("Missing control "+label+" / "+orders.feedback);
            return Hud(box.center.x,box.center.y);
        }
        IEnumerator Press(string label){
            yield return Click(ButtonPoint(label));
            yield return end;
        }
        IEnumerator Look(Place p,float span=32){
            session.Rig.Frame(p.I,p.J,span,.28f);
            session.View.Focus(session.mapCamera.transform.position);
            session.View.Flush();
            for(int i=0;i<8;i++)yield return end;
        }
        IEnumerator OpenSite(Post p){
            yield return Look(p.At);
            yield return Click(session.mapCamera.WorldToScreenPoint(new Vector3(p.At.I,(float)p.At.Y+2,p.At.J)));
        }
        IEnumerator GroundMenu(){
            for(int i=0;i<12;i++){
                yield return Click(Hud(358+75*(i%4),245+131*(i/4)));
                if(Has("派兵"))yield break;
            }
            throw new Exception("No free ground picked");
        }
        void Verify(string name,bool pass,string data){
            Check(name,pass,data);
            Begin();
        }
        IEnumerator MissionExercise(){
            for(int i=0;i<56;i++)yield return end;
            Begin();
            if(Section=="rig"){
                foreach(Action<Action<string,bool,string>> suite in new Action<Action<string,bool,string>>[]{
                    WorksScenarios.Run, MissionScenarios.Run, FireScenarios.Run}){
                    try{suite(Verify);}catch(Exception ex){Debug.LogException(ex);Verify(suite.Method.DeclaringType.Name,false,ex.Message);}
                    yield return end;
                }
            }else if(Section=="village")yield return ValleyExercise();
            else if(Section=="grid")yield return GridExercise();
            else if(Section=="strike")yield return Strike();
            else if(Section=="stress")yield return Stress();
            else if(Section=="sites")yield return Facilities();
            else yield return Front();
        }
        IEnumerator GridExercise(){
            var team=game.Current;
            var home=team.Get(Facility.Command);
            var field=game.HomeField(0);
            Capture("01-dome");
            Verify("grid-start",Has("阵列波纹")&&Has("护罩倒计时")&&team.Ore==TrialRules.StartOre,
                $"ore={team.Ore} radius={field.Radius} time={field.Remaining}");
            yield return Press("阵列波纹");
            Capture("02-buildings");
            Verify("grid-open",Has("防区建筑")&&Has("驻防部队")&&!Has("修建"),"opening sites="+team.Sites.Count);
            yield return Press("驻防部队");
            Capture("03-garrison");
            yield return Tap(Key.Escape);
            yield return Tap(Key.Space);
            yield return Press("护罩倒计时");
            Verify("grid-pause",session.paused&&Has("防区建筑")&&game.HomeField(0).Remaining==field.Remaining,"paused");
            yield return Tap(Key.Space);
            yield return Tap(Key.Escape);
            yield return OpenSite(home);Capture("04-ore");
            yield return Tap(Key.Escape);yield return Tap(Key.Home);
            yield return Tap(Key.F2);
            Verify("grid-side",game.Active==1&&Has("阵列波纹"),"active="+game.Active);
            yield return Press("阵列波纹");Capture("05-other");
            yield return Tap(Key.F2);
            yield return Advance(3600);
            Capture("05b-stable");
            Verify("grid-stable",game.HomeField(0).Strength==1&&game.HomeField(0).Remaining==120,"180 seconds");
            yield return Advance(1200);
            yield return Press("阵列波纹");Capture("06-decay");
            Verify("grid-decay",Math.Abs(game.HomeField(0).Strength-.75)<1e-6&&game.HomeField(0).Remaining==60,"240 seconds");
            yield return Tap(Key.Escape);
            yield return Advance(900);Capture("07-faint");
            yield return Look(home.At,16);Capture("07b-relays");
            yield return Tap(Key.Home);
            yield return Advance(300);Capture("08-expired");
            Verify("grid-expired",!Has("阵列波纹")&&!Has("护罩倒计时")&&game.HomeField(0).Strength==0&&home.Hp==home.MaxHp,"300 seconds");
            yield return Look(home.At,16);Capture("09-relays");
            yield return Advance(180);
            yield return OpenSite(home);
            Verify("grid-release",Has("升级")&&input.InspectedSite==home,"normal gameplay");
        }
        IEnumerator Front(){
            var team=game.Current;
            var home=team.Get(Facility.Command);
            var works=session.Works;
            Verify("41-minimal",Has("任务")&&!Has("升级")&&!Has("训练 ")&&!Has("修建")&&!projects.projects,
                $"ore={team.Ore}/{team.Capacity} income={team.Income} pop={game.Used(0)}/{team.Population}");
            Capture("01-battlefield");
            var viewer=session.Troops.Units.First(u=>u.Side==0&&u.Ready);
            yield return Look(viewer.Position,22);yield return Click(Point(viewer));Capture("01b-unit");
            Verify("view-only",Has("查看任务册")&&!Has("集火")&&!Has("撤退")&&viewer.MissionId==0,"unit #"+viewer.Id);
            yield return Tap(Key.Escape);
            var concealed=game.Teams[1].Get(Facility.Command);
            yield return OpenSite(concealed);Capture("01c-fog");
            Verify("20-fog",!game.Visible(0,concealed.At.I,concealed.At.J)&&input.InspectedSite!=concealed&&!Has("进攻"),"hidden target not selectable");
            yield return Tap(Key.Escape);
            foreach(var p in team.Sites.Where(p=>p.Live).GroupBy(p=>p.Kind).Select(g=>g.First())){
                yield return OpenSite(p);
                Verify("01-site-"+p.Kind,input.InspectedSite==p&&Has("升级"),$"#{p.Id} L{p.Level} HP={p.Hp}/{p.MaxHp}");
                Capture("02-"+p.Kind);
            }
            yield return OpenSite(team.Get(Facility.Arsenal));
            int clicks=0,errors=0;
            var audio=canvas.strike;
            canvas.strike=value=>{if(value)errors++;else clicks++;audio?.Invoke(value);};
            int ore=team.Ore;
            yield return Press("训练 步兵");yield return Press("训练 步兵");yield return Press("训练 侦察兵");
            Verify("training",team.Queue.Count==3&&ore-team.Ore==109,$"queued={team.Queue.Count} spent={ore-team.Ore} pop={game.Used(0)}");
            yield return Advance(440);
            Verify("delivery",team.Queue.Count==0&&Director.Available(0,TrialRules.Find("rifle"))==2,
                $"queue={team.Queue.Count} rifles={Director.Available(0,TrialRules.Find("rifle"))}");
            yield return Tap(Key.Escape);
            yield return Look(home.At,42);
            yield return GroundMenu();Capture("03-map");
            Verify("06-ground",Has("修建")&&Has("派兵")&&Has("轰炸"),"context");
            yield return Press("轰炸");Capture("04-no-bomber");
            Verify("37-no-bomber",Has("派兵")&&!Has("确认轰炸")&&orders.feedback.Contains("无轰炸单位"),orders.feedback);
            Verify("45-controls",clicks>0&&errors>0&&canvas.messageUntil>Time.unscaledTime,$"feedback={clicks} rejects={errors}");
            canvas.strike=audio;
            yield return Press("派兵");yield return Press("+步兵");yield return Press("+步兵");yield return Press("+侦察兵");
            yield return Press("确认派兵");Capture("05-missing-region");
            Verify("46-invalid",Latest==null&&Has("确认派兵")&&orders.feedback.Contains("圈选"),orders.feedback);
            yield return Drag(Hud(380,310),Hud(860,570));
            yield return Press("均匀部署");Capture("06-area");
            yield return Press("确认派兵");
            var first=Latest;
            Verify("11-combined",first!=null&&first.Units.Count==3&&!first.Request.Concentrated,orders.feedback);
            yield return Advance(15);
            Capture("07-routes");
            yield return Advance(48);Capture("07b-moving");
            Verify("47-routing",first!=null&&!first.Terminal&&session.Troops.Units.Exists(u=>u.MissionId==first.Id&&u.Target.HasValue),first?.Status);
            yield return Press("改派");yield return Press("集中部署");
            yield return Drag(Hud(409,355),Hud(720,554));yield return Press("确认派兵");
            var changed=Latest;
            yield return Advance(34);Capture("08-ledger");
            Verify("13-amend",changed!=first&&changed.Request.Concentrated&&first.State==MissionState.Cancelled&&
                changed.Units.Count==3&&Has("取消任务"),changed.Status);
            yield return Press("取消任务");
            Verify("27-cancel",changed.State==MissionState.Cancelled&&session.Troops.Units.All(u=>u.MissionId!=changed.Id),changed.Status);
            yield return Tap(Key.Escape);yield return GroundMenu();yield return Press("派兵");yield return Press("+侦察兵");
            yield return Drag(Hud(376,385),Hud(826,534));yield return Press("确认派兵");yield return Advance(116);
            Capture("09-patrol");
            Verify("patrol-ui",Latest?.Request.Kind==MissionKind.Patrol&&!Latest.Terminal,Latest?.Status);
            yield return Press("取消任务");yield return Tap(Key.Escape);
            yield return GroundMenu();yield return Press("修建");Capture("10-works");
            Verify("08-tools",new[]{"挖掘","填筑","坡道","桥梁","隧道","道路","新矿井"}.All(Has),"available tools");
            foreach(var kind in new[]{ProjectKind.Dig,ProjectKind.Bridge,ProjectKind.Tunnel,ProjectKind.Ramp,ProjectKind.Road}){
                yield return Press(ProjectControls.KindNames[(int)kind]);
                Verify("tool-"+kind,projects.projects&&projects.request.Kind==kind,projects.request.Kind.ToString());
                yield return Tap(Key.Escape);
            }
            yield return Press("填筑");yield return Tap(Key.Escape);
            Verify("48-back",Has("填筑")&&!projects.projects,"back to construction");
            yield return Press("填筑");
            var plot=Plot(home.At,false);
            yield return Click(plot.first);yield return Click(plot.last);
            var plan=projects.preview;Capture("11-quote");
            Verify("fill-quote",plan!=null&&plan.Actions.Count==2&&plan.Reason=="",$"cost={plan?.Cost} {projects.message}");
            yield return Tap(Key.Enter);
            var fill=projects.current;
            yield return Advance(1350,()=>fill==null||fill.Terminal);
            yield return Advance(2);
            yield return Tap(Key.T);Capture("12-completion");
            Verify("fill-done",fill?.State==ProjectState.Completed&&Latest?.State==MissionState.Completed,Latest?.Status);
            yield return Tap(Key.Escape);yield return OpenSite(home);
            yield return Advance(1200,()=>team.Ore>=TrialRules.UpgradeCost(home.Spec,home.Level));
            yield return Press("升级");Capture("13-upgrade");
            yield return Advance(1100,()=>!home.Busy);yield return Advance(2);
            Verify("03-upgrade",home.Level==2&&Latest?.State==MissionState.Completed,$"L{home.Level} {Latest?.Status}");
            yield return Tap(Key.Escape);yield return Tap(Key.P);yield return Tap(Key.Escape);
            Verify("48-exit",!Has("关闭")&&!projects.projects&&orders.selection.Count==0,"map restored");
            yield return Click(Hud(358,245),2);
            Verify("shortcut",Has("确认派兵"),"right click opens plan");
            yield return Tap(Key.Escape);
        }
        IEnumerator Strike(){
            var enemy=game.Teams[1].Get(Facility.Command);
            var bomber=session.Troops.Units.First(u=>u.Side==0&&u.Type.BombWeapon!=null);
            yield return Look(enemy.At,35);for(int i=0;i<45;i++)yield return end;
            yield return Press("收起战况");Capture("18-watch-folded");
            Verify("watch-collapse",Has("展开战况")&&!Has("收起战况"),"tab only");
            yield return Press("展开战况");for(int i=0;i<12;i++)yield return end;
            Capture("19-watch-open");
            Verify("watch-expand",Has("收起战况")&&!Has("展开战况"),"feed restored");
            var home=game.Teams[0].Get(Facility.Command).At;
            yield return Click(Hud(125,190));
            var focus=session.Rig.Focus;
            Verify("watch-jump",Math.Abs(focus.x-home.I)<32&&Math.Abs(focus.z-home.J)<32,$"focus={focus}");
            yield return OpenSite(enemy);Capture("20-enemy");
            Verify("21-enemy",game.Visible(0,enemy.At.I,enemy.At.J)&&Has("进攻")&&Has("轰炸"),$"post={enemy.Id}");
            yield return Press("进攻");yield return Press("+步兵");yield return Press("+步兵");
            yield return Press("兵工厂");yield return Press("指挥基地");Capture("21-priority");
            yield return Press("确认进攻");var order=Latest;
            Verify("22-attack",order?.Request.Kind==MissionKind.Assault&&order.Request.TargetPost==enemy.Id&&
                order.Units.Count==2&&order.Request.Priorities.SequenceEqual(new[]{Facility.Arsenal,Facility.Command}),orders.feedback);
            yield return Advance(4);Capture("22-attack");yield return Press("取消任务");
            Verify("cancel-offensive",order.State==MissionState.Cancelled,order.Status);
            yield return Tap(Key.Escape);yield return OpenSite(enemy);yield return Press("轰炸");
            yield return Press("选 #"+bomber.Id);yield return Press("分散");yield return Press("+");
            yield return Drag(Cell(enemy.At.I-6,enemy.At.J-6),Cell(enemy.At.I+6,enemy.At.J+6));
            Capture("23-cover");int stock=bomber.Ammo;
            yield return Press("确认轰炸");var bomb=Latest;
            Verify("39-target",bomb?.Request.Kind==MissionKind.Bomb&&bomb.Request.Intensity==1&&bomb.Request.Ammo==2&&
                bomb.Request.A.Distance(bomb.Request.B)>2,orders.feedback);
            int hp=enemy.Hp;
            yield return Advance(180,()=>bomb.SpentAmmo>0);Capture("24-drop");
            yield return Advance(750,()=>bomb.Terminal);yield return Advance(20);
            Capture("25-result");
            Verify("40-payload",bomb.State==MissionState.Completed&&bomb.SpentAmmo==2&&enemy.Hp<hp,
                $"ammunition={stock}->{bomber.Ammo} spent={bomb.SpentAmmo} HQ={hp}->{enemy.Hp} {bomb.Status}");
        }
        static void PrepareSites(Army a){
            var b=a.Battle;
            var home=b.Current.Get(Facility.Command);home.Level=5;
            var gun=b.Current.Get(Facility.MachineGun);
            gun.Level=2;gun.Hp=0;a.Map.Unregister(gun.Site.Lot);
            foreach(var mine in a.World.Camps.Mines){
                if(mine.Distance(b.Current.Mine)<8||mine.Distance(b.Teams[1].Mine)<8)continue;
                var gate=a.Map.Nearest(new Place(mine.I+7,mine.Y,mine.J),Roster.worker,5);
                if(!gate.HasValue)continue;
                var u=a.Spawn(Roster.worker,gate.Value);
                a.Spawn(Roster.spotter,mine);b.Observe();a.SelectWorkers(new[]{u});
                var quote=b.PreviewBuild(Facility.Extractor,mine.I,mine.J,Grade.Normal);
                if(quote.Error=="")break;
            }
            a.SelectWorkers(Array.Empty<Unit>());
            a.Spawn(Roster.spotter,b.Teams[1].Get(Facility.Command).At);
        }

        IEnumerator Facilities(){
            var a=session.Troops;var team=game.Current;var w=session.World;
            var enemy=game.Teams[1].Get(Facility.Command);
            yield return OpenSite(enemy);yield return Press("轰炸");Capture("26-no-air-support");
            Verify("37-enemy-disabled",Has("进攻")&&!Has("确认轰炸")&&orders.feedback.Contains("无轰炸单位"),orders.feedback);
            yield return Tap(Key.Escape);
            var ruin=team.Sites.First(p=>p.Hp==0&&p.Established);
            yield return OpenSite(ruin);Capture("30-ruin");yield return Press("重建");
            yield return Advance(1400,()=>!ruin.Busy);yield return Advance(2);
            Verify("04-rebuild",ruin.Live&&ruin.Level==2&&ruin.Hp==ruin.MaxHp,$"L{ruin.Level} HP={ruin.Hp} {orders.feedback}");
            Capture("31-rebuilt");
            yield return Tap(Key.Escape);
            bool built=false;
            foreach(var mine in w.Camps.Mines){
                if(mine.Distance(team.Mine)<8||mine.Distance(game.Teams[1].Mine)<8)continue;
                var quote=game.PreviewBuild(Facility.Extractor,mine.I,mine.J,Grade.Normal);
                if(quote.Error!="")continue;
                yield return Look(mine);
                yield return GroundMenu();yield return Press("修建");yield return Press("新矿井");
                var hit=Cell(mine.I,mine.J);
                Dispatch(Key.None,hit,0);yield return end;
                Capture("32-mine");yield return Click(hit);
                var site=team.Sites.Last();
                // Allow the same travel time as for other sites. Stop at actual completion.
                yield return Advance(2600,()=>!site.Busy);
                built=!site.Busy&&site.Live&&site.Hp==site.MaxHp&&site.Kind==Facility.Extractor&&!team.Starter(site);
                Capture("33-extractor");break;
            }
            Verify("09-mine",built,$"income={team.Income} {orders.feedback}");
            // Use normal building checks and real work on a scouted offset from the home base.
            foreach(var kind in new[]{Facility.Watch,Facility.Battery,Facility.Flak,Facility.Shield}){
                var next=TrialRules.Buildings[kind];var h=team.Get(Facility.Command).At;
                yield return Advance(4000,()=>team.Ore>next.Cost+100);
                bool started=false;
                for(int radius=8;radius<43&&!started;radius++)
                    for(int offset=-radius;offset<=radius&&!started;offset++)
                        for(int k=0;k<4&&!started;k++){
                            int x=h.I+(k<2?offset:k==2?radius:-radius),z=h.J+(k>=2?offset:k==0?radius:-radius);
                            if(!game.Visible(0,x,z))continue;
                            var q=game.PreviewBuild(kind,x,z,Grade.Normal);
                            if(q.Error!=""||q.Extra>80)continue;
                            started=game.Build(kind,x,z,Grade.Normal);
                        }
                if(!started){Verify("site-"+kind,false,"No legal site");continue;}
                var site=team.Sites.Last();
                yield return Advance(2600,()=>!site.Busy);
                yield return Tap(Key.Escape);
                yield return OpenSite(site);Capture("34-"+kind);
                Verify("site-"+kind,input.InspectedSite==site&&site.Kind==kind&&site.Live&&Has("升级"),$"#{site.Id} {site.Spec.Name} HP={site.Hp}");
            }
        }

        IEnumerator Stress(){
            var units=session.Troops.Units;
            var hub=game.Current.Get(Facility.Command).At;
            var r=new MissionRequest{Kind=MissionKind.Guard,A=new Place(hub.X-28,0,hub.Z-19),B=new Place(hub.X+12,0,hub.Z+19)};
            foreach(var u in units)if(u.Side==0&&u.Type.Gun!=null){
                r.Counts.TryGetValue(u.Type,out int cnt);r.Counts[u.Type]=cnt+1;
            }
            var clock=Stopwatch.StartNew();
            var order=Director.Submit(0,r,out string reply);
            double submit=clock.Elapsed.TotalMilliseconds;
            Verify("mass-orders",order!=null&&order.Units.Count>55,reply+" ms="+submit);
            yield return Tap(Key.T);
            using var log=File.CreateText(Path.Combine(output,"task-frames.csv"));
            log.WriteLine("frame,wallMs,simMs,assigned,scouts,mode,hudMs,transition");
            canvas.profileHud=true;
            double before=clock.Elapsed.TotalMilliseconds;
            for(int i=0;i<900;i++){
                if(i%150==0)yield return Tap(Key.T);
                canvas.hudTicks=0;
                double start=clock.Elapsed.TotalMilliseconds;
                session.TickWorld(1.0/60);
                double span=clock.Elapsed.TotalMilliseconds-start;
                yield return end;
                double now=clock.Elapsed.TotalMilliseconds;
                log.WriteLine(FormattableString.Invariant($"{i},{now-before:F4},{span:F4},{units.Count(u=>u.MissionId!=0)},{units.Count(u=>u.MissionId!=0&&MissionDirector.IsScout(u.Type))},{(Has("关闭")?1:0)},{canvas.hudTicks*1000.0/Stopwatch.Frequency:F4},{(canvas.panelLight>0?1:0)}"));
                before=now;
            }
            canvas.profileHud=false;
            Capture("mass-orders");
        }
    }
}
