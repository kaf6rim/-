using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Fogvale
{
    // Explicit test flag only. Exercise the same input handler, HUD hit testing and window as normal play.
    public sealed partial class FogvaleGame
    {
        string windowTest;
        IEnumerator RulesWindow(){
            var end=new WaitForEndOfFrame();
            Directory.CreateDirectory(windowTest);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var keyboard=InputSystem.AddDevice<Keyboard>("RulesKeyboard");
            var mouse=InputSystem.AddDevice<Mouse>("RulesPointer");
            int errors=0,passed=0;
            void Assert(bool ok,string what){
                Debug.Log((ok?"PASS ":"FAIL ")+what);
                if(ok)passed++;else errors++;
            }
            void RenderInput(Key key,Vector2 pos,int buttons){
                InputSystem.Update();
                InputState.Change(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                InputState.Change(mouse,new MouseState{position=pos,buttons=(ushort)buttons});
                keyboard.MakeCurrent();mouse.MakeCurrent();
                ReadStrategy(keyboard,mouse,1f/60);
            }
            IEnumerator Tap(Key key=Key.None,float x=0,float y=0,int button=0){
                var pos=new Vector2(x*HudScale,Screen.height-y*HudScale);
                RenderInput(key,pos,button);yield return end;
                RenderInput(Key.None,pos,0);yield return end;
            }
            void Save(string name){
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                var data=image.EncodeToPNG();
                if(data.Length>100000)File.WriteAllBytes(Path.Combine(windowTest,name+".png"),data);
                else Debug.LogWarning("Window back buffer unavailable. Skipped "+name);
                Destroy(image);
            }
            for(int i=0;i<110;i++)yield return end;
            float width=Screen.width/HudScale;
            Save("hud");
            yield return Tap(Key.Space);Assert(paused,"pause");
            yield return Tap(Key.None,width-265,238,1);
            Assert(Game.Current.Queue.Count==1&&Game.Current.Queue[0].Spec.Key=="rifle","HUD train while paused");
            yield return Tap(Key.None,width-185,40,1);Assert(pace==8,"8x");
            yield return Tap(Key.Space);Assert(!paused,"resume");
            for(int i=0;i<75;i++){TickWorld(1.0/60);yield return end;}
            Assert(Troops.Units.Count==11&&Game.Current.Queue.Count==0,"worker side trained infantry");
            yield return Tap(Key.F2);Assert(Game.Active==1&&Game.Used(1)==5&&Game.Used(0)==6,"F2 independent force");
            Save("red");
            yield return Tap(Key.F2);Assert(Game.Active==0&&selection.Count==0,"return blue");
            yield return Tap(Key.P);Assert(projects,"project controls");
            Save("projects");
            yield return Tap(Key.P);Assert(!projects,"return field");
            var p=mapCamera.WorldToScreenPoint(Center(Troops.Units[2]));
            yield return Tap(Key.None,p.x/HudScale,(Screen.height-p.y)/HudScale,1);
            Assert(selection.Contains(Troops.Units[2]),"selection");
            yield return Tap(Key.V);Assert(attackWalk,"attack move command");
            yield return Tap(Key.Escape);
            yield return Tap(Key.None,width-295,110,1);
            Assert(inspect==Game.Current.Get(Facility.Command),"select HQ through HUD");
            yield return Tap(Key.None,width-249,168,1);
            Assert(inspect==Game.Current.Get(Facility.Command)&&inspect.Busy,"HQ upgrade through HUD");
            var ms=new double[360];
            for(int i=0;i<ms.Length;i++){
                double start=Time.realtimeSinceStartupAsDouble;
                TickWorld(1.0/60);yield return end;
                ms[i]=(Time.realtimeSinceStartupAsDouble-start)*1000;
            }
            TickWorld(.1);Assert(Game.Current.Level(Facility.Command)==2,"upgrade finished");
            double total=0;foreach(var elapsed in ms)total+=elapsed;Array.Sort(ms);
            var h=Game.Teams[1].Get(Facility.Command);
            bool seen=false,shot=false;
            feedback="正常采集 · 升级与训练";
            foreach(string entry in Testing.RulesSortie.Run(Troops)){
                if(entry!=null)Debug.Log("Sortie "+entry);
                if(!seen&&Game.Visible(0,h.At.I,h.At.J)){
                    seen=true;
                    var leader=Troops.Units.Find(u=>u.Spec.Key=="lancer"&&u.Ready);
                    Rig.Frame((h.At.I+leader.Position.I)*.5f,(h.At.J+leader.Position.J)*.5f,31,.1f);
                    DrawTerrainMap();feedback="已发现敌方指挥基地";
                }
                View.Flush();yield return end;
                if(seen&&!shot&&h.Hp>0&&h.Hp<h.MaxHp){
                    shot=true;Save("assault");
                }
            }
            Assert(shot&&Game.Used(0)<=Game.Current.Population,"trained assault under cap");
            yield return end;
            Assert(Game.Result==1,"HQ knockout");Save("victory");
            File.WriteAllText(Path.Combine(windowTest,"window.txt"),FormattableString.Invariant(
                $"passed={passed} errors={errors} meanMs={total/ms.Length:F3} p95Ms={ms[341]:F3} n={ms.Length} pixels={Screen.width}x{Screen.height}"));
            Application.Quit(errors==0?0:4);
        }
    }
}
