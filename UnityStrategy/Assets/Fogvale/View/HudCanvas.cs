using UnityEngine;

namespace Fogvale
{
    internal sealed class HudCanvas
    {
        internal GUIStyle fieldText;
        internal bool moreOpen,settingsOpen;
        internal float nextMap;
        internal static readonly Color panel=new Color(.066f,.142f,.122f,.973f),line=new Color(.237f,.318f,.276f),
            tile=new Color(.113f,.185f,.157f),ink=new Color(.917f,.929f,.866f),soft=new Color(.721f,.78f,.708f),
            gold=new Color(.97f,.812f,.501f),active=new Color(.245f,.265f,.159f);
        internal readonly Vector2[] footprint=new Vector2[4];
        internal float HudScale=>Mathf.Clamp(Mathf.Min(Screen.width/1430f,Screen.height/900f),.5f,1.42f);
        // Input and paint use the same logical coordinates. Block the whole panel behind each control.
        internal bool clicking;
        internal Vector2 pointer;
        internal void Shade(Rect r,Color c){
            if(clicking)return;
            GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
        }
        internal void FrameBox(Rect r,Color c,Color border){
            if(clicking)return;
            Shade(new Rect(r.x+1,r.y,r.width-2,r.height),border);
            Shade(new Rect(r.x,r.y+1,r.width,r.height-2),border);
            Shade(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),c);
        }
        internal void Text(float x,float y,float w,float h,string label,Color c,int fs=13,bool bold=false,bool center=false){
            if(clicking)return;
            fieldText.fontSize=fs;fieldText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            fieldText.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            fieldText.normal.textColor=c;GUI.Label(new Rect(x,y,w,h),label,fieldText);
        }
        internal bool ButtonAt(float x,float y,float w,float h,string label,bool on=false,bool flat=false,int fs=13){
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(pointer);
            if(clicking)return hover;
            if(on||hover||!flat)FrameBox(r,on?gold:hover?line:tile,on?gold:line);
            Text(x,y,w,h,label,on?panel:ink,fs,on,true);return false;
        }
        internal void Stroke(Vector2 a,Vector2 b,float weight,Color c,float limit=197){
            // Clip the mini-map frustum in local coordinates before plotting.
            var d=b-a;float lo=0,hi=1;
            bool Trim(float p,float q){
                if(Mathf.Abs(p)<.0001f)return q>=0;
                if(p<0)lo=Mathf.Max(lo,q/p);else hi=Mathf.Min(hi,q/p);
                return lo<=hi;
            }
            if(!Trim(-d.x,a.x)||!Trim(d.x,limit-a.x)||!Trim(-d.y,a.y)||!Trim(d.y,limit-a.y))return;
            float ticks=Mathf.Max(1,Mathf.Ceil((hi-lo)*Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y))/1.4f));
            for(int j=0;j<=ticks;j++){
                var p=a+d*Mathf.Lerp(lo,hi,j/ticks);
                Shade(new Rect(p.x,p.y,weight+.5f,weight+.5f),c);
            }
        }
        internal bool hidden;
        internal GUIStyle hud,caption;
        internal int comparison{get=>ReconDisplay.Mode;set=>ReconDisplay.Mode=value;}
        internal GUIStyle buttons;
        internal static readonly Color enemyInk=Livery.ColorFor(1),friendlyInk=Livery.ColorFor(0);
        internal static readonly Color oreColor=new Color(1,.68f,.14f);
        internal static readonly Color mapShadow=new Color(.035f,.073f,.085f,.97f);
        internal void EnsureFont(){
            if(hud==null){
                var font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},18);
                hud=new GUIStyle(GUI.skin.label){font=font,fontSize=16,alignment=TextAnchor.MiddleLeft};
                buttons=new GUIStyle(GUI.skin.button){font=font,fontSize=14};
                caption=new GUIStyle(hud){fontSize=14};
                caption.normal.textColor=new Color(.8f,.87f,.86f);
            }
        }
        internal static void Panel(float x,float y,float w,float h){
                GUI.color=new Color(.035f,.087f,.092f,.89f);
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=Color.white;
            }
    }
}
