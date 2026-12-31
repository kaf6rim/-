using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class FieldHud
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly PlayerSettings preferences;
        readonly SquadOrders squads;
        readonly TacticalMap miniMap;
        readonly System.Action restartMatch;
        internal FieldHud(
            LaunchOptions options, HudCanvas canvas, BattleSession session, UnitOrders unitOrders,
            ProjectControls worksUI, PlayerSettings preferences, SquadOrders squads, TacticalMap miniMap,
            System.Action restartMatch){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.preferences=preferences;
            this.squads=squads;
            this.miniMap=miniMap;
            this.restartMatch=restartMatch;
        }
        // Hit testing and painting must execute the same layout.
        Action<float,float> layout;
        internal Func<float,Rect> productionArea;
        internal Func<float,float,bool?> contextHit;
        internal Action acknowledge;
        internal void BindPanel(Action<float,float> draw)=>layout=draw;

        Texture2D icons,mini;
        Color32[] relief;
        long mapRevision;
        int draftLand,draftSize,draftRange,launchCount;
        string draftSeed;
        internal static readonly string[] unitNames={"工程兵","侦察车","装甲车","坦克","工程车","侦察机","轰炸机","机枪","阵地炮"};
        internal static readonly string[] actions={"挖掘","填筑","坡道","架桥","隧道","爆炸"};
        internal static readonly ProjectKind[] kinds={ProjectKind.Dig,ProjectKind.Fill,ProjectKind.Ramp,ProjectKind.Bridge,ProjectKind.Tunnel};
        internal static readonly string[] north={"↑","↗","→","↘","↓","↙","←","↖"};
        internal readonly int[] counts=new int[9];
        internal readonly bool[] pickedType=new bool[9];
        internal void ResetFront(){
            icons=Resources.Load<Texture2D>("FieldIcons");
            if(options.rules)miniMap.ResetTacticalMap();
            else{
                if(mini==null)mini=new Texture2D(256,256,TextureFormat.RGBA32,false){name="Tactical map",wrapMode=TextureWrapMode.Clamp};
                relief??=new Color32[256*256];canvas.nextMap=0;
            }
            Array.Clear(unitOrders.commandGroups,0,9);Array.Clear(counts,0,9);
            if(!options.rules)foreach(var u in session.Troops.Units)counts[Array.IndexOf(Roster.All,u.Spec)]++;
            worksUI.LeaveMode();canvas.moreOpen=canvas.settingsOpen=false;preferences.ResetPanel();
            if(!options.rules)DrawTerrainMap();
        }
        internal void ReleaseFront(){canvas.Release();if(mini!=null)UnityEngine.Object.Destroy(mini);preferences.ReleaseGear();miniMap.ReleaseTacticalMap();}
        internal void DrawTerrainMap(){
            if(options.rules){miniMap.Invalidate();return;} // refresh after the active side's observed terrain is ready
            mapRevision=session.World.Revision;canvas.nextMap=Time.unscaledTime+1;
            for(int v=0;v<256;v++)for(int u=0;u<256;u++){
                int x=session.World.MinXZ+u*session.World.Size/256,z=session.World.MinXZ+v*session.World.Size/256;
                var c=session.World.Original(x,z);
                float y=(float)session.World.Top(x,z),height=Mathf.Clamp01(y/200f);
                var color=Color.Lerp(new Color(.54f,.696f,.417f),new Color(.158f,.339f,.212f),c.Forest/255f);
                if(c.Skin==Block.Gravel||c.Skin==Block.Stone)color=Color.Lerp(new Color(.54f,.503f,.473f),new Color(.838f,.8f,.734f),height);
                if(c.Skin==Block.Sand)color=new Color(.695f,.66f,.45f);
                if(session.Troops.Scene.Roads[(z-session.World.MinXZ)*session.World.Size+x-session.World.MinXZ]>45)color=HudCanvas.gold;
                else if(session.World.WaterTop(x,z)>y)color=new Color(.204f,.413f,.536f);
                else color*=Mathf.Clamp(1+(y-(float)session.World.Top(Mathf.Max(session.World.MinXZ,x-2),z))*.034f,.73f,1.22f);
                color.a=1;relief[(255-v)*256+u]=color;
            }
            mini.SetPixels32(relief);mini.Apply(false,false);
        }
        internal void OpenMap(){
            draftSeed=options.seed;launchCount=options.aiCount;draftLand=Array.IndexOf(LaunchOptions.terrains,options.landscape);draftSize=options.size;draftRange=Array.IndexOf(LaunchOptions.ranges,options.heightRange);
            canvas.settingsOpen=true;canvas.moreOpen=false;unitOrders.draggingBox=unitOrders.pointOrder=false;
        }
        void DrawSettings(float w,float h){
            var bounds=new Rect(w*.5f-250,h*.5f-199,500,398);
            canvas.Casing(bounds,HudCanvas.gold);
            GUI.BeginGroup(bounds);
            bool Key(float x,float y,float width,string text,bool on=false){
                var rect=new Rect(x,y,width,37);
                bool hover=rect.Contains(Event.current.mousePosition);
                bool activate=GUI.Button(rect,GUIContent.none,GUIStyle.none);
                bool down=hover&&GUIUtility.hotControl!=0;
                canvas.FrameBox(rect,on?HudCanvas.gold:down?HudCanvas.active:hover?HudCanvas.line:HudCanvas.tile,hover?HudCanvas.mint:HudCanvas.line);
                canvas.Text(x,y+(down?2:0),width,37,text,!GUI.enabled?HudCanvas.soft:on?HudCanvas.shadow:HudCanvas.ink,15,true,true);
                if(activate&&canvas.sound)canvas.strike?.Invoke(false);
                return activate;
            }
            canvas.Symbol(10,24,21,22,HudCanvas.gold);
            canvas.Text(59,12,370,40,"生成新战区",HudCanvas.ink,20,true);
            canvas.Text(26,52,445,26,"生成将结束当前对局    /    Esc 返回战场",HudCanvas.hot,15,true);
            canvas.Shade(new Rect(26,86,448,1),HudCanvas.line);
            canvas.Text(26,101,90,37,"地图种子",HudCanvas.soft,15);
            canvas.FrameBox(new Rect(121,101,231,37),HudCanvas.shadow,HudCanvas.line);
            var edit=new GUIStyle(canvas.hud){padding=new RectOffset(8,8,0,0)};
            edit.normal.textColor=edit.focused.textColor=HudCanvas.ink;
            draftSeed=GUI.TextField(new Rect(122,102,229,35),draftSeed,20,edit);
            if(Key(360,101,114,"随机"))draftSeed=BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0).ToString();
            if(Key(26,151,448,"地貌      "+LaunchOptions.names[draftLand]+"      >"))draftLand=(draftLand+1)%LaunchOptions.terrains.Length;
            if(Key(26,197,216,"边长    "+(launchCount>3?1024:draftSize)+" m   >")&&launchCount<=3)draftSize=draftSize==512?1024:512;
            if(Key(250,197,224,"高程    "+LaunchOptions.ranges[draftRange]+" m   >"))draftRange=(draftRange+1)%LaunchOptions.ranges.Length;
            canvas.Text(26,249,104,37,"电脑数量",HudCanvas.soft,15);
            for(int i=1;i<=LaunchOptions.MaxBots;i++)if(Key(123+(i-1)*71,249,66,i.ToString(),launchCount==i))launchCount=i;
            bool valid=long.TryParse(draftSeed,out var value);
            canvas.Text(26,292,448,29,!valid?"种子需要整数    /    可用随机生成":launchCount>3?"四个及以上对手将启用 1024 米地图":"可在齿轮设置中更改首个对手策略",valid?HudCanvas.soft:HudCanvas.hot,14);
            if(Key(26,337,215,"取消"))canvas.settingsOpen=false;
            GUI.enabled=valid;
            if(Key(252,337,222,"结束本局并生成",valid)){
                options.aiCount=launchCount;options.seed=value.ToString();options.size=draftSize;options.landscape=LaunchOptions.terrains[draftLand];options.heightRange=LaunchOptions.ranges[draftRange];
                canvas.settingsOpen=false;restartMatch();
            }
            GUI.enabled=true;GUI.EndGroup();
        }
        internal bool HudPointer(Mouse m){
            canvas.pointer=new Vector2(m.position.x.ReadValue(),Screen.height-m.position.y.ReadValue())/canvas.HudScale;
            float w=Screen.width/canvas.HudScale,h=Screen.height/canvas.HudScale;
            if(options.rules){
                if(miniMap.TacticalPointer(m,w,h))return true;
                if(canvas.comparison==0){
                    var zone=canvas.Notice(w);
                    if(Time.unscaledTime<canvas.messageUntil&&new Rect(zone.x,zone.y-5,zone.width,zone.height+5).Contains(canvas.pointer))return true;
                    if(canvas.faultBottom>0&&new Rect(zone.x,132,zone.width,canvas.faultBottom-132).Contains(canvas.pointer)){
                        if(m.leftButton.wasPressedThisFrame&&canvas.readButton.Contains(canvas.pointer))acknowledge();
                        return true;
                    }
                }
                if(options.fieldBuild&&PlayerSettings.GearRect(w).Contains(canvas.pointer)){
                    if(m.leftButton.wasPressedThisFrame)preferences.OpenPlayerSettings();
                    return true;
                }
                if(canvas.comparison!=0)return false;
            }
            var map=new Rect(26,h-225,198,198);
            if(!options.rules&&map.Contains(canvas.pointer)&&(m.leftButton.isPressed||m.rightButton.wasPressedThisFrame)){
                float x=session.World.MinXZ+(canvas.pointer.x-map.x)/map.width*(session.World.Size-1),z=session.World.MinXZ+(canvas.pointer.y-map.y)/map.height*(session.World.Size-1);
                if(m.leftButton.isPressed)session.Rig.Frame(x,z,session.Rig.Span,session.Rig.Heading);
                else if(unitOrders.selection.Count!=0){
                    int i=Mathf.RoundToInt(x),j=Mathf.RoundToInt(z);
                    unitOrders.feedback=session.Troops.MoveGroup(unitOrders.selection,new Place(i,session.World.Top(i,j),j))+" 个单位已接令";
                }
                return true;
            }
            bool over=(options.rules?contextHit?.Invoke(w,h):null)??(options.rules&&((!worksUI.projects&&!squads.compact&&productionArea(w).Contains(canvas.pointer)||new Rect(w-145,84,129,30).Contains(canvas.pointer))||(worksUI.projects||squads.defence)&&new Rect(246,h-201,w-262,45).Contains(canvas.pointer))||new Rect(16,16,w-32,56).Contains(canvas.pointer)||(options.rules?new Rect(w-241,84,225,30):new Rect(w-244,83,228,38)).Contains(canvas.pointer)||
                new Rect(16,h-259,219,243).Contains(canvas.pointer)||(options.rules?new Rect(246,h-156,w-262,140):new Rect(246,h-166,w-262,150)).Contains(canvas.pointer)||
                worksUI.projects&&worksUI.WorkBounds(w).Contains(canvas.pointer)||canvas.moreOpen&&new Rect(w-237,76,221,254).Contains(canvas.pointer));
            if(m.leftButton.wasPressedThisFrame){
                if(over){canvas.clicking=true;layout(w,h);canvas.clicking=false;}
                else if(canvas.moreOpen){canvas.moreOpen=false;return true;}
            }
            return over;
        }
        internal void Icon(int n,float x,float y,float s,Color c){
            if(canvas.clicking)return;
            GUI.color=c;GUI.DrawTextureWithTexCoords(new Rect(x,y,s,s),icons,new Rect(n/16f,0,1/16f,1));GUI.color=Color.white;
        }
        internal void MapPanel(float h){
            if(canvas.clicking)return;
            if(options.rules){
                if(!miniMap.TacticalMapExpanded)miniMap.DrawTacticalMap(Screen.width/canvas.HudScale,h);
                return;
            }
            if(session.World.Revision!=mapRevision&&Time.unscaledTime>canvas.nextMap)DrawTerrainMap();
            canvas.FrameBox(new Rect(16,h-259,219,243),HudCanvas.panel,HudCanvas.line);
            canvas.Text(26,h-257,130,31,"战术地图",HudCanvas.ink,13,true);canvas.Text(170,h-257,60,31,session.World.Size+" m",HudCanvas.soft);
            Rect map=new Rect(26,h-225,198,198);GUI.DrawTexture(map,mini);
            GUI.BeginGroup(map);
            Vector2 Point(float x,float z)=>new Vector2(x-session.World.MinXZ,z-session.World.MinXZ)*(198f/session.World.Size);
            foreach(var u in session.Troops.Units){
                Vector2 p=Point((float)u.Position.X,(float)u.Position.Z);
                canvas.Shade(new Rect(p.x-2,p.y-2,4,4),unitOrders.selection.Contains(u)?Color.white:HudCanvas.gold);
            }
            for(int i=0;i<4;i++){
                var ray=session.mapCamera.ViewportPointToRay(new Vector3(i==1||i==2?1:0,i>=2?1:0,0));
                Vector3 p=ray.GetPoint((session.Rig.Focus.y-ray.origin.y)/ray.direction.y);
                canvas.footprint[i]=Point(p.x,p.z);
            }
            for(int i=0;i<4;i++)canvas.Stroke(canvas.footprint[i],canvas.footprint[(i+1)%4],1.2f,HudCanvas.ink);
            GUI.EndGroup();
        }
        internal void FrontOverlay(){
            if(Event.current.type!=EventType.Repaint&&(!canvas.settingsOpen||preferences.playerSettings))return;
            canvas.fieldText??=new GUIStyle(canvas.hud){clipping=TextClipping.Clip,padding=new RectOffset(),wordWrap=false};
            if(unitOrders.draggingBox&&canvas.comparison==0&&Mouse.current!=null){
                var rect=UnitOrders.Box(unitOrders.leftStart,Mouse.current.position.ReadValue());rect.y=Screen.height-rect.yMax;
                canvas.Shade(rect,new Color(.49f,.73f,.56f,.21f));
                canvas.Shade(new Rect(rect.x,rect.y,rect.width,1),HudCanvas.gold);canvas.Shade(new Rect(rect.x,rect.yMax,rect.width,1),HudCanvas.gold);
                canvas.Shade(new Rect(rect.x,rect.y,1,rect.height),HudCanvas.gold);canvas.Shade(new Rect(rect.xMax,rect.y,1,rect.height),HudCanvas.gold);
            }
            float s=canvas.HudScale,w=Screen.width/s,h=Screen.height/s;
            var save=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));
            layout(w,h);
            if(options.rules&&miniMap.TacticalMapExpanded)miniMap.DrawTacticalMap(w,h);
            if(preferences.playerSettings)preferences.DrawPlayerSettings(w,h);
            else if(canvas.settingsOpen)DrawSettings(w,h);
            GUI.matrix=save;
        }
    }
}
