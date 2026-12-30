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
        // Exercise the actual window and capture the complete swap chain, including IMGUI.
        IEnumerator FieldCheck(string folder){
            var end=new WaitForEndOfFrame();
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
            var keyboard=InputSystem.AddDevice<Keyboard>("FieldKeyboard");
            var mouse=InputSystem.AddDevice<Mouse>("FieldPointer");
            int errors=0,passed=0,blasts=0;
            void Check(bool ok,string what){
                Debug.Log((ok?"PASS ":"FAIL ")+what);
                if(ok)passed++;else errors++;
            }
            void InputFrame(Key key,Vector2 pos,ushort buttons){
                InputSystem.Update();
                InputState.Change(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
                InputState.Change(mouse,new MouseState{position=pos,buttons=buttons});
                keyboard.MakeCurrent();mouse.MakeCurrent();
                CompareKey(keyboard);ReadStrategy(keyboard,mouse,1f/60);
            }
            IEnumerator Tap(Key key=Key.None,float x=620,float y=410,bool click=false){
                var p=new Vector2(x*HudScale,Screen.height-y*HudScale);
                InputFrame(key,p,(ushort)(click?1:0));yield return end;
                InputFrame(Key.None,p,0);yield return end;
            }
            IEnumerator Click(float x,float y)=>Tap(Key.None,x,y,true);
            for(int i=0;i<85;i++)yield return end;
            IEnumerator Capture(string name){
                View.Focus(mapCamera.transform.position,View.Count);
                View.Flush();
                for(int j=0;j<40;j++)yield return end;
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                var data=tex.EncodeToPNG();
                Check(data.Length>100000&&hud!=null,name+" player frame");
                File.WriteAllBytes(Path.Combine(folder,name+".png"),data);
                Debug.Log($"Capture {name} tick={record.Tick} mode={comparison} pos={mapCamera.transform.position} angles={mapCamera.transform.eulerAngles} span={Rig.Span} bytes={data.Length}");
                Destroy(tex);
            }
            float w=Screen.width/HudScale,h=Screen.height/HudScale;
            var box=PlayerPanel(w,h);
            float x=box.x,y=box.y,eye=Rig.EyeHeightAboveFocus;
            bool Close(float a,float b)=>Mathf.Abs(a-b)<.001f;
            Check(commander.Route==Doctrine.Air&&Game.Active==0&&record!=null,"PvE ready");
            Check(Close(Rig.HeadingDegrees,210)&&Close(Rig.PitchDegrees,51.3f),"default camera");
            yield return Tap(Key.F2);Check(Game.Active==0,"cannot switch teams");
            yield return Capture("home");
            yield return Click(w-48,44);
            Check(playerSettings&&paused,"gear opens and pauses");
            yield return Click(x+404,y+125);yield return Click(x+404,y+203);
            yield return Click(x+89,y+305);
            Check(Close(Rig.HeadingDegrees,211)&&Close(Rig.PitchDegrees,52.3f)&&Close(Rig.EyeHeightAboveFocus,eye),
                $"preview yaw/pitch eye={eye:F5}/{Rig.EyeHeightAboveFocus:F5}");
            yield return Capture("settings");
            yield return Click(x+375,y+438);
            var file=MapCamera.ReadSavedViewSettings();
            Check(!settingsOpen&&!paused&&file.aiStrategy=="Economy"&&Close(file.headingFromPositiveZDegrees,211)&&
                Close(file.pitchDegrees,52.3f)&&opponent==Doctrine.Economy&&commander.Route==Doctrine.Air,"gear persisted, current opponent retained");
            yield return Click(w-48,44);yield return Click(x+86,y+438);yield return Tap(Key.Escape);
            Check(!playerSettings&&Close(Rig.HeadingDegrees,211)&&Close(Rig.PitchDegrees,52.3f),"cancel restores preview");
            yield return Click(w-48,44);yield return Click(x+86,y+438);yield return Click(x+375,y+438);
            Check(opponent==Doctrine.Engineering&&Close(Rig.HeadingDegrees,210)&&Close(Rig.PitchDegrees,51.3f),"restore defaults");
            yield return Tap(Key.P);yield return Tap(Key.Digit2);
            yield return Click(w*.5f,h*.5f);
            Check(projects&&started&&!chosen,"first corner of a fill");
            yield return Click(w-48,44);yield return Click(x+262,y+438);
            yield return Click(193,h-241);yield return Click(300,420);
            Check(!settingsOpen&&!TacticalMapExpanded&&started&&!chosen,"closing overlays preserves first corner");
            yield return Tap(Key.Escape);yield return Tap(Key.Home);
            var home=Game.Current.Get(Facility.Command).At;
            bool spotted=false;
            Troops.Signal+=e=>{if(e.Kind==Cue.Blast)blasts++;};
            using(var csv=File.CreateText(Path.Combine(folder,"probes.csv"))){
                csv.WriteLine("tick,id,x,y,z,heading,hp");
                Testing.FieldOrders.Probe(Troops,0,csv);
                yield return Click(w-265,238);
                Check(Game.Current.Queue.Count==1&&Game.Current.Queue[0].Spec.Key=="rifle","HUD train rifle");
                for(int i=0;i<60000&&Game.Result==0;i++){
                    Testing.FieldOrders.Act(Troops,i);
                    commander.Tick();Works.Tick();
                    if((i+1)%200==0||Game.Result!=0)Testing.FieldOrders.Probe(Troops,i+1,csv);
                    if((i+1)%25==0){View.Flush();yield return end;}
                    if(!spotted&&i<1599&&(i+1)%25==0){
                        var enemy=Troops.Units.Find(u=>u.Side!=Game.Active&&Game.See(u));
                        if(enemy!=null){
                            spotted=true;
                            Rig.Frame(enemy.Position.I,enemy.Position.J,33,Rig.Heading);
                            yield return Capture("contact");
                            yield return Click(193,h-241);yield return Capture("map-contact");
                            yield return Tap(Key.Escape);
                        }
                    }
                    if(i==1599){
                        float cx=home.I+20,cz=home.J-48,heading=Rig.Heading;
                        Rig.Frame(cx,cz,50,heading);
                        var position=mapCamera.transform.position;
                        int orders=commander.Commands;
                        yield return Capture("A");
                        yield return Click(193,h-241);Check(TacticalMapExpanded,"expand A");
                        yield return Capture("map-A");
                        yield return Tap(Key.Escape);Check(!TacticalMapExpanded,"collapse A");
                        yield return Tap(Key.F5);Check(comparison==1,"mode B");
                        yield return Capture("B");
                        yield return Click(193,h-241);Check(TacticalMapExpanded,"expand B");
                        yield return Capture("map-B");
                        yield return Tap(Key.Escape);
                        Rig.Frame(cx,cz,50,heading+1.2f);
                        yield return Capture("B-side");
                        Rig.Frame(0,0,62,heading);
                        yield return Capture("B-valley");
                        Rig.Frame(cx,cz,50,heading);
                        yield return Tap(Key.F5);Check(comparison==2,"mode C");
                        yield return Capture("C");
                        Check(Vector3.Distance(position,mapCamera.transform.position)<.001f&&record.Tick==i+1&&orders==commander.Commands,"same camera, tick and AI");
                        yield return Tap(Key.F5);Check(comparison==0,"return A");
                        yield return Tap(Key.Home);
                    }
                }
            }
            Check(record.Error==null&&record.Tick>1600&&Game.Result!=0&&blasts>0,"full match including blasts");
            yield return Capture("end");

            string result=$"FIELD tick={record.Tick} result={Game.Result} AI={commander.Route} commands={commander.Commands} explosions={blasts} record={record.Filename} error={record.Error}";
            // Validate the next deployment and a second recording without modifying
            // a real player's preference file or the completed match.
            var oldRecord=record;
            seed="38";landscape="plains";NewWorld();
            yield return end;
            Check(commander.Route==Doctrine.Engineering&&Game.Active==0&&Game.Result==0&&record!=oldRecord&&record.Tick==0,
                "new match consumes saved strategy");
            for(int i=0;i<30;i++){commander.Tick();Works.Tick();}
            var next=record.Filename;
            EndRecord("exit");
            var restart=Directory.CreateDirectory(Path.Combine(folder,"restart"));
            File.Move(next,Path.Combine(restart.FullName,Path.GetFileName(next)));
            result+=$" restart={commander.Route} passed={passed} failed={errors}";
            File.WriteAllText(Path.Combine(folder,"window.txt"),result);Debug.Log(result);
            Application.Quit(errors==0?0:3);
        }
    }
}

