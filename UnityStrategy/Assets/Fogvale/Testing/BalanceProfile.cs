using System;
using System.IO;
using System.Collections;
using System.Globalization;
using UnityEngine;
using UnityEngine.Profiling;
using Watch=System.Diagnostics.Stopwatch;
namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        static readonly string[] DoctrineNames={"经济","早压","侦察","工程","装甲","航空"};
        MapGenerator stressMap;
        // Only invoked with -fvBalanceProfile. The stress fixture is separate from scored matches.
        IEnumerator ProfileBalance(string folder){
            Directory.CreateDirectory(folder);
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            int extra=int.Parse(Arg("-fvStress","0"));
            bool match=extra==0;
            if(commander==null)throw new InvalidOperationException("Profile requires an opponent");
            var blue=new TrialCommander(Troops,0,Doctrine.Armor);
            int signals=0;
            Troops.Signal+=feedback=>signals++;
            var home=Game.Teams[0].Get(Facility.Command).At;
            Rig.Frame(home.I,home.J,46,.22f);
            var process=System.Diagnostics.Process.GetCurrentProcess();
            var gpu=new FrameTiming[1];
            // On Windows a minimized swap chain may skip rendering entirely.
            // An explicit camera target keeps URP active without taking focus.
            bool offscreen=Array.IndexOf(Environment.GetCommandLineArgs(),"-fvOffscreen")>=0;
            RenderTexture target=null;
            var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest();
            if(offscreen){
                target=new RenderTexture(1440,900,24,RenderTextureFormat.ARGB32);
                target.antiAliasing=playPipeline.msaaSampleCount;
                target.Create();mapCamera.targetTexture=target;mapCamera.enabled=false;request.destination=target;
            }
            var clock=Watch.StartNew();
            double last=0;
            var end=new WaitForEndOfFrame();
            for(int i=0;i<100;i++)yield return end;
            if(!match){
                var hub=World.Camps.Main.At(World);
                // Simultaneous exchange within the player's view. Use only legal ground cells.
                for(int i=0;i<extra;i++){
                    int side=i%2;
                    var slot=TrialRules.Find(i%10<2?"lancer":i%10<4?"special":"rifle");
                    var p=new Place(hub.X+(side==0?-7:7)+(i/2%5)-2,hub.Y,hub.Z+(i/10)-extra/20);
                    var legal=Troops.Map.Nearest(p,slot.Spec,20);
                    if(!legal.HasValue)throw new InvalidOperationException("Stress placement");
                    Troops.Spawn(slot.Spec,legal.Value,0,side);
                }
                Game.Observe();
                if(stressMap!=null){StartRecord(stressMap);stressMap=null;}
                Rig.Frame(hub.I,hub.J,32,.22f);
            }
            var path=Path.Combine(folder,"frames.csv");
            File.WriteAllText(Path.Combine(folder,"host.txt"),$"{TrialRules.Version} {seed} {landscape} {size} x {heightRange} extra={extra} opponent={commander.Route}\n{Application.unityVersion} {SystemInfo.processorType} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} quality={quality} fpsCap={Application.targetFrameRate} timing={FrameTimingManager.IsFeatureEnabled()}");
            var cpu0=process.TotalProcessorTime;
            last=clock.Elapsed.TotalMilliseconds;
            using(var writer=new StreamWriter(path)){
                writer.WriteLine("frame,simSec,wallMs,simMs,cpuFrameMs,gpuMs,cpuMainMs,renderMs,processCpuTotalMs,allocatedMiB,managedMiB,workingMiB,living,visible,rounds,signals,particles,redOrders,blueOrders,result");
                for(int i=0;i<(match?4300:900)&&Game.Result==0;i++){
                    FrameTimingManager.CaptureFrameTimings();
                    double started=clock.Elapsed.TotalMilliseconds;
                    if(match){
                        for(int k=0;k<10&&Game.Result==0;k++){blue.Tick();commander.Tick();Works.Tick();}
                        View.Flush();
                    }else TickWorld(1.0/60);
                    double sim=clock.Elapsed.TotalMilliseconds-started;
                    yield return end;
                    if(target!=null)UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(mapCamera,request);
                    if(i==0&&target!=null){
                        var old=RenderTexture.active;RenderTexture.active=target;
                        var snap=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                        snap.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                        snap.Apply();File.WriteAllBytes(Path.Combine(folder,"scene.png"),snap.EncodeToPNG());
                        var pixels=snap.GetPixels32();
                        if(Array.TrueForAll(pixels,c=>c.Equals(pixels[0]))){
                            Debug.LogError("No camera signal");Application.Quit(3);yield break;
                        }
                        Destroy(snap);RenderTexture.active=old;
                    }
                    double now=clock.Elapsed.TotalMilliseconds;
                    int live=0,visible=0;
                    foreach(var u in Troops.Units){if(u.Ready)live++;if(Game.See(u))visible++;}
                    bool timing=FrameTimingManager.GetLatestTimings(1,gpu)>0;
                    var f=timing?gpu[0]:default;
                    string counters=",,,";
                    if(i%30==0||Game.Result!=0){
                        process.Refresh();
                        counters=$"{(process.TotalProcessorTime-cpu0).TotalMilliseconds:F1},{Profiler.GetTotalAllocatedMemoryLong()/1048576d:F2},{GC.GetTotalMemory(false)/1048576d:F2},{process.WorkingSet64/1048576d:F2}";
                    }
                    writer.WriteLine($"{i},{Works.Time:F2},{now-last:F3},{sim:F3},{f.cpuFrameTime:F3},{f.gpuFrameTime:F3},{f.cpuMainThreadFrameTime:F3},{f.cpuRenderThreadFrameTime:F3},{counters},{live},{visible},{Game.Rounds.Count},{signals},{bodies.Alive},{commander.Commands},{blue.Commands},{Game.Result}");
                    last=now;
                }
            }
            if(target!=null){mapCamera.targetTexture=null;target.Release();Destroy(target);}
            Debug.Log($"BALANCE PASS t={Works.Time:F2} result={Game.Result} signals={signals} red={commander.Commands} blue={blue.Commands}");
            Application.Quit();
        }
    }
}
