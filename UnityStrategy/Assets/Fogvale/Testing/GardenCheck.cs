using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        IEnumerator GardenCheck(RenderTexture target,Func<int> count,Action cleanup){
            var end=new WaitForEndOfFrame();
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var keyboard=InputSystem.AddDevice<Keyboard>("ArtLabKeyboard");
            var mouse=InputSystem.AddDevice<Mouse>("ArtLabMouse");
            int errors=0,checks=0,first=count(),submitted=0;
            void Check(bool ok,string what){Debug.Log((ok?"PASS ":"FAIL ")+what);checks++;if(!ok)errors++;}
            var center=new Vector2(target.width*.5f,target.height*.5f);
            void Step(){
                TickWorld(1.0/30);bodies.DrawScenery(mapCamera);bodies.Present(.9f,1f/30,Rig.Distance,selection);
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(mapCamera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest{destination=target});
                submitted++;
            }
            IEnumerator KeyStroke(Key key=Key.None,int buttons=0,float zoom=0){
                InputSystem.Update();
                InputState.Change(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                InputState.Change(mouse,new MouseState{position=center,buttons=(ushort)buttons,scroll=Vector2.up*zoom});
                keyboard.MakeCurrent();mouse.MakeCurrent();
                ReadGarden(keyboard,mouse,.045f);Step();yield return end;
                InputState.Change(keyboard,new KeyboardState());
                InputState.Change(mouse,new MouseState{position=center});InputSystem.Update();
                Step();yield return end;
            }
            var tex=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            void Shot(string title){
                var active=RenderTexture.active;RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);tex.Apply();RenderTexture.active=active;
                File.WriteAllBytes(Path.Combine(capture,title+".png"),tex.EncodeToPNG());
                Debug.Log($"Lab {title}  {Rig.Focus}   {bodies.Alive} particles");
            }
            for(int i=1;i<=6;i++){
                yield return KeyStroke((Key)((int)Key.Digit1+i-1));
                Check(gardenView==i,"view "+i);
                View.Focus(mapCamera.transform.position,View.Count);
                for(int j=0;j<12;j++){Step();yield return end;}
                Shot("view"+i);
                if(i==1){
                    yield return KeyStroke(Key.F2);Check(!reflections,"reflect toggle");Shot("waterOff");yield return KeyStroke(Key.F2);
                    yield return KeyStroke(Key.C);Check(bodies.Splashes>0&&bodies.Alive>0,"splash");
                    for(int j=0;j<6;j++){Step();yield return end;}Shot("splash");
                }
                if(i==2){ 
                    // Same pose for the lighting comparison.
                    yield return KeyStroke(Key.F4);Shot("evening");yield return KeyStroke(Key.F4);
                    yield return KeyStroke(Key.F1);Check(!wind,"wind");yield return KeyStroke(Key.F1);
                }
                if(i==4){
                    var tree=specimen;
                    yield return KeyStroke(Key.T);Check(tree?.Phase==TreePhase.Falling,"fell root");
                    for(int j=0;j<57;j++){Step();yield return end;if(j==27)Shot("timber");if(j==39)Shot("impact");}
                    Shot("cleared");
                    Check(tree?.Phase==TreePhase.Removed,"root released");
                }
            }
            // Shift + X with simultaneous keyboard state in the standalone player.
            InputSystem.Update();InputState.Change(keyboard,new KeyboardState(Key.LeftShift,Key.X));
            InputState.Change(mouse,new MouseState{position=center});
            var blasts=bodies.Bursts;ReadGarden(keyboard,mouse,.045f);Step();yield return end;
            Check(bodies.Bursts>blasts,"boost blast");InputState.Change(keyboard,new KeyboardState());
            for(int j=0;j<66;j++){Step();yield return end;}
            yield return KeyStroke(Key.Digit7);Check(gardenView==7,"water closeup");
            yield return KeyStroke(Key.C);
            for(int j=0;j<9;j++){Step();yield return end;}Shot("spray");
            yield return KeyStroke(Key.Digit8);Check(gardenView==8,"vista");Shot("vista");
            yield return KeyStroke(Key.Digit6);
            for(int j=0;j<18;j++){Step();yield return end;}
            long v=World.Revision;
            yield return KeyStroke(Key.None,1);Check(World.Revision>v&&bodies.Chips>0,"dig");Shot("dig");
            v=World.Revision;yield return KeyStroke(Key.LeftShift,1);Check(World.Revision>v,"fill");Shot("fill");
            int bursts=bodies.Bursts;yield return KeyStroke(Key.X);Check(bodies.Bursts>bursts,"blast");Shot("blast");
            for(int j=0;j<41;j++){Step();yield return end;if(j==5)Shot("burst");if(j==17)Shot("smoke");}
            yield return KeyStroke(Key.B);Check(brush==Block.Stone,"stone brush");
            yield return KeyStroke(Key.LeftShift,1);Shot("stone");
            yield return KeyStroke(Key.B);Check(brush==Block.Sand,"sand brush");
            yield return KeyStroke(Key.LeftShift,1);Shot("sand");
            int old=quality;yield return KeyStroke(Key.F6);Check(quality!=old,"quality");SetProfile(old);
            yield return KeyStroke(Key.F3);Check(!bodies.EffectsOn,"effects");yield return KeyStroke(Key.F3);
            var f=Rig.Focus;float yaw=Rig.Heading,dist=Rig.Distance;
            yield return KeyStroke(Key.W);yield return KeyStroke(Key.E);yield return KeyStroke(Key.None,0,120);
            Check(Vector3.Distance(f,Rig.Focus)>.01f&&yaw!=Rig.Heading&&dist!=Rig.Distance,"move yaw zoom");
            float up=Rig.Elevation;yield return KeyStroke(Key.U);Check(Rig.Elevation>up,"lift");
            var prev=World;yield return KeyStroke(Key.R);Check(World!=prev&&Troops.Scene.TreeCount>0,"restore");
            yield return KeyStroke(Key.V);
            for(int j=0;j<42;j++){Step();yield return end;}
            Check(Troops.Units.Find(u=>u.Spec==Roster.car).Travel>0,"drive");Shot("drive");
            Check(count()-first==submitted,"render callbacks");
            File.WriteAllText(Path.Combine(capture,"check.txt"),$"{SystemInfo.graphicsDeviceName} · {SystemInfo.graphicsDeviceType} · {target.width}x{target.height} · {checks} checks · {errors} errors · {submitted} renders");
            Destroy(tex);cleanup();Application.Quit(errors==0?0:6);
        }
    }
}
