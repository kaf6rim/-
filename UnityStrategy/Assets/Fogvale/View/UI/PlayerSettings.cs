using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class PlayerSettings
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        internal PlayerSettings(
            LaunchOptions options, HudCanvas canvas, BattleSession session, MapTools terrainTools,
            UnitOrders unitOrders){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
        }

        internal bool playerSettings {get;private set;}
        bool pausedBeforeSettings;
        float beforeHeading,beforePitch,draftHeading,draftPitch;
        Doctrine? draftStrategy;
        int sliderHeld,draftOpponents;
        string settingsWarning;
        Texture2D gear;
        internal void ResetPanel()=>playerSettings=false;
        internal void ReleaseGear(){if(gear!=null)UnityEngine.Object.Destroy(gear);}
        static readonly string[] strategyLabels={"经济优先","早期压制","侦察扩张","地形工程","装甲推进","航空突击"};

        internal static Rect GearRect(float w)=>new Rect(w-69,28,42,32);
        internal void DrawGear(float w){
            if(canvas.clicking)return;
            if(gear==null){
                // Eight teeth and a hollow hub. Avoid font-specific Unicode glyphs.
                gear=TacticalMap.ChartImage(64,"Settings cog");
                var pixels=new Color32[64*64];
                for(int i=0;i<pixels.Length;i++){
                    float x=i%64-31.5f,y=i/64-31.5f,r=x*x+y*y;
                    bool tooth=Mathf.Cos(8*Mathf.Atan2(y,x))>.04f;
                    pixels[i]=r>=95&&r<=(tooth?944:530)?Color.white:Color.clear;
                }
                gear.SetPixels32(pixels);gear.Apply(true,true);
            }
            var box=GearRect(w);
            bool hover=box.Contains(canvas.pointer);
            canvas.FrameBox(box,playerSettings?HudCanvas.gold:hover?HudCanvas.line:HudCanvas.tile,playerSettings?HudCanvas.gold:HudCanvas.line);
            GUI.color=playerSettings?HudCanvas.panel:hover?HudCanvas.gold:HudCanvas.ink;
            GUI.DrawTexture(new Rect(box.x+10,box.y+5,22,22),gear);
            GUI.color=Color.white;
        }
        internal void OpenPlayerSettings(){
            pausedBeforeSettings=session.paused;session.paused=true;
            canvas.settingsOpen=playerSettings=true;
            canvas.moreOpen=unitOrders.draggingBox=unitOrders.pointOrder=terrainTools.cursor.enabled=terrainTools.hovering=false;
            beforeHeading=draftHeading=session.Rig.HeadingDegrees;
            beforePitch=draftPitch=session.Rig.PitchDegrees;
            draftStrategy=options.opponent;draftOpponents=options.aiCount;
            sliderHeld=0;settingsWarning=null;
        }
        internal void ClosePlayerSettings(bool save){
            if(save){
                try{MapCamera.SaveViewSettings(draftHeading,draftPitch,draftStrategy,draftOpponents);}
                catch(System.Exception ex){
                    settingsWarning="保存失败，请检查设置目录是否可写";
                    Debug.LogWarning($"Could not save RTSView.json. {ex.Message}");
                    return;
                }
                // Deploy consumes this on NewWorld. Never replace the live commander.
                options.opponent=draftStrategy;options.aiCount=draftOpponents;
            }else session.Rig.PreviewView(beforeHeading,beforePitch);
            sliderHeld=0;playerSettings=canvas.settingsOpen=false;session.paused=pausedBeforeSettings;
        }

        internal static Rect PlayerPanel(float w,float h)=>new Rect(w-474,Mathf.Clamp(h-490,12,84),458,474);
        static Rect ViewTrack(Rect panel,int which)=>new Rect(panel.x+80,panel.y+(which==1?125:203)-17,290,34);
        void EditAngle(int which,float degrees){
            if(which==1)draftHeading=Mathf.Repeat(degrees,360);
            else draftPitch=Mathf.Clamp(degrees,25,80);
            session.Rig.PreviewView(draftHeading,draftPitch);
        }
        internal void ReadPlayerSettings(Keyboard k,Mouse m){
            if(k.escapeKey.wasPressedThisFrame){ClosePlayerSettings(false);return;}
            canvas.pointer=new Vector2(m.position.x.ReadValue(),Screen.height-m.position.y.ReadValue())/canvas.HudScale;
            float w=Screen.width/canvas.HudScale,h=Screen.height/canvas.HudScale;
            if(m.leftButton.wasPressedThisFrame){
                canvas.clicking=true;
                try{DrawPlayerSettings(w,h);}finally{canvas.clicking=false;}
            }
            if(!m.leftButton.isPressed)sliderHeld=0;
            if(sliderHeld==0)return;
            var track=ViewTrack(PlayerPanel(w,h),sliderHeld);
            float t=Mathf.InverseLerp(track.x,track.xMax,canvas.pointer.x);
            EditAngle(sliderHeld,Mathf.Round(10*(sliderHeld==1?t*359.9f:Mathf.Lerp(25,80,t)))*.1f);
        }

        internal void DrawPlayerSettings(float w,float h){
            var box=PlayerPanel(w,h);
            float x=box.x,y=box.y;
            canvas.Casing(box,HudCanvas.gold);
            canvas.Shade(new Rect(x+12,y+15,4,28),HudCanvas.gold);
            canvas.Text(x+25,y+8,126,40,"对局设置",HudCanvas.ink,20,true);
            canvas.Text(x+151,y+9,224,36,"已暂停    /    Esc 取消更改",HudCanvas.soft,13,false,true);
            if(canvas.ButtonAt(x+385,y+15,38,32,"×",false,false,19)){ClosePlayerSettings(false);return;}

            void Section(float top,string number,string title,string note){
                canvas.Shade(new Rect(x+12,top,434,26),HudCanvas.tile);
                canvas.Shade(new Rect(x+12,top,37,26),HudCanvas.line);
                canvas.Text(x+12,top,37,26,number,HudCanvas.ink,13,true,true);
                canvas.Text(x+60,top,178,26,title,HudCanvas.ink,14,true);
                canvas.Text(x+243,top,197,26,note,HudCanvas.soft,13,false,true);
            }
            Section(y+52,"01","战场视角","即时预览  /  加减微调 1°");
            void Slider(int which,string label,string reference,float value,float t){
                var track=ViewTrack(box,which);
                float cy=track.center.y;
                canvas.Text(x+25,cy-47,66,29,label,HudCanvas.ink,14,true);
                canvas.Text(x+93,cy-47,240,29,reference,HudCanvas.soft);
                canvas.Text(x+338,cy-47,84,29,$"{value:F1}°",HudCanvas.gold,17,true,true);
                if(canvas.ButtonAt(x+25,cy-16,38,32,"−",false,false,17))EditAngle(which,value-1);
                if(canvas.ButtonAt(x+385,cy-16,38,32,"+",false,false,17))EditAngle(which,value+1);
                if(canvas.clicking&&track.Contains(canvas.pointer))sliderHeld=which;
                float stop=track.width*t;
                // One short tick every 15 degrees of heading or 5 degrees of pitch.
                int count=which==1?24:11;
                for(int i=0;i<=count;i++){
                    bool major=i==0||i==count||i%(which==1?6:5)==0;
                    canvas.Shade(new Rect(track.x+track.width*i/count,cy+4,1,major?7:4),major?HudCanvas.soft:HudCanvas.line);
                }
                canvas.Shade(new Rect(track.x,cy-2,track.width,4),HudCanvas.line);
                canvas.Shade(new Rect(track.x,cy-2,stop,4),HudCanvas.gold);
                canvas.FrameBox(new Rect(track.x+stop-7,cy-10,14,20),sliderHeld==which||track.Contains(canvas.pointer)?HudCanvas.ink:HudCanvas.gold,HudCanvas.panel);
                canvas.Shade(new Rect(track.x+stop-1,cy-5,2,10),HudCanvas.panel);
            }
            Slider(1,"水平角","从 +Z 向 +X 旋转    0° – 359.9°",draftHeading,draftHeading/360);
            Slider(2,"俯角","从水平面向下    25° – 80°",draftPitch,Mathf.InverseLerp(25,80,draftPitch));
            Section(y+249,"02","首个电脑策略","保存后下局生效");
            for(int i=0;i<strategyLabels.Length;i++){
                if(canvas.ButtonAt(x+25+i%3*138,y+288+i/3*42,128,34,strategyLabels[i],draftStrategy==(Doctrine)i))
                    draftStrategy=(Doctrine)i;
            }
            canvas.Text(x+25,y+374,210,34,$"独立对手  {draftOpponents}    /    轮换策略",HudCanvas.ink,14);
            for(int i=1;i<=LaunchOptions.MaxBots;i++)if(canvas.ButtonAt(x+232+(i-1)*38,y+375,34,30,i.ToString(),draftOpponents==i))draftOpponents=i;
            canvas.Shade(new Rect(x+12,y+411,434,1),HudCanvas.line);
            if(canvas.ButtonAt(x+25,y+419,122,38,"恢复默认")){
                var initial=MapCamera.FactorySettings;
                draftOpponents=initial.aiCount;draftHeading=initial.headingFromPositiveZDegrees;draftPitch=initial.pitchDegrees;
                draftStrategy=System.Enum.TryParse<Doctrine>(initial.aiStrategy,true,out var ai)?ai:(Doctrine?)null;
                session.Rig.PreviewView(draftHeading,draftPitch);
            }
            if(canvas.ButtonAt(x+216,y+419,92,38,"取消"))ClosePlayerSettings(false);
            if(canvas.ButtonAt(x+326,y+419,98,38,"保存",true))ClosePlayerSettings(true);
            if(settingsWarning!=null){
                canvas.FrameBox(new Rect(x+12,y+7,364,41),HudCanvas.panel,HudCanvas.gold);
                canvas.Text(x+12,y+7,364,41,settingsWarning,HudCanvas.gold,15,true,true);
            }
        }
    }
}
