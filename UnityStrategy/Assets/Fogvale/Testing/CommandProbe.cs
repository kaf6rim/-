using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fogvale
{
    // Only the explicit -fvCommandCheck launch path owns these devices. WindowInput
    // dispatches through the player HUD. Simulation time advances in named intervals.
    internal sealed partial class CommandProbe
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly UnitOrders orders;
        readonly ProjectControls projects;
        readonly SquadOrders squads;
        readonly TacticalMap map;
        readonly StrategyInput input;
        readonly WaitForEndOfFrame end=new WaitForEndOfFrame();
        WindowInput devices;
        StreamWriter csv;
        string output,revision;
        int failures,known,left,right,drags,keys,switches,firstFrame;
        double began,simulation;
        string actions;
        Engagement game=>session.Game;
        float Scale=>canvas.HudScale;
        float W=>Screen.width/Scale;
        float H=>Screen.height/Scale;
        Vector2 Hud(float x,float y)=>new Vector2(x*Scale,Screen.height-y*Scale);
        Vector2 Point(Unit u)=>session.mapCamera.WorldToScreenPoint(orders.Center(u));
        Vector2 Cell(int x,int z)=>session.mapCamera.WorldToScreenPoint(new Vector3(x,(float)session.View.ObservedMap.Top(x,z),z));
        Vector2 Field=>Hud(W*.5f,H*.44f);
        bool Clear(Vector2 p)=>p.x>280*Scale&&p.x<Screen.width-365*Scale&&p.y>245*Scale&&p.y<Screen.height-150*Scale;
        int Panels=>(map.TacticalMapExpanded?1:0)|(projects.projects?2:0)|(canvas.settingsOpen?4:0)|(squads.compact?8:0)|(squads.defence?16:0);

        internal CommandProbe(HudCanvas canvas,BattleSession session,UnitOrders orders,ProjectControls projects,
            SquadOrders squads,TacticalMap map,StrategyInput input){
            this.canvas=canvas;this.session=session;this.orders=orders;this.projects=projects;
            this.squads=squads;this.map=map;this.input=input;
        }

        internal IEnumerator Run(string folder,string version){
            output=folder;revision=version;
            Directory.CreateDirectory(output);
            using var writer=new StreamWriter(new FileStream(Path.Combine(output,"commands.csv"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
            csv=writer;csv.AutoFlush=true;
            csv.WriteLine("revision,screen,task,left,right,drags,keyChords,panelChanges,expectedRejection,errors,knownBaselineFailure,frames,wallMs,gameSeconds,actions,observed,feedback");
            using var controls=new WindowInput(input,"CommandKeyboard","CommandPointer");
            devices=controls;
            // Unwind nested action iterators ourselves so a failed assertion or missing
            // fixture leaves the player with an exit code instead of an idle window.
            var stack=new Stack<IEnumerator>();
            stack.Push(revision=="missions"?MissionExercise():Exercise());
            while(stack.Count>0){
                object step=null;
                try{
                    var current=stack.Peek();
                    if(!current.MoveNext()){stack.Pop();continue;}
                    step=current.Current;
                    if(step is IEnumerator child){stack.Push(child);continue;}
                }catch(Exception e){
                    Debug.LogException(e);failures++;
                    if(revision=="missions")Capture("fault");
                    break;
                }
                yield return step;
            }
            var result=$"COMMAND {revision} pixels={Screen.width}x{Screen.height} errors={failures} known={known}";
            Debug.Log(result);File.WriteAllText(Path.Combine(output,"result.txt"),result);
            Application.Quit(failures==0?0:5);
        }

        void Begin(){
            left=right=drags=keys=switches=0;actions="";
            began=Time.realtimeSinceStartupAsDouble;simulation=session.Works.Time;firstFrame=Time.frameCount;
        }
        static string Quote(string value)=>"\""+(value??"").Replace("\"","\"\"").Replace("\n"," ").Replace("\r"," ")+"\"";
        void Check(string task,bool ok,string observed,bool rejection=false,bool oldDefect=false){
            bool baseline=!ok&&oldDefect&&revision=="base";
            if(baseline)known++;else if(!ok)failures++;
            int frames=Time.frameCount-firstFrame;
            double ms=(Time.realtimeSinceStartupAsDouble-began)*1000;
            string feedback=projects.projects?projects.message:orders.feedback;
            csv.WriteLine(FormattableString.Invariant(
                $"{revision},{Screen.width}x{Screen.height},{task},{left},{right},{drags},{keys},{switches},{(rejection&&ok?1:0)},{(!ok&&!baseline?1:0)},{(baseline?1:0)},{frames},{ms:F2},{session.Works.Time-simulation:F2},{Quote(actions.Trim())},{Quote(observed)},{Quote(feedback)}"));
            Debug.Log((ok?"PASS ":baseline?"BASELINE ":"FAIL ")+task+" "+observed+" "+feedback);
        }
        void Capture(string name){
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            byte[] bytes=image.EncodeToPNG();
            UnityEngine.Object.Destroy(image);
            File.WriteAllBytes(Path.Combine(output,name+".png"),bytes);
            if(bytes.Length<30000){failures++;Debug.LogWarning("Check back buffer "+name);}
        }
        void Dispatch(Key key,Vector2 p,int buttons,bool ctrl=false){
            int before=Panels;
            devices.Send(key,p,buttons);
            if(ctrl)InputState.Change(Keyboard.current,new KeyboardState(Key.LeftCtrl,key));
            devices.Compare();devices.Dispatch();
            if(before!=Panels)switches++;
        }
        IEnumerator Action(Key key,Vector2 start,int buttons=0,Vector2? finish=null,bool ctrl=false){
            if(key!=Key.None){keys++;actions+=" "+(ctrl?"Ctrl+":"")+key;}
            if(finish.HasValue)drags++;
            else if(buttons==1)left++;
            else if(buttons==2)right++;
            string At(Vector2 p)=>$"{Mathf.RoundToInt(p.x)}/{Screen.height-Mathf.RoundToInt(p.y)}";
            if(buttons!=0)actions+=" "+(buttons==1?"L":"R")+At(start)+(finish.HasValue?"-"+At(finish.Value):"");
            Dispatch(key,start,buttons,ctrl);yield return end;
            if(finish.HasValue){Dispatch(Key.None,finish.Value,buttons);yield return end;}
            Dispatch(Key.None,finish??start,0);yield return end;
        }
        IEnumerator Tap(Key key,Vector2? point=null,bool ctrl=false)=>Action(key,point??Field,ctrl:ctrl);
        IEnumerator Click(Vector2 point,int button=1)=>Action(Key.None,point,button);
        IEnumerator Drag(Vector2 a,Vector2 b)=>Action(Key.None,a,1,b);
        IEnumerator Advance(int ticks,Func<bool> until=null,bool realtime=false){
            if(session.paused)throw new InvalidOperationException("Advance while paused");
            double clock=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<ticks&&game.Result==0;i++){
                if(until!=null&&until())break;
                if(realtime)while(Time.realtimeSinceStartupAsDouble-clock<(i+1)*Engineering.Tick)yield return end;
                session.Works.Tick();
                if(realtime||i%32==31){session.View.Flush();yield return end;}
            }
            session.View.Flush();yield return end;
        }
        (Vector2 first,Vector2 last) Plot(Place home,bool tower){
            for(int d=9;d<=25;d++)for(int k=-10;k<=10;k++)foreach(int sign in new[]{1,-1}){
                int x=home.I+d*sign,z=home.J+k;
                if(!game.Visible(0,x,z)||!game.Visible(0,x,z+1))continue;
                var a=Cell(x,z);var b=Cell(x,z+1);
                bool Hit(Vector2 p,int j)=>Clear(p)&&session.Rig.Pick(session.mapCamera.ScreenPointToRay(p),out var cell,out _)&&cell.x==x&&cell.z==j;
                if(!Hit(a,z)||!Hit(b,z+1))continue;
                if(tower){
                    if(game.PreviewBuild(Facility.Watch,x,z,Grade.Normal).Error=="")return (a,b);
                }else{
                    var q=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(x,z),new Site(x,z+1)},Crew=1};
                    try{if(session.Works.Preview(q).Reason=="")return (a,b);}catch(ArgumentException){}
                }
            }
            throw new InvalidOperationException("No visible legal plot for "+(tower?"tower":"fill"));
        }

        IEnumerator Exercise(){
            if(session.commander!=null||game.Teams.Length!=2||!(revision=="base"||revision=="proto"||revision=="final"))
                throw new ArgumentException("Use -fvAI manual -fvOpponents 1 -fvRevision base|proto|final");
            for(int i=0;i<65;i++)yield return end;
            var team=game.Current;var army=session.Troops;var home=team.Get(Facility.Command).At;
            Begin();yield return end;
            Check("resources",!canvas.hidden&&canvas.hud!=null&&team.Capacity>0,$"ore={team.Ore}/{team.Capacity} income={team.Income} population={game.Used(0)}/{team.Population}");
            Capture("01-home");
            Begin();yield return Click(Hud(193,H-241));
            Check("situation",map.TacticalMapExpanded,"expanded="+map.TacticalMapExpanded);
            Capture("02-chart");
            Begin();yield return Tap(Key.Escape);
            Check("close-chart",!map.TacticalMapExpanded,"expanded="+map.TacticalMapExpanded);

            if(revision=="final"){
                Begin();yield return Click(Hud(W-69,239));Capture("02c-roster");
                Check("roster",team.Queue.Count==0,"queue unchanged");
                yield return Click(Hud(W-69,239));
                Begin();yield return Click(Hud(W-48,44));Capture("02a-settings");
                Check("preferences",canvas.settingsOpen,"settings="+canvas.settingsOpen);
                Begin();yield return Tap(Key.Escape);Check("exit-preferences",!canvas.settingsOpen,"closed");
                Begin();yield return Click(Hud(W-109,44));Capture("02b-sector");
                Check("new-map",canvas.settingsOpen,"settings="+canvas.settingsOpen);
                Begin();yield return Tap(Key.Escape);Check("exit-map",!canvas.settingsOpen,"closed");
            }
            Begin();yield return Tap(Key.Space);
            Check("pause",session.paused,"paused="+session.paused);
            var train=Hud(W-265,270);
            int stock=team.Ore;
            Begin();
            if(squads.compact)yield return Tap(Key.B);
            yield return Click(train);
            Check("train",team.Queue.Count==1&&team.Queue[0].Spec.Key=="rifle"&&team.Ore==stock-TrialRules.Find("rifle").Cost,
                $"queue={team.Queue.Count} ore={team.Ore}");
            Capture("03-training");
            Begin();yield return Click(train);yield return Click(Hud(W-70,revision=="final"?337:547));
            Check("cancel-tail",team.Queue.Count==1&&team.Ore==stock-TrialRules.Find("rifle").Cost,$"queue={team.Queue.Count} ore={team.Ore}");
            var group=army.Units.FindAll(u=>u.Side==0&&u.Ready);
            var one=group[2];
            Begin();yield return Click(Point(one));
            Check("select",orders.SelectedCount==1&&orders.IsSelected(one),$"selected={orders.SelectedCount} id={one.Id}");
            Capture("04-selection");
            var low=Point(one);var high=low;
            foreach(var u in group){low=Vector2.Min(low,Point(u));high=Vector2.Max(high,Point(u));}
            Begin();yield return Drag(low-Vector2.one*18,high+Vector2.one*18);
            Check("box",orders.selection.SetEquals(group),$"selected={orders.SelectedCount}/{group.Count}");
            Capture("05-squad");
            Begin();yield return Tap(Key.Digit1,ctrl:true);yield return Tap(Key.Escape);int cleared=orders.SelectedCount;
            yield return Tap(Key.Digit1);
            Check("group",cleared==0&&orders.selection.SetEquals(group)&&orders.commandGroups[0]!=null,$"clearedTo={cleared} recalled={orders.SelectedCount}");
            int old=squads.formation;
            Begin();yield return Tap(Key.F,Hud(410,H-140));
            Check("key-over-hud",squads.formation!=old,"formation="+squads.formation,oldDefect:true);
            for(int i=0;i<4&&squads.formation!=old;i++)yield return Tap(Key.F);
            Begin();yield return Click(Hud(W*.5f+98,H*.37f),2);
            int moving=group.FindAll(u=>u.Target.HasValue).Count;
            Check("move",moving==group.Count,"moving="+moving);
            Capture("06-move");
            Begin();yield return Tap(Key.R);
            int retreat=group.FindAll(u=>u.Retreating).Count;
            Check("retreat",retreat==group.Count,"retreating="+retreat);
            Capture("07-retreat");
            Begin();yield return Tap(Key.Z);
            Check("stop",group.TrueForAll(u=>!u.Retreating&&!u.Target.HasValue),"stop after retreat");
            if(revision=="final"){
                bool shown=canvas.messageUntil>Time.unscaledTime;
                Begin();yield return Click(Hud(W*.5f,100));
                Check("receipt-guard",shown&&orders.selection.SetEquals(group),"visible="+shown+" selected="+orders.SelectedCount);
            }
            Begin();yield return Drag(Field,Hud(338,H-139));
            Check("release-on-hud",orders.selection.SetEquals(group)&&!orders.draggingBox,"selected="+orders.SelectedCount);
            if(revision=="final"){
                var camera=session.Rig.Focus;
                Begin();yield return Drag(Field,Hud(125,H-130));
                Check("box-on-chart",orders.selection.SetEquals(group)&&!orders.draggingBox&&camera==session.Rig.Focus,"camera stable");
                Begin();yield return Action(Key.None,Hud(125,H-130),2,finish:Field);
                Check("right-drag-out",group.TrueForAll(u=>!u.Target.HasValue),"no move");
                Begin();yield return Tap(Key.B);Check("compact",squads.compact,"base hidden");Capture("07a-compact");
                yield return Tap(Key.B);
                Begin();yield return Tap(Key.F5);yield return Click(Field,2);
                Check("survey",canvas.comparison==1&&group.TrueForAll(u=>!u.Target.HasValue),"orders blocked");
                Capture("07b-survey");
                Begin();yield return Tap(Key.F5);
                Check("unknown",canvas.comparison==2,"unknown");Capture("07c-unknown");
                yield return Tap(Key.F5);
            }
            Begin();yield return Tap(Key.V);yield return Tap(Key.Escape);
            Check("cancel-mode",!squads.attackWalk&&orders.selection.SetEquals(group),"selected="+orders.SelectedCount,oldDefect:true);
            if(revision=="final"){
                Begin();yield return Tap(Key.V);yield return Tap(Key.M);
                Check("march-to-build",squads.placing==Facility.Extractor&&!squads.attackWalk,"place="+squads.placing);
                Begin();yield return Tap(Key.P);
                Check("build-to-project",projects.projects&&!squads.placing.HasValue,"project="+projects.projects);
                Begin();yield return Tap(Key.Escape);
                Check("cancel-project",!projects.projects&&orders.selection.SetEquals(group),"selected="+orders.SelectedCount);
            }
            yield return Tap(Key.Home);
            Begin();yield return Tap(Key.Space);
            Check("resume",!session.paused,"paused="+session.paused);
            yield return Advance(125);
            var rifle=army.Units.Find(u=>u.Side==0&&u.Spec.Key=="rifle");
            Begin();yield return end;
            Check("delivery",rifle!=null&&team.Queue.Count==0,"rifle="+rifle?.Id);
            yield return ConstructionFlow(home);
            if(rifle!=null)yield return ContactFlow(rifle);
        }
        IEnumerator ConstructionFlow(Place home){
            var team=game.Current;
            var fill=Plot(home,false);
            int stock=team.Ore;
            Begin();yield return Tap(Key.P);yield return Tap(Key.Digit3);
            Check("project",projects.projects&&projects.request.Kind==ProjectKind.Ramp,projects.request.Kind.ToString());
            Begin();yield return Tap(Key.Digit4);
            Check("bridge-key",projects.request.Kind==ProjectKind.Bridge,projects.request.Kind.ToString());
            Begin();yield return Tap(Key.Digit2);yield return Tap(Key.Enter);
            Check("missing-endpoints",session.Works.Jobs.Count==0&&team.Ore==stock&&projects.message.Length!=0,projects.message,true);
            Capture("08-project-warning");
            Begin();yield return Click(fill.first);yield return Click(Hud(193,H-241));yield return Tap(Key.Escape);
            Check("draft",projects.started&&!projects.chosen&&projects.projects&&!map.TacticalMapExpanded,"firstCorner="+projects.started);
            Begin();yield return Click(fill.last);
            var plan=projects.preview;
            Check("quote",team.Ore==stock&&plan!=null&&plan.Actions.Count==2&&plan.Reason=="",$"fill={plan?.Actions.Count} cost={plan?.Cost} ore={team.Ore}");
            Capture("09-fill-quote");
            if(revision=="final"){
                Begin();yield return Click(Hud(W-48,44));yield return Tap(Key.Escape);
                Check("quote-return",projects.chosen&&projects.preview!=null&&team.Ore==stock,"preserved without charge");
            }
            Begin();yield return Tap(Key.Enter);
            var job=projects.current;
            Check("commit",job!=null&&plan!=null&&team.Ore==stock-plan.Cost,$"job={job?.Id} ore={team.Ore}");
            Capture("10-crew");
            Begin();yield return Advance(1200,()=>job==null||job.Terminal);
            bool changed=job!=null&&job.State==ProjectState.Completed&&job.Completed==2;
            if(changed)foreach(var op in job.Plan.Actions){
                var at=op.Point;
                changed&=session.World.Get(at.X,at.Y,at.Z).Matches(op.Value);
            }
            Check("terrain",changed,$"{job?.State} cells={job?.Completed} {job?.Reason}");
            Capture("11-filled");
            yield return Tap(Key.P);yield return Tap(Key.Home);
            var tower=Plot(home,true);
            int count=team.Sites.Count;
            stock=team.Ore;
            Begin();
            if(revision=="final"){
                yield return Click(Hud(480,H-42));Capture("11a-fortify");
                yield return Click(Hud(1275,H-179));
            }else yield return Click(Hud(1080,H-61));
            Dispatch(Key.None,tower.first,0);yield return end;
            var quote=squads.quote;
            Check("site",squads.placing==Facility.Watch&&quote!=null&&quote.Error==""&&team.Ore==stock,$"facility={squads.placing} cost={quote?.Cost} {quote?.Error}");
            Capture("12-watch-quote");
            Begin();yield return Click(tower.first);
            var watch=team.Sites.Find(site=>site.Kind==Facility.Watch&&site.Building);
            Check("build",watch!=null&&quote!=null&&team.Sites.Count==count+1&&stock-team.Ore==quote.Cost,$"post={watch?.Id} ore={team.Ore}");
            Capture("13-watch");
            Begin();yield return Advance(2000,()=>watch==null||!watch.Building);
            Check("tower",watch!=null&&watch.Live,$"live={watch?.Live}");
            Capture("14-built");
            yield return Tap(Key.Home);
        }

        IEnumerator ContactFlow(Unit rifle){
            // Arrange an encounter on the map's existing road. Each side moves its own
            // units, no spawn/warp, visibility override, economy or combat mutation.
            var camps=session.World.Camps;
            var meeting=camps.Point(session.World,(camps.First+camps.Last)/2);
            var army=session.Troops;
            var worker=army.Units.Find(u=>u.Side==0&&u.Ready&&!u.Job.Assigned&&u.Spec.Key=="worker");
            var friendly=worker==null?new[]{rifle}:new[]{rifle,worker};
            int own=army.MoveGroup(friendly,meeting);
            game.Switch();
            var enemy=army.Units.Find(u=>u.Side==1&&u.Ready);
            int other=army.MoveGroup(new[]{enemy},meeting);
            game.Switch();
            Debug.Log($"Contact fixture road={meeting} orders={own}+{other}");
            yield return Advance(4600,()=>game.See(enemy)&&rifle.Position.Distance(enemy.Position)<26);
            bool seen=game.See(enemy);
            if(!seen){
                Begin();Check("contact",false,"no target in view at "+rifle.Position);
                yield break;
            }
            var a=rifle.Position;var b=enemy.Position;
            session.Rig.Frame((float)((a.X+b.X)*.5),(float)((a.Z+b.Z)*.5),31,session.Rig.Heading);
            session.View.Focus(session.mapCamera.transform.position,session.View.Count);
            // The fixture advances rapidly. Allow the actual .29 s recon blend
            // to catch up before the first click or the contact will be misted.
            double settled=Time.realtimeSinceStartupAsDouble+.45;
            while(Time.realtimeSinceStartupAsDouble<settled)yield return end;
            Begin();yield return Click(Point(rifle));
            Check("assault-select",orders.SelectedCount==1&&orders.IsSelected(rifle),$"selected={orders.SelectedCount} rifle={rifle.Id} contact={enemy.Id}");
            Capture("15-contact");
            var target=Point(enemy);
            int hp=enemy.Hp;
            Begin();yield return Click(target,2);
            Check("direct-attack",rifle.Focus?.U==enemy,$"id={rifle.Focus?.RefId} hp={hp}");
            Capture("16-direct-fire");
            if(revision!="base"){
                yield return Tap(Key.Z);
                Vector2 fire=Hud(882,H-(revision=="final"?129:175));
                long before=rifle.CommandId;
                Begin();yield return Tap(Key.V);yield return Click(fire);
                Check("target-mode",!squads.attackWalk&&orders.IsSelected(rifle),"V="+squads.attackWalk);
                Capture("17-aim");
                Begin();yield return Click(Hud(W*.5f-110,H*.31f));
                Check("reject-ground",rifle.CommandId==before&&!rifle.Attacking&&orders.IsSelected(rifle),"order="+rifle.CommandId,true);
                Capture("18-invalid");
                Begin();yield return Click(Point(rifle));
                Check("reject-ally",rifle.CommandId==before&&!rifle.Attacking&&orders.IsSelected(rifle),"order="+rifle.CommandId,true);
                Begin();yield return Click(Hud(125,H-130),2);
                Check("cancel-at-map",rifle.CommandId==before&&!rifle.Attacking&&orders.IsSelected(rifle),"order="+rifle.CommandId);
                if(revision=="final"){
                    Begin();yield return Click(fire);yield return Click(Hud(193,H-241));
                    yield return Click(Hud(W*.5f,H*.5f),2);
                    Check("expanded-cancel",!map.TacticalMapExpanded&&rifle.CommandId==before&&!rifle.Attacking,"order="+rifle.CommandId);
                    Begin();yield return Click(fire);yield return Click(Hud(420,H-88));yield return Click(Hud(W*.5f-110,H*.31f));
                    Check("stop-button",!rifle.Attacking&&orders.SelectedCount==0&&!squads.attackWalk,"stop and clear by clicking ground");
                }
                yield return Tap(Key.Z);yield return Click(Point(rifle));
                Begin();yield return Click(fire);yield return Click(target);
                Check("explicit-attack",rifle.Focus?.U==enemy,$"id={rifle.Focus?.RefId} hp={hp}");
                Capture("19-fire");
            }
            Begin();yield return Advance(180,()=>!game.See(enemy)||enemy.Hp<hp,true);
            bool visible=game.See(enemy);
            Check("result",visible&&enemy.Hp<hp,visible?$"hp={hp} to {enemy.Hp}":"lost sight");
            Capture("20-impact");
            if(revision=="final"&&visible){
                yield return Tap(Key.Z);
                Begin();yield return Tap(Key.A,ctrl:true);
                yield return Click(Hud(882,H-(revision=="final"?129:175)));yield return Click(Point(enemy));
                int armed=0;
                foreach(var member in orders.selection)if(member.Focus?.U==enemy)armed++;
                Check("partial",armed==1&&orders.SelectedCount>1&&rifle.Focus?.U==enemy,
                    $"accepted={armed}/{orders.SelectedCount}");
                Capture("20a-partial");
                var pa=rifle.Position;var pb=enemy.Position;
                session.Rig.Frame((float)((pa.X+pb.X)*.5),(float)((pa.Z+pb.Z)*.5),15,session.Rig.Heading);
                yield return Advance(12,null,true);
                Capture("20b-close");
            }
            yield return Advance(240,()=>!game.See(enemy));
            Capture("21-follow-up");
            if(revision=="final"){
                Begin();yield return Action(Key.None,Field,0);
                Check("contact-cleared",!game.See(enemy)&&!orders.feedback.Contains("已接令"),"no longer visible");
            }
        }
    }
}
