using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class StrategyTourProbe
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly FortGallery gallery;
        readonly StrategyInput input;
        internal StrategyTourProbe(
            LaunchOptions options, HudCanvas canvas, BattleSession session, FieldStyle lighting,
            MapTools terrainTools, UnitOrders unitOrders, ProjectControls worksUI, FortGallery gallery,
            StrategyInput input){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.gallery=gallery;
            this.input=input;
        }

        // Visible window required. Capture the normal back buffer after the HUD.
        internal IEnumerator StrategyTour(){
            Directory.CreateDirectory(options.tour);
            var end=new WaitForEndOfFrame();
            using var devices=new WindowInput(input,"FieldKeys","FieldMouse");
            int checks=0,errors=0,peak=0;
            void Check(bool pass,string reason){checks++;if(!pass)errors++;Debug.Log((pass?"PASS ":"FAIL ")+reason);}
            void Frame(Key key=Key.None,int buttons=0,float x=800,float y=450,float wheel=0){
                devices.Send(key,new Vector2(x,Screen.height-y),buttons,wheel);
                if(!session.paused)session.TickWorld(1.0/60);
                devices.Dispatch();peak=Math.Max(peak,session.bodies.Alive);
            }
            IEnumerator Wait(int frames){for(int j=0;j<frames;j++){Frame();yield return end;}}
            IEnumerator Tap(Key key=Key.None,int buttons=0,float x=800,float y=450,float wheel=0){
                Frame(key,buttons,x,y,wheel);yield return end;
                Frame(Key.None,0,x,y);yield return end;
            }
            void Shot(string name){
                var snap=ScreenCapture.CaptureScreenshotAsTexture();
                var png=snap.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(options.tour,name+".png"),png);UnityEngine.Object.Destroy(snap);
                if(png.Length<100000){Debug.LogError("Blank frame "+name);errors++;}
                Debug.Log($"Shot {name} {session.Rig.Focus:F3} {session.Rig.Span:F4} {session.Rig.Heading:F5} {session.mapCamera.transform.position:F3} {session.bodies.Alive} particles");
            }
            yield return Wait(session.World.Camps==null?25:115);Shot("base");
            if(session.World.Camps!=null&&session.Troops.Scene.Facilities.Count>0){
                var home=session.Rig.Focus;
                var lots=session.Troops.Map.Barriers.Count;
                Check(session.bodies.BoundsFit(),"all three appearances fit reserved lots");
                Check(session.Troops.Scene.Facilities.Count==9&&session.bodies.Tier==1,"initial model set");
                session.Rig.Frame(home.x,home.z,39,.31f);yield return Wait(10);Shot("overview");
                yield return Tap(Key.Home);
                yield return Tap(Key.F7);Check(session.bodies.Tier==2,"second tier");Shot("second");
                yield return Tap(Key.F7);Check(session.bodies.Tier==3,"third tier");Shot("third");
                yield return Tap(Key.F10);
                Check(gallery.catalogue&&session.paused,"paused gallery");
                for(int j=0;j<8;j++){
                    yield return Wait(4);
                    Check(gallery.currentType==j,"facility "+j);
                    Shot("gallery-"+FortGallery.galleryTypes[j]);
                    yield return Tap(Key.RightArrow);
                }
                yield return Tap(Key.E);Check(gallery.displayAngle<0,"turntable");
                yield return Tap(Key.Escape);
                Check(!gallery.catalogue&&!session.paused&&Vector3.Distance(home,session.Rig.Focus)<.02f,"restore normal view");
                for(int j=0;j<8;j++){
                    yield return Tap(Key.F8);Check(gallery.currentType==(j+1)%8&&session.Rig.Span==10,"inspect "+j);
                }
                yield return Wait(9);Shot("command");
                yield return Tap(Key.Home);yield return Tap(Key.F7);
                Check(session.bodies.Tier==1&&lots==session.Troops.Map.Barriers.Count&&session.Troops.Units.Count==13,"unchanged simulation");
                yield return Tap(Key.P);Check(worksUI.projects,"works menu");Shot("works");
                yield return Tap(Key.Escape);yield return Tap(Key.Digit4);Check(unitOrders.SelectedCount>0,"select unit");
                yield return Tap(Key.E);Check(Mathf.Abs(session.Rig.Heading-.49f)>.001f,"rotate RTS");
                yield return Tap(Key.Home);yield return Wait(10);
                var summary=$"{SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} {lighting.quality} {checks} checks {errors} errors";
                Debug.Log(summary);File.WriteAllText(Path.Combine(options.tour,"check.txt"),summary);
                Shot("complete");Application.Quit(errors==0?0:9);yield break;
            }
            var tank=session.Troops.Units.Find(u=>u.Spec==Roster.tank);
            Check(session.mapCamera.orthographic&&Mathf.Abs(session.mapCamera.transform.eulerAngles.x-51.3f)<.01f&&Mathf.Abs(session.Rig.Span-23)<.01f,"orthographic camera");
            Check(Vector3.Distance(session.Rig.Focus,new Vector3(203,51,-17))<.01f&&Vector3.Distance(session.mapCamera.transform.position,new Vector3(-2.774f,342.101f,92.757f))<.01f,"base matches Three");
            var point=session.mapCamera.WorldToScreenPoint(unitOrders.Center(tank));
            var anchor=session.mapCamera.WorldToScreenPoint(new Vector3(tank.Position.I,(float)tank.Position.Y+1,tank.Position.J));
            Debug.Log($"Tank pixel {anchor.x} {Screen.height-anchor.y}");
            Check(Mathf.Abs(anchor.x-696.4218f)<.05f&&Mathf.Abs(Screen.height-anchor.y-394.6503f)<.05f,"tank anchor");
            yield return Tap(Key.None,1,point.x,Screen.height-point.y);Check(unitOrders.IsSelected(tank),"screen pick");
            yield return Tap(Key.Escape);yield return Tap(Key.Digit4);Check(unitOrders.SelectedCount==1&&unitOrders.IsSelected(tank)&&session.Rig.Span==23,"roster 4");
            Shot("tank");yield return Tap(wheel:360);yield return Wait(40);Shot("zoom");
            Check(Mathf.Abs(session.Rig.Span-16.04655f)<.01f,"wheel");
            Frame(Key.None,4,820,380);yield return end;Frame(Key.None,4,980,470);yield return end;
            yield return Tap(Key.None,1,1450,99);yield return Wait(34);Shot("pan");
            Check(Mathf.Abs(session.Rig.Heading+.688097f)<.001f&&Vector3.Distance(session.Rig.Focus,new Vector3(203.9432f,51,-23.9694f))<.05f,"middle drag and rotation button");
            yield return Tap(wheel:8000);yield return Wait(32);
            Check(Mathf.Abs(session.Rig.Span-7)<.01f,"closest zoom");
            yield return Tap(wheel:-8000);yield return Wait(38);
            Check(Mathf.Abs(session.Rig.Span-session.Rig.Overview)<.1f,"maximum zoom");
            yield return Tap(Key.Home);var start=session.Rig.Focus;
            for(int i=0;i<30;i++){Frame(Key.W);yield return end;}
            Check(Mathf.Abs(Vector3.Distance(start,session.Rig.Focus)-7.475f)<.09f,"W speed");
            var released=session.Rig.Focus;yield return Wait(5);Check(released==session.Rig.Focus,"no drift");
            yield return Tap(Key.Home);yield return Tap(Key.None,1,312,46);yield return Wait(15);Shot("bridge");Check(input.station==1,"bridge tab");
            yield return Tap(Key.None,1,550,45);yield return Wait(12);Shot("ridge");Check(input.station==4,"overview tab");
            yield return Tap(Key.None,1,621,45);yield return Wait(12);Shot("map");Check(input.station==5&&Mathf.Abs(session.Rig.Span-437.09985f)<.05f,"full map");
            yield return Tap(Key.None,1,110,770);Check(Mathf.Abs(session.Rig.Focus.x)>15,"minimap");
            yield return Tap(Key.Home);yield return Tap(Key.None,1,297,841);
            Check(unitOrders.SelectedCount==4,"roster click");
            yield return Tap(Key.None,1,1160,794);Check(worksUI.projects&&worksUI.request.Kind==ProjectKind.Dig,"command click");Shot("works");
            yield return Tap(Key.Escape);yield return Tap(Key.Space);Check(session.paused,"pause");
            double clock=session.Works.Time;yield return Wait(7);Check(session.Works.Time==clock,"pause stops simulation");yield return Tap(Key.Space);
            yield return Tap(Key.None,1,1200,856);Check(terrainTools.edit,"edit button");
            long v=session.World.Revision;
            yield return Tap(Key.None,1);Check(session.World.Revision>v&&session.bodies.Chips>0,"dig");Shot("dig");v=session.World.Revision;
            yield return Tap(Key.LeftShift,1);Check(session.World.Revision>v,"fill");Shot("fill");
            int bursts=session.bodies.Bursts;yield return Tap(Key.X);Check(session.bodies.Bursts>bursts,"explosion");Shot("blast");
            yield return Tap(Key.Tab);
            yield return Wait(68);
            int splash=session.bodies.Splashes;yield return Tap(Key.None,1,1330,855);yield return Wait(9);
            Check(session.bodies.Splashes>splash,"splash button");Shot("splash");
            yield return Wait(24);
            int trees=session.Troops.Scene.TreeCount;
            yield return Tap(Key.None,1,1492,855);yield return Wait(57);Shot("timber");yield return Wait(55);
            Check(session.Troops.Scene.TreeCount<trees,"tree removed after fall");Shot("cleared");
            yield return Tap(Key.Home);yield return Tap(Key.Escape);yield return Tap(Key.Digit4);
            yield return Tap(Key.None,2,812,451);yield return Wait(24);Shot("move");
            for(int i=0;i<125&&tank.Travel<1;i++){Frame();yield return end;}
            Check(tank.Travel>.5,"order move");yield return Tap(Key.Z);
            yield return Tap(Key.Home);yield return Wait(20);
            yield return Tap(Key.None,1,1540,46);Check(canvas.moreOpen,"more");yield return Tap(Key.Escape);
            yield return Tap(Key.None,1,1395,46);Check(canvas.settingsOpen,"map dialog");Shot("settings");
            yield return Tap(Key.Escape);yield return Tap(Key.Escape);
            yield return Tap(Key.None,1,300,44);Check(input.station==1,"return to bridge");
            yield return Tap(Key.Home);yield return Tap(Key.Digit4);
            var samples=new double[240];
            double prior=Time.realtimeSinceStartupAsDouble,sum=0;
            for(int i=0;i<samples.Length;i++){
                Frame(i<120?Key.E:Key.Q);yield return end;
                var now=Time.realtimeSinceStartupAsDouble;
                sum+=samples[i]=(now-prior)*1000;prior=now;
            }
            Array.Sort(samples);
            string result=$"{SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height} {lighting.quality} {checks} checks {errors} errors peak={peak} 240 frames mean={sum/samples.Length:F3} p95={samples[228]:F3} max={samples[239]:F3} ms";
            Debug.Log(result);File.WriteAllText(Path.Combine(options.tour,"check.txt"),result);
            Shot("complete");Application.Quit(errors==0?0:9);
        }
    }
}
