using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace Fogvale
{
    internal sealed class StabilityCheckProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        internal StabilityCheckProbe(LaunchOptions options, BattleSession session){
            this.options=options;
            this.session=session;
        }

        // Runs only under -fvCapture -fvStress. Timed samples exclude warm-up,
        // forced collections, object censuses and file output.
        internal IEnumerator Stress(PlayerCheckProbe.Run run,Action draw,Func<int> frames,WaitForEndOfFrame end){
            int n=Math.Max(480,int.Parse(LaunchOptions.Arg("-fvStress","2400"))/480*480);
            var a=session.Troops;var w=session.World;var home=w.Camps.Main;
            var site=home.At(w,-10,-9);
            var patch=new List<Place>();
            for(int x=site.I-3;x<=site.I+3;x++)for(int z=site.J-3;z<=site.J+3;z++){
                if(a.Protected(x,z))continue;
                patch.Add(new Place(x,w.Top(x,z),z));
            }
            if(patch.Count<2)throw new InvalidOperationException("missing work area");
            void Require(bool ok,string label){if(!ok){UnityEngine.Debug.LogError(label);run.invalid++;}}
            session.Rig.Snap(a.Base.I,a.Base.J,63,152);session.View.Focus(session.mapCamera.transform.position,session.View.Count);
            var p=patch[0];
            var req=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(p.I,p.J)}};
            var job=session.Works.Create(req,session.Works.Preview(req));
            a.Explosion(p,1);
            Require(job.State==ProjectState.Failed&&!session.Works.Cancel(job.Id),"failed job refunded");
            Require(session.bodies.BoundsFit(),"tier bounds");
            var mob=a.Units.FindAll(u=>u.Spec.Mobile&&!u.Spec.Air);
            var mem=new List<string>{"frame,unityAllocated,managedUsed,meshes,objects,particles,waterQueue"};
            void Snapshot(int i){
                GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
                long alloc=Profiler.GetTotalAllocatedMemoryLong(),used=Profiler.GetMonoUsedSizeLong();
                mem.Add($"{i},{alloc},{used},{Resources.FindObjectsOfTypeAll<Mesh>().Length},{Resources.FindObjectsOfTypeAll<GameObject>().Length},{session.bodies.Alive},{w.Water.Pending}");
            }
            var frame=new double[n];var cpu=new double[n];var refresh=new double[n];var events=new double[n];
            var gc=new long[n];var chunks=new int[n];var particles=new int[n];var orders=new int[n];
            var clock=new Stopwatch();
            var allocCounter=Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory,"GC Allocated In Frame",1);
            var frameAlloc=new long[n];
            int edits=0,blasts=0,hits=0,ordered=0,cycles=0,collections=0,peak=0,picks=0;
            long before=GC.GetAllocatedBytesForCurrentThread();
            var probe=new byte[65536];
            long detected=GC.GetAllocatedBytesForCurrentThread()-before;GC.KeepAlive(probe);
            long Bytes()=>detected>=65536?GC.GetAllocatedBytesForCurrentThread():Profiler.GetMonoUsedSizeLong();
            for(int i=0;i<120;i++){session.Works.Tick();session.View.Flush();draw();yield return end;}
            for(int pass=0;pass<2;pass++){
                Snapshot(pass*n/2);
                int start=frames(),c=GC.CollectionCount(0);
                for(int i=pass*n/2;i<(pass+1)*n/2;i++){
                    long b=Bytes();clock.Restart();
                    int k=i%240;
                    if(k==0){
                        int count=a.Map.Barriers.Count;long rev=w.Revision;
                        session.bodies.TierView(1+cycles++%3);
                        Require(a.Map.Barriers.Count==count&&w.Revision==rev,"tier modified simulation");
                    }
                    if(k%60==0){
                        var dest=home.At(w,(k%120==0?9:-9),3);
                        orders[i]=a.MoveGroup(mob,dest);ordered+=orders[i];
                    }
                    var q=patch[(i/2)%patch.Count];
                    if(k%3==0){a.Explosion(q,1.5f+(i%5));blasts++;}
                    a.Impact(q,Block.Dirt);hits++;
                    if(k%8<2){
                        for(int j=0;j<5;j++){
                            var r=patch[(i/8*5+j)%patch.Count];int y=(int)r.Y;
                            if(k%8==0){
                                bool busy=false;
                                foreach(var u in mob)if(u.Position.Overlaps(r.I,r.J,u.Spec.Radius+.04)){busy=true;break;}
                                if(!busy&&w.Fill(r.I,y,r.J,Block.Clay))edits++;
                            }else if(w.At(r.I,y,r.J)==Block.Clay&&w.Dig(r.I,y,r.J))edits++;
                        }
                    }
                    events[i]=clock.Elapsed.TotalMilliseconds;
                    session.Works.Tick();double t=clock.Elapsed.TotalMilliseconds;
                    session.View.Flush();cpu[i]=clock.Elapsed.TotalMilliseconds;
                    refresh[i]=cpu[i]-t;chunks[i]=session.View.Rebuilt;
                    if(k%8<2){
                        var r=patch[i/8*5%patch.Count];
                        int y=(int)Math.Floor(w.Top(r.I,r.J)-.001);
                        var ray=new Ray(new Vector3(r.I,y+5,r.J),Vector3.down);
                        Require(session.Rig.Pick(ray,out var hit,out _)&&hit.y==y&&hit.x==r.I&&hit.z==r.J&&
                            w.SolidAt(r.I,y+.5,r.J)&&!w.SolidAt(r.I,y+1.01,r.J),"pick vs volume");
                        picks++;
                    }
                    draw();gc[i]=Math.Max(0,Bytes()-b);particles[i]=session.bodies.Alive;peak=Math.Max(peak,particles[i]);
                    yield return end;
                    frame[i]=clock.Elapsed.TotalMilliseconds;
                    frameAlloc[i]=allocCounter.Valid&&allocCounter.Count>0?allocCounter.LastValue:-1;
                }
                run.rendered+=frames()-start;collections+=GC.CollectionCount(0)-c;
            }
            Snapshot(n);
            allocCounter.Dispose();
            foreach(var u in mob)a.Stop(u);
            for(int i=0;i<480;i++){session.Works.Tick();session.View.Flush();draw();yield return end;}
            Snapshot(n+480);
            Require(run.rendered==n&&edits>0&&ordered>0&&peak>0&&w.Water.Pending==0,"no traffic, particles, edits, renders or unsettled queue");
            foreach(var q in patch)Require(w.At(q.I,(int)q.Y,q.J)!=Block.Clay,"residual fill");
            using(var csv=new StreamWriter(Path.Combine(options.capture,"frames.csv"))){
                csv.WriteLine("frame,ms,updateMs,flushMs,inputMs,allocationEstimateBytes,landChunks,particles,orders,profilerAllocBytes");
                for(int i=0;i<n;i++){
                    csv.WriteLine(FormattableString.Invariant($"{i},{frame[i]:F5},{cpu[i]:F5},{refresh[i]:F5},{events[i]:F5},{gc[i]},{chunks[i]},{particles[i]},{orders[i]},{frameAlloc[i]}"));
                    run.meanMs+=frame[i]/n;
                }
            }
            File.WriteAllLines(Path.Combine(options.capture,"memory.csv"),mem);
            File.WriteAllText(Path.Combine(options.capture,"workload.txt"),$"frames={n} orders={ordered} hits={hits} blasts={blasts} edits={edits} tiers={cycles} picks={picks} peak={peak} collections={collections} threadProbe={detected}");
            Array.Sort(frame);run.frames=n;run.p95Ms=frame[(int)(n*.95)];run.p99Ms=frame[(int)(n*.99)];run.worstMs=frame[n-1];run.fps=1000/run.meanMs;
            File.WriteAllText(Path.Combine(options.capture,"metrics.json"),JsonUtility.ToJson(run,true));
        }
    }
}
