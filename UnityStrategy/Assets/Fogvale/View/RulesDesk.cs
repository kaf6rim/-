using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        static readonly Facility[] defencePalette={Facility.Flak,Facility.Battery,Facility.Shield,Facility.MachineGun,Facility.Watch};
        static readonly (Facility kind,string label)[] basePalette={
            (Facility.Command,"指挥"),(Facility.Quarters,"兵营"),(Facility.Arsenal,"工厂"),(Facility.Extractor,"采集"),(Facility.Depot,"仓库")};
        bool rules,attackWalk;
        int pace=1;
        Post inspect;
        Facility? placing;
        Grade strength=Grade.Normal;
        Engagement Game=>Troops.Battle;
        static readonly Color enemyInk=Livery.ColorFor(1),friendlyInk=Livery.ColorFor(0);
        Rect RuleBounds(float w)=>new Rect(w-333,118,317,464);
        void HomeSide(){
            LeaveMode();selection.Clear();attackWalk=false;placing=null;
            inspect=Game.Current.Get(Facility.Command);current=null;CycleJob();SelectCrew();
            var site=World.Camps.Sites[Game.Active];compact=false;
            Rig.Observations=View;
            if(fieldBuild)Rig.FrameHome(site.X,site.Z);else Rig.Frame(site.X,site.Z,38,.22f);
            DrawTerrainMap();feedback=commander==null?"选择设施升级   ·   兵工厂训练   ·   F2 切换指挥方":"蓝方指挥   ·   兵工厂训练   ·   空格暂停下令";
        }
        void Flip(){if(commander==null){Game.Switch();HomeSide();}}
        void LookAt(Post p){inspect=p;selection.Clear();Rig.Frame(p.At.I,p.At.J,22,Rig.Heading);}
        Unit FirstFriendly(){
            foreach(var u in selection)if(u.Type.Seats>0)return u;
            foreach(var u in selection)return u;
            return null;
        }
        void RetreatAll(){
            foreach(var u in selection)Game.Retreat(u);
            feedback=Game.Message;
        }
        void LoadParty(){
            var v=FirstFriendly();
            if(v==null||v.Type.Seats==0){feedback="框选一辆运输工具和附近乘员";return;}
            foreach(var u in selection)if(u!=v)Game.Load(v,u);
            feedback=Game.Message;
        }
        Post LotAt(Vector3Int hit){
            foreach(var b in Game.Posts)
                if((b.Side==Game.Active&&(b.Hp>0||b.Established)||b.Hp>0&&Game.Visible(Game.Active,b.At.I,b.At.J))&&b.Site.Lot.Contains(hit.x,hit.z,.01))return b;
            return null;
        }
        void RulesInput(Keyboard k,Mouse m,float dt){
            selection.RemoveWhere(u=>!u.Ready||u.Side!=Game.Active);
            if(TacticalMapExpanded&&k.escapeKey.wasPressedThisFrame){ToggleTacticalMap();return;}
            if(comparison!=0||TacticalMapExpanded){
                if(k.hKey.wasPressedThisFrame){hidden=!hidden;TacticalMapExpanded=false;}
                draggingBox=pointOrder=false;
                bool onMap=!hidden&&HudPointer(m);
                if(playerSettings)return;
                Rig.StrategyInput(dt,!onMap);
                View.Focus(mapCamera.transform.position);cursor.enabled=hovering=false;
                return;
            }
            if(inspect!=null&&inspect.Side!=Game.Active&&(!inspect.Live||!Game.Visible(Game.Active,inspect.At.I,inspect.At.J)))inspect=null;
            if(k.f2Key.wasPressedThisFrame){Flip();return;}
            if(k.hKey.wasPressedThisFrame)hidden=!hidden;
            if(k.f6Key.wasPressedThisFrame)SetProfile((quality+1)%3);
            if(k.homeKey.wasPressedThisFrame)HomeSide();
            if(k.spaceKey.wasPressedThisFrame)paused=!paused;
            if(k.escapeKey.wasPressedThisFrame){LeaveMode();attackWalk=false;placing=null;selection.Clear();inspect=null;return;}
            if(k.pKey.wasPressedThisFrame){placing=null;if(projects)LeaveMode();else ProjectMode(request.Kind);}
            bool over=!hidden&&HudPointer(m);
            if(playerSettings)return;
            Rig.StrategyInput(dt,!over);
            View.Focus(mapCamera.transform.position);cursor.enabled=hovering=false;
            if(over||Game.Result!=0){
                if(m.leftButton.wasReleasedThisFrame)draggingBox=false;
                if(m.rightButton.wasReleasedThisFrame)pointOrder=false;
                return;
            }
            if(projects){if(m.rightButton.wasPressedThisFrame)LeaveMode();else ReadProjects(k,m);cursor.enabled=hovering;return;}
            if(k.vKey.wasPressedThisFrame||k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){
                if(k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){selection.Clear();foreach(var u in Troops.Units)if(u.Ready&&u.Side==Game.Active)selection.Add(u);inspect=null;}
                else attackWalk=!attackWalk;
            }
            ReadSquadKeys(k);
            if(k.cKey.wasPressedThisFrame&&selection.Count>0)FocusUnit();
            if(k.zKey.wasPressedThisFrame)StopSelection();
            if(k.rKey.wasPressedThisFrame)RetreatAll();
            if(k.lKey.wasPressedThisFrame)LoadParty();
            if(k.uKey.wasPressedThisFrame){Game.Unload(FirstFriendly());feedback=Game.Message;}
            var pos=m.position.ReadValue();
            bool ground=Rig.Pick(mapCamera.ScreenPointToRay(pos),out var hit,out _);
            if(placing.HasValue){
                if(m.rightButton.wasPressedThisFrame){placing=null;return;}
                quote=null;
                if(ground&&Game.Visible(Game.Active,hit.x,hit.z)){
                    if(placing==Facility.Extractor){
                        foreach(var mine in World.Camps.Mines)if(Math.Abs(mine.I-hit.x)<=5&&Math.Abs(mine.J-hit.z)<=5){
                            hit=new Vector3Int(mine.I,(int)View.ObservedMap.Top(mine.I,mine.J)-1,mine.J);break;
                        }
                    }
                    SelectCrew();quote=Game.PreviewBuild(placing.Value,hit.x,hit.z,strength);
                    brushRadius=TrialRules.Buildings[placing.Value].Half;Preview(hit);brushRadius=0;cursor.enabled=true;
                    if(m.leftButton.wasPressedThisFrame){
                        SelectCrew();
                        if(Game.Build(placing.Value,hit.x,hit.z,strength)){placing=null;inspect=LotAt(hit);selection.Clear();}
                        feedback=Game.Message;
                    }
                }
                return;
            }
            if(m.leftButton.wasPressedThisFrame){draggingBox=true;leftStart=pos;}
            if(draggingBox&&m.leftButton.wasReleasedThisFrame){
                draggingBox=false;inspect=null;
                if(!k.shiftKey.isPressed&&!k.ctrlKey.isPressed)selection.Clear();
                if(Vector2.Distance(pos,leftStart)>6){
                    var box=Box(leftStart,pos);
                    foreach(var u in Troops.Units)if(u.Side==Game.Active&&u.Ready){
                        var pt=mapCamera.WorldToScreenPoint(Center(u));
                        if(pt.z>0&&box.Contains(pt)){if(k.ctrlKey.isPressed)selection.Remove(u);else selection.Add(u);}
                    }
                }else{
                    var u=PickUnit(pos);
                    if(u!=null&&u.Ready&&u.Side==Game.Active){if(!selection.Add(u))selection.Remove(u);}
                    else if(ground){inspect=LotAt(hit);if(inspect!=null)compact=false;}
                }
                SelectCrew();
            }
            if(m.rightButton.wasPressedThisFrame){pointOrder=true;rightStart=pos;}
            if(pointOrder&&m.rightButton.wasReleasedThisFrame){
                pointOrder=false;
                if(Vector2.Distance(pos,rightStart)>6||selection.Count==0)return;
                var target=PickUnit(pos);var b=ground?LotAt(hit):null;
                if(target!=null&&!Game.See(target))target=null;
                if(target!=null&&target.Side!=Game.Active||b!=null&&b.Side!=Game.Active){
                    var aim=target!=null&&target.Side!=Game.Active?new Contact(target):new Contact(b);
                    int accepted=0;foreach(var u in selection)if(Game.Attack(u,aim))accepted++;
                    feedback=accepted>0?$"集中攻击 #{aim.RefId}  ·  {accepted}/{selection.Count} 已接令":Game.Message;
                }else if(ground){
                    var dest=new Place(hit.x,View.ObservedMap.Get(hit.x,hit.y,hit.z).Top(hit.y),hit.z);
                    SquadMove(dest);
                }
            }
        }
        void RulesPanel(float w,float h){
            if(comparison!=0){
                FrameBox(new Rect(16,16,296,45),panel,line);
                Text(30,18,270,40,comparison==1?"B　全部已探明    ·    F5 切换":"C　全部未探明    ·    F5 切换",ink,16,true);
                if(fieldBuild)DrawGear(w);
                MapPanel(h);
                return;
            }
            var f=Game.Current;int side=Game.Active;
            var one=FirstFriendly();
            if(!clicking){
                FieldOrdersHud(w,h);
                void Tag(Place p,float up,float ratio,string text,bool ally,int owner){
                    var v=mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y+up,(float)p.Z));
                    if(v.z<0)return;
                    float a=v.x/HudScale,b=(Screen.height-v.y)/HudScale;
                    if(a<0||a>w||b<75||b>h-22)return;
                    if(text!=""){
                        FrameBox(new Rect(a-58,b-24,116,22),panel,line);
                        Text(a-58,b-24,116,22,text,ally?ink:enemyInk,12,true,true);
                    }
                    Shade(new Rect(a-18,b,36,4),panel);Shade(new Rect(a-18,b,36*ratio,3),SideColor(owner));
                }
                foreach(var p in Game.Posts){
                    bool ally=p.Side==side;
                    if(ally?!p.Established&&p.Hp==0:!Game.Visible(side,p.At.I,p.At.J)||p.Hp==0)continue;
                    Tag(p.At,p.Hp==0?1:p.Kind==Facility.MachineGun?2.4f:5.6f,p.Hp/(float)p.MaxHp,
                        Rig.Span>58&&p.Kind!=Facility.Command?"":p.Spec.Name+(p.Hp==0?" · 遗址":p.Building?" · 在建":"  "+p.Level),ally,p.Side);
                }
                foreach(var u in Troops.Units)if(Game.See(u))Tag(u.Position,(float)u.Spec.Height+.65f,u.Hp/(float)u.Type.Health,
                    selection.Contains(u)&&selection.Count==1?u.Spec.Name:"",u.Side==side,u.Side);
            }
            FrameBox(new Rect(16,16,w-32,56),panel,line);
            Text(32,17,136,53,"雾谷战区",ink,21,true);
            Text(149,18,235,51,Livery.Label(side)+ "   /   A 迷雾  F5   "+TimeSpan.FromSeconds(Works.Time).ToString(@"mm\:ss"),SideColor(side),16,true);
            Text(397,18,420,51,$"矿石  {f.Ore} / {f.Capacity}   +{f.Income}/分      人口  {Game.Used(side)} / {f.Population}",gold,16,true);
            if(commander!=null)Text(w-605,28,125,32,"对手 "+commanders.Length+"  ·  "+DoctrineNames[(int)commander.Route],enemyInk,14,true,true);
            else if(ButtonAt(w-605,28,125,32,"切换阵营  F2")){Flip();return;}
            if(ButtonAt(w-470,28,93,32,paused?"继续":"暂停",paused))paused=!paused;
            for(int i=0;i<4;i++)if(ButtonAt(w-365+52*i,28,46,32,(1<<i)+"×",pace==(1<<i)))pace=1<<i;
            if(ButtonAt(w-148,28,fieldBuild?74:115,32,"生成战区"))OpenMap();
            if(fieldBuild)DrawGear(w);
            MapPanel(h);
            if(Game.Result!=0){
                FrameBox(new Rect(w*.5f-210,h*.5f-52,420,104),panel,gold);
                Text(w*.5f-210,h*.5f-44,420,54,Game.Result<0?"各方基地失守":Game.Result==1?"蓝方胜利":"电脑 "+(Game.Result-1)+" 胜利",gold,25,true,true);
                Text(w*.5f-210,h*.5f+7,420,30,"指挥基地归零    ·    选择生成战区开始新局",ink,14,false,true);return;
            }
            float left=260,y=h-190;
            FrameBox(new Rect(left-14,y-8,w-left-2,182),panel,line);
            string desc=one==null?"框选  Shift 加选  Ctrl 减选    ·    Ctrl + 1–9 编队    ·    C 定位   Home 回营":
                $"已选 {selection.Count}     {one.Spec.Name} #{one.Id}    生命 {one.Hp}/{one.Type.Health}    {(one.Retreating?"撤退":states[(int)one.State])}"+
                (one.Type.Seats>0?$"    载量 {one.Load}/{one.Type.Seats}":one.Screen?$"    抗伤 {one.Charge:0}":one.Spec==Roster.bomber?$"    炸弹 {one.Ammo}":"");
            Text(left,y,725,30,desc,ink,15,true);
            Text(left+728,y,w-left-755,30,placing.HasValue?(quote==null?"侦察后选址   ·   右键取消":quote.Error!=""?quote.Error:$"填 {quote.Fill} 格 +{quote.Extra} 矿    合计 {quote.Cost} 矿 / {quote.Seconds:0.#} 秒"):projects?message:feedback,gold,14);
            y+=34;
            if(ButtonAt(left,y,109,32,"攻击移动 V",attackWalk))attackWalk=!attackWalk;
            if(ButtonAt(left+117,y,94,32,"停止 Z"))StopSelection();
            if(ButtonAt(left+219,y,94,32,"撤退 R"))RetreatAll();
            if(ButtonAt(left+321,y,94,32,"装载 L"))LoadParty();
            if(ButtonAt(left+423,y,94,32,"卸载 U")){Game.Unload(one);feedback=Game.Message;}
            if(ButtonAt(left+525,y,95,32,"加速补弹")){Game.Boost(one);feedback=Game.Message;}
            int residents=0;foreach(var u in Troops.Units)if(u.Side==side&&u.Sheltered)residents++;
            if(ButtonAt(left+628,y,129,32,"出营   驻营 "+residents)){Game.DeployResident();feedback=Game.Message;}
            if(ButtonAt(left+765,y,119,32,"建筑强度  "+StrengthNames[(int)strength]))strength=(Grade)(((int)strength+1)%3);
            if(ButtonAt(left+892,y,145,32,"工程面板  P",projects)){placing=null;if(projects)LeaveMode();else ProjectMode(request.Kind);}
            y+=41;Text(left,y,74,31,"工程",soft,14,true);
            for(int i=0;i<5;i++)if(ButtonAt(left+73+95*i,y,87,30,actions[i],projects&&request.Kind==kinds[i])){placing=null;ProjectMode(kinds[i]);}
            Text(left+565,y,w-left-590,31,current==null?"探明施工区，派工程人员到岗。受击穿透保护会停工。":$"工单 #{current.Id}   {States[(int)current.State]}   {current.Progress:P0}   {current.Reason}",soft);
            y+=38;Text(left,y,70,32,"设防",soft,14,true);
            for(int i=0;i<defencePalette.Length;i++){
                var kind=defencePalette[i];var spec=TrialRules.Buildings[kind];
                if(ButtonAt(left+73+167*i,y,159,31,$"{spec.Name}   {Math.Ceiling(spec.Cost*TrialRules.Strength[(int)strength])}   L{spec.Level}",placing==kind)){
                    LeaveMode();placing=kind;
                }
            }
            if(ButtonAt(left+922,y,151,31,"采集器  M    "+TrialRules.Buildings[Facility.Extractor].Cost,placing==Facility.Extractor)){LeaveMode();placing=Facility.Extractor;}
            if(ButtonAt(left+1054,h-156,91,32,"阵型 "+formations[formation]))CycleFormation();
            if(!projects&&ButtonAt(w-145,84,129,30,compact?"展开基地  B":"收起基地  B"))compact=!compact;
            if(projects){WorkPanel(w);return;}
            if(compact)return;
            var box=RuleBounds(w);FrameBox(box,panel,line);
            float x=box.x+12; y=box.y+10;
            var picked=inspect;
            if(picked!=null&&picked.Side!=side&&(!picked.Live||!Game.Visible(side,picked.At.I,picked.At.J)))picked=null;
            for(int i=0;i<basePalette.Length;i++){
                var site=f.Sites.Find(q=>q.Kind==basePalette[i].kind);
                if(site!=null&&ButtonAt(x+i*59,y,55,28,basePalette[i].label,site==picked)){LookAt(site);return;}
            }
            y+=34;
            if(picked!=null){
                string state=picked.Hp==0?"待重建":picked.Busy?(picked.Filling?$"填筑 {picked.Filled}/{picked.FillSteps.Count}":$"剩 {picked.Remaining:0.0} s"):picked.Kind==Facility.Shield?$"抗伤 {picked.Charge:0}":"";
                Text(x,y,297,25,$"{picked.Spec.Name}  L{picked.Level}    {picked.Hp}/{picked.MaxHp}   {state}",gold,14,true);
                if(picked.Side==side){
                    if(picked.Busy){
                        if(ButtonAt(x,y+28,292,28,"中止并退回未完成部分")){Game.Cancel(picked);feedback=Game.Message;}
                    }else if(picked.Hp<=0){
                        var bill=Game.PreviewBuild(picked.Kind,picked.At.I,picked.At.J,strength,picked);
                        if(ButtonAt(x,y+28,292,28,bill.Error==""?$"重建 L{picked.Level}  {bill.Cost}矿   含填筑{bill.Extra}矿  {bill.Seconds:0}秒":"重建 · "+bill.Error)){
                            SelectCrew();Game.Build(picked.Kind,picked.At.I,picked.At.J,strength,picked);feedback=Game.Message;
                        }
                    }else if(picked.Level<TrialRules.MaxLevel){
                        if(ButtonAt(x,y+28,292,28,$"升级   {TrialRules.UpgradeCost(picked.Spec,picked.Level)} 矿石   {TrialRules.UpgradeTime(picked.Spec,picked.Level):0} 秒")){
                            Game.Upgrade(picked);feedback=Game.Message;
                        }
                    }
                }
            }else Text(x,y,292,52,"选择上方设施定位、升级或重建",soft);
            y+=66;
            int level=f.Level(Facility.Arsenal);
            Text(x,y,292,27,$"兵工厂   L{level}     /     训练队列   {f.Queue.Count} / {TrialRules.QueueLimit}",ink,15,true);
            y+=30;
            for(int i=0;i<TrialRules.Units.Length;i++){
                var t=TrialRules.Units[i];float a=x+149*(i%2),b=y+30*(i/2);
                bool emergency=i==1&&Game.NeedsRescue(side);
                if(ButtonAt(a,b,143,26,emergency?"应急工兵 "+t.Cost+"矿":$"{t.Spec.Name}  {(t.Level>level?"L"+t.Level:t.Cost+"矿")}",false,t.Level>level&&!emergency)){
                    Game.Train(t);feedback=Game.Message;
                }
            }
            y+=274;
            if(f.Rescue>0)Text(x,y,290,31,$"总部补充工人   {f.Rescue:F1} 秒",gold);
            else if(f.Queue.Count>0){
                var r=f.Queue[0];
                Text(x,y,185,31,$"{r.Spec.Name}  {(level==0||f.Population<Game.Used(side)?"暂停":Math.Max(0,r.Seconds-f.Training).ToString("0")+" 秒")}",gold,14,true);
                if(ButtonAt(x+190,y,102,30,"撤销队尾")){Game.CancelTraining();feedback=Game.Message;}
            }else Text(x,y,289,30,commander==null?"双方手动指挥   ·   F2 切换":"人机对战   ·   训练队列空闲",soft);
        }
    }
}
