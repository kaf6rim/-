using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace Fogvale
{
    internal sealed class UnitCheckProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        internal UnitCheckProbe(LaunchOptions options, BattleSession session, UnitOrders unitOrders, ProjectControls worksUI){
            this.options=options;
            this.session=session;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
        }

        internal bool CrowdCapture=>options.capture!=null&&!options.range&&Array.IndexOf(Environment.GetCommandLineArgs(),"-fvCrowd")>=0;
        internal readonly Dictionary<Unit,Place> convoys=new Dictionary<Unit,Place>();
        // Only used by the Opt-in player benchmark. Find clear lanes on the unedited map.
        internal void PrepareCrowd(){
            convoys.Clear();
            var a=session.Troops;
            var types=new[]{Roster.apc,Roster.worker,Roster.car,Roster.dozer,Roster.worker,Roster.tank};
            for(int i=0;i<2400&&convoys.Count<48;i++){
                var s=types[convoys.Count%types.Length];
                double angle=i*2.39996;
                int x=a.Base.I+(int)(Math.Cos(angle)*(18+i%20)),z=a.Base.J+(int)(Math.Sin(angle)*(18+i%20));
                var from=new Place(x,session.World.Top(x,z),z);
                if(!a.Map.Stand(from,s)||a.Units.Exists(u=>!u.Spec.Air&&from.Distance(u.Position)<Math.Max(2,u.Spec.Length*.48+s.Length*.48)))continue;
                for(int j=0;j<8;j++){
                    double yaw=Math.PI/2-angle+j*Math.PI/4;
                    int tx=x+(int)Math.Round(18*Math.Sin(yaw)),tz=z+(int)Math.Round(18*Math.Cos(yaw));
                    var end=new Place(tx,session.World.Top(tx,tz),tz);
                    if(!a.Map.Sweep(from,end,s))continue;
                    convoys.Add(a.Spawn(s,from,yaw),end);break;
                }
            }
        }
        [Serializable] sealed class FieldResult
        {
            public string seed,terrain,gpu,cpu,backend,version;
            public int peakMoving,width,height,aa,frames,rendered,errors,units,orders,arrivals,plans,expanded,ore,completed,working,edits;
            public bool picked,airborne,replanned;
            public double workTrip,workRate,mean,p95,p95Update,maxUpdate,worst;
        }
        internal IEnumerator RunUnits(Action draw,Func<string,float,float,float,float,IEnumerator> shot,
            Func<int> frames,Func<int> invalid,Action cleanup,int aa)
        {
            var r=new FieldResult{seed=options.range?"range":options.seed,terrain=options.range?"works":options.landscape,gpu=SystemInfo.graphicsDeviceName,
                cpu=SystemInfo.processorType,backend=SystemInfo.graphicsDeviceType.ToString(),version=Application.unityVersion,
                units=session.Troops.Units.Count,width=Screen.width,height=Screen.height,aa=aa};
            var rows=new List<string>{"sample,expanded,landChunks,waterChunks,cpuUpdateMs,frameMs"};
            var times=new List<double>();var updates=new List<double>();
            var end=new WaitForEndOfFrame();
            void Require(bool ok,string msg){if(!ok){r.errors++;Debug.LogError(msg);}}
            var watch=new Stopwatch();
            var a=session.Troops;var w=session.World;
            Require(options.range?a.Map.Barriers.Count==0:a.Map.Barriers.Count>1,"building footprint");
            Unit Find(UnitSpec s)=>a.Units.Find(u=>u.Spec==s);
            var tank=Find(Roster.tank);var engineer=Find(Roster.dozer);
            Place Point(int x,int z)=>new Place(x,w.Top(x,z),z);
            IEnumerator Sample(int ticks,bool pan=false){
                int before=frames(),expanded=0;
                watch.Restart();
                for(int i=0;i<ticks;i++){session.Works.Tick();expanded+=a.LastExpanded;}
                if(pan){
                    var f=options.range?tank.Position:a.Base;
                    session.Rig.Move((float)f.X+Mathf.Sin(r.frames*.017f)*4,(float)f.Z,options.range?22:CrowdCapture?74:33,18+r.frames*.12f,.016f);
                }
                session.View.Focus(session.mapCamera.transform.position);session.View.Flush();
                double ms=watch.Elapsed.TotalMilliseconds;
                updates.Add(ms);r.expanded+=expanded;
                draw();yield return end;
                double elapsed=watch.Elapsed.TotalMilliseconds;
                r.rendered+=frames()-before;r.frames++;times.Add(elapsed);
                rows.Add(FormattableString.Invariant($"{r.frames},{expanded},{session.View.Rebuilt},{session.View.WaterRebuilt},{ms:F5},{elapsed:F5}"));
            }
            Require(r.units==(CrowdCapture?61:13),"roster");
            unitOrders.selection.Clear();unitOrders.selection.Add(tank);
            var p=tank.Position;
            yield return shot(options.range?"tank":"armor",(float)p.X,(float)p.Z,13,145);
            var screen=session.mapCamera.WorldToScreenPoint(unitOrders.Center(tank));
            r.picked=unitOrders.PickUnit(screen)==tank;
            Require(r.picked,"unit pick");
            unitOrders.selection.Clear();
            if(CrowdCapture){
                yield return shot("deployment",a.Base.I,a.Base.J,74,18);
                foreach(var lane in convoys)if(a.Move(lane.Key,lane.Value))r.orders++;
                for(int i=0;i<480;i++){
                    yield return Sample(i%3==0?1:0,true);
                    int moving=0;foreach(var lane in convoys)if(lane.Key.Speed>.01)moving++;
                    r.peakMoving=Math.Max(moving,r.peakMoving);
                    if(i==92)yield return shot("convoy",a.Base.I,a.Base.J,74,31);
                }
                foreach(var lane in convoys)if(lane.Key.Travel>1&&lane.Key.Arrived)r.arrivals++;
                Require(r.peakMoving>=40&&r.orders==48&&r.arrivals==48,"moving "+r.peakMoving+" arrived "+r.arrivals);
            }else if(options.range){
                unitOrders.selection.Add(engineer);worksUI.SelectCrew();worksUI.SelectKind(ProjectKind.Bridge);worksUI.RangeExample();
                worksUI.request.Width=5;worksUI.Replan();worksUI.Commit();
                Require(worksUI.current!=null,"bridge "+worksUI.message);
                if(worksUI.current!=null){
                    for(int i=0;i<1500&&!worksUI.current.Terminal&&!worksUI.current.ExternalChange;i++){
                        yield return Sample(4);
                        if(worksUI.current.Worked>0&&r.working==0){
                            r.workTrip=engineer.Travel;r.working=engineer.Id;
                            r.workRate=engineer.Spec.Rate;
                            var h=engineer.Position;
                            yield return shot("crew",(float)h.X+2,(float)h.Z,15,-24);
                        }
                    }
                    r.completed=worksUI.current.Completed;r.ore=worksUI.current.Spent;
                    Require(worksUI.current.State==ProjectState.Completed&&r.workTrip>1&&!engineer.Job.Assigned,"construction "+worksUI.current.State+" "+worksUI.current.Reason);
                }
                unitOrders.selection.Clear();unitOrders.selection.Add(tank);
                a.Move(tank,Point(-16,0));
                for(int i=0;i<200&&!tank.Arrived;i++)yield return Sample(1);
                Require(tank.Arrived,"staging "+tank.Position);
                bool mid=false;
                r.orders=a.MoveGroup(unitOrders.selection,Point(16,0));
                for(int i=0;i<330&&!tank.Arrived;i++){
                    yield return Sample(1,true);
                    if(!mid&&Math.Abs(tank.Position.X)<.6){
                        mid=true;yield return shot("crossing",0,0,17,27);
                    }
                }
                r.arrivals=tank.Arrived?1:0;
                Require(mid&&tank.Arrived&&w.Water.Depth(0,0,-5)==5,"tank bridge "+tank.State+" "+tank.Position);
            }else{
                int x=a.Base.I,z=a.Base.J;
                yield return shot("base",x,z,43,152);
                var gun=Find(Roster.artillery).Position;
                var hq=a.Map.Barriers[0];
                yield return shot("hq",(float)hq.X,(float)hq.Z,22,159);
                yield return shot("outpost",(float)gun.X,(float)gun.Z,11,124);
                var worker=Find(Roster.worker);
                yield return shot("infantry",(float)worker.Position.X+2,(float)worker.Position.Z,10,-133);
                foreach(var u in a.Units)if(u.Spec.Mobile)unitOrders.selection.Add(u);
                r.orders=a.MoveGroup(unitOrders.selection,Point(x+5,z+3));
                // The fourth engineer now walks from the forward camp.
                int steps=w.Camps==null?400:400+(int)(a.Base.Distance(w.Camps.Front.At(w))*9);
                for(int i=0;i<steps;i++){
                    if(i==19)yield return shot("orders",x,z,34,19);
                    if(i==12||i==75){
                        var t=Point(x-1,z+1);
                        for(int k=0;k<3;k++)if(i==12?w.Fill(t.I,(int)t.Y+k,t.J,Block.Stone):w.Dig(t.I,(int)t.Y-1-k,t.J))r.edits++;
                    }
                    yield return Sample(1,true);
                }
                foreach(var u in unitOrders.selection)if(!u.Spec.Air&&u.Arrived&&u.Travel>.01)r.arrivals++;
                r.replanned=tank.Plans>1;
                Require(r.orders==11&&r.arrivals==9&&r.edits==6&&r.replanned,"group "+r.arrivals+" edits "+r.edits);
                unitOrders.selection.Clear();
                var plane=Find(Roster.bomber);
                float yaw=(float)plane.Heading*Mathf.Rad2Deg+135;
                var delta=Quaternion.Euler(0,yaw,0)*Vector3.forward*18;
                yield return shot("air",(float)plane.Position.X+delta.x,(float)plane.Position.Z+delta.z,46,yaw);
                yield return shot("flight",(float)plane.Position.X,(float)plane.Position.Z,25,yaw);
            }
            r.airborne=true;
            foreach(var u in a.Units){
                r.plans+=u.Plans;
                if(u.Spec.Air)r.airborne&=u.State==Activity.Patrol&&u.Position.Y>=w.Top(u.Position.I,u.Position.J)+10;
                else Require(a.Map.Stand(u.Position,u.Spec),u.Spec.Key+" unsupported "+u.Position);
            }
            Require(r.airborne&&r.frames>0&&r.rendered==r.frames,"air/render");
            r.errors+=invalid();times.Sort();updates.Sort();
            foreach(double v in times)r.mean+=v/times.Count;
            r.p95=times[(int)(times.Count*.95)];r.worst=times[times.Count-1];
            r.p95Update=updates[(int)(updates.Count*.95)];r.maxUpdate=updates[updates.Count-1];
            File.WriteAllLines(Path.Combine(options.capture,"frames.csv"),rows);
            string json=JsonUtility.ToJson(r,true);
            File.WriteAllText(Path.Combine(options.capture,"metrics.json"),json);
            Debug.Log(json);cleanup();Application.Quit(r.errors==0?0:5);
        }
    }
}
