using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class CommandHud
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        readonly FieldHud overlay;
        readonly StrategyInput input;
        internal CommandHud(
            LaunchOptions options, HudCanvas canvas, BattleSession session, FieldStyle lighting,
            MapTools terrainTools, UnitOrders unitOrders, ProjectControls worksUI, FieldHud overlay,
            StrategyInput input){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
            this.overlay=overlay;
            this.input=input;
        }
        internal void LayoutField(float w,float h){
            var k=Keyboard.current;
            canvas.FrameBox(new Rect(16,16,w-32,56),HudCanvas.panel,HudCanvas.line);
            overlay.Icon(15,32,28,32,HudCanvas.gold);
            canvas.Text(73,18,92,52,"雾谷战区",HudCanvas.ink,19,true);
            canvas.Shade(new Rect(169,27,1,34),HudCanvas.line);
            float tab=184;
            for(int i=0;i<input.stations.Length;i++){
                float width=i==5?56:79;
                if(canvas.ButtonAt(tab,27,width,34,input.stations[i].name,i==input.station,true)){input.Station(i);canvas.moreOpen=false;return;}
                tab+=width+3;
            }
            canvas.Shade(new Rect(w-470,36,15,15),new Color(.79f,.498f,.28f));canvas.Shade(new Rect(w-467,37,11,5),HudCanvas.gold);
            canvas.Text(w-447,26,73,36,session.Works.Ore.ToString(),HudCanvas.ink,17,true);
            canvas.Text(w-394,26,40,36,"矿石",HudCanvas.soft);
            overlay.Icon(0,w-351,33,20,HudCanvas.soft);
            canvas.Text(w-325,26,35,36,session.Troops.Units.Count.ToString(),HudCanvas.ink,17,true);
            canvas.Text(w-297,26,42,36,"单位",HudCanvas.soft);
            if(canvas.ButtonAt(w-258,27,107,34,LaunchOptions.names[ArrayIndex()]+" · 换图")){overlay.OpenMap();return;}
            if(canvas.ButtonAt(w-143,27,49,34,session.paused?"继续":"暂停",session.paused)){session.paused=!session.paused;return;}
            if(canvas.ButtonAt(w-85,27,58,34,canvas.moreOpen?"收起":"更多 ▾")){canvas.moreOpen=!canvas.moreOpen;return;}
            if(canvas.moreOpen){
                float x=w-237;
                canvas.FrameBox(new Rect(x,76,221,254),HudCanvas.panel,HudCanvas.line);
                if(canvas.ButtonAt(x+9,85,203,30,"返回基地     Home",false,true)){input.Station(0);canvas.moreOpen=false;return;}
                if(canvas.ButtonAt(x+9,118,203,30,"直接挖填     Tab",terrainTools.edit,true)){bool old=terrainTools.edit;worksUI.LeaveMode();terrainTools.edit=!old;canvas.moreOpen=false;return;}
                if(canvas.ButtonAt(x+9,151,203,30,"界面显隐     H",false,true)){canvas.hidden=true;canvas.moreOpen=false;return;}
                if(canvas.ButtonAt(x+9,184,203,30,"画质     "+FieldStyle.QualityNames[lighting.quality]+"    F6",false,true)){
                    lighting.SetProfile((lighting.quality+1)%3);session.Rig.Frame(session.Rig.Focus.x,session.Rig.Focus.z,session.Rig.Span,session.Rig.Heading);return;
                }
                if(canvas.ButtonAt(x+9,217,203,30,"粒子反馈     "+(session.bodies.EffectsOn?"开启":"关闭"),false,true)){session.bodies.EffectsOn=!session.bodies.EffectsOn;return;}
                if(canvas.ButtonAt(x+9,250,203,30,session.fast?"恢复正常速度":"模拟加速  8×",session.fast,true)){session.fast=!session.fast;return;}
                canvas.Text(x+6,288,209,31,"种子 "+options.seed+"   ·   "+options.heightRange+" m",HudCanvas.soft,13,false,true);
            }else{
                canvas.FrameBox(new Rect(w-244,83,228,38),HudCanvas.panel,HudCanvas.line);
                if(canvas.ButtonAt(w-242,85,34,34,"↶",false,true,20))session.Rig.Rotate(-Mathf.PI/8);
                canvas.Text(w-209,85,43,34,"N "+FieldHud.north[(Mathf.RoundToInt(session.Rig.Heading*4/Mathf.PI)%8+8)%8],HudCanvas.ink,13,false,true);
                if(canvas.ButtonAt(w-166,85,34,34,"↷",false,true,20))session.Rig.Rotate(Mathf.PI/8);
                canvas.Shade(new Rect(w-131,93,1,18),HudCanvas.line);
                if(canvas.ButtonAt(w-129,85,32,34,"−",false,true,18))session.Rig.Zoom(1.18f);
                canvas.Text(w-98,85,45,34,Mathf.RoundToInt(1600/session.Rig.Span)+"%",HudCanvas.ink,13,false,true);
                if(canvas.ButtonAt(w-51,85,34,34,"+",false,true,18))session.Rig.Zoom(1/1.18f);
            }
            if(worksUI.projects&&!canvas.moreOpen)worksUI.WorkPanel(w);
            overlay.MapPanel(h);
            float y=h-166,end=w-491,l=246,bw=end-l;
            canvas.FrameBox(new Rect(l,y,bw,150),HudCanvas.panel,HudCanvas.line);
            Unit one=null;
            System.Array.Clear(overlay.pickedType,0,9);
            foreach(var u in unitOrders.selection){one??=u;overlay.pickedType[System.Array.IndexOf(Roster.All,u.Spec)]=true;}
            string title=one==null?"选择部队":unitOrders.selection.Count>1?"混合编队":FieldHud.unitNames[System.Array.IndexOf(Roster.All,one.Spec)]+" #"+one.Id;
            string body=one==null?"左键点选或框选单位，右键移动。也可按下方数字键选兵。":
                unitOrders.selection.Count==1?$"{unitOrders.states[(int)one.State]}    {one.Speed:0.0} m/s    {one.Hp} HP    "+(one.Reason.Length>0?one.Reason:one.Spec.Mobile?one.Spec.Air?"右键巡航":one.Spec.Rate>0?"右键移动 · G 挖掘 · B 架桥":"右键移动":"固定阵地"):"右键派遣 · Alt + 数字编队";
            if(unitOrders.feedback.Length>0)body=unitOrders.feedback;
            if(one==null&&worksUI.current==null&&unitOrders.feedback.Length==0)body="左键点选或框选，右键移动。WASD 或中键平移，Q / E 旋转，滚轮缩放。";
            if(worksUI.projects){title=ProjectControls.KindNames[(int)worksUI.request.Kind]+"选区";body="左键指定两点，Enter 开工，右键退出 · P 工单面板";}
            if(terrainTools.edit){title="地形编辑";body="左键挖掘   Shift + 左键填筑   1 土  2 石  3 草   B 笔刷   X 爆炸   Tab 退出    "+terrainTools.notice;}
            if(worksUI.blastMode){title="环境爆炸";body="左键触发    Shift 加强    右键退出    "+terrainTools.notice;}
            canvas.Text(l+13,y+10,145,28,title,HudCanvas.gold,16,true);
            canvas.Text(l+134,y+10,165,28,unitOrders.selection.Count+" 已选择",HudCanvas.soft);
            canvas.Text(l+13,y+37,bw-25,25,body,HudCanvas.ink);
            if(one!=null){
                if(canvas.ButtonAt(end-129,y+12,55,26,"定位 C"))unitOrders.FocusUnit();
                if(canvas.ButtonAt(end-68,y+12,55,26,"停止 Z"))unitOrders.StopSelection();
            }else if(worksUI.current!=null&&canvas.ButtonAt(end-130,y+11,116,29,$"工单 {worksUI.current.Id}   {worksUI.current.Progress:P0}"))worksUI.ProjectMode(worksUI.current.Plan.Kind);
            float cell=(bw-21)/9;
            for(int i=0;i<9;i++){
                float x=l+12+i*cell;
                var r=new Rect(x,y+70,cell-5,68);
                bool selected=overlay.pickedType[i],hot=r.Contains(canvas.pointer);
                if(canvas.clicking&&hot){input.RosterKey(i,k.shiftKey.isPressed);return;}
                canvas.FrameBox(r,selected?HudCanvas.active:hot?HudCanvas.line:HudCanvas.tile,selected?HudCanvas.gold:HudCanvas.line);
                canvas.Text(x+6,y+72,19,19,(i+1).ToString(),HudCanvas.soft,11);
                canvas.Text(r.xMax-22,y+72,20,19,overlay.counts[i].ToString(),HudCanvas.gold,13,true,true);
                overlay.Icon(i,r.center.x-12,y+86,24,selected?HudCanvas.gold:HudCanvas.ink);
                canvas.Text(x,y+111,r.width,23,FieldHud.unitNames[i],selected?HudCanvas.gold:HudCanvas.ink,13,false,true);
                if(selected)canvas.Shade(new Rect(x+1,y+135,r.width-2,3),HudCanvas.gold);
            }
            l=end+11;
            canvas.FrameBox(new Rect(l,y,w-16-l,150),HudCanvas.panel,HudCanvas.line);
            canvas.Text(l+12,y+5,190,31,"行动指令",HudCanvas.ink,13,true);
            if(canvas.ButtonAt(w-106,y+6,81,28,"Esc 取消",false,true)){worksUI.LeaveMode();return;}
            for(int i=0;i<6;i++){
                float x=l+12+i*73.5f;
                var r=new Rect(x,y+37,68.5f,63);
                bool hot=r.Contains(canvas.pointer),on=i==5?worksUI.blastMode:worksUI.projects&&worksUI.request.Kind==FieldHud.kinds[i];
                if(canvas.clicking&&hot){
                    if(i==5){worksUI.LeaveMode();worksUI.blastMode=true;}else worksUI.ProjectMode(FieldHud.kinds[i]);
                    return;
                }
                canvas.FrameBox(r,on?HudCanvas.active:hot?HudCanvas.line:HudCanvas.tile,on?HudCanvas.gold:HudCanvas.line);
                canvas.Text(x+6,y+39,15,16,"GFBRTX"[i].ToString(),HudCanvas.soft,11);
                overlay.Icon(9+i,x+22,y+48,24,HudCanvas.gold);
                canvas.Text(x,y+75,68,22,FieldHud.actions[i],HudCanvas.gold,13,false,true);
            }
            if(canvas.ButtonAt(l+12,y+108,141,30,"挖填  Tab",terrainTools.edit)){bool was=terrainTools.edit;worksUI.LeaveMode();terrainTools.edit=!was;}
            if(canvas.ButtonAt(l+159,y+108,141,30,"水花  J"))input.TestEffect(false);
            if(canvas.ButtonAt(l+306,y+108,141,30,"倒树  K"))input.TestEffect(true);
        }
        int ArrayIndex()=>System.Array.IndexOf(LaunchOptions.terrains,options.landscape);
        internal void ClassicOverlay(){
            HudCanvas.Panel(18,18,480,78);
            GUI.color=new Color(.72f,.87f,.48f); GUI.DrawTexture(new Rect(18,18,4,78),Texture2D.whiteTexture); GUI.color=Color.white;
            GUI.Label(new Rect(36,26,460,28),options.range?"雾谷战区    /    工程试验场     128 × 128 m":$"雾谷战区    /    {LaunchOptions.names[Array.IndexOf(LaunchOptions.terrains,options.landscape)]}     {options.size} × {options.size} m    高程 {options.heightRange} m",canvas.hud);
            GUI.Label(new Rect(36,55,460,26),$"{(options.range?"测试地形":"种子  "+options.seed)}    视距 {session.Rig.Distance:0} m    {(worksUI.projects?"工程建设":terrainTools.edit?"地形编辑":"部队指挥")}    {(session.fast?"8×":"1×")}    F6 {FieldStyle.QualityNames[lighting.quality]}",canvas.caption);
            if(worksUI.projects) worksUI.DrawProjects(); else if(!terrainTools.edit) unitOrders.DrawOrders();
            float y=Screen.height-86;
            HudCanvas.Panel(18,y,Mathf.Min(890,Screen.width-36),68);
            string tools=terrainTools.brush==Block.Stone?"石材":terrainTools.brush==Block.Dirt?"泥土":"草地";
            string line=terrainTools.edit?$"左键 挖掘     Shift + 左键 填筑     1 / 2 / 3 泥土、石材、草地     B 笔刷   X 爆炸 / Shift 加强   I 命中   Tab 退出     ·    {tools}  {1+2*terrainTools.brushRadius} × {1+2*terrainTools.brushRadius}":
                "WASD 平移     右键或中键 拖动     滚轮 缩放     Q / E 旋转     Tab 地形编辑     H 隐藏界面";
            string info=terrainTools.edit?(session.Rig.Distance>105?"请拉近至 105 米以内再编辑":(terrainTools.hovering?$"目标  {terrainTools.selected.x}   {terrainTools.selected.y}   {terrainTools.selected.z}       ":"")+terrainTools.notice):
                "以下操作会重开地图      R 随机种子     F 切换地貌     M 切换尺寸     G 切换高程";
            if(!terrainTools.edit){
                line="左键选兵 / 框选    Shift 加选    右键移动    Z 停止    P 工程    Tab 改地    H 隐藏界面";
                if(worksUI.projects) info="左键选两点    Enter 开工    X 取消工单    空格切换速度    F9 切换地图并清空进度";
                else if(options.range) info="F9 返回随机战区并清空进度    P 工程面板    V 示例选点";
                else info="WASD / 右拖 平移    Q/E 转向    滚轮缩放    Ctrl+A 地面部队    重开地图 R / F / M / G    F9 试验场";
            }
            GUI.Label(new Rect(34,y+6,860,28),line,canvas.hud);
            GUI.Label(new Rect(34,y+34,860,25),info,canvas.caption);
        }
    }
}
