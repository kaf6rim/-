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
    public sealed partial class FogvaleGame {
        // A player-side test driver. The opponent uses its unmodified commander.
        // The blue side knows public deposits, its own force and observed contacts only.
        int nextPurchase,went,scanned;
        double trainingAt,nextMove;
        void ScriptPlayer(){
            var f=Game.Current;
            if(f.Defeated||Works.Time<trainingAt)return;
            trainingAt=Works.Time+3;
            var h=f.Get(Facility.Command);if(h==null)return;
            var factory=f.Get(Facility.Arsenal);
            var worker=TrialRules.Find("worker");
            if(Game.NeedsRescue(0)){Game.Train(worker);return;}
            if(f.Rescue>0)return;
            if(!f.Sites.Exists(p=>p.Building)){
                foreach(var p in f.Sites)
                    if(p.Hp==0&&p.Established&&Array.Exists(basePalette,entry=>entry.kind==p.Kind)&&Game.Build(p.Kind,p.At.I,p.At.J,Grade.Normal,p))return;
            }
            if(factory==null||f.Population==0)return;
            if(Works.Time>=nextMove){
                var g=new List<Unit>();var scout=new List<Unit>();
                foreach(var u in Troops.Units)if(u.Ready&&u.Side==0&&!u.Job.Assigned&&u.Spec.Rate==0){
                    if(u.Spec.Key=="scout"||u.Spec.Key=="car")scout.Add(u);else if(u.Type.Gun!=null)g.Add(u);
                }
                if(scout.Count>0){
                    var m=World.Camps.Mines[scanned++%World.Camps.Mines.Count];
                    Troops.MoveGroup(scout,m);
                }
                if(g.Count>=8||g.Exists(u=>u.Spec.Air)){
                    Contact? aim=null;
                    foreach(var p in Game.Posts)if(p.Side!=0&&p.Hp>0&&Game.Visible(0,p.At.I,p.At.J)){
                        aim=new Contact(p);if(p.Kind==Facility.Command)break;
                    }
                    if(aim.HasValue)foreach(var u in g)Game.Attack(u,aim.Value);
                    else {
                        var goal=World.Camps.Mines[went++%World.Camps.Mines.Count];
                        Troops.MoveGroup(g,goal);
                    }
                }
                nextMove=Works.Time+40;
            }
            if(!f.Sites.Exists(p=>p.Building)&&f.Ore>240&&f.Sites.FindAll(p=>p.Live&&p.Kind==Facility.Extractor).Count<2)
                foreach(var m in World.Camps.Mines)if(Game.Visible(0,m.I,m.J)&&!f.Sites.Exists(p=>p.At.Distance(m)<1)){
                    var q=Game.PreviewBuild(Facility.Extractor,m.I,m.J,Grade.Normal);
                    if(q.Error==""&&Game.Build(Facility.Extractor,m.I,m.J,Grade.Normal))return;
                }
            if(f.Queue.Count>=2)return;
            if(nextPurchase<9){
                if(Game.Train(TrialRules.Find(nextPurchase==0?"scout":"rifle")))nextPurchase++;
                return;
            }
            if(f.Population-Game.Used(0)<5&&f.Level(Facility.Quarters)<h.Level){
                var barracks=f.Get(Facility.Quarters);
                if(!barracks.Busy)Game.Upgrade(barracks);return;
            }
            if(factory.Level<h.Level){if(!factory.Busy)Game.Upgrade(factory);return;}
            if(h.Level<4){if(!h.Busy)Game.Upgrade(h);return;}
            var pick=nextPurchase%4==1?"fighter":nextPurchase%4==2?"lancer":nextPurchase%4==3?"apc":"rifle";
            if(Game.Train(TrialRules.Find(pick)))nextPurchase++;
        }
        IEnumerator StrategyCheck(string folder){
            Directory.CreateDirectory(folder);CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            bool Flag(string flag)=>Array.IndexOf(Environment.GetCommandLineArgs(),flag)>=0;
            bool realtime=Flag("-fvRealtime"),off=Flag("-fvOffscreen");
            var blue=Flag("-fvAutoplay")?new TrialCommander(Troops,0,Doctrine.Armor):null;
            int limit=int.Parse(Arg("-fvLimit","3000")),i=0;
            var end=new WaitForEndOfFrame();
            var req=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest();
            RenderTexture rt=null;
            if(off){
                rt=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32){antiAliasing=playPipeline.msaaSampleCount};
                rt.Create();mapCamera.targetTexture=rt;mapCamera.enabled=false;req.destination=rt;
            }
            for(int k=0;k<45;k++)yield return end;
            IEnumerator Frame(string name){
                View.Flush();View.Focus(mapCamera.transform.position,View.Count);
                for(int k=0;k<20;k++)yield return end;
                Texture2D tex;
                if(off){
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(mapCamera,req);
                    var old=RenderTexture.active;RenderTexture.active=rt;
                    tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);tex.Apply();RenderTexture.active=old;
                }else tex=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());Destroy(tex);
            }
            yield return Frame("start");
            if(!off){
                OpenPlayerSettings();yield return Frame("gear");ClosePlayerSettings(false);
                ToggleTacticalMap();yield return Frame("chart");ToggleTacticalMap();
                CycleComparison();
                foreach(var obj in Troops.Scene.Objects)if(obj.Model=="ruin.tank"||obj.Model=="ruin.house"){
                    Rig.Frame((float)obj.X,(float)obj.Z,21,Rig.Heading);yield return Frame("ruin");break;
                }
                foreach(var s in Troops.Scene.Spans)if(s.kind==ProjectKind.Bridge){
                    Rig.Frame(s.start.I,s.start.J,26,Rig.Heading);yield return Frame("bridge");break;
                }
                CycleComparison();CycleComparison();HomeSide();
            }
            var proc=System.Diagnostics.Process.GetCurrentProcess();
            var watch=Watch.StartNew();
            double last=0;
            var cpu=proc.TotalProcessorTime;
            Application.targetFrameRate=realtime?60:120;
            using(var csv=File.CreateText(Path.Combine(folder,"frames.csv"))){
                csv.WriteLine("frame,sec,wallMs,logicMs,live,shots,workingMiB,cpuMs,managedMiB,result");
                while(Game.Result==0&&Works.Time<limit){
                    double begin=watch.Elapsed.TotalMilliseconds;
                    int steps=realtime?Math.Min(5,(int)((begin*.001-Works.Time)/Engineering.Tick)):15;
                    for(int j=0;j<steps&&Game.Result==0;j++){
                        if(blue==null)ScriptPlayer();else blue.Tick();
                        foreach(var ai in commanders)ai.Tick();
                        Works.Tick();
                    }
                    View.Flush();
                    double logic=watch.Elapsed.TotalMilliseconds-begin;
                    yield return end;
                    if(rt!=null)UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(mapCamera,req);
                    double now=watch.Elapsed.TotalMilliseconds;
                    string count=",,";
                    if(i%60==0||Game.Result!=0){
                        proc.Refresh();count=$"{proc.WorkingSet64/1048576.0:F1},{(proc.TotalProcessorTime-cpu).TotalMilliseconds:F1},{GC.GetTotalMemory(false)/1048576.0:F1}";
                        csv.Flush();
                    }
                    int live=0;foreach(var u in Troops.Units)if(u.Hp>0)live++;
                    csv.WriteLine($"{i++},{Works.Time:F2},{now-last:F3},{logic:F3},{live},{Game.Rounds.Count},{count},{Game.Result}");last=now;
                    if(record?.Error!=null)throw new IOException(record.Error);
                }
            }
            var info=$"seed={seed} size={size} bots={commanders.Length} realtime={realtime} sim={Works.Time:F2} wall={watch.Elapsed.TotalSeconds:F2} result={Game.Result} frames={i} mines={World.Camps.Mines.Count} wrecks={Troops.Scene.Wrecks} links={Troops.Scene.Spans.Count}";
            EndRecord(Game.Result==0?"limit":"victory");
            yield return Frame("finish");
            if(rt!=null){mapCamera.targetTexture=null;rt.Release();Destroy(rt);}
            File.WriteAllText(Path.Combine(folder,"result.txt"),info);
            Debug.Log("STRATEGY "+info);Application.Quit(recordError==null?0:1);
        }
    }
}
