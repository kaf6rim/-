using UnityEngine;

namespace Fogvale
{
    internal sealed class HudCanvas
    {
        internal GUIStyle fieldText;
        internal bool moreOpen,settingsOpen;
        internal float nextMap,messageUntil;
        internal Rect Notice(float w)=>new Rect(w*.5f-260,85,520,38);
        static Color RGB(int hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
        internal static readonly Color panel=RGB(0x17231d),line=RGB(0x536756),
            tile=RGB(0x2b3d32),ink=RGB(0xf0eedf),soft=RGB(0xcbd7bc),
            gold=RGB(0xdfc185),active=RGB(0x4c5036),shadow=RGB(0x0b1512),
            hot=RGB(0xf59877),mint=RGB(0x9fd1b3),rail=RGB(0x1f3028);
        internal System.Action<bool> strike;
        internal bool sound=true;
        internal string recordFault;
        internal float faultBottom;
        internal Rect readButton;
        internal float panelStart,opacity=1;
        internal float panelLight=>1-Mathf.SmoothStep(0,1,(Time.unscaledTime-panelStart)/.16f);
        Rect pressed;
        float pressedAt=-1;
        Texture2D plate;
        // Ten 12 by 12 stencils. The same glyph always identifies the same action.
        static readonly string[] marks={
            "0000000600f01f83fc7fefff9f973e61c000", // valley
            "0000f019839c77efff7fe3fc1f80f0060000", // ore
            "0000606f66f60602746fefff6f6264264000", // group
            "0601f82444226668018016664222441f8060", // reticle
            "0f0090090fff801b0db0db0d801fff000000", // depot
            "00600f01e03c0788f0de07c0380100000000", // tick
            "0600600f00f019819830c30c6067fefff000", // danger
            "00600f01f81f83e01c0380700e01c0380100", // dig
            "0000600601f81f83fc7fe6666667fe7fe000", // guard
            "0000600f01f83fc7fe6660003fc1f8060000", // rank
            "0000600f01f83fc7fe060060060060060000", // compass
            "00000031879efcf79e31800031879e318000", // tracks
        };
        internal void Symbol(int id,float x,float y,float size,Color tone){
            if(clicking)return;
            if(plate==null){
                plate=new Texture2D(12*marks.Length,12,TextureFormat.RGBA32,false){name="Command stencils",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[plate.width*12];
                for(int n=0;n<marks.Length;n++)
                for(int k=0;k<12;k++){
                    int bits=System.Convert.ToInt32(marks[n].Substring(k*3,3),16);
                    for(int j=0;j<12;j++)if((bits&(2048>>j))!=0)pixels[(11-k)*plate.width+n*12+j]=new Color32(255,255,255,255);
                }
                plate.SetPixels32(pixels);plate.Apply(false,true);
            }
            tone.a*=opacity;GUI.color=tone;
            GUI.DrawTextureWithTexCoords(new Rect(x,y,size,size),plate,new Rect((float)id/marks.Length,0,1f/marks.Length,1));
            GUI.color=Color.white;
        }
        internal void Release(){if(plate!=null)Object.Destroy(plate);}
        internal void Casing(Rect box,Color accent){
            if(clicking)return;
            Shade(new Rect(box.x-1,box.y-1,box.width+2,box.height+4),shadow);
            FrameBox(box,panel,line);
            Shade(new Rect(box.x+1,box.y+1,box.width-2,2),rail);
            Shade(new Rect(box.x+1,box.y,Mathf.Min(box.width-2,46+panelLight*74),3),accent);
            for(int i=0;i<3;i++)Shade(new Rect(box.xMax-9-i*6,box.y+5,3,3),line);
        }
        internal void Rail(float x,float y,float w,float ratio,Color tone){
            Shade(new Rect(x,y,w,4),shadow);
            Shade(new Rect(x,y,w*Mathf.Clamp01(ratio),3),tone);
        }
        internal readonly Vector2[] footprint=new Vector2[4];
        internal float HudScale=>Mathf.Clamp(Mathf.Min(Screen.width/1430f,Screen.height/900f),.5f,1.42f);
        // Input and paint use the same logical coordinates. Block the whole panel behind each control.
        internal bool clicking;
        internal Vector2 pointer;
        internal void Shade(Rect r,Color c){
            if(clicking)return;
            c.a*=opacity;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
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
            c.a*=opacity;fieldText.normal.textColor=c;GUI.Label(new Rect(x,y,w,h),label,fieldText);
        }
        internal bool ButtonAt(float x,float y,float w,float h,string label,bool on=false,bool flat=false,int fs=13){
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(pointer);
            if(clicking){
                if(!hover)return false;
                pressed=r;pressedAt=Time.unscaledTime;
                if(sound)strike?.Invoke(false);
                return true;
            }
            float down=pressed==r?1-Mathf.SmoothStep(0,1,(Time.unscaledTime-pressedAt)/.106f):0;
            var face=on?gold:hover?RGB(0x425947):flat?rail:tile;
            var edge=on?gold:hover?mint:flat?rail:line;
            float offset=Mathf.Round(2*down);
            Shade(r,shadow);
            FrameBox(new Rect(x,y+offset,w,h-2),Color.Lerp(face,on?ink:active,down),edge);
            if(!flat||hover||on)Shade(new Rect(x+1,y+1+offset,w-2,1),on?ink:Color.Lerp(face,soft,.18f));
            if(on||hover)Shade(new Rect(x+2,y+5+offset,3,h-12),on?panel:gold);
            Text(x+2,y+offset-1,w-4,h,label,on?shadow:flat&&!hover?soft:ink,
                fs==13&&h>=26&&label.Length*13<w-3?14:fs,on||hover,true);
            return false;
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
        internal static readonly Color mapShadow=shadow;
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
