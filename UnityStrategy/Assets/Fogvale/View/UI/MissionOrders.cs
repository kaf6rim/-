using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    internal sealed partial class RulesDesk
    {
        static string AreaText(MissionRequest r)=>$"X {r.A.I} 至 {r.B.I}    Z {r.A.J} 至 {r.B.J}";
        static string SizeText(MissionRequest r)=>$"{Math.Abs(r.A.I-r.B.I)+1} × {Math.Abs(r.A.J-r.B.J)+1} m";
        static readonly (string label,Facility[] kinds)[] ranks={
            ("指挥基地",new[]{Facility.Command}),("兵工厂",new[]{Facility.Arsenal}),
            ("兵营",new[]{Facility.Quarters}),("采集器",new[]{Facility.Extractor}),
            ("仓库",new[]{Facility.Depot}),("防御设施",new[]{Facility.MachineGun,Facility.Battery,Facility.Flak,Facility.Watch,Facility.Shield})
        };
        readonly List<Troop> rows=new List<Troop>();
        readonly List<Unit> aircraft=new List<Unit>();
        readonly HashSet<int> reviewed=new HashSet<int>();
        int LedgerRows=>48+Math.Min(Tasks.Count,6)*39+(Tasks.Count>6?36:0);
        int BombRows=>48+Mathf.Clamp(aircraft.Count,1,4)*40+(aircraft.Count>4?36:0);
        int TeamRows=>Mathf.Clamp(rows.Count,1,6)*43;
        void RefreshDraft(){
            rows.Clear();aircraft.Clear();
            if(draft.Kind==MissionKind.Bomb){
                foreach(var u in session.Troops.Units){
                    if(u.Side==Side&&u.Hp>0&&u.Type.BombWeapon!=null)aircraft.Add(u);
                }
                return;
            }
            foreach(var t in TrialRules.Units){
                if(draft.Counts.ContainsKey(t)||Director.Available(Side,t,replacing)>0||Director.Assigned(Side,t)>0||
                   session.Troops.Units.Exists(u=>u.Side==Side&&u.Hp>0&&u.Type==t))rows.Add(t);
            }
        }
        bool Pager(float x,float y,int total,int batch){
            int pages=Math.Max(1,(total+batch-1)/batch);
            page=Mathf.Clamp(page,0,pages-1);
            if(canvas.ButtonAt(x,y,76,30,"上一页")){page=(page+pages-1)%pages;return true;}
            canvas.Text(x+78,y,74,30,$"{page+1} / {pages}",soft,13,false,true);
            if(canvas.ButtonAt(x+154,y,76,30,"下一页")){page=(page+1)%pages;return true;}
            return false;
        }
        void PlanCard(float x,float y){
            if(draft.Kind==MissionKind.Bomb){Payload(x,y);return;}
            bool assault=draft.Kind==MissionKind.Assault;
            if(assault){
                Post objective=null;
                foreach(var p in session.Game.Posts)if(SeenSite(p)&&p.Side!=Side&&p.Id==draft.TargetPost){objective=p;break;}
                Band(x,y,objective==null?"按最后观察点复查    /    点击敌楼更换":$"目标 #{objective.Id}   {objective.Spec.Name}    /    点击敌楼更换");
            }else Band(x,y,areaReady||areaDraw?$"{SizeText(draft)}   X {draft.A.I}…{draft.B.I}   Z {draft.A.J}…{draft.B.J}":"在战场按住左键拖出区域，松开确认范围");
            y+=36;
            int expected=0,patrol=0;
            foreach(var t in TrialRules.Units){
                draft.Counts.TryGetValue(t,out int count);
                expected+=count;if(MissionDirector.IsScout(t))patrol+=count;
            }
            void Cell(float left,float top,float width,string text,Color tone,bool bold=false){
                canvas.Text(x+left,top,width,28,text,tone,14,bold,true);
            }
            canvas.Text(x+3,y,104,28,"兵种 / 视距",soft,14);
            Cell(108,y,42,"可用",soft);Cell(151,y,42,"已派",soft);Cell(194,y,42,"驻营",soft);Cell(240,y,120,"本次投入",gold,true);
            y+=33;
            const int batch=6;
            page=Mathf.Clamp(page,0,Math.Max(0,(rows.Count-1)/batch));
            bool all=Keyboard.current?.ctrlKey.isPressed==true;
            int step=Keyboard.current?.shiftKey.isPressed==true?10:1;
            for(int i=page*batch;i<rows.Count&&i<(page+1)*batch;i++){
                var t=rows[i];float top=y+i%batch*43;
                draft.Counts.TryGetValue(t,out var n);
                int ready=Director.Available(Side,t,replacing),used=Director.Assigned(Side,t);
                int reserve=0;foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Type==t&&u.Hp>0&&u.Sheltered)reserve++;
                if(n>0)canvas.Shade(new Rect(x,top,body,39),active);
                canvas.Text(x+5,top,100,21,t.Spec.Name,ink,14,true);
                canvas.Text(x+5,top+20,102,18,$"{t.Sight} m · "+(MissionDirector.IsScout(t)?"侦察":t.Gun==null?"支援":"射 "+t.Gun.Range),soft,12);
                Cell(108,top+6,42,ready.ToString(),mint);Cell(151,top+6,42,used.ToString(),ink);
                Cell(194,top+6,42,reserve.ToString(),soft);Cell(279,top+6,44,n.ToString(),n>ready?hot:gold,true);
                canvas.RegisterControl("-"+t.Spec.Name,new Rect(x+240,top+2,38,36));
                if(ActionKey(x+240,top+2,38,"−")){
                    if(all||n<=step)draft.Counts.Remove(t);else draft.Counts[t]=n-step;return;
                }
                canvas.RegisterControl("+"+t.Spec.Name,new Rect(x+324,top+2,38,36));
                if(ActionKey(x+324,top+2,38,"+",false,n>=ready)){
                    if(n<ready)draft.Counts[t]=all?ready:Math.Min(ready,n+step);
                    else Report("可用兵力不足    /    请先补员、出营或改派",true);
                    return;
                }
            }
            if(rows.Count==0)Row(x,y+5,"暂无部队    /    请先在兵工厂训练",hot);
            y+=TeamRows;
            canvas.Text(x+3,y,129,30,$"预计投入 {expected}",gold,15,true);
            if(rows.Count>batch&&Pager(x+134,y,rows.Count,batch))return;
            Row(x,y+32,"Shift 点 ± 调 10 人车    /    Ctrl 点 + 选满、− 清空",soft,13);
            y+=69;
            if(assault){
                Band(x,y,draft.Priorities.Count==0?"视野内目标优先   /   点击建筑指定先后":"建筑优先顺序   /   再点类别移除");
                for(int i=0;i<ranks.Length;i++){
                    var (label,group)=ranks[i];
                    int rank=draft.Priorities.IndexOf(group[0]);
                    int order=1;foreach(var item in ranks){
                        int preceding=draft.Priorities.IndexOf(item.kinds[0]);
                        if(preceding>=0&&preceding<rank)order++;
                    }
                    if(ActionKey(x+i%3*123,y+35+i/3*41,118,label+(rank<0?"":"  "+order),rank>=0)){
                        if(rank>=0)foreach(var kind in group)draft.Priorities.Remove(kind);
                        else draft.Priorities.AddRange(group);
                        return;
                    }
                }
                if(ActionKey(x,y+120,body,"恢复默认优先级")){draft.Priorities.Clear();return;}
                Row(x,y+160,"死战不退    /    仍可在任务册改派、取消",soft,14);
            }else{
                Band(x,y,"部署方式    /    无法到达时以实际受理为准");
                if(ActionKey(x,y+36,178,"均匀部署",!draft.Concentrated))draft.Concentrated=false;
                if(ActionKey(x+186,y+36,178,"集中部署",draft.Concentrated))draft.Concentrated=true;
                Row(x,y+82,$"区域驻守   {expected-patrol} 人车     持续侦察   {patrol} 人车",ink);
                Row(x,y+117,"侦察兵、侦察车和侦察机自动巡逻",soft,14);
                Row(x,y+151,"需改变位置时，重新拖出任务范围",soft,14);
            }
            if(ActionKey(x,y+205,body,assault?"确认进攻":"确认派兵",true))CommitPlan();
        }
        void CommitPlan(){
            if(draft.Kind!=MissionKind.Assault&&!areaReady){Report("尚未圈选    /    请在地图左键拖出任务范围",true);return;}
            if(draft.Kind==MissionKind.Bomb&&draft.UnitIds.Count==0){Report("请先选中可用轰炸单位",true);return;}
            var next=Director.Submit(Side,draft.Copy(),out var message,replacing);
            if(next!=null)OpenBook(next);
            Report(message,next==null);
        }
        static readonly string[] pattern={"","分散","均衡","集中"};
        void Payload(float x,float y){
            int supply=0;double radius=0;
            foreach(var u in aircraft){
                if(draft.UnitIds.Contains(u.Id)){
                    supply+=u.Ammo;radius=Math.Max(radius,u.Type.BombWeapon.Radius);
                }
            }
            // A craft can be lost while editing. Never leave an unselectable old ID in a draft.
            for(int i=draft.UnitIds.Count-1;i>=0;i--){
                bool live=false;
                foreach(var u in aircraft)if(u.Id==draft.UnitIds[i]){live=true;break;}
                if(!live)draft.UnitIds.RemoveAt(i);
            }
            Band(x,y,"01   选择参与单位    /    逐架查看余弹");
            const int batch=4;
            page=Mathf.Clamp(page,0,Math.Max(0,(aircraft.Count-1)/batch));
            for(int i=page*batch;i<aircraft.Count&&i<(page+1)*batch;i++){
                var u=aircraft[i];
                bool chosen=draft.UnitIds.Contains(u.Id);
                bool available=u.Ready&&!u.Retreating&&!u.Job.Assigned&&(u.MissionId==0||u.MissionId==replacing)&&u.Ammo>0;
                string state=available?"可用":u.Ammo==0?"待补弹":"占用";
                string label=$"选 #{u.Id}    {u.Spec.Name}     余弹 {u.Ammo}/{u.Spec.Ammo}    {state}";
                if(ActionKey(x,y+34+i%batch*40,body,label,chosen,!available&&!chosen)){
                    if(chosen)draft.UnitIds.Remove(u.Id);
                    else if(available)draft.UnitIds.Add(u.Id);
                    else Report("该单位不可用    /    等待补给、出营或任务结束",true);
                    return;
                }
            }
            if(aircraft.Count==0)Row(x,y+48,"无轰炸单位    /    请先训练",hot);
            if(aircraft.Count>batch&&Pager(x+134,y+198,aircraft.Count,batch))return;
            y+=BombRows;
            Band(x,y,"02   轰炸强度    /    命中分布");
            for(int i=1;i<=3;i++)if(ActionKey(x+(i-1)*123,y+35,118,pattern[i],draft.Intensity==i))draft.Intensity=i;
            Row(x,y+82,$"用弹  {draft.Ammo} / {supply}     矿石消耗  0",supply>=draft.Ammo?ink:hot);
            if(ActionKey(x+258,y+77,48,"−"))draft.Ammo=Math.Max(1,draft.Ammo-1);
            if(ActionKey(x+316,y+77,48,"+")){
                if(draft.Ammo<supply)draft.Ammo++;
                else Report("可用弹药不足    /    增选单位或等待补弹",true);
            }
            y+=130;
            Band(x,y,"03   按住左键拖出轰炸区    /    要求实时视野");
            Row(x,y+32,areaReady||areaDraw?AreaText(draft):"尚未选择打击范围",areaReady?mint:soft);
            Row(x,y+62,$"最大爆炸半径 {radius:0.#} m    /    "+(draft.Ammo>24?"图上预览前 24 枚":"橙圈为预计覆盖"),soft,14);
            if(ActionKey(x,y+102,body,"确认轰炸",true))CommitPlan();
        }
        void Ledger(float x,float y){
            var tasks=Tasks;
            if(tasks.Count==0){
                Band(x,y,"当前没有任务");
                Row(x,y+43,"点地块修建、派兵或轰炸",ink);
                Row(x,y+74,"点可见敌方建筑发起进攻",ink);
                Row(x,y+110,"点兵工厂训练，兵营管理驻兵",soft);return;
            }
            const int batch=6;
            Band(x,y,"任务编号     任务类型     人数       状态");
            for(int i=page*batch;i<tasks.Count&&i<(page+1)*batch;i++){
                var t=tasks[tasks.Count-1-i];
                float top=y+34+i%batch*39;
                canvas.RegisterControl($"#{t.Id:D3}",new Rect(x,top,body,36));
                if(ActionKey(x,top,body,"",t==tracked)){tracked=t;amending=false;return;}
                var tone=t==tracked?shadow:ink;
                canvas.Text(x+9,top,72,34,$"#{t.Id:D3}",tone,14,true,true);
                canvas.Text(x+83,top,94,34,Label(t),tone,14,true,true);
                canvas.Text(x+180,top,64,34,t.Units.Count.ToString(),tone,14,false,true);
                canvas.Text(x+245,top,99,34,Phase(t),tone,14,true,true);
            }
            if(tasks.Count>batch&&Pager(x+134,y+273,tasks.Count,batch))return;
            if(tracked==null)return;
            var job=tracked;
            var r=job.Request;
            y+=LedgerRows;
            Band(x,y,$"#{job.Id:D3}    {Label(job)}     {Phase(job)}     {TimeSpan.FromSeconds(job.Created):hh\\:mm\\:ss}");
            int live=0;
            if(!job.Terminal)foreach(var u in session.Troops.Units)
                if(u.Side==Side&&u.Hp>0&&(job.Work.Assigned?u.Job==job.Work:u.MissionId==job.Id))live++;
            string stats=r.Kind==MissionKind.Bomb?$"用弹 {job.SpentAmmo}/{r.Ammo}    {pattern[Mathf.Clamp(r.Intensity,1,3)]}":
                r.Kind==MissionKind.Engineering?$"{(job.Work.IsTerrain?"工单":"设施")} #{job.Work.Id}":
                r.Kind==MissionKind.Assault?$"进攻 #{r.TargetPost}":r.Concentrated?"集中":"均匀";
            Row(x,y+33,(job.Terminal?$"原编制 {job.Units.Count}":$"在编 {live}/{job.Units.Count}")+"     "+stats,ink);
            Row(x,y+65,AreaText(r),soft,14);
            Row(x,y+97,job.Status,mint,14,true);
            Row(x,y+130,!string.IsNullOrEmpty(job.Reason)?job.Reason:job.Result==job.Status?"":job.Result,
                !string.IsNullOrEmpty(job.Reason)?hot:soft,14);
            if(ActionKey(x,y+175,107,"定位")){
                session.Rig.Frame((r.A.I+r.B.I)*.5f,(r.A.J+r.B.J)*.5f,session.Rig.Span,session.Rig.Heading);return;
            }
            if(!job.Terminal){
                if(r.Kind!=MissionKind.Engineering){
                    if(ActionKey(x+114,y+175,110,"改派")){
                        OpenDesk(Desk.Plan);draft=r.Copy();replacing=job.Id;
                        if(draft.Kind==MissionKind.Bomb){
                            draft.Ammo=Math.Max(1,r.Ammo-job.SpentAmmo);
                            draft.UnitIds.RemoveAll(id=>!session.Troops.Units.Exists(u=>
                                u.Side==Side&&u.Id==id&&u.Hp>0&&u.MissionId==job.Id));
                        }else{
                            draft.Counts.Clear();
                            foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Hp>0&&u.MissionId==job.Id){
                                draft.Counts.TryGetValue(u.Type,out int n);
                                draft.Counts[u.Type]=n+1;
                            }
                        }
                        if(draft.Kind==MissionKind.Patrol)draft.Kind=MissionKind.Guard;
                        areaReady=true;marker=draft.A;return;
                    }
                }else if(ActionKey(x+114,y+175,110,"施工详情")){
                    if(job.Work.IsTerrain){
                        foreach(var project in session.Works.Jobs)if(project.Side==Side&&project.Id==job.Work.Id){
                            ShowTools(project.Plan.Kind);worksUI.current=project;return;
                        }
                    }else foreach(var p in Team.Sites)if(p.Id==job.Work.Id){SiteSheet(p);return;}
                    return;
                }
                if(ActionKey(x+231,y+175,133,"取消任务")){
                    bool ok=Director.Cancel(Side,job.Id,out var reply);
                    Report(reply,!ok);return;
                }
                if(r.Kind==MissionKind.Engineering){
                    if(ActionKey(x,y+219,body,amending?"确认撤旧并重算    /    仅退未施工部分":"修改工程   /   撤旧后重新报价")){
                        if(!amending)amending=true;
                        else ReviseWork(job);
                        return;
                    }
                }else Row(x,y+221,"改派成功后才解除原指令    /    取消立即生效",soft,13);
            }else if(job.State==MissionState.Failed||job.State==MissionState.Interrupted){
                if(ActionKey(x+114,y+175,250,reviewed.Contains(job.Id)?"已读":"确认异常"))reviewed.Add(job.Id);
            }
            if(job.Units.Count>0){
                string text="成员  ";
                for(int i=0;i<Math.Min(6,job.Units.Count);i++)text+="#"+job.Units[i]+"  ";
                Row(x,y+254,text+(job.Units.Count>6?"…":""),soft,13);
            }
        }
        void ReviseWork(Mission job){
            if(job.Work.IsTerrain){
                foreach(var p in session.Works.Jobs)if(p.Side==Side&&p.Id==job.Work.Id&&!p.Terminal){
                    if(!Director.Cancel(Side,job.Id,out var why)){Report(why,true);return;}
                    ShowTools(p.Plan.Kind);worksUI.Revise(p);
                    Report("已撤销原工单    /    复核剩余地形与报价后再开工");return;
                }
            }else foreach(var p in Team.Sites)if(p.Id==job.Work.Id&&p.Busy){
                var grade=p.Grade;
                if(!Director.Cancel(Side,job.Id,out var why)){Report(why,true);return;}
                if(p.Established||p.Hp>0)SiteSheet(p);
                else{strength=grade;Blueprint(p.Kind);}
                Report("已撤销旧工序    /    调整参数后重新核价");return;
            }
            Report("原工序已结束    /    请重新选择任务",true);
        }
    }
}
