using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fogvale
{
    internal sealed class GardenCheckProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ArtGardenView gardenLab;
        internal GardenCheckProbe(
            LaunchOptions options, BattleSession session, FieldStyle lighting, MapTools terrainTools,
            UnitOrders unitOrders, ArtGardenView gardenLab){
            this.options=options;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.gardenLab=gardenLab;
        }

        internal IEnumerator GardenCheck(RenderTexture target,Func<int> count,Action cleanup){
            var end=new WaitForEndOfFrame();
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var keyboard=InputSystem.AddDevice<Keyboard>("ArtLabKeyboard");
            var mouse=InputSystem.AddDevice<Mouse>("ArtLabMouse");
            int errors=0,checks=0,first=count(),submitted=0;
            void Check(bool ok,string what){Debug.Log((ok?"PASS ":"FAIL ")+what);checks++;if(!ok)errors++;}
            var center=new Vector2(target.width*.5f,target.height*.5f);
            void Step(){
                session.TickWorld(1.0/30);session.bodies.DrawScenery(session.mapCamera);session.bodies.Present(.9f,1f/30,session.Rig.Distance,unitOrders.selection);
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(session.mapCamera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=target});
                submitted++;
            }
            IEnumerator KeyStroke(Key key=Key.None,int buttons=0,float zoom=0){
                InputSystem.Update();
                InputState.Change(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                InputState.Change(mouse,new MouseState{position=center,buttons=(ushort)buttons,scroll=Vector2.up*zoom});
                keyboard.MakeCurrent();mouse.MakeCurrent();
                gardenLab.ReadGarden(keyboard,mouse,.045f);Step();yield return end;
                InputState.Change(keyboard,new KeyboardState());
                InputState.Change(mouse,new MouseState{position=center});InputSystem.Update();
                Step();yield return end;
            }
            var tex=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            void Shot(string title){
                var active=RenderTexture.active;RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);tex.Apply();RenderTexture.active=active;
                File.WriteAllBytes(Path.Combine(options.capture,title+".png"),tex.EncodeToPNG());
                Debug.Log($"Lab {title}  {session.Rig.Focus}   {session.bodies.Alive} particles");
            }
            for(int i=1;i<=6;i++){
                yield return KeyStroke((Key)((int)Key.Digit1+i-1));
                Check(gardenLab.gardenView==i,"view "+i);
                session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                for(int j=0;j<12;j++){Step();yield return end;}
                Shot("view"+i);
                if(i==1){
                    yield return KeyStroke(Key.F2);Check(!lighting.reflections,"reflect toggle");Shot("waterOff");yield return KeyStroke(Key.F2);
                    yield return KeyStroke(Key.C);Check(session.bodies.Splashes>0&&session.bodies.Alive>0,"splash");
                    for(int j=0;j<6;j++){Step();yield return end;}Shot("splash");
                }
                if(i==2){
                    // Same pose for the lighting comparison.
                    yield return KeyStroke(Key.F4);Shot("evening");yield return KeyStroke(Key.F4);
                    yield return KeyStroke(Key.F1);Check(!lighting.wind,"wind");yield return KeyStroke(Key.F1);
                }
                if(i==4){
                    var tree=gardenLab.specimen;
                    yield return KeyStroke(Key.T);Check(tree?.Phase==TreePhase.Falling,"fell root");
                    for(int j=0;j<57;j++){Step();yield return end;if(j==27)Shot("timber");if(j==39)Shot("impact");}
                    Shot("cleared");
                    Check(tree?.Phase==TreePhase.Removed,"root released");
                }
            }
            // Shift + X with simultaneous keyboard state in the standalone player.
            InputSystem.Update();InputState.Change(keyboard,new KeyboardState(Key.LeftShift,Key.X));
            InputState.Change(mouse,new MouseState{position=center});
            var blasts=session.bodies.Bursts;gardenLab.ReadGarden(keyboard,mouse,.045f);Step();yield return end;
            Check(session.bodies.Bursts>blasts,"boost blast");InputState.Change(keyboard,new KeyboardState());
            for(int j=0;j<66;j++){Step();yield return end;}
            yield return KeyStroke(Key.Digit7);Check(gardenLab.gardenView==7,"water closeup");
            yield return KeyStroke(Key.C);
            for(int j=0;j<9;j++){Step();yield return end;}Shot("spray");
            yield return KeyStroke(Key.Digit8);Check(gardenLab.gardenView==8,"vista");Shot("vista");
            yield return KeyStroke(Key.Digit6);
            for(int j=0;j<18;j++){Step();yield return end;}
            long v=session.World.Revision;
            yield return KeyStroke(Key.None,1);Check(session.World.Revision>v&&session.bodies.Chips>0,"dig");Shot("dig");
            v=session.World.Revision;yield return KeyStroke(Key.LeftShift,1);Check(session.World.Revision>v,"fill");Shot("fill");
            int bursts=session.bodies.Bursts;yield return KeyStroke(Key.X);Check(session.bodies.Bursts>bursts,"blast");Shot("blast");
            for(int j=0;j<41;j++){Step();yield return end;if(j==5)Shot("burst");if(j==17)Shot("smoke");}
            yield return KeyStroke(Key.B);Check(terrainTools.brush==Block.Stone,"stone brush");
            yield return KeyStroke(Key.LeftShift,1);Shot("stone");
            yield return KeyStroke(Key.B);Check(terrainTools.brush==Block.Sand,"sand brush");
            yield return KeyStroke(Key.LeftShift,1);Shot("sand");
            int old=lighting.quality;yield return KeyStroke(Key.F6);Check(lighting.quality!=old,"quality");lighting.SetProfile(old);
            yield return KeyStroke(Key.F3);Check(!session.bodies.EffectsOn,"effects");yield return KeyStroke(Key.F3);
            var f=session.Rig.Focus;float yaw=session.Rig.Heading,dist=session.Rig.Distance;
            yield return KeyStroke(Key.W);yield return KeyStroke(Key.E);yield return KeyStroke(Key.None,0,120);
            Check(Vector3.Distance(f,session.Rig.Focus)>.01f&&yaw!=session.Rig.Heading&&dist!=session.Rig.Distance,"move yaw zoom");
            float up=session.Rig.Elevation;yield return KeyStroke(Key.U);Check(session.Rig.Elevation>up,"lift");
            var prev=session.World;yield return KeyStroke(Key.R);Check(session.World!=prev&&session.Troops.Scene.TreeCount>0,"restore");
            yield return KeyStroke(Key.V);
            for(int j=0;j<42;j++){Step();yield return end;}
            Check(session.Troops.Units.Find(u=>u.Spec==Roster.car).Travel>0,"drive");Shot("drive");
            Check(count()-first==submitted,"render callbacks");
            File.WriteAllText(Path.Combine(options.capture,"check.txt"),$"{SystemInfo.graphicsDeviceName} · {SystemInfo.graphicsDeviceType} · {target.width}x{target.height} · {checks} checks · {errors} errors · {submitted} renders");
            UnityEngine.Object.Destroy(tex);cleanup();Application.Quit(errors==0?0:6);
        }
    }
}
