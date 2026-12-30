using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    // Explicit test flag only. Exercise the same input handler, HUD hit testing and window as normal play.
    internal sealed class RulesWindowProbe
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly SquadOrders squads;
        readonly FieldHud overlay;
        readonly StrategyInput input;
        readonly RulesDesk rulesDesk;
        internal RulesWindowProbe(
            HudCanvas canvas, BattleSession session, UnitOrders unitOrders, ProjectControls worksUI,
            SquadOrders squads, FieldHud overlay, StrategyInput input, RulesDesk rulesDesk){
            this.canvas=canvas;
            this.session=session;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.squads=squads;
            this.overlay=overlay;
            this.input=input;
            this.rulesDesk=rulesDesk;
        }

        internal IEnumerator RulesWindow(string windowTest){
            var end=new WaitForEndOfFrame();
            Directory.CreateDirectory(windowTest);
            using var devices=new WindowInput(input,"RulesKeyboard","RulesPointer");
            int errors=0,passed=0;
            void Assert(bool ok,string what){
                Debug.Log((ok?"PASS ":"FAIL ")+what);
                if(ok)passed++;else errors++;
            }
            void RenderInput(Key key,Vector2 pos,int buttons){
                devices.Send(key,pos,buttons);
                devices.Dispatch();
            }
            IEnumerator Tap(Key key=Key.None,float x=0,float y=0,int button=0){
                var pos=new Vector2(x*canvas.HudScale,Screen.height-y*canvas.HudScale);
                RenderInput(key,pos,button);yield return end;
                RenderInput(Key.None,pos,0);yield return end;
            }
            void Save(string name){
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                var data=image.EncodeToPNG();
                if(data.Length>100000)File.WriteAllBytes(Path.Combine(windowTest,name+".png"),data);
                else Debug.LogWarning("Window back buffer unavailable. Skipped "+name);
                UnityEngine.Object.Destroy(image);
            }
            for(int i=0;i<110;i++)yield return end;
            float width=Screen.width/canvas.HudScale;
            Save("hud");
            yield return Tap(Key.Space);Assert(session.paused,"pause");
            yield return Tap(Key.None,width-265,238,1);
            Assert(session.Game.Current.Queue.Count==1&&session.Game.Current.Queue[0].Spec.Key=="rifle","HUD train while paused");
            yield return Tap(Key.None,width-185,40,1);Assert(session.pace==8,"8x");
            yield return Tap(Key.Space);Assert(!session.paused,"resume");
            for(int i=0;i<75;i++){session.TickWorld(1.0/60);yield return end;}
            Assert(session.Troops.Units.Count==11&&session.Game.Current.Queue.Count==0,"worker side trained infantry");
            yield return Tap(Key.F2);Assert(session.Game.Active==1&&session.Game.Used(1)==5&&session.Game.Used(0)==6,"F2 independent force");
            Save("red");
            yield return Tap(Key.F2);Assert(session.Game.Active==0&&unitOrders.SelectedCount==0,"return blue");
            yield return Tap(Key.P);Assert(worksUI.projects,"project controls");
            Save("projects");
            yield return Tap(Key.P);Assert(!worksUI.projects,"return field");
            var p=session.mapCamera.WorldToScreenPoint(unitOrders.Center(session.Troops.Units[2]));
            yield return Tap(Key.None,p.x/canvas.HudScale,(Screen.height-p.y)/canvas.HudScale,1);
            Assert(unitOrders.IsSelected(session.Troops.Units[2]),"selection");
            yield return Tap(Key.V);Assert(squads.attackWalk,"attack move command");
            yield return Tap(Key.Escape);
            yield return Tap(Key.None,width-295,110,1);
            Assert(rulesDesk.inspect==session.Game.Current.Get(Facility.Command),"select HQ through HUD");
            yield return Tap(Key.None,width-249,168,1);
            Assert(rulesDesk.inspect==session.Game.Current.Get(Facility.Command)&&rulesDesk.inspect.Busy,"HQ upgrade through HUD");
            var ms=new double[360];
            for(int i=0;i<ms.Length;i++){
                double start=Time.realtimeSinceStartupAsDouble;
                session.TickWorld(1.0/60);yield return end;
                ms[i]=(Time.realtimeSinceStartupAsDouble-start)*1000;
            }
            session.TickWorld(.1);Assert(session.Game.Current.Level(Facility.Command)==2,"upgrade finished");
            double total=0;foreach(var elapsed in ms)total+=elapsed;Array.Sort(ms);
            var h=session.Game.Teams[1].Get(Facility.Command);
            bool seen=false,shot=false;
            unitOrders.Notify("正常采集 · 升级与训练");
            foreach(string entry in Testing.RulesSortie.Run(session.Troops)){
                if(entry!=null)Debug.Log("Sortie "+entry);
                if(!seen&&session.Game.Visible(0,h.At.I,h.At.J)){
                    seen=true;
                    var leader=session.Troops.Units.Find(u=>u.Spec.Key=="lancer"&&u.Ready);
                    session.Rig.Frame((h.At.I+leader.Position.I)*.5f,(h.At.J+leader.Position.J)*.5f,31,.1f);
                    overlay.DrawTerrainMap();unitOrders.Notify("已发现敌方指挥基地");
                }
                session.View.Flush();yield return end;
                if(seen&&!shot&&h.Hp>0&&h.Hp<h.MaxHp){
                    shot=true;Save("assault");
                }
            }
            Assert(shot&&session.Game.Used(0)<=session.Game.Current.Population,"trained assault under cap");
            yield return end;
            Assert(session.Game.Result==1,"HQ knockout");Save("victory");
            File.WriteAllText(Path.Combine(windowTest,"window.txt"),FormattableString.Invariant(
                $"passed={passed} errors={errors} meanMs={total/ms.Length:F3} p95Ms={ms[341]:F3} n={ms.Length} pixels={Screen.width}x{Screen.height}"));
            Application.Quit(errors==0?0:4);
        }
    }
}
