using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        void LayoutField(float w,float h){
            if(rules){RulesPanel(w,h);return;}
            var k=Keyboard.current;
            FrameBox(new Rect(16,16,w-32,56),panel,line);
            Icon(15,32,28,32,gold);
            Text(73,18,92,52,"雾谷战区",ink,19,true);
            Shade(new Rect(169,27,1,34),line);
            float tab=184;
            for(int i=0;i<stations.Length;i++){
                float width=i==5?56:79;
                if(ButtonAt(tab,27,width,34,stations[i].name,i==station,true)){Station(i);moreOpen=false;return;}
                tab+=width+3;
            }
            Shade(new Rect(w-470,36,15,15),new Color(.79f,.498f,.28f));Shade(new Rect(w-467,37,11,5),gold);
            Text(w-447,26,73,36,Works.Ore.ToString(),ink,17,true);
            Text(w-394,26,40,36,"矿石",soft);
            Icon(0,w-351,33,20,soft);
            Text(w-325,26,35,36,Troops.Units.Count.ToString(),ink,17,true);
            Text(w-297,26,42,36,"单位",soft);
            if(ButtonAt(w-258,27,107,34,names[ArrayIndex()]+" · 换图")){OpenMap();return;}
            if(ButtonAt(w-143,27,49,34,paused?"继续":"暂停",paused)){paused=!paused;return;}
            if(ButtonAt(w-85,27,58,34,moreOpen?"收起":"更多 ▾")){moreOpen=!moreOpen;return;}
            if(moreOpen){
                float x=w-237;
                FrameBox(new Rect(x,76,221,254),panel,line);
                if(ButtonAt(x+9,85,203,30,"返回基地     Home",false,true)){Station(0);moreOpen=false;return;}
                if(ButtonAt(x+9,118,203,30,"直接挖填     Tab",edit,true)){bool old=edit;LeaveMode();edit=!old;moreOpen=false;return;}
                if(ButtonAt(x+9,151,203,30,"界面显隐     H",false,true)){hidden=true;moreOpen=false;return;}
                if(ButtonAt(x+9,184,203,30,"画质     "+QualityNames[quality]+"    F6",false,true)){
                    SetProfile((quality+1)%3);Rig.Frame(Rig.Focus.x,Rig.Focus.z,Rig.Span,Rig.Heading);return;
                }
                if(ButtonAt(x+9,217,203,30,"粒子反馈     "+(bodies.EffectsOn?"开启":"关闭"),false,true)){bodies.EffectsOn=!bodies.EffectsOn;return;}
                if(ButtonAt(x+9,250,203,30,fast?"恢复正常速度":"模拟加速  8×",fast,true)){fast=!fast;return;}
                Text(x+6,288,209,31,"种子 "+seed+"   ·   "+heightRange+" m",soft,13,false,true);
            }else{
                FrameBox(new Rect(w-244,83,228,38),panel,line);
                if(ButtonAt(w-242,85,34,34,"↶",false,true,20))Rig.Rotate(-Mathf.PI/8);
                Text(w-209,85,43,34,"N "+north[(Mathf.RoundToInt(Rig.Heading*4/Mathf.PI)%8+8)%8],ink,13,false,true);
                if(ButtonAt(w-166,85,34,34,"↷",false,true,20))Rig.Rotate(Mathf.PI/8);
                Shade(new Rect(w-131,93,1,18),line);
                if(ButtonAt(w-129,85,32,34,"−",false,true,18))Rig.Zoom(1.18f);
                Text(w-98,85,45,34,Mathf.RoundToInt(1600/Rig.Span)+"%",ink,13,false,true);
                if(ButtonAt(w-51,85,34,34,"+",false,true,18))Rig.Zoom(1/1.18f);
            }
            if(projects&&!moreOpen)WorkPanel(w);
            MapPanel(h);
            float y=h-166,end=w-491,l=246,bw=end-l;
            FrameBox(new Rect(l,y,bw,150),panel,line);
            Unit one=null;
            System.Array.Clear(pickedType,0,9);
            foreach(var u in selection){one??=u;pickedType[System.Array.IndexOf(Roster.All,u.Spec)]=true;}
            string title=one==null?"选择部队":selection.Count>1?"混合编队":unitNames[System.Array.IndexOf(Roster.All,one.Spec)]+" #"+one.Id;
            string body=one==null?"左键点选或框选单位，右键移动。也可按下方数字键选兵。":
                selection.Count==1?$"{states[(int)one.State]}    {one.Speed:0.0} m/s    {one.Hp} HP    "+(one.Reason.Length>0?one.Reason:one.Spec.Mobile?one.Spec.Air?"右键巡航":one.Spec.Rate>0?"右键移动 · G 挖掘 · B 架桥":"右键移动":"固定阵地"):"右键派遣 · Alt + 数字编队";
            if(feedback.Length>0)body=feedback;
            if(one==null&&current==null&&feedback.Length==0)body="左键点选或框选，右键移动。WASD 或中键平移，Q / E 旋转，滚轮缩放。";
            if(projects){title=KindNames[(int)request.Kind]+"选区";body="左键指定两点，Enter 开工，右键退出 · P 工单面板";}
            if(edit){title="地形编辑";body="左键挖掘   Shift + 左键填筑   1 土  2 石  3 草   B 笔刷   X 爆炸   Tab 退出    "+notice;}
            if(blastMode){title="环境爆炸";body="左键触发    Shift 加强    右键退出    "+notice;}
            Text(l+13,y+10,145,28,title,gold,16,true);
            Text(l+134,y+10,165,28,selection.Count+" 已选择",soft);
            Text(l+13,y+37,bw-25,25,body,ink);
            if(one!=null){
                if(ButtonAt(end-129,y+12,55,26,"定位 C"))FocusUnit();
                if(ButtonAt(end-68,y+12,55,26,"停止 Z"))StopSelection();
            }else if(current!=null&&ButtonAt(end-130,y+11,116,29,$"工单 {current.Id}   {current.Progress:P0}"))ProjectMode(current.Plan.Kind);
            float cell=(bw-21)/9;
            for(int i=0;i<9;i++){
                float x=l+12+i*cell;
                var r=new Rect(x,y+70,cell-5,68);
                bool selected=pickedType[i],hot=r.Contains(pointer);
                if(clicking&&hot){RosterKey(i,k.shiftKey.isPressed);return;}
                FrameBox(r,selected?active:hot?line:tile,selected?gold:line);
                Text(x+6,y+72,19,19,(i+1).ToString(),soft,11);
                Text(r.xMax-22,y+72,20,19,counts[i].ToString(),gold,13,true,true);
                Icon(i,r.center.x-12,y+86,24,selected?gold:ink);
                Text(x,y+111,r.width,23,unitNames[i],selected?gold:ink,13,false,true);
                if(selected)Shade(new Rect(x+1,y+135,r.width-2,3),gold);
            }
            l=end+11;
            FrameBox(new Rect(l,y,w-16-l,150),panel,line);
            Text(l+12,y+5,190,31,"行动指令",ink,13,true);
            if(ButtonAt(w-106,y+6,81,28,"Esc 取消",false,true)){LeaveMode();return;}
            for(int i=0;i<6;i++){
                float x=l+12+i*73.5f;
                var r=new Rect(x,y+37,68.5f,63);
                bool hot=r.Contains(pointer),on=i==5?blastMode:projects&&request.Kind==kinds[i];
                if(clicking&&hot){
                    if(i==5){LeaveMode();blastMode=true;}else ProjectMode(kinds[i]);
                    return;
                }
                FrameBox(r,on?active:hot?line:tile,on?gold:line);
                Text(x+6,y+39,15,16,"GFBRTX"[i].ToString(),soft,11);
                Icon(9+i,x+22,y+48,24,gold);
                Text(x,y+75,68,22,actions[i],gold,13,false,true);
            }
            if(ButtonAt(l+12,y+108,141,30,"挖填  Tab",edit)){bool was=edit;LeaveMode();edit=!was;}
            if(ButtonAt(l+159,y+108,141,30,"水花  J"))TestEffect(false);
            if(ButtonAt(l+306,y+108,141,30,"倒树  K"))TestEffect(true);
        }
        Rect WorkBounds(float w)=>new Rect(w-302,134,286,190+(chosen?78:0)+(current!=null?78:0)+(DeckMode?32:0));
        void WorkPanel(float w){
            var r=WorkBounds(w);
            FrameBox(r,panel,line);
            float x=r.x+12,y=r.y+8;
            Text(x,y,150,24,"工程任务",ink,14,true);
            if(ButtonAt(x+194,y,67,24,"关闭 P",false,true)){LeaveMode();return;}
            y+=31;
            string what=started?"指定终点":chosen?"已选区域":AreaMode?"点选或框选":"选择起点";
            Text(x,y,260,24,KindNames[(int)request.Kind]+"    "+what,gold,14,true);y+=28;
            int Number(string label,int value,int min,int max){
                Text(x,y,170,25,label+"   "+value,ink);
                if(ButtonAt(x+189,y,32,25,"−"))value=Mathf.Max(min,value-1);
                if(ButtonAt(x+228,y,32,25,"+"))value=Mathf.Min(max,value+1);
                y+=32;return value;
            }
            var before=(request.Depth,request.Width,request.Thickness,request.Crew,request.Material,request.Grade);
            if(AreaMode)request.Depth=Number("层数",request.Depth,1,request.Kind==ProjectKind.Dig?4:8);
            else request.Width=Number("净宽",request.Width,2,12);
            if(DeckMode)request.Thickness=Number("板厚",request.Thickness,1,3);
            request.Crew=Number("施工人数",request.Crew,1,Troops.SelectedCrew.Count>0?Troops.SelectedCrew.Count:5);
            if(ButtonAt(x,y,125,26,"材料   "+StockNames[(int)request.Material]))request.Material=(Stock)(((int)request.Material+1)%3);
            if(ButtonAt(x+132,y,128,26,"强度   "+StrengthNames[(int)request.Grade]))request.Grade=(Grade)(((int)request.Grade+1)%3);
            y+=32;
            if(before!=(request.Depth,request.Width,request.Thickness,request.Crew,request.Material,request.Grade))Replan();
            if(chosen){
                if(preview!=null)Text(x,y,262,23,$"{preview.Actions.Count} 道操作   {preview.Cost} 矿石   约 {preview.Work/Math.Max(1,Troops.EstimatedRate(preview,request.Crew)):0.#} 秒",ink);
                else Text(x,y,262,23,message,gold);
                y+=26;
                if(ButtonAt(x,y,94,28,"清空")){ResetSelection();return;}
                if(ButtonAt(x+102,y,158,28,"开工  Enter",preview!=null)){Commit();return;}
                y+=36;
            }
            if(current!=null){
                Text(x,y,262,26,$"#{current.Id}  {States[(int)current.State]}    {current.Progress:P0}",gold,14);y+=31;
                if(ButtonAt(x,y,125,26,"切换工单  N"))CycleJob();
                if(ButtonAt(x+132,y,128,26,"取消工单  X"))CancelJob();
                y+=32;
            }
            if(preview!=null&&message.Length>0)Text(x,y,262,23,message,soft);
        }
        int ArrayIndex()=>System.Array.IndexOf(terrains,landscape);
    }
}
