using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    internal sealed class FieldCheckProbe
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly MatchRecording recording;
        readonly ProjectControls worksUI;
        readonly PlayerSettings preferences;
        readonly TacticalMap miniMap;
        readonly StrategyInput input;
        readonly System.Action<string,string> restartMatch;
        internal FieldCheckProbe(LaunchOptions options, HudCanvas canvas, BattleSession session, MatchRecording recording, ProjectControls worksUI, PlayerSettings preferences, TacticalMap miniMap, StrategyInput input, System.Action<string,string> restartMatch){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.recording=recording;
            this.worksUI=worksUI;
            this.preferences=preferences;
            this.miniMap=miniMap;
            this.input=input;
            this.restartMatch=restartMatch;
        }

        // Exercise the actual window and capture the complete swap chain, including IMGUI.
        internal IEnumerator FieldCheck(string folder){
            var end=new WaitForEndOfFrame();
            using var devices=new WindowInput(input,"FieldKeyboard","FieldPointer");
            int errors=0,passed=0,blasts=0;
            void Check(bool ok,string what){
                Debug.Log((ok?"PASS ":"FAIL ")+what);
                if(ok)passed++;else errors++;
            }
            void InputFrame(Key key,Vector2 pos,ushort buttons){
                devices.Send(key,pos,buttons);
                devices.Compare();
                devices.Dispatch();
            }
            IEnumerator Tap(Key key=Key.None,float x=620,float y=410,bool click=false){
                var p=new Vector2(x*canvas.HudScale,Screen.height-y*canvas.HudScale);
                InputFrame(key,p,(ushort)(click?1:0));yield return end;
                InputFrame(Key.None,p,0);yield return end;
            }
            IEnumerator Click(float x,float y)=>Tap(Key.None,x,y,true);
            for(int i=0;i<85;i++)yield return end;
            IEnumerator Capture(string name){
                session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                session.View.Flush();
                for(int j=0;j<40;j++)yield return end;
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                var data=tex.EncodeToPNG();
                Check(data.Length>100000&&canvas.hud!=null,name+" player frame");
                File.WriteAllBytes(Path.Combine(folder,name+".png"),data);
                Debug.Log($"Capture {name} tick={recording.record.Tick} mode={canvas.comparison} pos={session.mapCamera.transform.position} angles={session.mapCamera.transform.eulerAngles} span={session.Rig.Span} bytes={data.Length}");
                UnityEngine.Object.Destroy(tex);
            }
            float w=Screen.width/canvas.HudScale,h=Screen.height/canvas.HudScale;
            var box=PlayerSettings.PlayerPanel(w,h);
            float x=box.x,y=box.y,eye=session.Rig.EyeHeightAboveFocus;
            bool Close(float a,float b)=>Mathf.Abs(a-b)<.001f;
            Check(session.commander.Route==Doctrine.Air&&session.Game.Active==0&&recording.record!=null,"PvE ready");
            Check(Close(session.Rig.HeadingDegrees,210)&&Close(session.Rig.PitchDegrees,51.3f),"default camera");
            yield return Tap(Key.F2);Check(session.Game.Active==0,"cannot switch teams");
            yield return Capture("home");
            yield return Click(w-48,44);
            Check(preferences.playerSettings&&session.paused,"gear opens and pauses");
            yield return Click(x+404,y+125);yield return Click(x+404,y+203);
            yield return Click(x+89,y+305);
            Check(Close(session.Rig.HeadingDegrees,211)&&Close(session.Rig.PitchDegrees,52.3f)&&Close(session.Rig.EyeHeightAboveFocus,eye),
                $"preview yaw/pitch eye={eye:F5}/{session.Rig.EyeHeightAboveFocus:F5}");
            yield return Capture("settings");
            yield return Click(x+375,y+438);
            var file=MapCamera.ReadSavedViewSettings();
            Check(!canvas.settingsOpen&&!session.paused&&file.aiStrategy=="Economy"&&Close(file.headingFromPositiveZDegrees,211)&&
                Close(file.pitchDegrees,52.3f)&&options.opponent==Doctrine.Economy&&session.commander.Route==Doctrine.Air,"gear persisted, current opponent retained");
            yield return Click(w-48,44);yield return Click(x+86,y+438);yield return Tap(Key.Escape);
            Check(!preferences.playerSettings&&Close(session.Rig.HeadingDegrees,211)&&Close(session.Rig.PitchDegrees,52.3f),"cancel restores preview");
            yield return Click(w-48,44);yield return Click(x+86,y+438);yield return Click(x+375,y+438);
            Check(options.opponent==Doctrine.Engineering&&Close(session.Rig.HeadingDegrees,210)&&Close(session.Rig.PitchDegrees,51.3f),"restore defaults");
            yield return Tap(Key.P);yield return Tap(Key.Digit2);
            yield return Click(w*.5f,h*.5f);
            Check(worksUI.projects&&worksUI.started&&!worksUI.chosen,"first corner of a fill");
            yield return Click(w-48,44);yield return Click(x+262,y+438);
            yield return Click(193,h-241);yield return Click(300,420);
            Check(!canvas.settingsOpen&&!miniMap.TacticalMapExpanded&&worksUI.started&&!worksUI.chosen,"closing overlays preserves first corner");
            yield return Tap(Key.Escape);yield return Tap(Key.Home);
            var home=session.Game.Current.Get(Facility.Command).At;
            bool spotted=false;
            session.Troops.Signal+=e=>{if(e.Kind==Cue.Blast)blasts++;};
            using(var csv=File.CreateText(Path.Combine(folder,"probes.csv"))){
                csv.WriteLine("tick,id,x,y,z,heading,hp");
                Testing.FieldOrders.Probe(session.Troops,0,csv);
                yield return Click(w-265,238);
                Check(session.Game.Current.Queue.Count==1&&session.Game.Current.Queue[0].Spec.Key=="rifle","HUD train rifle");
                for(int i=0;i<60000&&session.Game.Result==0;i++){
                    Testing.FieldOrders.Act(session.Troops,i);
                    session.commander.Tick();session.Works.Tick();
                    if((i+1)%200==0||session.Game.Result!=0)Testing.FieldOrders.Probe(session.Troops,i+1,csv);
                    if((i+1)%25==0){session.View.Flush();yield return end;}
                    if(!spotted&&i<1599&&(i+1)%25==0){
                        var enemy=session.Troops.Units.Find(u=>u.Side!=session.Game.Active&&session.Game.See(u));
                        if(enemy!=null){
                            spotted=true;
                            session.Rig.Frame(enemy.Position.I,enemy.Position.J,33,session.Rig.Heading);
                            yield return Capture("contact");
                            yield return Click(193,h-241);yield return Capture("map-contact");
                            yield return Tap(Key.Escape);
                        }
                    }
                    if(i==1599){
                        float cx=home.I+20,cz=home.J-48,heading=session.Rig.Heading;
                        session.Rig.Frame(cx,cz,50,heading);
                        var position=session.mapCamera.transform.position;
                        int orders=session.commander.Commands;
                        yield return Capture("A");
                        yield return Click(193,h-241);Check(miniMap.TacticalMapExpanded,"expand A");
                        yield return Capture("map-A");
                        yield return Tap(Key.Escape);Check(!miniMap.TacticalMapExpanded,"collapse A");
                        yield return Tap(Key.F5);Check(canvas.comparison==1,"mode B");
                        yield return Capture("B");
                        yield return Click(193,h-241);Check(miniMap.TacticalMapExpanded,"expand B");
                        yield return Capture("map-B");
                        yield return Tap(Key.Escape);
                        session.Rig.Frame(cx,cz,50,heading+1.2f);
                        yield return Capture("B-side");
                        session.Rig.Frame(0,0,62,heading);
                        yield return Capture("B-valley");
                        session.Rig.Frame(cx,cz,50,heading);
                        yield return Tap(Key.F5);Check(canvas.comparison==2,"mode C");
                        yield return Capture("C");
                        Check(Vector3.Distance(position,session.mapCamera.transform.position)<.001f&&recording.record.Tick==i+1&&orders==session.commander.Commands,"same camera, tick and AI");
                        yield return Tap(Key.F5);Check(canvas.comparison==0,"return A");
                        yield return Tap(Key.Home);
                    }
                }
            }
            Check(recording.record.Error==null&&recording.record.Tick>1600&&session.Game.Result!=0&&blasts>0,"full match including blasts");
            yield return Capture("end");

            string result=$"FIELD tick={recording.record.Tick} result={session.Game.Result} AI={session.commander.Route} commands={session.commander.Commands} explosions={blasts} record={recording.record.Filename} error={recording.record.Error}";
            // Validate the next deployment and a second recording without modifying
            // a real player's preference file or the completed match.
            var oldRecord=recording.record;
            restartMatch("38","plains");
            yield return end;
            Check(session.commander.Route==Doctrine.Engineering&&session.Game.Active==0&&session.Game.Result==0&&recording.record!=oldRecord&&recording.record.Tick==0,
                "new match consumes saved strategy");
            for(int i=0;i<30;i++){session.commander.Tick();session.Works.Tick();}
            var next=recording.record.Filename;
            recording.EndRecord("exit");
            var restart=Directory.CreateDirectory(Path.Combine(folder,"restart"));
            File.Move(next,Path.Combine(restart.FullName,Path.GetFileName(next)));
            result+=$" restart={session.commander.Route} passed={passed} failed={errors}";
            File.WriteAllText(Path.Combine(folder,"window.txt"),result);Debug.Log(result);
            Application.Quit(errors==0?0:3);
        }
    }
}
