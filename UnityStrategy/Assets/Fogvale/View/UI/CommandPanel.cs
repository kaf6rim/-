using System;
using UnityEngine;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    internal sealed partial class RulesDesk
    {
        bool fullRoster;
        int RosterRows(int level){
            int total=0;
            foreach(var t in TrialRules.Units)if(fullRoster||t.Level<=level||t.Spec.Key=="worker"&&session.Game.NeedsRescue(session.Game.Active))total++;
            return (total+1)/2;
        }
        internal Rect ProductionArea(float w)=>new Rect(w-333,118,317,194+30*RosterRows(session.Game.Current.Level(Facility.Arsenal)));
        void StatusRail(float w){
            var f=session.Game.Current;int side=session.Game.Active;
            canvas.Casing(new Rect(16,16,w-32,56),SquadOrders.SideColor(side));
            void Divider(float at)=>canvas.Shade(new Rect(at,26,1,36),line);
            var badge=SquadOrders.SideColor(side);
            canvas.Symbol(0,29,28,30,gold);
            canvas.Text(68,20,102,26,"雾谷战区",ink,19,true);
            canvas.Text(68,44,116,21,Livery.Label(side)+"   /   指挥席",soft,13);
            Divider(188);
            canvas.Shade(new Rect(202,29,5,30),badge);
            canvas.Text(217,20,130,25,TimeSpan.FromSeconds(session.Works.Time).ToString(@"hh\:mm\:ss"),ink,17,true);
            canvas.Text(217,44,120,21,session.paused?"暂停下令":"实况   F5 对照",session.paused?gold:soft);
            Divider(337);
            canvas.Symbol(1,352,32,22,gold);
            canvas.Text(383,20,193,27,$"矿石  {f.Ore} / {f.Capacity}",ink,17,true);
            canvas.Text(384,44,113,21,$"+{f.Income} / 分",gold,13,true);
            canvas.Rail(476,53,84,f.Ore/(float)Math.Max(1,f.Capacity),gold);
            Divider(578);
            canvas.Symbol(2,594,31,24,mint);
            canvas.Text(628,20,190,27,$"兵力   {session.Game.Used(side)} / {f.Population}",ink,17,true);
            canvas.Text(629,44,181,21,$"待训   {f.Queue.Count} / {TrialRules.QueueLimit}",soft);
            Divider(w-620);
            if(session.commander!=null){
                canvas.Text(w-609,20,128,26,"对手  "+session.commanders.Length,ink,15,true,true);
                canvas.Text(w-609,44,128,21,"首席  "+DoctrineNames[(int)session.commander.Route],soft,13,false,true);
            }else if(canvas.ButtonAt(w-605,28,125,32,"换席  F2")){Flip();return;}
            if(canvas.ButtonAt(w-470,28,93,32,session.paused?"继续":"暂停",session.paused))session.paused=!session.paused;
            for(int i=0;i<4;i++)if(canvas.ButtonAt(w-365+52*i,28,46,32,(1<<i)+"×",session.pace==(1<<i)))session.pace=1<<i;
            if(canvas.ButtonAt(w-148,28,options.fieldBuild?74:115,32,"新战区"))overlay.OpenMap();
            if(options.fieldBuild)preferences.DrawGear(w);
            overlay.MapPanel(Screen.height/canvas.HudScale);
        }
        string Selection(Unit one){
            int count=unitOrders.selection.Count;
            if(one==null){
                if(inspect!=null&&inspect.Side==session.Game.Active)
                    return $"{inspect.Spec.Name}   L{inspect.Level}     {inspect.Hp}/{inspect.MaxHp}    ·    选兵后右键调度";
                return "拖框选兵    Shift 加选   Ctrl 减选    ·    Home 回营";
            }
            if(count>1){
                int working=0,armed=0,wounded=0;
                foreach(var u in unitOrders.selection){
                    if(u.Job.Assigned)working++;
                    if(u.Type.Gun!=null)armed++;
                    if(u.Hp<u.Type.Health)wounded++;
                }
                return $"已选 {count}     有武器 {armed}     施工 {working}     受损 {wounded}";
            }
            string info=one.Type.Seats>0?$"载量 {one.Load}/{one.Type.Seats}":one.Screen?$"抗伤 {one.Charge:0}":one.Spec==Roster.bomber?$"炸弹 {one.Ammo}":"";
            return $"{one.Spec.Name} #{one.Id}    {one.Hp}/{one.Type.Health}    {(one.Retreating?"撤退":one.Attacking?"攻击":unitOrders.states[(int)one.State])}   {info}";
        }
        string Guidance(){
            if(focusFire)return "点选带角标的敌方   /   右键取消";
            if(squads.placing.HasValue){
                var q=squads.quote;
                if(q==null)return "可见地面选址   /   右键取消";
                if(q.Error!="")return q.Error;
                return $"填 {q.Fill} 格  +{q.Extra} 矿    合计 {q.Cost} 矿   净工时 {q.Seconds:0.#} 秒";
            }
            if(worksUI.projects)return worksUI.message!=""?worksUI.message:"保留两端或拖框   /   Enter 开工";
            if(squads.attackWalk)return "攻击移动   /   请右键指定目的地";
            if(lastContact.HasValue&&Time.unscaledTime<showUntil)return Observed(lastContact.Value)?"已接令    /    目标仍可见":"目标脱离观察";
            if(unitOrders.selection.Count==0)return "战术图可放大    ·    空格暂停下令";
            return "右键移动或集火    ·    Ctrl + 1–9 编队";
        }
        void CommandBank(float w,float h,Unit one){
            float x=260,y=h-148;
            canvas.Casing(new Rect(246,h-156,w-262,140),gold);
            canvas.Shade(new Rect(x-4,y+2,553,33),rail);
            canvas.Symbol(one==null?4:2,x+5,y+8,20,one==null?soft:mint);
            canvas.Text(x+35,y+1,505,34,Selection(one),ink,16,true);
            if(one!=null||focusFire){
                if(canvas.ButtonAt(823,y+1,118,35,focusFire?"取消集火":"集火",focusFire))ArmFocus();
                if(!focusFire)canvas.Symbol(3,835,y+9,16,gold);
            }else canvas.Text(823,y+1,118,35,"战场指令",soft,14,true,true);
            canvas.Text(958,y+1,w-989,34,Guidance(),squads.placing.HasValue&&squads.quote!=null&&squads.quote.Error!=""?hot:gold,14,true);

            // Motor anchors are identical across selection types and construction modes.
            y=h-105;
            if(one==null&&!focusFire){
                canvas.Symbol(10,x+6,y+7,18,gold);
                canvas.Text(x+35,y,500,33,"左键选兵    /    Shift 追加    /    Ctrl 减选    /    Ctrl + 数字编队",soft,14);
            }else{
                if(canvas.ButtonAt(x,y,110,35,"攻击移动 V",squads.attackWalk))ToggleMarch();
                if(canvas.ButtonAt(x+117,y,92,35,"停止 Z"))StopParty();
                if(canvas.ButtonAt(x+216,y,92,35,"撤退 R"))RetreatAll();
                if(canvas.ButtonAt(x+315,y,134,35,"阵型 "+SquadOrders.formations[squads.formation]+" F"))squads.CycleFormation();
                if(canvas.ButtonAt(x+456,y,95,35,"定位 C")){if(one!=null)unitOrders.FocusUnit();else Report("请先选中部队，再定位",true);}
            }
            bool carrier=one!=null&&one.Type.Seats>0;
            if(carrier){
                if(canvas.ButtonAt(x+563,y,98,35,"装载 L"))LoadParty();
                if(canvas.ButtonAt(x+667,y,98,35,"卸载 U"))Unload();
            }else if(one!=null&&one.Spec==Roster.bomber){
                if(canvas.ButtonAt(x+563,y,133,35,"加速补弹")){
                    ClearAction();Reply(session.Game.Boost(one),"检查补给与库存");
                }
            }else if(one!=null){
                int supply=0,maxSupply=0;
                foreach(var member in unitOrders.selection){supply+=member.Hp;maxSupply+=member.Type.Health;}
                canvas.Text(x+572,y-1,205,28,$"总生命   {supply}/{maxSupply}",soft,14);
                canvas.Rail(x+573,y+26,195,supply/(float)Math.Max(1,maxSupply),mint);
            }
            int residents=0;foreach(var u in session.Troops.Units)if(u.Side==session.Game.Active&&u.Sheltered)residents++;
            if(canvas.ButtonAt(w-293,y,119,35,$"出营  {residents}",false,residents==0))Reply(session.Game.DeployResident(),"检查兵营与出口");
            if(canvas.ButtonAt(w-166,y,135,35,"回营  Home")){HomeSide();return;}

            canvas.Shade(new Rect(x,y+40,w-x-31,1),line);
            y=h-58;
            canvas.Symbol(7,x+3,y+7,18,soft);
            if(canvas.ButtonAt(x+28,y,104,32,"工程 P",worksUI.projects))ToggleProject();
            canvas.Symbol(8,x+151,y+7,18,soft);
            if(canvas.ButtonAt(x+177,y,104,32,"设防",squads.defence)){
                bool on=!squads.defence;ClearAction();squads.defence=on;canvas.panelStart=Time.unscaledTime;
            }
            if(canvas.ButtonAt(x+295,y,155,32,"采集 M  "+Math.Ceiling(TrialRules.Buildings[Facility.Extractor].Cost*TrialRules.Strength(strength))+"起",squads.placing==Facility.Extractor))PlaceStructure(Facility.Extractor);
            var current=worksUI.current;
            string task=current==null?"选工程改造地形    /    选设防部署火力和调整强度":
                $"工单 #{current.Id}   {ProjectControls.States[(int)current.State]}   {current.Progress:P0}   {current.Reason}";
            canvas.Text(x+468,y,w-x-500,32,task,current==null?soft:ink,14);
            if(worksUI.projects||squads.defence){
                y=h-201;
                canvas.Casing(new Rect(246,y,w-262,43),gold);
                y+=6;
                if(worksUI.projects){
                    canvas.Text(x,y,90,32,"地形施工",gold,15,true);
                    for(int i=0;i<5;i++){
                        var kind=FieldHud.kinds[i];
                        if(canvas.ButtonAt(x+98+110*i,y,103,32,(int)kind+"  "+FieldHud.actions[i],worksUI.request.Kind==kind)){
                            ClearAction();worksUI.ProjectMode(kind);
                        }
                    }
                    canvas.Text(x+672,y,452,32,"挖填可拖框    /    坡道、桥梁、隧道选两端",soft,14);
                }else{
                    if(canvas.ButtonAt(x,y,123,32,"强度  "+ProjectControls.StrengthNames[(int)strength])){strength=(Grade)(((int)strength+1)%3);squads.quote=null;}
                    for(int i=0;i<defencePalette.Length;i++){
                        var kind=defencePalette[i];var spec=TrialRules.Buildings[kind];
                        string price=Math.Ceiling(spec.Cost*TrialRules.Strength(strength))+"起";
                        if(canvas.ButtonAt(x+134+202*i,y,194,32,$"{spec.Name}  {price}  L{spec.Level}",squads.placing==kind))PlaceStructure(kind);
                    }
                }
            }
            if(!worksUI.projects&&canvas.ButtonAt(w-145,84,129,30,squads.compact?"基地  B":"收起基地  B",!squads.compact)){
                squads.compact=!squads.compact;canvas.panelStart=Time.unscaledTime;
            }
            if(canvas.ButtonAt(w-241,84,90,30,canvas.sound?"键音 开":"键音 关",false,true))canvas.sound=!canvas.sound;
        }
    }
}
