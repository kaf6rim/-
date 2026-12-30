using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        Texture2D icons,mini;
        Color32[] relief;
        GUIStyle fieldText;
        bool moreOpen,settingsOpen;
        long mapRevision;float nextMap;
        int draftLand,draftSize,draftRange,launchCount;
        string draftSeed;
        static readonly Color panel=new Color(.066f,.142f,.122f,.973f),line=new Color(.237f,.318f,.276f),
            tile=new Color(.113f,.185f,.157f),ink=new Color(.917f,.929f,.866f),soft=new Color(.721f,.78f,.708f),
            gold=new Color(.97f,.812f,.501f),active=new Color(.245f,.265f,.159f);
        static readonly string[] unitNames={"工程兵","侦察车","装甲车","坦克","工程车","侦察机","轰炸机","机枪","阵地炮"};
        static readonly string[] actions={"挖掘","填筑","架桥","坡道","隧道","爆炸"};
        static readonly ProjectKind[] kinds={ProjectKind.Dig,ProjectKind.Fill,ProjectKind.Bridge,ProjectKind.Ramp,ProjectKind.Tunnel};
        static readonly string[] north={"↑","↗","→","↘","↓","↙","←","↖"};
        readonly int[] counts=new int[9];
        readonly bool[] pickedType=new bool[9];
        readonly Vector2[] footprint=new Vector2[4];
        float HudScale=>Mathf.Clamp(Mathf.Min(Screen.width/1430f,Screen.height/900f),.5f,1.42f);
        void ResetFront(){
            icons=Resources.Load<Texture2D>("FieldIcons");
            if(rules)ResetTacticalMap();
            else{
                if(mini==null)mini=new Texture2D(256,256,TextureFormat.RGBA32,false){name="Tactical map",wrapMode=TextureWrapMode.Clamp};
                relief??=new Color32[256*256];nextMap=0;
            }
            Array.Clear(commandGroups,0,9);Array.Clear(counts,0,9);
            if(!rules)foreach(var u in Troops.Units)counts[Array.IndexOf(Roster.All,u.Spec)]++;
            LeaveMode();moreOpen=settingsOpen=playerSettings=false;
            if(!rules)DrawTerrainMap();
        }
        void ReleaseFront(){if(mini!=null)Destroy(mini);if(gear!=null)Destroy(gear);ReleaseTacticalMap();}
        void DrawTerrainMap(){
            if(rules){chartSide=-1;return;} // refresh after the active side's observed terrain is ready
            mapRevision=World.Revision;nextMap=Time.unscaledTime+1;
            for(int v=0;v<256;v++)for(int u=0;u<256;u++){
                int x=World.MinXZ+u*World.Size/256,z=World.MinXZ+v*World.Size/256;
                var c=World.Original(x,z);
                float y=(float)World.Top(x,z),height=Mathf.Clamp01(y/200f);
                var color=Color.Lerp(new Color(.54f,.696f,.417f),new Color(.158f,.339f,.212f),c.Forest/255f);
                if(c.Skin==Block.Gravel||c.Skin==Block.Stone)color=Color.Lerp(new Color(.54f,.503f,.473f),new Color(.838f,.8f,.734f),height);
                if(c.Skin==Block.Sand)color=new Color(.695f,.66f,.45f);
                if(Troops.Scene.Roads[(z-World.MinXZ)*World.Size+x-World.MinXZ]>45)color=gold;
                else if(World.WaterTop(x,z)>y)color=new Color(.204f,.413f,.536f);
                else color*=Mathf.Clamp(1+(y-(float)World.Top(Mathf.Max(World.MinXZ,x-2),z))*.034f,.73f,1.22f);
                color.a=1;relief[(255-v)*256+u]=color;
            }
            mini.SetPixels32(relief);mini.Apply(false,false);
        }
        void OpenMap(){
            draftSeed=seed;launchCount=aiCount;draftLand=Array.IndexOf(terrains,landscape);draftSize=size;draftRange=Array.IndexOf(ranges,heightRange);
            settingsOpen=true;moreOpen=false;draggingBox=pointOrder=false;
        }
        void DrawSettings(float w,float h){
            Shade(new Rect(0,0,w,h),new Color(0,0,0,.38f));
            var bounds=new Rect(w*.5f-220,h*.5f-165,440,330);
            FrameBox(bounds,panel,line);
            GUI.BeginGroup(bounds);
            Text(22,12,370,35,"生成战区",gold,19,true);
            Text(22,49,384,26,"确认后结束当前局    ·    独立对抗",soft);
            Text(22,88,95,30,"地图种子",ink);
            draftSeed=GUI.TextField(new Rect(123,88,180,30),draftSeed,20,GUI.skin.textField);
            if(GUI.Button(new Rect(311,88,103,30),"随机",buttons))draftSeed=BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0).ToString();
            if(GUI.Button(new Rect(22,130,392,32),"地貌     "+names[draftLand]+"    >",buttons))draftLand=(draftLand+1)%5;
            if(GUI.Button(new Rect(22,170,190,32),"地图   "+draftSize+" m     >",buttons))draftSize=draftSize==512?1024:512;
            if(GUI.Button(new Rect(221,170,193,32),"高程   "+ranges[draftRange]+" m     >",buttons))draftRange=(draftRange+1)%4;
            Text(22,210,96,30,"电脑数量",ink);
            for(int i=1;i<=MaxBots;i++)if(GUI.Button(new Rect(123+(i-1)*57,210,51,30),launchCount==i?"• "+i:i.ToString(),buttons))launchCount=i;
            Text(22,240,404,23,launchCount>3?"四个及以上对手将启用 1024 米地图":"策略在齿轮设置中更改",soft,13);
            if(GUI.Button(new Rect(22,266,185,38),"取消",buttons))settingsOpen=false;
            GUI.enabled=long.TryParse(draftSeed,out var value);
            if(GUI.Button(new Rect(219,266,195,38),"生成战区",buttons)){
                aiCount=launchCount;seed=value.ToString();size=draftSize;landscape=terrains[draftLand];heightRange=ranges[draftRange];
                settingsOpen=false;NewWorld();
            }
            GUI.enabled=true;GUI.EndGroup();
        }
        // Input and paint use the same logical coordinates. Block the whole panel behind each control.
        bool clicking;Vector2 pointer;
        bool HudPointer(Mouse m){
            pointer=new Vector2(m.position.x.ReadValue(),Screen.height-m.position.y.ReadValue())/HudScale;
            float w=Screen.width/HudScale,h=Screen.height/HudScale;
            if(rules){
                if(TacticalPointer(m,w,h))return true;
                if(fieldBuild&&GearRect(w).Contains(pointer)){
                    if(m.leftButton.wasPressedThisFrame)OpenPlayerSettings();
                    return true;
                }
                if(comparison!=0)return false;
            }
            var map=new Rect(26,h-225,198,198);
            if(!rules&&map.Contains(pointer)&&(m.leftButton.isPressed||m.rightButton.wasPressedThisFrame)){
                float x=World.MinXZ+(pointer.x-map.x)/map.width*(World.Size-1),z=World.MinXZ+(pointer.y-map.y)/map.height*(World.Size-1);
                if(m.leftButton.isPressed)Rig.Frame(x,z,Rig.Span,Rig.Heading);
                else if(selection.Count!=0){
                    int i=Mathf.RoundToInt(x),j=Mathf.RoundToInt(z);
                    feedback=Troops.MoveGroup(selection,new Place(i,World.Top(i,j),j))+" 个单位已接令";
                }
                return true;
            }
            bool over=rules&&((!projects&&!compact&&RuleBounds(w).Contains(pointer)||new Rect(w-145,84,129,30).Contains(pointer))||new Rect(246,h-201,w-262,45).Contains(pointer))||new Rect(16,16,w-32,56).Contains(pointer)||new Rect(w-244,83,228,38).Contains(pointer)||
                new Rect(16,h-259,219,243).Contains(pointer)||new Rect(246,h-166,w-262,150).Contains(pointer)||
                projects&&WorkBounds(w).Contains(pointer)||moreOpen&&new Rect(w-237,76,221,254).Contains(pointer);
            if(m.leftButton.wasPressedThisFrame){
                if(over){clicking=true;LayoutField(w,h);clicking=false;}
                else if(moreOpen){moreOpen=false;return true;}
            }
            return over;
        }
        void Shade(Rect r,Color c){
            if(clicking)return;
            GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
        }
        void FrameBox(Rect r,Color c,Color border){
            if(clicking)return;
            Shade(new Rect(r.x+1,r.y,r.width-2,r.height),border);
            Shade(new Rect(r.x,r.y+1,r.width,r.height-2),border);
            Shade(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),c);
        }
        void Text(float x,float y,float w,float h,string label,Color c,int fs=13,bool bold=false,bool center=false){
            if(clicking)return;
            fieldText.fontSize=fs;fieldText.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            fieldText.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            fieldText.normal.textColor=c;GUI.Label(new Rect(x,y,w,h),label,fieldText);
        }
        void Icon(int n,float x,float y,float s,Color c){
            if(clicking)return;
            GUI.color=c;GUI.DrawTextureWithTexCoords(new Rect(x,y,s,s),icons,new Rect(n/16f,0,1/16f,1));GUI.color=Color.white;
        }
        bool ButtonAt(float x,float y,float w,float h,string label,bool on=false,bool flat=false,int fs=13){
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(pointer);
            if(clicking)return hover;
            if(on||hover||!flat)FrameBox(r,on?gold:hover?line:tile,on?gold:line);
            Text(x,y,w,h,label,on?panel:ink,fs,on,true);return false;
        }
        void Stroke(Vector2 a,Vector2 b,float weight,Color c,float limit=197){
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
        void MapPanel(float h){
            if(clicking)return;
            if(rules){
                if(!TacticalMapExpanded)DrawTacticalMap(Screen.width/HudScale,h);
                return;
            }
            if(World.Revision!=mapRevision&&Time.unscaledTime>nextMap)DrawTerrainMap();
            FrameBox(new Rect(16,h-259,219,243),panel,line);
            Text(26,h-257,130,31,"战术地图",ink,13,true);Text(170,h-257,60,31,World.Size+" m",soft);
            Rect map=new Rect(26,h-225,198,198);GUI.DrawTexture(map,mini);
            GUI.BeginGroup(map);
            Vector2 Point(float x,float z)=>new Vector2(x-World.MinXZ,z-World.MinXZ)*(198f/World.Size);
            foreach(var u in Troops.Units){
                Vector2 p=Point((float)u.Position.X,(float)u.Position.Z);
                Shade(new Rect(p.x-2,p.y-2,4,4),selection.Contains(u)?Color.white:gold);
            }
            for(int i=0;i<4;i++){
                var ray=mapCamera.ViewportPointToRay(new Vector3(i==1||i==2?1:0,i>=2?1:0,0));
                Vector3 p=ray.GetPoint((Rig.Focus.y-ray.origin.y)/ray.direction.y);
                footprint[i]=Point(p.x,p.z);
            }
            for(int i=0;i<4;i++)Stroke(footprint[i],footprint[(i+1)%4],1.2f,ink);
            GUI.EndGroup();
        }
        void FrontOverlay(){
            if(Event.current.type!=EventType.Repaint&&(!settingsOpen||playerSettings))return;
            fieldText??=new GUIStyle(hud){clipping=TextClipping.Clip,padding=new RectOffset(),wordWrap=false};
            if(draggingBox&&comparison==0&&Mouse.current!=null){
                var rect=Box(leftStart,Mouse.current.position.ReadValue());rect.y=Screen.height-rect.yMax;
                Shade(rect,new Color(.49f,.73f,.56f,.21f));
                Shade(new Rect(rect.x,rect.y,rect.width,1),gold);Shade(new Rect(rect.x,rect.yMax,rect.width,1),gold);
                Shade(new Rect(rect.x,rect.y,1,rect.height),gold);Shade(new Rect(rect.xMax,rect.y,1,rect.height),gold);
            }
            float s=HudScale,w=Screen.width/s,h=Screen.height/s;
            var save=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            LayoutField(w,h);
            if(rules&&TacticalMapExpanded)DrawTacticalMap(w,h);
            if(playerSettings)DrawPlayerSettings(w,h);
            else if(settingsOpen)DrawSettings(w,h);
            GUI.matrix=save;
        }
    }
}
