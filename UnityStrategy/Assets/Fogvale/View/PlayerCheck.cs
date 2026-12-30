using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Debug=UnityEngine.Debug;

namespace Fogvale
{
    // Opt-in player verification. Never entered in a normal play session.
    public sealed partial class FogvaleGame
    {
        [Serializable] sealed class Run
        {
            public string seed,terrain,device,backend,driver,cpu,os,unity,pipeline;
            public int size,range,width,height,graphicsMB,systemMB,chunks,quads,editChunks,frames,invalid,aa,rendered;
            public long generationMs,loadedMs,allocatedMB;
            public double meanMs,p50Ms,p95Ms,p99Ms,worstMs,fps,editMs;
            public float maxStep,maxTurn;
            public bool pick,overhang;
            public int detailMin=int.MaxValue,detailMax;
        }
        IEnumerator Measure()
        {
            Directory.CreateDirectory(capture);
            var run=new Run{
                seed=seed,terrain=landscape,size=size,range=heightRange,width=Screen.width,height=Screen.height,
                device=SystemInfo.graphicsDeviceName,backend=SystemInfo.graphicsDeviceType.ToString(),
                driver=SystemInfo.graphicsDeviceVersion,cpu=SystemInfo.processorType,unity=Application.unityVersion,
                os=SystemInfo.operatingSystem,graphicsMB=SystemInfo.graphicsMemorySize,systemMB=SystemInfo.systemMemorySize,
                pipeline=GraphicsSettings.currentRenderPipeline.name,chunks=View.Count,quads=View.CoarseQuads,
                aa=QualitySettings.antiAliasing,generationMs=generationMs,loadedMs=loadMs
            };
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) { Application.Quit(3); yield break; }
            // Hidden Win32 windows may suppress the swap chain entirely. Render
            // into a real GPU target and verify that URP completed the camera.
            var pipeline=(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var target=new RenderTexture(run.width,run.height,24,RenderTextureFormat.ARGB32){
                antiAliasing=pipeline.msaaSampleCount,name="Fogvale verification"
            };
            target.Create();
            run.aa=target.antiAliasing;
            mapCamera.targetTexture=target;
            int renders=0;
            void Frame(ScriptableRenderContext context,Camera camera){if(camera==mapCamera) renders++;}
            RenderPipelineManager.endCameraRendering+=Frame;
            var end=new WaitForEndOfFrame();
            mapCamera.enabled=false;
            var request=new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=target};
            void Draw(){
                bodies?.DrawScenery(mapCamera);
                bodies?.Present(1,Time.unscaledDeltaTime,Rig.Distance,selection);
                RenderPipeline.SubmitRenderRequest(mapCamera,request);
            }
            yield return null;
            // Exercise the same OS font and input path before the camera-only captures.
            hidden=false;
            Rig.ReadInput(0);
            Draw(); yield return end;
            hidden=true;
            Debug.Log($"Pipeline {RenderPipelineManager.currentPipeline}, camera {mapCamera.name}, manual render request");
            IEnumerator Shot(string name,float x,float z,float dist,float yaw)
            {
                Rig.Snap(x,z,dist,yaw);
                if(name.StartsWith("site-"))mapCamera.transform.position+=Vector3.up*2.6f;
                if(name.StartsWith("tiers-"))ShowCatalogue();
                if(name=="aircraft")mapCamera.transform.position+=Vector3.up*14;
                if(name=="airdrop")mapCamera.transform.position+=Vector3.up*8;
                if(name=="flight"){
                    var plane=Troops.Units.Find(u=>u.Spec==Roster.bomber);
                    mapCamera.transform.position+=Vector3.up*((float)plane.Position.Y-Rig.Focus.y);
                }
                View.Focus(mapCamera.transform.position,View.Count);
                float until=Time.realtimeSinceStartup+.48f;
                do{Draw(); yield return end;}while(Time.realtimeSinceStartup<until);
                var previous=RenderTexture.active;
                RenderTexture.active=target;
                var tex=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                tex.Apply(); RenderTexture.active=previous;
                int different=0;
                var first=tex.GetPixel(0,0);
                for(int y=5;y<tex.height;y+=20) for(int u=5;u<tex.width;u+=20)
                    if(tex.GetPixel(u,y)!=first) different++;
                Debug.Log($"URP frames {renders}, image variation {different}, props {bodies.Submitted}");
                if(renders==0||different<100||(name=="village"||name=="woodland")&&bodies.Submitted==0) run.invalid++;
                File.WriteAllBytes(Path.Combine(capture,name+".png"),tex.EncodeToPNG());
                Destroy(tex); Debug.Log("Saved "+name);
            }
            void Cleanup(){
                RenderPipelineManager.endCameraRendering-=Frame;
                mapCamera.targetTexture=null; target.Release(); Destroy(target);
            }
            if(rules){
                var home=Troops.Base;
                yield return Shot("start",home.I,home.J,80,154);
                if(!Game.Train(TrialRules.Units[0]))run.invalid++;
                for(int i=0;i<160;i++)Works.Tick();
                if(Troops.Units.Count!=11)run.invalid++;
                var mg=Game.Current.Get(Facility.MachineGun);
                yield return Shot("nest",mg.At.I,mg.At.J,16,178);
                Flip();
                var other=World.Camps.Front.At(World);
                yield return Shot("opponent",other.I,other.J,82,164);
                Flip();
                bool built=false;
                for(int r=7;r<23&&!built;r++)for(int i=-r;i<=r&&!built;i++)for(int j=-r;j<=r&&!built;j+=Math.Abs(i)==r?1:2*r)
                    built=Game.Build(Facility.Watch,home.I+i,home.J+j,Grade.Normal);
                if(built){
                    for(int i=0;i<720;i++)Works.Tick();
                    View.Flush();var watch=Game.Current.Get(Facility.Watch);
                    if(watch==null)run.invalid++;
                    else yield return Shot("site-watch",watch.At.I,watch.At.J,20,135);
                }else run.invalid++;
                Unit Display(int index,int dx,int dz){
                    var spec=TrialRules.Units[index].Spec;
                    int x=home.I+dx,z=home.J+dz;
                    var pos=new Place(x,World.Top(x,z),z);
                    var q=spec.Air?pos:Troops.Map.Nearest(pos,spec,20);
                    if(!q.HasValue){run.invalid++;return null;}
                    return Troops.Spawn(spec,q.Value,Math.PI);
                }
                Display(0,-4,0);Display(2,-2,0);Display(4,0,0);Display(8,3,0);
                Game.Observe();
                yield return Shot("infantry",home.I,home.J,9,23);
                Display(7,-11,-4);Display(9,-4,-4);Display(10,3,-4);Display(11,10,-4);
                Game.Observe();
                yield return Shot("escorts",home.I,home.J-4,29,13);
                var tank=Display(12,-4,6);
                var plane=Display(14,-4,6);
                Display(13,-16,-9);Display(15,11,6);Display(16,17,-9);
                Game.Observe();
                yield return Shot("units",home.I,home.J,64,191);
                yield return Shot("aircraft",home.I,home.J+5,48,161);
                if(tank!=null&&plane!=null&&Game.Load(plane,tank)&&Game.Unload(plane)){
                    for(int frame=0;frame<19;frame++)Works.Tick();
                    yield return Shot("airdrop",tank.Position.I,tank.Position.J,36,100);
                }else run.invalid++;
                File.WriteAllText(Path.Combine(capture,"player.json"),JsonUtility.ToJson(run,true));
                Debug.Log($"Rules player validation invalid={run.invalid} renders={renders} active={Game.Active} units={Troops.Units.Count}");
                Cleanup();Application.Quit(run.invalid==0?0:4);yield break;
            }
            if(garden){
                yield return GardenCheck(target,()=>renders,Cleanup);
                yield break;
            }
            if(Arg("-fvStress",null)!=null){
                yield return Stress(run,Draw,()=>renders,end);
                yield return Shot("recovery",Troops.Base.I,Troops.Base.J,60,152);
                Cleanup();Application.Quit(run.invalid==0?0:4);yield break;
            }
            if(Arg("-fvGarrison",null)!=null){
                var p=Troops.Base;
                if(!bodies.BoundsFit()||Troops.Scene.Facilities.Count!=9)run.invalid++;
                yield return Shot("settlement",p.I,p.J,85,162);
                yield return Shot("rts",p.I,p.J,54,152);
                bool all=Arg("-fvGarrison",null)=="full";
                if(all)for(int i=0;i<Math.Min(Troops.Scene.Facilities.Count,8);i++){
                    var f=Troops.Scene.Facilities[i];
                    yield return Shot("site-"+f.Type,(float)f.Lot.X,(float)f.Lot.Z,17,150-90*f.Turns);
                }
                for(int level=2;level<=3;level++){
                    bodies.TierView(level);
                    yield return Shot("settlement-"+level,p.I,p.J,85,162);
                    yield return Shot("rts-"+level,p.I,p.J,54,152);
                }
                if(all){
                    for(int i=0;i<8;i++){
                        currentType=i;
                        yield return Shot("tiers-"+galleryTypes[i],0,0,30,180);
                    }
                    EndCatalogue();
                }
                run.rendered=renders;
                File.WriteAllText(Path.Combine(capture,"metrics.json"),JsonUtility.ToJson(run,true));
                Cleanup();Application.Quit(run.invalid==0?0:4);yield break;
            }
            if(Arg("-fvSurvey",null)!=null){
                yield return SurveyLight(run,Draw,Shot,()=>renders);
                Cleanup();
                File.WriteAllText(Path.Combine(capture,"metrics.json"),JsonUtility.ToJson(run,true));
                Application.Quit(run.invalid==0?0:4);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fvCamps")>=0){
                var p=Troops.Base;var camps=World.Camps;
                var q=camps?.Front.At(World)??Troops.Units.Find(u=>u.Spec==Roster.mg).Position;
                var m=camps?.Point(World,(camps.First+camps.Last)/2)??p;
                float yaw=180+Mathf.Atan2((float)(q.Z-p.Z),(float)(q.X-p.X))*Mathf.Rad2Deg;
                yield return Shot("base",p.I,p.J,54,152);
                yield return Shot("front",q.I,q.J,51,152);
                yield return Shot("route",m.I,m.J,Mathf.Max(108,(float)p.Distance(q)*.94f+40),yaw);
                yield return Shot("terrain",m.I,m.J,size==512?280:392,167);
                yield return Shot("map",0,0,Rig.Overview/.425f,180);
                run.rendered=renders;
                Debug.Log($"Camps {p} to {q}, midpoint {m}");
                File.WriteAllText(Path.Combine(capture,"metrics.json"),JsonUtility.ToJson(run,true));
                Cleanup();Application.Quit(run.invalid==0?0:4);yield break;
            }
            if(Arg("-fvFeedback",null)!=null){
                yield return CheckFeedback(target,()=>renders,()=>RenderPipeline.SubmitRenderRequest(mapCamera,request),Cleanup);
                yield break;
            }
            if(CrowdCapture||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvUnits")>=0){
                yield return RunUnits(Draw,Shot,()=>renders,()=>run.invalid,Cleanup,run.aa);
                yield break;
            }
            if(range||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvFlood")>=0){
                yield return RunWorks(Draw,Shot,()=>renders,()=>run.invalid,Cleanup,run.aa);
                yield break;
            }
            if(landscape=="canyon"){
                yield return Shot("canyon",-76,36,173,143);
                yield return Shot("gorge",-78,39,74,149);
            }else if(landscape=="lake"){
                yield return Shot("lake",-12,2,156,65);
            }else if(size==512){
                yield return Shot("valley",20,23,104,213);
                yield return Shot("bank",-9,65,29,126);
            }else{
                yield return Shot("river",-250,-146,115,23);
                yield return Shot("far",-113,-65,439,27);
            }
            var pivot=Rig.Focus;
            if(size==1024&&Troops.Scene!=null){
                var fields=Troops.Scene;
                Place village=Troops.Base,woods=Troops.Base;
                int score=0,peak=0;
                var trees=new int[View.Count];
                foreach(var p in fields.Villages){
                    int n=0;
                    foreach(var t in fields.Objects)if(!t.Small&&t.Model!="pine"&&t.Model!="oak"&&t.Model!="birch"&&
                        Math.Abs(t.X-p.X)<28&&Math.Abs(t.Z-p.Z)<28)n++;
                    if(n>score){score=n;village=p;}
                }
                foreach(var t in fields.Objects)if(t.Model=="pine"||t.Model=="birch"||t.Model=="oak"){
                    int id=World.ChunkAt(t.X,t.Z);
                    if(++trees[id]>peak){
                        peak=trees[id];woods=new Place(World.MinXZ+id%World.Across*32+16,0,World.MinXZ+id/World.Across*32+16);
                    }
                }
                Debug.Log($"Settlement {village}, woodland {woods}");
                yield return Shot("village",(float)village.X,(float)village.Z,66,32);
                yield return Shot("woodland",(float)woods.X,(float)woods.Z,58,121);
            }
            if(landscape=="mountains"){
                int px=0,pz=0;
                for(int j=-88;j<=88;j+=4)for(int i=-88;i<=88;i+=4)
                    if(World.Top(i,j)>World.Top(px,pz)){px=i;pz=j;}
                yield return Shot("summit",px,pz,139,144);
            }
            float cx=size==1024?-245:pivot.x,cz=size==1024?-120:pivot.z;
            Rig.Snap(cx,cz,70,40);
            View.Focus(mapCamera.transform.position,View.Count);
            for(int k=0;k<80;k++){Draw(); yield return end;}
            const int frames=720;
            var times=new double[frames];
            var cam=mapCamera.transform;
            renders=0;
            var timer=Stopwatch.StartNew();
            double prior=0;
            for(int i=0;i<frames;i++){
                float t=i*(Mathf.PI*2/frames);
                var prev=cam.position; var prevRot=cam.rotation;
                Rig.Move(cx+Mathf.Sin(t)*95,cz+Mathf.Sin(2*t)*62,70+(1-Mathf.Cos(t))*156,40+360f*i/frames,1f/60);
                View.Focus(cam.position);
                if(!float.IsFinite(cam.position.sqrMagnitude)||
                   World.At(Mathf.FloorToInt(cam.position.x+.5f),Mathf.FloorToInt(cam.position.y),Mathf.FloorToInt(cam.position.z+.5f))!=Block.Air) run.invalid++;
                run.maxStep=Mathf.Max(run.maxStep,Vector3.Distance(prev,cam.position));
                run.maxTurn=Mathf.Max(run.maxTurn,Quaternion.Angle(prevRot,cam.rotation));
                run.detailMin=Math.Min(View.Detailed,run.detailMin); run.detailMax=Math.Max(View.Detailed,run.detailMax);
                Draw(); yield return end;
                double now=timer.Elapsed.TotalMilliseconds;
                times[i]=now-prior; prior=now;
            }
            run.rendered=renders; if(renders!=frames) run.invalid++;
            run.frames=frames; run.meanMs=prior/frames; run.fps=1000/run.meanMs;
            using(var csv=new StreamWriter(Path.Combine(capture,"frames.csv"))){
                csv.WriteLine("frame,ms");
                for(int i=0;i<frames;i++) csv.WriteLine(FormattableString.Invariant($"{i},{times[i]:F4}"));
            }
            Array.Sort(times);
            run.p50Ms=times[frames/2]; run.p95Ms=times[(int)(frames*.95)]; run.p99Ms=times[(int)(frames*.99)]; run.worstMs=times[frames-1];
            run.allocatedMB=Profiler.GetTotalAllocatedMemoryLong()>>20;

