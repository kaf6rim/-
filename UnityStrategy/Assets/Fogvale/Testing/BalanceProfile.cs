using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;
namespace Fogvale
{
    internal sealed class BalanceProfileProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly MatchRecording recording;
        readonly FieldStyle lighting;
        internal BalanceProfileProbe(LaunchOptions options, BattleSession session, MatchRecording recording, FieldStyle lighting){
            this.options=options;
            this.session=session;
            this.recording=recording;
            this.lighting=lighting;
        }

        // Only invoked with -fvBalanceProfile. The stress fixture is separate from scored matches.
        internal IEnumerator ProfileBalance(string folder,MapGenerator stressMap){
            Directory.CreateDirectory(folder);
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            int extra=int.Parse(LaunchOptions.Arg("-fvStress","0"));
            bool match=extra==0;
            if(session.commander==null)throw new InvalidOperationException("Profile requires an opponent");
            var blue=new TrialCommander(session.Troops,0,Doctrine.Armor);
            int signals=0;
            session.Troops.Signal+=feedback=>signals++;
            var home=session.Game.Teams[0].Get(Facility.Command).At;
            session.Rig.Frame(home.I,home.J,46,.22f);
            var process=System.Diagnostics.Process.GetCurrentProcess();
            var gpu=new FrameTiming[1];
            // On Windows a minimized swap chain may skip rendering entirely.
            // An explicit camera target keeps URP active without taking focus.
            bool offscreen=Array.IndexOf(Environment.GetCommandLineArgs(),"-fvOffscreen")>=0;
            RenderTexture target=null;
            var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest();
            if(offscreen){
                target=new RenderTexture(1440,900,24,RenderTextureFormat.ARGB32);
                target.antiAliasing=lighting.playPipeline.msaaSampleCount;
                target.Create();session.mapCamera.targetTexture=target;session.mapCamera.enabled=false;request.destination=target;
            }
            var clock=Watch.StartNew();
            double last=0;
            var end=new WaitForEndOfFrame();
            for(int i=0;i<100;i++)yield return end;
            if(!match){
                var hub=session.World.Camps.Main.At(session.World);
                // Simultaneous exchange within the player's view. Use only legal ground cells.
                for(int i=0;i<extra;i++){
                    int side=i%2;
                    var slot=TrialRules.Find(i%10<2?"lancer":i%10<4?"special":"rifle");
                    var p=new Place(hub.X+(side==0?-7:7)+(i/2%5)-2,hub.Y,hub.Z+(i/10)-extra/20);
                    var legal=session.Troops.Map.Nearest(p,slot.Spec,20);
                    if(!legal.HasValue)throw new InvalidOperationException("Stress placement");
                    session.Troops.Spawn(slot.Spec,legal.Value,0,side);
                }
                session.Game.Observe();
                if(stressMap!=null){recording.StartRecord(stressMap);stressMap=null;}
                session.Rig.Frame(hub.I,hub.J,32,.22f);
            }
            var path=Path.Combine(folder,"frames.csv");
            File.WriteAllText(Path.Combine(folder,"host.txt"),$"{TrialRules.Version} {options.seed} {options.landscape} {options.size} x {options.heightRange} extra={extra} opponent={session.commander.Route}\n{Application.unityVersion} {SystemInfo.processorType} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} quality={lighting.quality} fpsCap={Application.targetFrameRate} timing={FrameTimingManager.IsFeatureEnabled()}");
            var cpu0=process.TotalProcessorTime;
            last=clock.Elapsed.TotalMilliseconds;
            using(var writer=new StreamWriter(path)){
                writer.WriteLine("frame,simSec,wallMs,simMs,cpuFrameMs,gpuMs,cpuMainMs,renderMs,processCpuTotalMs,allocatedMiB,managedMiB,workingMiB,living,visible,rounds,signals,particles,redOrders,blueOrders,result");
                for(int i=0;i<(match?4300:900)&&session.Game.Result==0;i++){
                    FrameTimingManager.CaptureFrameTimings();
                    double started=clock.Elapsed.TotalMilliseconds;
                    if(match){
                        for(int k=0;k<10&&session.Game.Result==0;k++){blue.Tick();session.commander.Tick();session.Works.Tick();}
                        session.View.Flush();
                    }else session.TickWorld(1.0/60);
                    double sim=clock.Elapsed.TotalMilliseconds-started;
                    yield return end;
                    if(target!=null)UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(session.mapCamera,request);
                    if(i==0&&target!=null){
                        var old=RenderTexture.active;RenderTexture.active=target;
                        var snap=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                        snap.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                        snap.Apply();File.WriteAllBytes(Path.Combine(folder,"scene.png"),snap.EncodeToPNG());
                        var pixels=snap.GetPixels32();
                        if(Array.TrueForAll(pixels,c=>c.Equals(pixels[0]))){
                            Debug.LogError("No camera signal");Application.Quit(3);yield break;
                        }
                        UnityEngine.Object.Destroy(snap);RenderTexture.active=old;
                    }
                    double now=clock.Elapsed.TotalMilliseconds;
                    int live=0,visible=0;
                    foreach(var u in session.Troops.Units){if(u.Ready)live++;if(session.Game.See(u))visible++;}
                    bool timing=FrameTimingManager.GetLatestTimings(1,gpu)>0;
                    var f=timing?gpu[0]:default;
                    string counters=",,,";
                    if(i%30==0||session.Game.Result!=0){
                        process.Refresh();
                        counters=$"{(process.TotalProcessorTime-cpu0).TotalMilliseconds:F1},{Profiler.GetTotalAllocatedMemoryLong()/1048576d:F2},{GC.GetTotalMemory(false)/1048576d:F2},{process.WorkingSet64/1048576d:F2}";
                    }
                    writer.WriteLine($"{i},{session.Works.Time:F2},{now-last:F3},{sim:F3},{f.cpuFrameTime:F3},{f.gpuFrameTime:F3},{f.cpuMainThreadFrameTime:F3},{f.cpuRenderThreadFrameTime:F3},{counters},{live},{visible},{session.Game.Rounds.Count},{signals},{session.bodies.Alive},{session.commander.Commands},{blue.Commands},{session.Game.Result}");
                    last=now;
                }
            }
            if(target!=null){session.mapCamera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);}
            Debug.Log($"BALANCE PASS t={session.Works.Time:F2} result={session.Game.Result} signals={signals} red={session.commander.Commands} blue={blue.Commands}");
            Application.Quit();
        }
    }
}
