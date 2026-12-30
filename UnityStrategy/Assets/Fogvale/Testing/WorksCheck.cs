using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Fogvale
{
    internal sealed class WorksCheckProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly ProjectControls worksUI;
        internal WorksCheckProbe(LaunchOptions options, BattleSession session, ProjectControls worksUI){
            this.options=options;
            this.session=session;
            this.worksUI=worksUI;
        }

        [Serializable] sealed class WorksResult
        {
            public int ticks,steps,frames,rendered,errors,actions,spent,sourcesAdded,wetStart,wetPeak,wetEnd,pending;
            public long evaluations;
            public double admitted,secondRow,drained,under,deck,meanMs,p95Ms,worstMs,p95UpdateMs,maxUpdateMs;
            public int maxWaterChunks,maxLandChunks;
            public bool picked,roof,refund;
            public string device,backend,version,cpu;
            public int width,height,aa;
        }
        internal IEnumerator RunWorks(Action draw,Func<string,float,float,float,float,IEnumerator> shot,
            Func<int> frames,Func<int> invalid,Action cleanup,int aa)
        {
            var w=session.World; var water=w.Water;
            var r=new WorksResult{wetStart=water.Count,wetPeak=water.Count,device=SystemInfo.graphicsDeviceName,
                backend=SystemInfo.graphicsDeviceType.ToString(),version=Application.unityVersion,cpu=SystemInfo.processorType,
                width=Screen.width,height=Screen.height,aa=aa};
            var rows=new List<string>{"frame,ticks,waterChecks,wet,queue,landChunks,waterChunks,cpuUpdateMs,frameMs"};
            var elapsed=new List<double>(); var updates=new List<double>();
            var frameEnd=new WaitForEndOfFrame();
            void Require(bool ok,string why){if(!ok){Debug.LogError(why); r.errors++;}}
            var watch=new Stopwatch();
            int before=0;
            long checkedBefore=0;
            void Begin(int ticks){
                before=frames(); checkedBefore=water.Updates;
                watch.Restart();
                for(int k=0;k<ticks;k++) session.Works.Tick();
                r.ticks+=ticks;
                session.View.Flush();
                double ms=watch.Elapsed.TotalMilliseconds;
                r.wetPeak=Math.Max(water.Count,r.wetPeak);
                r.evaluations+=water.Updates-checkedBefore;
                r.maxWaterChunks=Math.Max(r.maxWaterChunks,session.View.WaterRebuilt);
                r.maxLandChunks=Math.Max(r.maxLandChunks,session.View.Rebuilt);
                r.frames++; updates.Add(ms);
                draw();
            }
            void End(){
                double ms=watch.Elapsed.TotalMilliseconds;
                r.rendered+=frames()-before;
                elapsed.Add(ms);
                rows.Add(FormattableString.Invariant($"{r.frames},{r.ticks},{water.Updates-checkedBefore},{water.Count},{water.Pending},{session.View.Rebuilt},{session.View.WaterRebuilt},{updates[updates.Count-1]:F5},{ms:F5}"));
            }
            if(options.range){
                foreach(var kind in new[]{ProjectKind.Dig,ProjectKind.Fill,ProjectKind.Bridge,ProjectKind.Ramp,ProjectKind.Tunnel}){
                    worksUI.SelectKind(kind); worksUI.RangeExample(); session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                    Require(worksUI.preview!=null&&worksUI.preview.Reason=="","preview "+kind+" "+worksUI.message);
                    if(worksUI.preview==null) break;
                    if(kind==ProjectKind.Bridge) yield return shot("preview",0,0,34,22);
                    worksUI.Commit();
                    Require(worksUI.current!=null&&worksUI.current.Plan.Kind==kind,"create "+kind+" "+worksUI.message);
                    if(worksUI.current==null) break;
                    for(int k=0;k<5000&&(!worksUI.current.Terminal||water.Pending!=0)&&!worksUI.current.ExternalChange;k++){
                        Begin(4); yield return frameEnd; End();
                    }
                    Require(worksUI.current.State==ProjectState.Completed,"finish "+kind+" "+worksUI.current.Reason);
                    r.steps++; r.actions+=worksUI.current.Completed; r.spent+=worksUI.current.Spent;
                    Debug.Log($"Finished {kind}, {worksUI.current.Completed} operations, {worksUI.current.Spent} ore");
                    if(kind==ProjectKind.Dig){
                        r.admitted=water.Depth(-5,0,-2); r.secondRow=water.Depth(-6,0,-2);
                        Require(r.admitted==1.875&&r.secondRow==.875,"excavated bank");
                        yield return shot("admitted",-5,0,18,23);
                    }
                    if(kind==ProjectKind.Fill){
                        r.drained=water.Depth(-6,0,-2); Require(r.drained==0&&water.Depth(-5,0,-2)==0,"bank sealed");
                        yield return shot("sealed",-5,0,18,23);
                    }
                    if(kind==ProjectKind.Bridge){
                        r.under=water.Depth(0,0,-5); r.deck=water.Depth(0,0,w.Top(0,0));
                        Require(r.under==5&&r.deck==0&&!w.SolidAt(0,0,0),"bridge water");
                        yield return shot("bridge",0,0,29,32);
                        r.picked=session.Rig.Pick(session.mapCamera.ViewportPointToRay(new Vector3(.5f,.5f,0)),out var hit,out _)&&
                            w.Get(hit.x,hit.y,hit.z).Kind==ProjectKind.Bridge;
                        Require(r.picked,"real deck pick");
                    }
                    if(kind==ProjectKind.Ramp) yield return shot("grades",-36,1,23,32);
                    if(kind==ProjectKind.Tunnel){
                        r.roof=w.SolidAt(23,8,0)&&!w.SolidAt(23,6,0);
                        Require(r.roof,"roof");
                        yield return shot("tunnel",18,0,13,75);
                    }
                }
                int initial=session.Works.Ore;
                // The original bank is now spanned by a bridge. Reject an
                // overlapping fill, then test a real partial refund off the deck.
                worksUI.SelectKind(ProjectKind.Fill); worksUI.RangeExample();
                Require(worksUI.preview==null&&worksUI.message.Contains("重叠"),"deck fill must be rejected "+worksUI.message);
                worksUI.SelectKind(ProjectKind.Fill);
                worksUI.Choose(new Site(-11,6,w.Top(-11,6)));worksUI.Choose(new Site(-8,9,w.Top(-8,9)));
                Require(worksUI.preview!=null&&worksUI.preview.Reason=="","refund preview "+worksUI.message);
                worksUI.Commit();
                if(worksUI.current!=null&&!worksUI.current.Terminal){
                    for(int k=0;k<300&&worksUI.current.Spent==0;k++){Begin(10); yield return frameEnd; End();}
                    int spent=worksUI.current.Spent;
                    worksUI.CancelJob(); worksUI.CancelJob();
                    r.refund=spent>0&&spent<worksUI.current.Plan.Cost&&worksUI.current.State==ProjectState.Cancelled&&session.Works.Ore==initial-spent;
                }
                Require(r.refund,"partial cancellation"); session.View.Flush();
                while(water.Pending>0&&r.frames<8000){ Begin(1); yield return frameEnd; End(); }
            }else{
                yield return shot("river",-250,-146,115,23);
                session.Rig.Snap(0,320,98,20); session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                for(int k=0;k<75;k++){draw(); yield return frameEnd;}
                var sources=new List<GridPoint>();
                for(int z=296;z<344;z++) for(int x=-24;x<24;x++){
                    if(water.Top(x,z)!=Column.Dry) continue;
                    var p=new GridPoint(x,(int)w.Top(x,z),z);
                    sources.Add(p); water.SetSource(x,p.Y,z);
                }
                r.sourcesAdded=sources.Count;
                for(int pass=0;pass<2;pass++){
                    if(pass==1) foreach(var p in sources) water.SetSource(p.X,p.Y,p.Z,false);
                    for(int k=0;k<2500&&water.Pending!=0;k++){
                        Begin(1); yield return frameEnd; End();
                    }
                    Require(water.Pending==0,"flow did not converge");
                    if(pass==0) yield return shot("flood",0,320,87,20);
                }
                Require(r.sourcesAdded==2304&&water.Count==r.wetStart,"residual test water");
            }
            r.wetEnd=water.Count; r.pending=water.Pending;
            Require(r.frames==r.rendered&&r.frames>0&&r.pending==0,"render/queue mismatch");
            r.errors+=invalid();
            elapsed.Sort(); updates.Sort();
            if(elapsed.Count>0){
                foreach(double v in elapsed) r.meanMs+=v/elapsed.Count;
                r.p95Ms=elapsed[(int)(elapsed.Count*.95)]; r.worstMs=elapsed[elapsed.Count-1];
                r.p95UpdateMs=updates[(int)(updates.Count*.95)]; r.maxUpdateMs=updates[updates.Count-1];
            }
            File.WriteAllLines(Path.Combine(options.capture,"frames.csv"),rows);
            string json=JsonUtility.ToJson(r,true);
            File.WriteAllText(Path.Combine(options.capture,"metrics.json"),json);
            Debug.Log(json);
            cleanup(); Application.Quit(r.errors==0?0:5);
        }
    }
}
