using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed partial class CommandProbe
    {
        static FarmPlot BestPlot(Landscape s)=>s.Plots
            .GroupBy(p=>p.District).SelectMany(group=>group.Take(2))
            .OrderByDescending(p=>p.HalfX*p.HalfZ).FirstOrDefault();
        static void PrepareValley(Army army){
            var scene=army.Scene;
            // Only this explicit test fixture adds aircraft. A ridge can hide
            // even a nearby village. Check actual sight before taking photos.
            var w=army.World;
            void Fly(int x,int z){
                if(w.Inside(x,z))army.Spawn(Roster.spotter,new Place(x,w.Top(x,z),z));
            }
            foreach(var hub in scene.Villages){
                Fly(hub.I,hub.J+(hub.J<0?50:-50));
            }
            foreach(var dam in scene.Services.Where(u=>u.Kind==UtilityKind.Weir))
                Fly(dam.At.I+(dam.At.I>0?-32:32),dam.At.J+(dam.At.J>0?-34:34));
            void Scout(int x,int z){
                if(army.Battle.Visible(0,x,z))return;
                Fly(x+12,z+8);
                army.Battle.Observe();
                if(!army.Battle.Visible(0,x,z))Fly(x,z);
            }
            army.Battle.Observe();
            if(scene.Plots.Count!=0){
                var plot=BestPlot(scene);
                if(!army.Battle.Visible(0,plot.X,plot.Z)){
                    Fly(plot.X+(plot.X>0?-29:29),plot.Z);army.Battle.Observe();
                }
                Scout(plot.X,plot.Z);
                var hub=scene.Villages[plot.District];Scout(hub.I,hub.J);
            }
            foreach(var t in scene.Spans.Where(t=>t.kind==ProjectKind.Tunnel))Scout(t.start.I,t.start.J);
            foreach(var p in scene.Services.Where(u=>u.Kind==UtilityKind.Substation||u.Kind==UtilityKind.Intake))
                Scout(p.At.I,p.At.J);
        }

        IEnumerator Study(Place point,float span,string file,float angle=.28f){
            session.Rig.Frame(point.I,point.J,span,angle);
            session.View.Flush();
            // Let the near meshes finish their LOD transition at high FPS.
            double settled=Time.realtimeSinceStartupAsDouble+(span<=15?.55:0);
            for(int i=0;i<34||Time.realtimeSinceStartupAsDouble<settled;i++){
                session.View.Focus(session.mapCamera.transform.position,8);
                yield return end;
            }
            Capture(file);
        }
        IEnumerator ValleyExercise(){
            var army=session.Troops;
            var w=army.World;var s=army.Scene;
            Place At(int x,int z)=>new Place(x,w.Top(x,z),z);
            int Index(int x,int z)=>(z-w.MinXZ)*w.Size+x-w.MinXZ;
            int Count(UtilityKind k)=>s.Services.Count(u=>u.Kind==k);
            Verify("valley-layout",s.Villages.Count>0&&s.Objects.Any(b=>b.Model.StartsWith("valley_")),
                $"towns={s.Villages.Count} fields={s.Plots.Count} pylons={Count(UtilityKind.Pylon)} lamps={Count(UtilityKind.Lamp)} dams={Count(UtilityKind.Weir)} bridges={s.Spans.Count(p=>p.kind==ProjectKind.Bridge)} tunnels={s.Spans.Count(p=>p.kind==ProjectKind.Tunnel)}");
            var plot=BestPlot(s);
            bool hasFarm=s.Plots.Count>0;
            int district=hasFarm?plot.District:0;
            var centre=s.Villages[district];
            var farm=hasFarm?At(plot.X,plot.Z):centre;
            var mid=At((farm.I+centre.I)/2,(farm.J+centre.J)/2);
            yield return Click(Hud(32,97));
            yield return Study(At(0,0),session.Rig.Overview,"01-live-map",0);
            yield return Tap(Key.F5);
            yield return Study(At(0,0),session.Rig.Overview,"02-survey-map",0);
            yield return Study(mid,62,"03-survey-town");
            foreach(var span in s.Spans.Where(p=>p.kind==ProjectKind.Tunnel).Take(1)){
                yield return Study(span.start,35,"04-portal");
            }
            yield return Tap(Key.F5);yield return Tap(Key.F5);
            foreach(var span in s.Spans.Where(p=>p.kind==ProjectKind.Tunnel).Take(1))
                yield return Study(span.start,35,"04b-portal-live");
            yield return Study(mid,62,"05-town");
            yield return Study(centre,38,"06-square");
            // Fixed camera, rendering only. The separate stress scenario
            // exercises simulation, mission assignment and HUD load.
            var timings=new double[300];
            double last=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<timings.Length;i++){
                yield return end;
                double now=Time.realtimeSinceStartupAsDouble;
                timings[i]=(now-last)*1000;last=now;
            }
            Array.Sort(timings);
            Verify("valley-frames",timings[0]>0,$"n=300 p50={timings[149]:F2} p95={timings[284]:F2} p99={timings[296]:F2} ms");
            foreach(var u in s.Services.Where(u=>u.Kind==UtilityKind.Substation).OrderBy(u=>u.District==district?0:1).Take(1)){
                var other=s.Services.First(a=>a.District==u.District&&a.Kind==UtilityKind.Feeder).At;
                var line=At((other.I+u.At.I)/2,(other.J+u.At.J)/2);
                float tilt=(float)Math.Atan2(other.J-u.At.J,other.I-u.At.I);
                float yaw=Mathf.Repeat(-tilt+Mathf.PI*.5f,Mathf.PI)-Mathf.PI*.5f;
                yield return Study(line,31,"07-grid",yaw*.86f);
            }
            foreach(var u in s.Services.Where(u=>u.Kind==UtilityKind.Weir).Take(1)){
                var p=At((u.At.I+u.End.I)/2,(u.At.J+u.End.J)/2);
                yield return Study(p,28,"08-river");yield return Study(p,13,"08b-spillway");
            }
            foreach(var u in s.Services.Where(u=>u.Kind==UtilityKind.Intake).Take(1)){
                yield return Study(u.At,24,"09-water");
            }

            var sample=new GroundCover{Lots=army.Map,Battle=game,Crops=s.Crops,Burn=s.Burn};
            sample.SetPlants(w,s);
            int[] totals=new int[29];int drowned=0;
            int weeds=0,dryStalks=0,rest=0,mixed=0;
            var stems=new byte[s.Crops.Length];
            var roots=new Place?[5];
            int Family(int t)=>t<8||t==11?0:t<11?1:t<18?2:t==23||t==24?3:t==25||t==26?4:-1;
            sample.Sample=(p,t,h)=>{
                totals[t]++;
                int x=Place.Cell(p.x),z=Place.Cell(p.z),family=Family(t);
                int cell=Index(x,z),crop=s.Crops[cell];
                if(crop==1||crop==2){
                    if(t==21||t==22){stems[cell]|=1;if(t==22)dryStalks++;}
                    else{stems[cell]|=2;weeds++;}
                }else if(crop==3)rest++;
                if(w.WaterTop(x,z)>p.y+1.09)drowned++;
                if(family<0||roots[family].HasValue||s.Crops[Index(x,z)]!=0||w.HasEdits(x,z)||
                    !game.Visible(0,x,z)||farm.Distance(At(x,z))<24||army.Map.Protected(x,z))return;
                var q=At(x,z);
                if(roots.All(r=>!r.HasValue||r.Value.Distance(q)>9))roots[family]=q;
            };
            for(int i=0;i<session.View.Count;i++){
                sample.Build(w,i,s.Roads);
                if(i%16==15)yield return end;
            }
            int fern=totals.Skip(8).Take(3).Sum(),flowers=totals.Skip(12).Take(6).Sum();
            int wheat=totals[21]+totals[22],reeds=totals[23]+totals[24],bush=totals[25]+totals[26];
            Verify("valley-meadow",fern>0&&flowers>0&&bush>0&&drowned==0&&(!hasFarm||wheat>0),
                $"grass={totals.Take(8).Sum()+totals[11]} fern={fern} flowers={flowers} shrubs={bush} reeds={reeds} grain={wheat} deep={drowned}");
            if(hasFarm){
                int rows=0,bare=0,steps=0,sideCount=0;
                float bestYaw=0;
                var bank=farm;
                foreach(var field in s.Plots){
                    for(int z=field.Z-field.HalfZ;z<=field.Z+field.HalfZ;z++)
                    for(int x=field.X-field.HalfX;x<=field.X+field.HalfX;x++){
                        int i=Index(x,z);
                        if(w.Top(x,z)!=field.Gate.Y)steps++;
                        if(s.Crops[i]<=2){
                            rows++;if(stems[i]==3)mixed++;
                            if(stems[i]==0)bare++;
                        }
                    }
                    foreach(var (dx,dz) in new[]{(0,1),(1,0),(0,-1),(-1,0)}){
                        int length=dx==0?field.HalfX:field.HalfZ;
                        int count=0;
                        for(int d=-length;d<=length;d++){
                            int x=field.X+dx*field.HalfX+dz*d,z=field.Z+dz*field.HalfZ+dx*d;
                            if(game.Visible(0,x,z)&&w.Top(x+dx,z+dz)<w.Top(x,z))count++;
                        }
                        if(count<=sideCount)continue;
                        sideCount=count;bestYaw=Mathf.Atan2(dx,dz)+.28f;
                        bank=At(field.X+dx*field.HalfX,field.Z+dz*field.HalfZ);
                    }
                }
                Verify("farm-level",steps==0,$"fields={s.Plots.Count} area={s.Crops.Count(c=>c>0)} steps={steps} exposed={sideCount} at={bank}");
                Verify("farm-abandoned",weeds>0&&mixed>0&&wheat<rows*2&&dryStalks>0,
                    $"sownCells={rows} wheat={wheat} dry={dryStalks} weedsInRows={weeds} mixedCells={mixed} bare={bare} weedsOnFallow={rest}");
                float pitch=session.Rig.PitchDegrees;
                session.Rig.PreviewView(180,29);
                if(sideCount>0)yield return Study(bank,7.5f,"09b-soil",bestYaw);
                yield return Study(farm,8.5f,"09c-weeds",.48f);
                session.Rig.PreviewView(180,37);
                yield return Study(farm,7.5f,"09d-rows",.48f+Mathf.PI);
                if(sideCount>0)yield return Study(bank,6,"09e-bank",bestYaw-.69f);
                session.Rig.PreviewView(180,pitch);
            }
            // A surface-only blast (no voxel edit) must still change the cards,
            // even after disposing the mesh. Repeated impacts may only add heat.
            int tested=0;
            foreach(var plant in roots){
                if(!plant.HasValue)continue;
                var p=plant.Value;
                int k=Index(p.I,p.J);
                army.Explosion(p,3);
                int heat=s.Burn[k];
                army.Explosion(p,3);
                session.View.Flush();
                int shootsHere=0;
                sample.Sample=(v,t,h)=>{if(Place.Cell(v.x)==p.I&&Place.Cell(v.z)==p.J)shootsHere++;};
                sample.Build(w,k/w.Size/32*w.Across+k%w.Size/32,s.Roads);
                Verify("valley-surface-"+Array.IndexOf(roots,plant),heat>=180&&s.Burn[k]>=heat&&
                    session.View.ObservedBurn(k)==s.Burn[k]&&!w.HasEdits(p.I,p.J)&&shootsHere==0,
                    $"at={p} first={heat} second={s.Burn[k]} regrowth={shootsHere}");
                tested++;
            }
            Verify("valley-biomes",tested>=3,"families="+tested);
            if(!hasFarm)yield break;
            yield return Study(farm,30,"10-farm");
            yield return Study(farm,15,"11-before");
            var weapon=TrialRules.Find("bomber").BombWeapon;
            int id=Index(farm.I,farm.J);
            Verify("valley-observer",game.Sight.State[id]==2&&s.Burn[id]==0,
                $"sight={game.Sight.State[id]} heat={s.Burn[id]}");
            int sector=(farm.J-w.MinXZ)/32*w.Across+(farm.I-w.MinXZ)/32;
            var fire=new FireControl(game,army.Map);
            var prior=(byte[])s.Burn.Clone();
            bool observedByEnemy=game.Intel[1].State[id]==2;
            fire.Bomb(farm,weapon.Damage,weapon.Radius);
            session.View.Flush();
            yield return Advance(20);
            int charred=0,burnt=0;
            bool bounded=true;
            for(int i=0;i<s.Burn.Length;i++)if(s.Burn[i]!=prior[i]){
                if(farm.Distance(At(i%w.Size+w.MinXZ,i/w.Size+w.MinXZ))>=weapon.Radius)bounded=false;
                if(s.Burn[i]>=180)burnt++;
                else if(s.Burn[i]>=90)charred++;
            }
            Verify("valley-shell",bounded&&charred>0&&burnt>0&&session.View.ObservedBurn(id)>=180&&w.HasEdits(farm.I,farm.J),
                $"at={farm} radius={weapon.Radius} rim={charred} cleared={burnt} centre={s.Burn[id]} memory={session.View.ObservedBurn(id)} soil={w.Top(farm.I,farm.J)}");
            yield return Tap(Key.F5);session.View.Flush();
            Verify("valley-original",session.View.ObservedBurn(id)==0,"comparison="+ReconDisplay.Mode);
            yield return Tap(Key.F5);yield return Tap(Key.F5);
            yield return Tap(Key.F2);session.View.Flush();
            observedByEnemy|=game.Sight.State[id]==2;
            Verify("valley-team",game.Active==1&&session.View.ObservedBurn(id)==(observedByEnemy?s.Burn[id]:0),
                $"side={game.Active} sight={game.Sight.State[id]} fire={session.View.ObservedBurn(id)}");
            yield return Tap(Key.F2);
            yield return Look(At(0,0),session.Rig.Overview);
            yield return Advance(400);
            yield return Study(farm,15,"12-after");
            float savedPitch=session.Rig.PitchDegrees;
            session.Rig.PreviewView(180,32);
            yield return Study(farm,8,"12b-cut",.54f);
            session.Rig.PreviewView(180,savedPitch);
            int shoots=0,stubble=0;
            sample.Sample=(p,t,h)=>{
                if(s.Burn[Index(Place.Cell(p.x),Place.Cell(p.z))]>=180)shoots++;
                if(t>=27)stubble++;
            };
            sample.Build(w,sector,s.Roads);
            Verify("valley-persistence",shoots==0&&session.View.ObservedBurn(id)>=180&&s.Burn[id]>=180,
                $"clock={session.Works.Time:F1} regrowth={shoots} charredClumps={stubble} heat={session.View.ObservedBurn(id)}");
            yield return Study(farm,30,"13-return");
        }
    }
}
