using System;
using UnityEngine;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    internal sealed partial class RulesDesk
    {
        const float body=364;
        void Row(float x,float y,string text,Color color,int size=15,bool bold=false){
            canvas.Text(x,y,body,28,text,color,size,bold);
        }
        void Band(float x,float y,string title){
            canvas.Shade(new Rect(x,y,body,28),rail);
            canvas.Shade(new Rect(x,y,3,28),gold);
            canvas.Text(x+12,y,body-14,28,title,gold,14,true);
        }
        bool ActionKey(float x,float y,float width,string label,bool selected=false,bool disabled=false){
            return canvas.ButtonAt(x,y,width,36,label,selected,false,14,disabled);
        }
        void BombKey(float x,float y,float width){
            bool capable=Bombers();
            if(ActionKey(x,y,width,"轰炸",false,!capable))EnterPlan(MissionKind.Bomb);
        }
        void DrawDesk(float w,float h){
            if(desk==Desk.Map)return;
            if(desk==Desk.Works){
                var shelf=ToolShelf(w,h);canvas.Casing(shelf,gold);
                canvas.Text(shelf.x+14,shelf.y+12,91,38,"工程工具",gold,15,true);
                for(int i=1;i<=6;i++){
                    var kind=(ProjectKind)i;
                    if(ActionKey(shelf.x+104+(i-1)*114,shelf.y+13,108,ProjectControls.KindNames[i]+"   "+i,worksUI.request.Kind==kind)){
                        worksUI.SelectKind(kind);return;
                    }
                }
                worksUI.WorkPanel(w);return;
            }
            if(desk==Desk.Site&&!SeenSite(inspect)||desk==Desk.Unit&&(member==null||member.Hp<=0))return;
            if(desk==Desk.Plan&&!canvas.clicking)RefreshDraft();
            var box=Sheet(w,h);
            float x=box.x+16,y=box.y+12;
            string title=desk switch{
                Desk.Grid=>Livery.Label(Side)+"    /    旧矿区防护阵列",
                Desk.Ground=>$"地块   X {marker.I}    Z {marker.J}",
                Desk.Site=>(inspect.Side==Side?"":"敌方  ")+inspect.Spec.Name+"   #"+inspect.Id.ToString("D3"),
                Desk.Unit=>member.Spec.Name+"   #"+member.Id.ToString("D3"),
                Desk.Build=>"修建    /    工程分队",
                Desk.Place=>"选址    /    "+TrialRules.Buildings[squads.placing.Value].Name,
                Desk.Plan=>(replacing>0?"改派   ":"")+(draft.Kind==MissionKind.Assault?"进攻任务":draft.Kind==MissionKind.Bomb?"区域轰炸":"区域派兵"),
                Desk.Book=>"任务册    /    "+Tasks.Count+" 项",_=>""
            };
            int icon=desk switch{
                Desk.Ground=>10,Desk.Site=>4,Desk.Unit=>2,Desk.Plan=>draft.Kind==MissionKind.Guard?8:3,
                Desk.Book=>11,_=>7
            };
            canvas.Casing(box,gold);
            canvas.Symbol(icon,x,y+7,20,gold);
            canvas.Text(x+34,y,268,34,title,ink,18,true);
            if(canvas.ButtonAt(x+303,y,61,33,"关闭",false,true)){CancelPane();return;}
            canvas.Shade(new Rect(x,y+43,body,1),line);
            y+=55;
            switch(desk){
                case Desk.Grid: GridDetails(x,y);break;
                case Desk.Ground:
                    if(ActionKey(x,y+5,116,"修建")){OpenDesk(Desk.Build);return;}
                    if(ActionKey(x+124,y+5,116,"派兵")){EnterPlan(MissionKind.Guard);return;}
                    BombKey(x+248,y+5,116);break;
                case Desk.Site: BuildingCard(x,y,inspect);break;
                case Desk.Unit: PersonCard(x,y,member);break;
                case Desk.Build: WorkChoices(x,y);break;
                case Desk.Place: PlacementCard(x,y);break;
                case Desk.Plan: PlanCard(x,y);break;
                case Desk.Book: Ledger(x,y);break;
            }
        }
        void PersonCard(float x,float y,Unit u){
            var field=session.Game.HomeField(Side);
            var who=new Contact(u);
            if(field.Capacity(who)>0){
                Row(x,y+211,$"临时生命 +{field.Buffer(who)} / {field.Capacity(who)}     罩内火力 +{field.FireBonus(who):0.#%}",gold,14);
            }
            Row(x,y,$"生命  {u.Hp} / {u.Type.Health}       视野  {u.Type.Sight} m      {unitOrders.states[(int)u.State]}",mint);
            canvas.Rail(x,y+31,body,u.Hp/(float)u.Type.Health,mint);
            var gun=u.Type.Gun;
            Row(x,y+42,gun==null?"无主武器":$"射程  {gun.Range:0.#} m     伤害  {gun.Damage}     间隔  {gun.Delay:0.##} s",ink);
            Row(x,y+77,$"坐标   {u.Position.I} , {u.Position.J}      速度   {u.Speed:0.#} m/s",soft);
            if(u.MissionId>0){
                if(ActionKey(x,y+116,body,$"所属任务  #{u.MissionId}   /   查看任务")){
                    foreach(var t in Tasks)if(t.Id==u.MissionId){OpenBook(t);return;}
                }
            }else if(u.Job.Assigned)Row(x,y+116,$"施工中    /    工单 #{u.Job.Id}",gold);
            else if(u.Type.Seats>0){
                if(ActionKey(x,y+116,178,"装载 "+u.Load+"/"+u.Type.Seats,onTarget))onTarget=!onTarget;
                if(ActionKey(x+186,y+116,178,"卸载"))Reply(session.Game.Unload(u),"检查载员和周围空间");
                Row(x,y+162,onTarget?"点击附近空闲乘员装载    /    Esc 退出":"装载后通过区域派兵调动载具",soft,14);return;
            }else if(u.Type.BombWeapon!=null){
                if(ActionKey(x,y+116,body,$"加速补弹   {TrialRules.BoostCost} 矿    ·    弹药 {u.Ammo}/{u.Spec.Ammo}"))
                    Reply(session.Game.Boost(u),"检查弹药与库存");
            }else if(u.Screen)Row(x,y+116,$"防护余量  {u.Charge:0} / {TrialRules.MobileShield}",gold);
            else Row(x,y+116,"可从地块菜单安排派兵",soft);
            if(ActionKey(x,y+164,body,"查看任务册    T"))OpenBook();
        }
        void BuildingCard(float x,float y,Post p){
            bool own=p.Side==Side;
            var spec=p.Spec;
            string state=p.Busy?(p.Filling?"填筑中":p.Building?"在建":"升级中"):p.Hp<=0?"遗址":"运行中";
            Row(x,y,$"L{p.Level}    {state}        生命  {p.Hp} / {p.MaxHp}",ink,16,true);
            canvas.Rail(x,y+33,body,p.Hp/(float)p.MaxHp,own?mint:hot);
            y+=49;
            if(!own){
                Row(x,y,$"当前可见    /    X {p.At.I}   Z {p.At.J}",hot);
                if(ActionKey(x,y+42,178,"进攻")){EnterPlan(MissionKind.Assault);return;}
                BombKey(x+186,y+42,178);return;
            }
            if(p.Busy){
                Row(x,y,p.Filling?$"地基   {p.Filled} / {p.FillSteps.Count} 格":$"剩余  {p.Remaining:0.#} 秒     已付 {p.Cost} 矿",gold);
                canvas.Rail(x,y+30,body,(float)(1-p.Remaining/Math.Max(.001,p.Duration)),gold);
                if(ActionKey(x,y+42,body,"中止    /    退回未完成部分")){
                    Reply(session.Game.Cancel(p),"复核施工状态");return;
                }
                y+=92;
            }else if(p.Hp<=0){
                Band(x,y,$"原址重建    /    保留 {spec.Name} L{p.Level}");
                Row(x,y+36,$"X {p.At.I}   Z {p.At.J}    原强度  {ProjectControls.StrengthNames[(int)p.Grade]}",soft);
                if(Strength(x,y+71))return;
                var bill=session.Game.PreviewBuild(p.Kind,p.At.I,p.At.J,strength,p);
                Row(x,y+117,bill.Error==""?$"含填筑 {bill.Extra} 矿    /    净工时 {bill.Seconds:0.#} 秒":bill.Error,bill.Error==""?ink:hot);
                if(ActionKey(x,y+160,body,bill.Error==""?$"重建  L{p.Level}     共 {bill.Cost} 矿":"重建   /   暂不可用",false,bill.Error!=""))
                    Reply(session.Game.Build(p.Kind,p.At.I,p.At.J,strength,p),"复核工位、视野和库存");
                return;
            }else{
                if(p.Level<TrialRules.MaxLevel){
                    bool locked=p.Kind!=Facility.Command&&Team.Level(Facility.Command)<=p.Level;
                    if(ActionKey(x,y,body,$"升级  L{p.Level+1}   /   {TrialRules.UpgradeCost(spec,p.Level)} 矿    {TrialRules.UpgradeTime(spec,p.Level):0.#} 秒",false,locked)){
                        Reply(session.Game.Upgrade(p),locked?"请先升级指挥基地":"检查矿石和当前等级");return;
                    }
                    if(locked)Row(x,y+37,"需要先升级指挥基地",soft,13);
                    else{
                        int cost=TrialRules.UpgradeCost(spec,p.Level);
                        int missing=cost-Team.Ore;
                        if(missing>0){
                            string wait=Team.Capacity<cost?"仓容不足，请先扩仓":Team.Income<=0?"当前没有矿石收入":
                                $"按当前产量约需 {Math.Ceiling(60d*missing/Team.Income)} 秒";
                            Row(x,y+37,$"还缺 {missing} 矿    ·    "+wait,gold,13);
                        }
                    }
                }else Row(x,y,"已达最高等级",gold);
                y+=69;
            }
            switch(p.Kind){
                case Facility.Command:
                    Band(x,y,"指挥权限");
                    Row(x,y+35,$"设施等级上限 L{p.Level}    ·    视野  {TrialRules.Sight(spec,p.Level)} m",ink);
                    Row(x,y+65,$"本方采集  {Team.Income} 矿 / 分    ·    训练队列  {Team.Queue.Count}",mint);
                    if(session.Game.NeedsRescue(Side)||Team.Rescue>0){
                        var worker=TrialRules.Find("worker");
                        if(ActionKey(x,y+104,body,Team.Rescue>0?$"应急补充中  {Team.Rescue:0.#} s":$"应急训练工人    {worker.Cost} 矿"))
                            Reply(session.Game.Train(worker),"检查应急条件");
                    }else if(ActionKey(x,y+104,body,canvas.sound?"机械键音   开":"机械键音   关"))canvas.sound=!canvas.sound;
                    if(ActionKey(x,y+145,body,"新战区    /    调整地图与种子"))overlay.OpenMap();
                    break;
                case Facility.Quarters:
                    int sheltered=0,ready=0,assigned=0;
                    foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Hp>0){
                        if(u.Sheltered)sheltered++;else if(u.MissionId>0||u.Job.Assigned)assigned++;
                        else if(u.Ready&&!u.Retreating)ready++;
                    }
                    Band(x,y,$"兵力容量   {session.Game.Used(Side)} / {Team.Population}    含待训");
                    Row(x,y+34,$"待命 {ready}    驻营储备 {sheltered}    已派 {assigned}",ink);
                    if(ActionKey(x,y+77,178,$"出营    {sheltered}",false,sheltered==0))Reply(session.Game.DeployResident(),"检查驻兵及出口");
                    if(ActionKey(x+186,y+77,178,"待命部队回营")){
                        int sent=0;
                        foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Ready&&u.MissionId==0&&!u.Retreating&&!u.Job.Assigned&&session.Game.Retreat(u))sent++;
                        Report($"下令回营   {sent} 人车    /    任务部队留在原地",sent==0);
                    }
                    Row(x,y+121,"回营只召回空闲部队，不中断在执行的任务",soft,13);
                    break;
                case Facility.Arsenal: Production(x,y);break;
                case Facility.Extractor:
                    Band(x,y,Team.Starter(p)?"起始矿区":"前线矿区");
                    Row(x,y+37,$"生产能力  {Team.Rate(p)} 矿 / 分",ink,17,true);
                    Row(x,y+74,!p.Live?"施工期间不产矿":Team.Ore>=Team.Capacity?"仓库已满    /    暂停入库":$"全军采集  + {Team.Income} 矿 / 分",mint);
                    break;
                case Facility.Depot:
                    Band(x,y,"仓储调度");Row(x,y+35,$"库存  {Team.Ore} / {Team.Capacity} 矿",ink,17,true);
                    canvas.Rail(x,y+72,body,Team.Ore/(float)Math.Max(1,Team.Capacity),gold);
                    Row(x,y+86,$"余量  {Math.Max(0,Team.Capacity-Team.Ore)} 矿    ·    满仓暂停采集",soft);break;
                case Facility.Shield:
                    Band(x,y,"空袭拦截");
                    Row(x,y+36,$"抗伤余量  {p.Charge:0} / {TrialRules.ShieldMax(p.Level)}",mint,17,true);
                    canvas.Rail(x,y+72,body,(float)(p.Charge/TrialRules.ShieldMax(p.Level)),mint);
                    Row(x,y+86,$"防护半径  {TrialRules.DomeRadius} m     恢复等待  {p.Recharge:0.#} 秒",soft);break;
                case Facility.Watch:
                    Band(x,y,"战区观察");
                    Row(x,y+37,$"视野半径  {TrialRules.Sight(spec,p.Level)} m",mint,18,true);
                    Row(x,y+77,"实际观察范围受地形遮挡",soft);break;
                default:
                    var gun=spec.Gun;if(gun==null)break;
                    Band(x,y,p.Kind==Facility.Flak?"对空火力    /    飞行目标":p.Kind==Facility.Battery?"穿甲火力    /    对地反坦克炮":"机枪火力    /    对地拦截");
                    Row(x,y+35,$"基础伤害  {gun.Damage*TrialRules.GunPower(p.Level):0.#}     射速 {TrialRules.GunRate(p.Level)/gun.Delay:0.##} 发 / 秒",ink);
                    Row(x,y+70,$"射程  {gun.Range} m       视野  {TrialRules.Sight(spec,p.Level)} m",mint);
                    var home=session.Game.HomeField(Side);
                    var source=new Contact(p);
                    if(home.Capacity(source)>0)
                        Row(x,y+104,$"临时生命 +{home.Buffer(source)} / {home.Capacity(source)}     罩内火力 +{home.FireBonus(source):0.#%}",gold,14);
                    else Row(x,y+104,"命中伤害取决于目标装甲和防护",soft,13);
                    break;
            }
        }
        void Production(float x,float y){
            int level=Team.Level(Facility.Arsenal);
            int count=Team.Queue.Count;
            Band(x,y,$"生产序列   {count} / {TrialRules.QueueLimit}       兵种解锁  L{level}");
            if(count!=0){
                var first=Team.Queue[0];
                Row(x,y+33,$"{first.Spec.Name}   剩 {Math.Max(0,first.Seconds-Team.Training):0.#} 秒",ink);
                canvas.Rail(x,y+66,202,(float)(Team.Training/first.Seconds),mint);
                if(ActionKey(x+213,y+33,151,"撤销队尾")){Reply(session.Game.CancelTraining(),"检查生产队列");return;}
            }else Row(x,y+36,"点击兵种训练    /    暗色显示所需等级",soft,14);
            y+=82;
            int i=0;
            foreach(var t in TrialRules.Units){
                bool locked=t.Level>level;
                string price=locked?"L"+t.Level:t.Cost+"矿";
                float bx=x+184*(i%2),by=y+37*(i/2);
                canvas.RegisterControl("训练 "+t.Spec.Name,new Rect(bx,by,178,35));
                if(canvas.ButtonAt(bx,by,178,35,t.Spec.Name+"   "+price,false,false,14,locked)){
                    if(locked)Report($"需要 L{t.Level} 兵工厂    /    先升级设施",true);
                    else Reply(session.Game.Train(t),"检查人口、资源和训练队列");
                    return;
                }
                i++;
            }
        }
        bool Strength(float x,float y){
            for(int i=0;i<3;i++)if(ActionKey(x+123*i,y,118,ProjectControls.StrengthNames[i],strength==(Grade)i)){
                strength=(Grade)i;squads.quote=null;return true;
            }
            return false;
        }
        void WorkChoices(float x,float y){
            Band(x,y,"01    地形工程    /    保留选区与参数");
            for(int i=1;i<=6;i++){
                if(ActionKey(x+123*((i-1)%3),y+35+42*((i-1)/3),118,ProjectControls.KindNames[i])){
                    ShowTools((ProjectKind)i,true);return;
                }
            }
            y+=129;
            Band(x,y,"02    采集与防卫    /    建筑基价另计土方");
            if(Strength(x,y+35))return;
            var prices=buildable;
            for(int i=0;i<prices.Length;i++){
                var kind=prices[i];var spec=TrialRules.Buildings[kind];
                string label=kind==Facility.Extractor?"新矿井":spec.Name;
                if(ActionKey(x+184*(i%2),y+80+41*(i/2),179,
                    $"{label}  {Math.Ceiling(spec.Cost*TrialRules.Strength(strength))}矿  L{spec.Level}",false,Team.Level(Facility.Command)<spec.Level)){
                    Blueprint(kind,true);return;
                }
            }
            y+=217;
            Band(x,y,"03    原址重建    /    保留等级");
            int n=0;foreach(var p in Team.Sites)if(p.Established&&p.Hp<=0)n++;
            if(n==0){Row(x,y+39,"暂无需要重建的己方遗址",soft);return;}
            page=Math.Min(page,n-1);
            int index=0;foreach(var p in Team.Sites)if(p.Established&&p.Hp<=0&&index++==page){
                if(ActionKey(x,y+38,232,$"遗址  #{p.Id}   {p.Spec.Name}  L{p.Level}")){
                    SiteSheet(p);session.Rig.Frame(p.At.I,p.At.J,session.Rig.Span,session.Rig.Heading);return;
                }
                if(ActionKey(x+240,y+38,124,$"下一个  {page+1}/{n}"))page=(page+1)%n;
                break;
            }
        }
        static readonly Facility[] buildable={Facility.Extractor,Facility.MachineGun,Facility.Battery,Facility.Flak,Facility.Shield,Facility.Watch};
        void PlacementCard(float x,float y){
            if(Strength(x,y))return;
            Row(x,y+45,squads.placing==Facility.Extractor?"对准已侦察的矿点左击施工":"选择已侦察的地面左击施工",gold);
            var q=squads.quote;
            if(q!=null){
                Row(x,y+79,q.Error!=""?q.Error:$"土方 {q.Fill} 格   +{q.Extra} 矿    /    总价 {q.Cost} 矿",q.Error!=""?hot:ink);
                if(q.Error=="")Row(x,y+114,$"预计净工时 {q.Seconds:0.#} 秒    /    不含到岗",mint);
            }
            Row(x,y+155,(nestedBuild?"右键返回修建菜单":"右键退出选址")+"    ·    受击中断不退款",soft,14);
        }
    }
}
