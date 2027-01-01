using UnityEngine;

namespace Fogvale
{
    internal sealed class HudCanvas
    {
        internal GUIStyle fieldText;
        internal bool moreOpen,settingsOpen;
        internal float nextMap,messageUntil;
        internal bool profileHud;
        internal long hudTicks;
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
        // A 5×7 point-sampled readout. Keep Chinese labels in the system fallback
        // font so the terminal never drops CJK glyphs on a different installation.
        Texture2D readout;
        static readonly string[] numerals={
            "0E11131519110E","040C040404040E","0E11010204081F","1E01010E01011E",
            "02060A121F0202","1F101E0101110E","0608101E11110E","1F010204080808",
            "0E11110E11110E","0E11110F01020C","00040400040400"
        };
        internal void Digits(float x,float y,string text,Color tone){
            if(clicking)return;
            if(readout==null){
                readout=new Texture2D(55,7,TextureFormat.RGBA32,false){name="Field clock",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[55*7];
                for(int n=0;n<numerals.Length;n++)
                for(int k=0;k<7;k++){
                    int row=System.Convert.ToInt32(numerals[n].Substring(k*2,2),16);
                    for(int i=0;i<5;i++)if((row&(16>>i))!=0)pixels[(6-k)*55+n*5+i]=new Color32(255,255,255,255);
                }
                readout.SetPixels32(pixels);readout.Apply(false,true);
            }
            GUI.color=tone;
            foreach(char digit in text){
                int index=digit==':'?10:digit-'0';
                GUI.DrawTextureWithTexCoords(new Rect(x,y,10,14),readout,new Rect(index/11f,0,1f/11f,1));
                x+=13;
            }
            GUI.color=Color.white;
        }
        Texture2D pulseMask;
        internal void Pulse(Vector2 at,Color tint,float power,float phase,bool focus){
            if(pulseMask==null){
                const int n=64;
                var pixels=new Color32[n*n*2];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),new Vector2(32,32));
                    pixels[y*n*2+x]=new Color(1,1,1,Mathf.Clamp01(30-d));
                    pixels[y*n*2+x+n]=new Color(1,1,1,Mathf.Clamp01(2-Mathf.Abs(d-28)));
                }
                pulseMask=new Texture2D(n*2,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                pulseMask.SetPixels32(pixels);pulseMask.Apply(false,true);
            }
            void Dot(float r,Color color,bool ring=false){
                GUI.color=color;
                GUI.DrawTextureWithTexCoords(new Rect(at.x-r,at.y-r,2*r,2*r),pulseMask,new Rect(ring?.5f:0,0,.5f,1));
            }
            Color old=GUI.color;
            float alpha=Mathf.Sqrt(power);
            for(int i=0;i<2;i++){
                float t=Mathf.Repeat(phase+i*.5f,1);
                Dot(9+18*t,new Color(tint.r,tint.g,tint.b,(1-t)*alpha),true);
            }
            float size=(focus?10:8)+Mathf.Sin(phase*Mathf.PI*2);
            Dot(size+2,new Color(shadow.r,shadow.g,shadow.b,alpha));
            tint.a=alpha;Dot(size,tint);Dot(size*.4f,new Color(1,1,1,alpha));
            GUI.color=old;
        }
        internal void Release(){
            if(pulseMask!=null)Object.Destroy(pulseMask);
            if(plate!=null)Object.Destroy(plate);
            if(readout!=null)Object.Destroy(readout);
        }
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
        // Window tests click the last visible controls using real mouse events.
        readonly System.Collections.Generic.List<(string label,Rect rect)> controls=
            LaunchOptions.Arg("-fvMissionCheck",null)==null?null:new System.Collections.Generic.List<(string,Rect)>();
        internal void BeginControls(){if(!clicking)controls?.Clear();}
        internal void RegisterControl(string label,Rect rect){
            if(!clicking)controls?.Add((label,rect));
        }
        internal Rect FindControl(string prefix,int match=0){
            if(controls!=null)foreach(var item in controls)
                if(item.label.StartsWith(prefix,System.StringComparison.Ordinal)&&match--==0)return item.rect;
            return Rect.zero;
        }
        // Rotate around the logical origin, then apply the full parent HUD transform.
        internal void Segment(Vector2 a,Vector2 b,Color c,float weight=2,bool dotted=false){
            if(clicking)return;
            var d=b-a;float length=d.magnitude;
            if(length<.1f)return;
            var old=GUI.matrix;
            GUI.matrix=old*Matrix4x4.TRS(a,Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
            if(!dotted)Shade(new Rect(0,-weight*.5f,length,weight),c);
            else{
                int count=Mathf.Clamp(Mathf.CeilToInt(length/13),1,44);
                for(int i=0;i<count;i++){
                    float x=length*i/count;
                    Shade(new Rect(x,-weight*.5f,length/count*.59f,weight),c);
                }
            }
            GUI.matrix=old;
        }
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
        internal bool ButtonAt(float x,float y,float w,float h,string label,bool on=false,bool flat=false,int fs=13,bool muted=false){
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(pointer);
            if(clicking){
                if(!hover)return false;
                pressed=r;pressedAt=Time.unscaledTime;
                if(sound)strike?.Invoke(false);
                return true;
            }
            float down=pressed==r?1-Mathf.SmoothStep(0,1,(Time.unscaledTime-pressedAt)/.106f):0;
            RegisterControl(label,r);
            var face=muted?RGB(0x364039):on?gold:hover?RGB(0x425947):flat?rail:tile;
            var edge=muted?RGB(0x576158):on?gold:hover?mint:flat?rail:line;
            float offset=Mathf.Round(2*down);
            Shade(r,shadow);
            FrameBox(new Rect(x,y+offset,w,h-2),Color.Lerp(face,on?ink:active,down),edge);
            if(!flat||hover||on)Shade(new Rect(x+1,y+1+offset,w-2,1),on?ink:Color.Lerp(face,soft,.18f));
            if(on||hover)Shade(new Rect(x+2,y+5+offset,3,h-12),on?panel:gold);
            Text(x+2,y+offset-1,w-4,h,label,muted?RGB(0xd3d6d1):on?shadow:flat&&!hover?soft:ink,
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
