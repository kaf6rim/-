using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Watch=System.Diagnostics.Stopwatch;
namespace Fogvale {
    internal sealed class StrategyCheckProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly MatchRecording recording;
        readonly FieldStyle lighting;
        readonly PlayerSettings preferences;
        readonly TacticalMap miniMap;
        readonly StrategyInput input;
        readonly RulesDesk rulesDesk;
        internal StrategyCheckProbe(
            LaunchOptions options, BattleSession session, MatchRecording recording, FieldStyle lighting,
            PlayerSettings preferences, TacticalMap miniMap, StrategyInput input, RulesDesk rulesDesk){
            this.options=options;
            this.session=session;
            this.recording=recording;
            this.lighting=lighting;
            this.preferences=preferences;
            this.miniMap=miniMap;
            this.input=input;
            this.rulesDesk=rulesDesk;
        }

        // A player-side test driver. The opponent uses its unmodified commander.
        // The blue side knows public deposits, its own force and observed contacts only.
        int nextPurchase,went,scanned;
        double trainingAt,nextMove;
        void ScriptPlayer(){
            var f=session.Game.Current;
            if(f.Defeated||session.Works.Time<trainingAt)return;
            trainingAt=session.Works.Time+3;
            var h=f.Get(Facility.Command);if(h==null)return;
            var factory=f.Get(Facility.Arsenal);
            var worker=TrialRules.Find("worker");
            if(session.Game.NeedsRescue(0)){session.Game.Train(worker);return;}
            if(f.Rescue>0)return;
            if(!f.Sites.Exists(p=>p.Building)){
                foreach(var p in f.Sites)
                    if(p.Hp==0&&p.Established&&RulesDesk.BaseFacility(p.Kind)&&session.Game.Build(p.Kind,p.At.I,p.At.J,Grade.Normal,p))return;
            }
            if(factory==null||f.Population==0)return;
            if(session.Works.Time>=nextMove){
                var g=new List<Unit>();var scout=new List<Unit>();
                foreach(var u in session.Troops.Units)if(u.Ready&&u.Side==0&&!u.Job.Assigned&&u.Spec.Rate==0){
                    if(u.Spec.Key=="scout"||u.Spec.Key=="car")scout.Add(u);else if(u.Type.Gun!=null)g.Add(u);
                }
                if(scout.Count>0){
                    var m=session.World.Camps.Mines[scanned++%session.World.Camps.Mines.Count];
                    session.Troops.MoveGroup(scout,m);
                }
                if(g.Count>=8||g.Exists(u=>u.Spec.Air)){
                    Contact? aim=null;
                    foreach(var p in session.Game.Posts)if(p.Side!=0&&p.Hp>0&&session.Game.Visible(0,p.At.I,p.At.J)){
                        aim=new Contact(p);if(p.Kind==Facility.Command)break;
                    }
                    if(aim.HasValue)foreach(var u in g)session.Game.Attack(u,aim.Value);
                    else {
                        var goal=session.World.Camps.Mines[went++%session.World.Camps.Mines.Count];
                        session.Troops.MoveGroup(g,goal);
                    }
                }
                nextMove=session.Works.Time+40;
            }
            if(!f.Sites.Exists(p=>p.Building)&&f.Ore>240&&f.Sites.FindAll(p=>p.Live&&p.Kind==Facility.Extractor).Count<2)
                foreach(var m in session.World.Camps.Mines)if(session.Game.Visible(0,m.I,m.J)&&!f.Sites.Exists(p=>p.At.Distance(m)<1)){
                    var q=session.Game.PreviewBuild(Facility.Extractor,m.I,m.J,Grade.Normal);
                    if(q.Error==""&&session.Game.Build(Facility.Extractor,m.I,m.J,Grade.Normal))return;
                }
            if(f.Queue.Count>=2)return;
            if(nextPurchase<9){
                if(session.Game.Train(TrialRules.Find(nextPurchase==0?"scout":"rifle")))nextPurchase++;
                return;
            }
            if(f.Population-session.Game.Used(0)<5&&f.Level(Facility.Quarters)<h.Level){
                var barracks=f.Get(Facility.Quarters);
                if(!barracks.Busy)session.Game.Upgrade(barracks);return;
            }
            if(factory.Level<h.Level){if(!factory.Busy)session.Game.Upgrade(factory);return;}
            if(h.Level<4){if(!h.Busy)session.Game.Upgrade(h);return;}
            var pick=nextPurchase%4==1?"fighter":nextPurchase%4==2?"lancer":nextPurchase%4==3?"apc":"rifle";
            if(session.Game.Train(TrialRules.Find(pick)))nextPurchase++;
        }
        internal IEnumerator StrategyCheck(string folder){
            Directory.CreateDirectory(folder);CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            bool Flag(string flag)=>Array.IndexOf(Environment.GetCommandLineArgs(),flag)>=0;
            bool realtime=Flag("-fvRealtime"),off=Flag("-fvOffscreen");
            var blue=Flag("-fvAutoplay")?new TrialCommander(session.Troops,0,Doctrine.Armor):null;
            int limit=int.Parse(LaunchOptions.Arg("-fvLimit","3000")),i=0;
            var end=new WaitForEndOfFrame();
            var req=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest();
            RenderTexture rt=null;
            if(off){
                rt=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32){antiAliasing=lighting.playPipeline.msaaSampleCount};
                rt.Create();session.mapCamera.targetTexture=rt;session.mapCamera.enabled=false;req.destination=rt;
            }
            for(int k=0;k<45;k++)yield return end;
            IEnumerator Frame(string name){
                session.View.Flush();session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                for(int k=0;k<20;k++)yield return end;
                Texture2D tex;
                if(off){
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(session.mapCamera,req);
                    var old=RenderTexture.active;RenderTexture.active=rt;
                    tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);tex.Apply();RenderTexture.active=old;
                }else tex=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
            }
            yield return Frame("start");
            if(!off){
                preferences.OpenPlayerSettings();yield return Frame("gear");preferences.ClosePlayerSettings(false);
                miniMap.ToggleTacticalMap();yield return Frame("chart");miniMap.ToggleTacticalMap();
                input.CycleComparison();
                foreach(var obj in session.Troops.Scene.Objects)if(obj.Model=="ruin.tank"||obj.Model=="ruin.house"){
                    session.Rig.Frame((float)obj.X,(float)obj.Z,21,session.Rig.Heading);yield return Frame("ruin");break;
                }
                foreach(var s in session.Troops.Scene.Spans)if(s.kind==ProjectKind.Bridge){
                    session.Rig.Frame(s.start.I,s.start.J,26,session.Rig.Heading);yield return Frame("bridge");break;
                }
                input.CycleComparison();input.CycleComparison();rulesDesk.HomeSide();
            }
            var proc=System.Diagnostics.Process.GetCurrentProcess();
            var watch=Watch.StartNew();
            double last=0;
            var cpu=proc.TotalProcessorTime;
            Application.targetFrameRate=realtime?60:120;
            using(var csv=File.CreateText(Path.Combine(folder,"frames.csv"))){
                csv.WriteLine("frame,sec,wallMs,logicMs,live,shots,workingMiB,cpuMs,managedMiB,result");
                while(session.Game.Result==0&&session.Works.Time<limit){
                    double begin=watch.Elapsed.TotalMilliseconds;
                    int steps=realtime?Math.Min(5,(int)((begin*.001-session.Works.Time)/Engineering.Tick)):15;
                    for(int j=0;j<steps&&session.Game.Result==0;j++){
                        if(blue==null)ScriptPlayer();else blue.Tick();
                        foreach(var ai in session.commanders)ai.Tick();
                        session.Works.Tick();
                    }
                    session.View.Flush();
                    double logic=watch.Elapsed.TotalMilliseconds-begin;
                    yield return end;
                    if(rt!=null)UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(session.mapCamera,req);
                    double now=watch.Elapsed.TotalMilliseconds;
                    string count=",,";
                    if(i%60==0||session.Game.Result!=0){
                        proc.Refresh();count=$"{proc.WorkingSet64/1048576.0:F1},{(proc.TotalProcessorTime-cpu).TotalMilliseconds:F1},{GC.GetTotalMemory(false)/1048576.0:F1}";
                        csv.Flush();
                    }
                    int live=0;foreach(var u in session.Troops.Units)if(u.Hp>0)live++;
                    csv.WriteLine($"{i++},{session.Works.Time:F2},{now-last:F3},{logic:F3},{live},{session.Game.Rounds.Count},{count},{session.Game.Result}");last=now;
                    if(recording.record?.Error!=null)throw new IOException(recording.record.Error);
                }
            }
            var info=$"seed={options.seed} size={options.size} bots={session.commanders.Length} realtime={realtime} sim={session.Works.Time:F2} wall={watch.Elapsed.TotalSeconds:F2} result={session.Game.Result} frames={i} mines={session.World.Camps.Mines.Count} wrecks={session.Troops.Scene.Wrecks} links={session.Troops.Scene.Spans.Count}";
            recording.EndRecord(session.Game.Result==0?"limit":"victory");
            yield return Frame("finish");
            if(rt!=null){session.mapCamera.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);}
            File.WriteAllText(Path.Combine(folder,"result.txt"),info);
            Debug.Log("STRATEGY "+info);Application.Quit(recording.recordError==null?0:1);
        }
    }
}
