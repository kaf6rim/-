using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        [Serializable] sealed class EffectsRun {
            public string seed,gpu,backend,mode;
            public int densePaths,denseLargest,denseOrdered;
            public int units,frames,rendered,errors,peak,splashes,bursts,largest,groups,marks,checks,collections;
            public long threadProbe,heapProbe;
            public double p95,mean,worst,cpu,cpu95,gc,viewGc;
        }
        IEnumerator CheckFeedback(RenderTexture target,Func<int> count,Action submit,Action cleanup){
            var a=Troops;var w=World;int bx=a.Base.I,bz=a.Base.J;
            var mode=Arg("-fvFeedback","show");bool record=mode=="record";
            var r=new EffectsRun{seed=seed,mode=mode,gpu=SystemInfo.graphicsDeviceName,backend=SystemInfo.graphicsDeviceType.ToString(),units=a.Units.Count};
            var end=new WaitForEndOfFrame();
            int number=0;
            void Test(bool ok,string what){
                r.checks++;Debug.Log((ok?"PASS ":"FAIL ")+what);
                if(!ok)r.errors++;
            }
            void Lens(float x,float z,float d,float yaw){
                Rig.Snap(x,z,d,yaw);View.Focus(mapCamera.transform.position,View.Count);View.Flush();
            }
            void Draw(float dt,float alpha=1){
                bodies.DrawScenery(mapCamera);bodies.Present(alpha,dt,Rig.Distance,selection);
                submit();
                r.peak=Math.Max(r.peak,bodies.Alive);
                r.groups=Math.Max(r.groups,bodies.Bundles);r.marks=Math.Max(r.marks,bodies.Marked);r.largest=Math.Max(r.largest,bodies.Largest);
                r.frames++;
            }
            var tex=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            void Save(string label){
                if(!record&&label==null)return;
                var tmp=RenderTexture.active;RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);tex.Apply();RenderTexture.active=tmp;
                if(record)File.WriteAllBytes(Path.Combine(capture,$"frame{number++:0000}.jpg"),tex.EncodeToJPG(92));
                if(label!=null){
                    File.WriteAllBytes(Path.Combine(capture,label+".png"),tex.EncodeToPNG());
                    Debug.Log($"Shot {label}, groups {bodies.Bundles}, largest {bodies.Largest}, tags {bodies.Marked}, particles {bodies.Alive}");
                }
            }
            Place Ground(int x,int z)=>new Place(x,w.Top(x,z),z);
            var people=a.Units.FindAll(u=>u.Spec==Roster.worker);
            var tank=a.Units.Find(u=>u.Spec==Roster.tank);var car=a.Units.Find(u=>u.Spec==Roster.car);
            void Stage(Unit u,int x,int z){
                a.Stop(u);
                var p=a.Map.Nearest(Ground(bx+x,bz+z),u.Spec,7);
                if(!p.HasValue)throw new InvalidOperationException("No staging support");
                u.Position=u.Previous=p.Value;u.Heading=Math.PI*.5;
            }
            void March(bool split){
                for(int i=0;i<4;i++)Stage(people[i],-11+i%2*2,(i<2?-1:1)*(split?6:1));
                a.MoveGroup(people,Ground(bx+12,bz+1));Works.Tick();
            }
            int initial=count();
            selection.Clear();
            if(mode=="dense"){
                var column=new List<Unit>();
                foreach(var pair in convoys){
                    var u=pair.Key;int j=column.Count;
                    Stage(u,-12+j%4*2,j/4%6-3);column.Add(u);
                }
                r.denseOrdered=a.MoveGroup(column,Ground(bx+11,bz));
                Lens(bx,bz,60,172);
                for(int i=0;i<24;i++){
                    if(i<8)Works.Tick();
                    Draw(.05f);yield return end;
                    if(i==20){Save("concentrated");r.densePaths=bodies.Bundles;r.denseLargest=bodies.Largest;}
                }
                Test(r.denseOrdered==48&&bodies.Marked==48&&r.denseLargest>=8&&r.densePaths<15,"dense orders "+r.denseOrdered+" / "+r.densePaths+" groups, largest "+r.denseLargest);
                int m=0;
                foreach(var u in column){
                    Stage(u,-24+(m%8)*6,18+m/8*4);m++;
                }
                // Same endpoints on two different orders must remain identifiable.
                var one=people[0];var two=people[1];
                Stage(one,-8,1);Stage(two,-8,1);var common=Ground(bx+9,bz);
                Lens(bx,bz,32,188);
                a.Move(one,common);a.Move(two,common);
                for(int i=0;i<5;i++)Works.Tick();
                for(int i=0;i<13;i++){Draw(.05f);yield return end;}
                Save("coincident");
                Test(bodies.Bundles==2&&bodies.NumberOf(one)!=bodies.NumberOf(two),"overlapping tickets");
                int prev=bodies.NumberOf(one);
                a.Move(one,Ground(bx-2,bz+5));Draw(.033f);yield return end;
                Test(bodies.NumberOf(one)>0&&bodies.NumberOf(one)!=prev,"reassignment");
                a.Stop(two);
                for(int i=0;i<170;i++)Works.Tick();
                Draw(.033f);yield return end;
                Test(one.Arrived&&bodies.Marked==0&&bodies.Bundles==0,"completion releases badge");
                Test(ArmyView.CheckRoutes(),"separate detours and levels, split hysteresis");
            }else if(mode=="show"||record){
                // Fixed cameras with the same world simulation used by play.
                Lens(bx,bz,31,188);
                for(int i=0;i<16;i++){Draw(.05f);yield return end;}
                TreeState tree=null;double best=double.MaxValue;
                foreach(var obj in a.Scene.Objects){
                    if(obj.Tree==null||obj.Model!="oak"||obj.Scale<.91f)continue;
                    var t=obj.Tree;var q=t.Root;
                    if(q.Distance(a.Base)>115||q.Distance(a.Base)<19||!a.Map.Protected(q.I,q.J))continue;
                    int near=0;
                    foreach(var o in a.Scene.Objects)if(!o.Small&&o.Tree!=t&&Math.Abs(o.X-q.X)<10&&Math.Abs(o.Z-q.Z)<10)near++;
                    double cost=near*30+q.Distance(a.Base)+20*Math.Abs(w.Top(q.I+6,q.J)-q.Y);
                    if(cost<best){best=cost;tree=t;}
                }
                if(tree==null)throw new InvalidOperationException("Tree sample");
                var root=tree.Root;
                Lens(root.I+3,root.J,26,7);
                var revision=w.Revision;
                int oldTrees=a.Scene.TreeCount;
                Test(!a.Map.Stand(root,Roster.worker)&&!a.Map.Stand(root,Roster.tank)&&!w.Dig(root.I,(int)root.Y-1,root.J),"standing tree blocks infantry, vehicle, dig");
                a.Impact(root,Block.Wood);
                Test(tree.Phase==TreePhase.Standing,"contact leaves tree standing");
                Test(a.Explosion(new Place(root.X,root.Y+6,root.Z),.55f)==0,"crown blast misses roots");
                for(int i=0;i<29;i++){Draw(.1f);yield return end;}
                int hits=0;
                for(int i=0;i<99;i++){
                    if(i==19){
                        var origin=new Place(root.X-1.18,root.Y+.12,root.Z+.1);
                        hits=a.Explosion(origin,2.16f);
                        Test(hits==1&&tree.X>.92&&a.Explosion(origin,.5f)==0,"one blast, outward fall");
                    }
                    if(i>=19&&i%3!=0)Works.Tick();
                    if(i==43)Test(tree.Phase==TreePhase.Falling&&!a.Map.Stand(root,Roster.worker)&&a.Map.Protected(root.I,root.J),"fall retains root");
                    Draw(1f/30);yield return end;
                    Save(i==3?"tree":i==23?"blast":i==52?"falling":i==62?"timber":i==93?"cleared":null);
                }
                Test(tree.Phase==TreePhase.Removed&&a.Scene.TreeCount==oldTrees-1&&w.Revision>revision&&
                    !a.Map.Protected(root.I,root.J)&&a.Map.Stand(root,Roster.worker)&&a.Map.Roof(root.X,root.Z,root.Y)==root.Y,"root freed and versions advanced "+root);
                // Isolated stronger impact in open terrain, without a projectile.
                Lens(root.I+5,root.J,14,78);
                for(int i=0;i<51;i++){
                    if(i==4)a.Explosion(Ground(root.I+5,root.J),3.75f);
                    Works.Tick();Draw(1f/30);yield return end;Save(i==8?"explosion":i==22?"smoke":null);
                }
                int x=bx+1,z=bz+3,y=(int)w.Top(x,z);
                Lens(x,z,10,152);
                for(int k=-2;k<=2;k++)w.Set(x+k,y-1,z,k<0?Block.Stone:k==0?Block.Dirt:Block.Sand);
                View.Flush();
                for(int i=0;i<76;i++){
                    if(i==10||i==12||i==14||i==16||i==18)w.Dig(x+(i-14)/2,y-1,z);
                    if(i==36)for(int j=-2;j<=2;j++)w.Fill(x+j,y-1,z,j<0?Block.Stone:j==0?Block.Dirt:Block.Sand);
                    if(i==59)a.Impact(new Place(x,y,z),Block.Stone);
                    View.Flush();Draw(1f/30);yield return end;
                    Save(i==20?"dig":i==40?"fill":i==61?"impact":null);
                }
                Test(bodies.Chips>0&&bodies.Bursts>=2,"material fragments and flashes");
                // A shallow strip fed by actual water sources, driven across via Army.Move.
                Stage(tank,-11,-9);
                Stage(car,-11,0);a.Move(car,Ground(bx+12,bz));
                int h=(int)w.Top(bx,bz);
                for(int j=-4;j<=4;j++)for(int i=-5;i<=5;i++){
                    w.Dig(bx+i,h-1,bz+j);w.Water.SetSource(bx+i,h-1,bz+j);
                }
                w.Water.Settle();View.Flush();
                int before=bodies.Splashes;bool wet=false;
                for(int i=0;i<112;i++){
                    if(i%3!=0)Works.Tick();
                    var q=car.Position;Lens((float)q.X+1,(float)q.Z,12,149);
                    Draw(1f/30);yield return end;
                    if(car.Depth>.045)wet=true;
                    Save(i==66?"splash":i==77?"wake":null);
                }
                Test(wet&&bodies.Splashes-before>=2&&bodies.Splashes-before<30,"vehicle enters and wakes "+(bodies.Splashes-before));
                // Restore the staging lane before testing vegetation and orders.
                for(int j=-4;j<=4;j++)for(int i=-5;i<=5;i++){
                    w.Water.SetSource(bx+i,h-1,bz+j,false);w.Fill(bx+i,h-1,bz+j,Block.Grass);
                }
                w.Water.Settle();View.Flush();
                Landmark shrub=default;bool found=false;
                foreach(var item in a.Scene.Objects){
                    if(item.Model!="bush"&&item.Model!="tuft"||Math.Abs(item.X-bx)>50||Math.Abs(item.Z-bz)>50||w.HasEdits(item.X,item.Z))continue;
                    var from=Ground(item.X-4,item.Z);var to=Ground(item.X+5,item.Z);
                    if(a.Map.Stand(from,Roster.worker)&&a.Map.Sweep(from,to,Roster.worker)&&Math.Abs(from.Y-to.Y)<.2){shrub=item;found=true;break;}
                }
                Test(found,"walkable understory");
                for(int i=0;i<18;i++){Draw(.1f);yield return end;}
                var scout=people[0];Stage(scout,shrub.X-4-bx,shrub.Z-bz);
                a.Move(scout,Ground(shrub.X+5,shrub.Z));Lens(shrub.X,shrub.Z,9,156);
                int bend=0;
                for(int i=0;i<112;i++){
                    if(i%3!=0)Works.Tick();
                    Draw(1f/30);yield return end;
                    bend=Math.Max(bend,bodies.Bends);
                    Save(i==0?"plant":i==44?"brush":i==104?"recover":null);
                }
                Test(bend>0&&bodies.Bends==0&&scout.Arrived,"brush recovers without collision");
                int barriers=a.Map.Barriers.Count;
                int peakBrush=0;
                for(int i=0;i<142;i++){
                    if(i%10==0&&i<40){
                        var walker=people[i/10];
                        Stage(walker,shrub.X-4-bx,shrub.Z-bz);
                        a.Move(walker,Ground(shrub.X+5,shrub.Z));
                    }
                    Works.Tick();Draw(.05f);yield return end;
                    peakBrush=Math.Max(peakBrush,bodies.Bends);
                }
                Test(peakBrush>0&&bodies.Bends==0&&a.Map.Barriers.Count==barriers&&
                    people.TrueForAll(u=>u.Arrived&&u.Position.Distance(Ground(shrub.X+5,shrub.Z))<.05),
                    "four walkers cross same cover and share destination");
                // Clear the line of sight without altering any command under test.
                Stage(tank,-13,-9);Stage(car,13,-5);
                Stage(a.Units.Find(u=>u.Spec==Roster.apc),2,-10);
                Stage(a.Units.Find(u=>u.Spec==Roster.dozer),-11,9);
                March(false);Lens(bx,bz,33,188);
                for(int i=0;i<25;i++){Draw(1f/30);yield return end;Save(i==21?"combined":null);}
                Test(bodies.Bundles==1&&bodies.Largest==4,"four clustered");
                int flips=0;
                for(int i=0;i<44;i++){
                    Lens(bx,bz,33+Mathf.Sin(i*.23f)*6,188+i*.31f);
                    if(i%3!=0)Works.Tick();
                    Draw(1f/30);yield return end;Save(null);
                    if(bodies.Bundles!=1)flips++;
                }
                Test(flips==0,"camera jitter "+flips);
                March(true);Lens(bx,bz,33,188);
                for(int i=0;i<41;i++){Draw(1f/30);yield return end;Save(i==27?"split":null);}
                Test(bodies.Bundles==2,"two separated groups");
                Stage(tank,-13,-3);Stage(car,-12,3);
                var apc=a.Units.Find(u=>u.Spec==Roster.apc);Stage(apc,-10,-8);
                a.Move(tank,Ground(bx+11,bz-3));a.Move(car,Ground(bx+11,bz+4));a.Move(apc,Ground(bx+11,bz-7));
                for(int i=0;i<5;i++)Works.Tick();
                for(int i=0;i<60;i++){
                    Lens(bx,bz,38,192);if(i>30&&i%3!=0)Works.Tick();
                    Draw(1f/30);yield return end;Save(i==18?"batches":null);
                }
                Test(bodies.NumberOf(tank)!=bodies.NumberOf(car)&&bodies.NumberOf(apc)!=bodies.NumberOf(tank),"separate tickets");
                for(int i=0;i<43;i++){
                    Lens((float)tank.Position.X,(float)tank.Position.Z,11,156+i*.47f);Draw(1f/30);yield return end;Save(i==12?"plate":null);
                }
                var bomber=a.Units.Find(u=>u.Spec==Roster.bomber);
                a.Move(bomber,Ground(bx+9,bz+5));
                for(int i=0;i<31;i++){
                    if(i%3!=0)Works.Tick();
                    var pos=Center(bomber);
                    Lens(pos.x,pos.z,23,(float)bomber.Heading*Mathf.Rad2Deg+115);
                    mapCamera.transform.position+=Vector3.up*(pos.y-Rig.Focus.y);
                    Draw(1f/30);yield return end;Save(i==16?"air":null);
                }
                foreach(var u in a.Units)a.Stop(u);
                Draw(.033f);yield return end;
                Test(bodies.Bundles==0&&bodies.Marked==0,"stop clears ribbons");
            }else{
                bool enabled=Arg("-fx","on")=="on";bodies.EffectsOn=enabled;
                Lens(bx,bz,CrowdCapture?72:38,177);
                for(int i=0;i<40;i++){Draw(.016f);yield return end;}
                long used=UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                long thread=GC.GetAllocatedBytesForCurrentThread();
                var probe=new byte[65536];
                r.threadProbe=GC.GetAllocatedBytesForCurrentThread()-thread;
                r.heapProbe=UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()-used;
                GC.KeepAlive(probe);
                long Bytes()=>r.threadProbe>=65536?GC.GetAllocatedBytesForCurrentThread():UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                int collections=GC.CollectionCount(0);
                int samples=420;
                var frame=new double[samples];var cpu=new double[samples];var gc=new long[samples];
                var viewGc=new long[samples];var particles=new int[samples];
                if(CrowdCapture){
                    var group=new List<Unit>();
                    foreach(var lane in convoys){
                        group.Add(lane.Key);
                        if(group.Count==12){a.MoveGroup(group,lane.Value);group.Clear();}
                    }
                }else a.MoveGroup(a.Units,Ground(bx+6,bz+2));
                var clock=new Stopwatch();
                int start=count();r.frames=0;initial=start;
                for(int i=0;i<samples;i++){
                    clock.Restart();
                    long mem=Bytes();
                    if(i%3==0)Works.Tick();
                    if(i%5==0)for(int k=0;k<4;k++){
                        int dx=(i/5+k*5)%17-8,dz=k*3-5;
                        a.Impact(Ground(bx+dx,bz+dz),k%2==0?Block.Stone:Block.Wood);
                    }
                    if(i%23==0)a.Explosion(Ground(bx+2,bz),2.5f);
                    if(i%9==0)a.Splash(Ground(bx+6,bz-6),2.5,5);
                    Rig.Move(bx+Mathf.Sin(i*.015f)*4,bz,CrowdCapture?72:38,177+i*.15f,.0166f);
                    View.Focus(mapCamera.transform.position);View.Flush();
                    long startView=Bytes();
                    bodies.DrawScenery(mapCamera);bodies.Present((i%3)/3f,1f/60,Rig.Distance,selection);
                    long after=Bytes();
                    gc[i]=Math.Max(0,after-mem);viewGc[i]=Math.Max(0,after-startView);particles[i]=bodies.Alive;
                    r.peak=Math.Max(r.peak,particles[i]);r.groups=Math.Max(r.groups,bodies.Bundles);
                    r.marks=Math.Max(r.marks,bodies.Marked);r.largest=Math.Max(r.largest,bodies.Largest);
                    cpu[i]=clock.Elapsed.TotalMilliseconds;
                    submit();yield return end;
                    frame[i]=clock.Elapsed.TotalMilliseconds;r.frames++;
                    if(i==40)Save("load");
                }
                r.collections=GC.CollectionCount(0)-collections;
                using(var csv=new StreamWriter(Path.Combine(capture,"frames.csv"))){
                    csv.WriteLine("frame,frameMs,cpuMs,allocB,viewAllocB,particles");
                    for(int i=0;i<samples;i++){
                        csv.WriteLine(FormattableString.Invariant($"{i},{frame[i]:F5},{cpu[i]:F5},{gc[i]},{viewGc[i]},{particles[i]}"));
                        r.mean+=frame[i]/samples;r.cpu+=cpu[i]/samples;r.gc+=(double)gc[i]/samples;r.viewGc+=(double)viewGc[i]/samples;
                    }
                }
                Array.Sort(frame);Array.Sort(cpu);
                r.p95=frame[(int)(samples*.95)];r.worst=frame[samples-1];r.cpu95=cpu[(int)(samples*.95)];
                Test(r.units==(CrowdCapture?61:13)&&r.marks>0&&r.groups>0,"real orders");
                Test(enabled?r.peak>60&&r.peak<=1110:r.peak==0,"particle budget");
            }
            r.splashes=bodies.Splashes;r.bursts=bodies.Bursts;r.rendered=count()-initial;
            Test(r.rendered==r.frames,"camera callbacks");
            Destroy(tex);cleanup();
            string json=JsonUtility.ToJson(r,true);File.WriteAllText(Path.Combine(capture,"metrics.json"),json);
            Debug.Log(json);Application.Quit(r.errors==0?0:7);
        }
    }
}