            // Exercise the exact input path, then a repeatable section through a chunk corner.
            int ax=0,az=0,best=int.MaxValue;
            for(int z=World.MinXZ+32;z<World.MaxXZ;z+=32) for(int x=World.MinXZ+32;x<World.MaxXZ;x+=32){
                int h=(int)World.Top(x,z),v=0;
                for(int dz=-7;dz<=7;dz++) for(int dx=-7;dx<=7;dx++)
                    v+=(int)Math.Abs(World.Top(x+dx,z+dz)-h)+(World.WaterTop(x+dx,z+dz)==Column.Dry?0:400);
                int score=v*400+x*x+z*z;
                if(score<best){ax=x; az=z; best=score;}
            }
            Rig.Snap(ax,az,18,28); View.Focus(cam.position,View.Count);
            run.pick=Rig.Pick(mapCamera.ViewportPointToRay(new Vector3(.5f,.5f,0)),out var hit,out var outside)&&
                World.At(outside.x,outside.y,outside.z)==Block.Air&&World.At(hit.x,hit.y,hit.z)!=Block.Air;
            int floor=(int)World.Top(ax,az);
            View.Flush(); // Isolate edit sector count from any pending startup work.
            var editTime=Stopwatch.StartNew();
            if(run.pick){Paint(hit,false,0); Paint(hit,true,0);}
            for(int x=-5;x<=4;x++) for(int z=-3;z<=2;z++){
                for(int y=-3;y<0;y++) World.Dig(ax+x,floor+y,az+z);
                if(z==-1||z==0) World.Fill(ax+x,floor+1,az+z,Block.Stone);
            }
            for(int x=-5;x<=4;x++)
                for(int y=-3;y<=0;y++) if(x==-5||x==4) for(int z=-1;z<=0;z++) World.Fill(ax+x,floor+y,az+z,Block.Stone);
            View.Flush(); run.editMs=editTime.Elapsed.TotalMilliseconds; run.editChunks=View.Rebuilt;
            run.overhang=World.At(ax,floor+1,az)==Block.Stone&&World.At(ax,floor,az)==Block.Air;
            if(size==1024) yield return Shot("edit",ax,az,17,30);
            Cleanup();
            string json=JsonUtility.ToJson(run,true);
            File.WriteAllText(Path.Combine(capture,"metrics.json"),json);
            Debug.Log(json);
            Application.Quit(run.invalid==0&&run.pick&&run.overhang&&run.editChunks==4?0:4);
        }
    }
}
