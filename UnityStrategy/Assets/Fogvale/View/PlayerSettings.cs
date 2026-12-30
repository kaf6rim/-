using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        bool playerSettings,pausedBeforeSettings;
        float beforeHeading,beforePitch,draftHeading,draftPitch;
        Doctrine? draftStrategy;
        int sliderHeld,draftOpponents;
        string settingsWarning;
        Texture2D gear;
        static readonly string[] strategyLabels={"经济优先","早期压制","侦察扩张","地形工程","装甲推进","航空突击"};

        static Rect GearRect(float w)=>new Rect(w-69,28,42,32);
        void DrawGear(float w){
            if(clicking)return;
            if(gear==null){
                // Eight teeth and a hollow hub. Avoid font-specific Unicode glyphs.
                gear=ChartImage(64,"Settings cog");
                var pixels=new Color32[64*64];
                for(int i=0;i<pixels.Length;i++){
                    float x=i%64-31.5f,y=i/64-31.5f,r=x*x+y*y;
                    bool tooth=Mathf.Cos(8*Mathf.Atan2(y,x))>.04f;
                    pixels[i]=r>=95&&r<=(tooth?944:530)?Color.white:Color.clear;
                }
                gear.SetPixels32(pixels);gear.Apply(true,true);
            }
            var box=GearRect(w);
            bool hover=box.Contains(pointer);
            FrameBox(box,playerSettings?gold:hover?line:tile,playerSettings?gold:line);
            GUI.color=playerSettings?panel:hover?gold:ink;
            GUI.DrawTexture(new Rect(box.x+10,box.y+5,22,22),gear);
            GUI.color=Color.white;
        }
        void OpenPlayerSettings(){
            pausedBeforeSettings=paused;paused=true;
            settingsOpen=playerSettings=true;
            moreOpen=draggingBox=pointOrder=cursor.enabled=hovering=false;
            beforeHeading=draftHeading=Rig.HeadingDegrees;
            beforePitch=draftPitch=Rig.PitchDegrees;
            draftStrategy=opponent;draftOpponents=aiCount;
            sliderHeld=0;settingsWarning=null;
        }
        void ClosePlayerSettings(bool save){
            if(save){
                try{MapCamera.SaveViewSettings(draftHeading,draftPitch,draftStrategy,draftOpponents);}
                catch(System.Exception ex){
                    settingsWarning="保存失败，请检查设置目录是否可写";
                    Debug.LogWarning($"Could not save RTSView.json. {ex.Message}");
                    return;
                }
                // Deploy consumes this on NewWorld. Never replace the live commander.
                opponent=draftStrategy;aiCount=draftOpponents;
            }else Rig.PreviewView(beforeHeading,beforePitch);
            sliderHeld=0;playerSettings=settingsOpen=false;paused=pausedBeforeSettings;
        }

        static Rect PlayerPanel(float w,float h)=>new Rect(w-474,Mathf.Clamp(h-490,12,84),458,474);
        static Rect ViewTrack(Rect panel,int which)=>new Rect(panel.x+80,panel.y+(which==1?125:203)-17,290,34);
        void EditAngle(int which,float degrees){
            if(which==1)draftHeading=Mathf.Repeat(degrees,360);
            else draftPitch=Mathf.Clamp(degrees,25,80);
            Rig.PreviewView(draftHeading,draftPitch);
        }
        void ReadPlayerSettings(Keyboard k,Mouse m){
            if(k.escapeKey.wasPressedThisFrame){ClosePlayerSettings(false);return;}
            pointer=new Vector2(m.position.x.ReadValue(),Screen.height-m.position.y.ReadValue())/HudScale;
            float w=Screen.width/HudScale,h=Screen.height/HudScale;
            if(m.leftButton.wasPressedThisFrame){
                clicking=true;
                try{DrawPlayerSettings(w,h);}finally{clicking=false;}
            }
            if(!m.leftButton.isPressed)sliderHeld=0;
            if(sliderHeld==0)return;
            var track=ViewTrack(PlayerPanel(w,h),sliderHeld);
            float t=Mathf.InverseLerp(track.x,track.xMax,pointer.x);
            EditAngle(sliderHeld,Mathf.Round(10*(sliderHeld==1?t*359.9f:Mathf.Lerp(25,80,t)))*.1f);
        }

        void DrawPlayerSettings(float w,float h){
            var box=PlayerPanel(w,h);
            float x=box.x,y=box.y;
            FrameBox(new Rect(x-3,y-3,box.width+6,box.height+6),mapShadow,mapShadow);
            FrameBox(box,panel,line);
            Text(x+25,y+11,202,40,"对局设置",ink,20,true);
            Text(x+288,y+15,91,32,"对局已暂停",friendlyInk,13,false,true);
            if(ButtonAt(x+385,y+15,38,32,"×",false,false,19)){ClosePlayerSettings(false);return;}
            Shade(new Rect(x+25,y+60,399,1),line);

            void Slider(int which,string label,float value,float t){
                var track=ViewTrack(box,which);
                float cy=track.center.y;
                Text(x+25,cy-50,292,30,label,soft,14,true);
                Text(x+338,cy-51,84,30,$"{value:F1}°",gold,17,true,true);
                if(ButtonAt(x+25,cy-16,38,32,"−",false,false,17))EditAngle(which,value-1);
                if(ButtonAt(x+385,cy-16,38,32,"+",false,false,17))EditAngle(which,value+1);
                if(clicking&&track.Contains(pointer))sliderHeld=which;
                float stop=track.width*t;
                Shade(new Rect(track.x,cy-2,track.width,4),line);
                Shade(new Rect(track.x,cy-2,stop,4),gold);
                FrameBox(new Rect(track.x+stop-6,cy-10,12,20),sliderHeld==which?ink:gold,panel);
            }
            Slider(1,"水平角    从 +Z 向 +X 旋转",draftHeading,draftHeading/360);
            Slider(2,"俯角    从水平面向下",draftPitch,Mathf.InverseLerp(25,80,draftPitch));
            Shade(new Rect(x+25,y+236,399,1),line);
            Text(x+25,y+245,130,32,"首个电脑策略",ink,16,true);
            Text(x+264,y+245,160,32,"保存后下局生效",friendlyInk,13,false,true);
            for(int i=0;i<strategyLabels.Length;i++){
                if(ButtonAt(x+25+i%3*138,y+288+i/3*42,128,34,strategyLabels[i],draftStrategy==(Doctrine)i))
                    draftStrategy=(Doctrine)i;
            }
            Text(x+25,y+374,210,34,settingsWarning??$"独立对手  {draftOpponents}    ·    轮换策略",settingsWarning==null?ink:enemyInk,14);
            for(int i=1;i<=MaxBots;i++)if(ButtonAt(x+232+(i-1)*38,y+375,34,30,i.ToString(),draftOpponents==i))draftOpponents=i;
            if(ButtonAt(x+25,y+419,122,38,"恢复默认")){
                var initial=MapCamera.FactorySettings;
                draftOpponents=initial.aiCount;draftHeading=initial.headingFromPositiveZDegrees;draftPitch=initial.pitchDegrees;
                draftStrategy=System.Enum.TryParse<Doctrine>(initial.aiStrategy,true,out var ai)?ai:(Doctrine?)null;
                Rig.PreviewView(draftHeading,draftPitch);
            }
            if(ButtonAt(x+216,y+419,92,38,"取消"))ClosePlayerSettings(false);
            if(ButtonAt(x+326,y+419,98,38,"保存",true))ClosePlayerSettings(true);
        }
    }
}
