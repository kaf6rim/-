using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    // Quotes are read-only, including the chosen stand positions. Commit repeats
    // the survey to catch occupants, lost vision and floods after preview.
    public sealed class Foundation
    {
        public readonly List<GridPoint> Steps=new List<GridPoint>();
        public readonly List<(Unit u,Place goal)> Crew=new List<(Unit,Place)>();
        public string Error="";
        public int Fill=>Steps.Count;
        public int Extra=>Fill*TrialRules.FoundationOre;
        public double Work=>Fill*TrialRules.FoundationSeconds;
        public int Cost,Relief;
        public double Seconds;
        public Barrier Lot;
    }
    public interface IBuildingHost : IOrderIssuer {
        IReadOnlyList<Unit> Units {get;}
        bool Protected(int x,int z);
        bool Visible(int side,int x,int z);
        double RememberedHeight(int side,int x,int z);
        Post Register(int side,Compound site);
        bool Move(OrderContext actor,Unit unit,Place goal);
        void ReleaseOrder(Unit unit,string reason);
    }
    public sealed class BuildingWorks {
        readonly IBuildingHost issuer;
        readonly Force[] Teams;
        readonly Construction works;
        readonly Passage map;
        VoxelWorld w=>map.World;
        ActionJournal Journal=>issuer.Journal;
        public BuildingWorks(IBuildingHost host,Force[] teams,Construction works,Passage map){
            issuer=host;Teams=teams;this.works=works;this.map=map;
        }
        bool Owns(OrderContext actor,Post p)=>p!=null&&p.Side==actor.Side&&Teams[actor.Side].Sites.Contains(p);
        public Foundation PreviewBuild(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null){
            var s=TrialRules.Buildings[kind];var q=new Foundation();
            Foundation No(string why){q.Error=why;return q;}
            if(!issuer.CanIssue(actor)||Teams[actor.Side].Level(Facility.Command)<s.Level)return No("指挥基地等级不足");
            if(ruin!=null&&(!Owns(actor,ruin)||ruin.Kind!=kind||ruin.Hp>0||ruin.At.I!=x||ruin.At.J!=z||!ruin.Established))return No("遗址无效");
            int count=0;
            foreach(var p in Teams[actor.Side].Sites)if(p.Kind==kind&&p!=ruin&&(p.Hp>0||p.Established&&kind!=Facility.Extractor))count++;
            if(count>=s.Limit)return No("已达上限，请选原址重建");
            if(kind==Facility.Extractor&&!w.Camps.Mines.Exists(p=>p.I==x&&p.J==z))return No("采集器需对准矿点");
            int r=s.Half,low=int.MaxValue,high=int.MinValue;
            if(kind!=Facility.Extractor&&w.Camps.Mines.Exists(p=>Abs(p.I-x)<=r+4&&Abs(p.J-z)<=r+4))return No("占用矿点开采区");
            for(int i=x-r;i<=x+r;i++)for(int j=z-r;j<=z+r;j++){
                if(!issuer.Visible(actor.Side,i,j))return No("需看清完整施工区");
                if(issuer.Protected(i,j))return No("占用建筑或障碍物");
                if(w.WaterTop(i,j)!=Column.Dry)return No("地基有水");
                int y=(int)w.Top(i,j);
                var tile=w.Get(i,y-1,j);
                if(!tile.Natural&&tile.Kind!=ProjectKind.Fill)return No("不能覆盖桥梁或坡道");
                low=Min(low,y);high=Max(high,y);
            }
            q.Relief=high-low;
            if(q.Relief>TrialRules.MaxRelief)return No("高差 "+q.Relief+" 米，超出填筑上限");
            for(int i=x-r;i<=x+r;i++)for(int j=z-r;j<=z+r;j++){
                for(int y=(int)w.Top(i,j);y<high;y++){
                    if(!w.CanFill(i,y,j))return No("填筑层净空不足");
                    q.Steps.Add(new GridPoint(i,y,j));
                }
            }
            if(q.Fill>TrialRules.MaxFill)return No("土方超过 "+TrialRules.MaxFill+" 格");
            q.Cost=(int)Ceiling(s.Cost*TrialRules.Strength(grade))+q.Extra;
            foreach(var job in works.Jobs)if(!job.Terminal)foreach(var op in job.Plan.Actions)
                if(Abs(op.Point.X-x)<=r&&Abs(op.Point.Z-z)<=r)return No("与在建工程冲突");
            var lot=q.Lot=new Barrier(x,z,2*r+1,2*r+1,high,kind==Facility.MachineGun?2:9);
            var center=new Place(x,high,z);
            double rate=0;
            foreach(var u in issuer.Units){
                if(!u.Ready||u.Spec.Air)continue;
                if(lot.Contains(u.Position.X,u.Position.Z,u.Spec.Radius))return No("先移开地基内的人员车辆");
                if(u.Side!=actor.Side||u.MissionId!=0||u.Job.Assigned||u.Spec.Rate<=0||!actor.Allows(u.Id))continue;
                var gate=map.Nearest(center,u.Spec,r+4,g=>!lot.Contains(g.X,g.Z,u.Spec.Radius+.05)&&Abs(g.Y-high)<=3&&lot.Contains(g.X,g.Z,u.Spec.Reach));
                if(gate.HasValue){q.Crew.Add((u,gate.Value));rate+=u.Spec.Rate/Roster.worker.Rate;}
            }
            if(q.Crew.Count==0)return No("没有空闲工程人员或工位");
            q.Seconds=(s.Seconds+q.Work)/rate;
            return q;
        }
        public bool Upgrade(OrderContext actor, Post p){
            if(!issuer.CanIssue(actor))return false;
            Journal?.Begin(issuer,actor,"upgrade",post:p?.Id??0,at:p?.At,key:p?.Kind.ToString());
            if(!Owns(actor,p)||!p.Live||p.Busy)return issuer.Reply(actor,false,"设施不可升级");
            if(p.Level>=TrialRules.MaxLevel||p.Kind!=Facility.Command&&p.Level>=Teams[actor.Side].Level(Facility.Command))
                return issuer.Reply(actor,false,"达到等级上限");
            p.Cost=TrialRules.UpgradeCost(p.Spec,p.Level);
            if(Teams[actor.Side].Ore<p.Cost)return issuer.Reply(actor,false,"矿石不足");
            Teams[actor.Side].Adjust(-p.Cost);p.Duration=p.Remaining=TrialRules.UpgradeTime(p.Spec,p.Level);
            Journal?.Ore(issuer,actor.Side,-p.Cost,"upgrade",post:p.Id,key:p.Kind.ToString());
            Journal?.Site(p,"upgrade",actor.Side);
            return issuer.Reply(actor,true,"升级中");
        }
        public bool Build(OrderContext actor, Facility kind,int x,int z,Grade grade,Post ruin=null){
            if(!issuer.CanIssue(actor))return false;
            Journal?.Begin(issuer,actor,ruin==null?"build":"rebuild",post:ruin?.Id??0,key:kind.ToString(),
                goal:Owns(actor,ruin)?ruin.At:(issuer.Visible(actor.Side,x,z)?new Place(x,issuer.RememberedHeight(actor.Side,x,z),z):(Place?)null),grade:grade.ToString());
            Journal?.Emit("footprint",actor.Side,"order",Journal.CurrentOrder,"x",x,"z",z,"selected",actor.CrewIds);
            var q=PreviewBuild(actor,kind,x,z,grade,ruin);
            if(q.Error!="")return issuer.Reply(actor,false,q.Error);
            if(Teams[actor.Side].Ore<q.Cost)return issuer.Reply(actor,false,"矿石不足，含填筑需 "+q.Cost);
            var s=TrialRules.Buildings[kind];
            var lot=q.Lot;var crew=q.Crew;int cost=q.Cost;
            var site=new Compound(kind,lot,ruin?.Site.Turns??0,crew[0].goal,new Place(x,lot.Bottom,z));
            var retired=Teams[actor.Side].Sites.Find(a=>!a.Established&&a.Hp==0&&a.Kind==kind&&a.At.I==x&&a.At.J==z);
            var p=ruin??retired??issuer.Register(actor.Side,site);
            p.Established=ruin!=null;p.Site=site;p.Grade=grade;p.Building=true;p.Hp=1;
            p.FillSteps.Clear();p.FillSteps.AddRange(q.Steps);p.Filled=0;p.FillCost=q.Extra;p.FillSeconds=q.Work;
            p.Duration=p.Remaining=s.Seconds+q.Work;p.Cost=cost;Teams[actor.Side].Adjust(-cost);
            Journal?.Emit("foundation",actor.Side,"post",p.Id,"order",Journal.CurrentOrder,"count",q.Fill,"ore",q.Extra,"work",q.Work);
            if(Journal!=null){
                string action=ruin==null?"build":"rebuild";
                Journal.Ore(issuer,actor.Side,-cost,action,post:p.Id,key:kind.ToString());
                Journal.Site(p,action,actor.Side);
            }
            map.Add(lot);
            int assigned=0;
            foreach(var pair in crew){
                if(issuer.Move(actor,pair.u,pair.goal)){
                    pair.u.Job=WorkId.Building(p.Id);assigned++;
                    Journal?.Emit("assign",actor.Side,"unit",pair.u.Id,"post",p.Id,"job",0,"goal",pair.goal,"order",Journal.CurrentOrder);
                }
            }
            if(assigned==0){Finish(p,true,true);return issuer.Reply(actor,false,"工位已不可用");}
            return issuer.Reply(actor,true,"已派工 "+assigned+" 人/车");
        }
        public bool Cancel(OrderContext actor, Post p){
            if(!issuer.CanIssue(actor))return false;
            Journal?.Begin(issuer,actor,"cancelSite",post:p?.Id??0,key:p?.Kind.ToString(),at:p?.At);
            if(!Owns(actor,p)||!p.Busy)return issuer.Reply(actor,false,"无可取消的工序");
            Finish(p,true,true);return issuer.Reply(actor,true,"已退未施工部分");
        }
        public void Finish(Post p,bool abort,bool refund){
            p.WasCancelled=abort&&refund;
            if(refund){
                int value=(int)Floor(p.Cost*p.Remaining/p.Duration);
                Teams[p.Side].Adjust(value);
                Journal?.Ore(issuer,p.Side,value,p.Building?"refundBuild":"refundUpgrade",post:p.Id,key:p.Kind.ToString());
            }
            foreach(var u in issuer.Units)if(u.Job==WorkId.Building(p.Id)){u.Job=WorkId.None;issuer.ReleaseOrder(u,abort?"siteInterrupted":"siteCompleted");}
            if(p.Building){
                p.Charge=0;p.Recharge=0;
                if(abort){map.Unregister(p.Site.Lot);p.Hp=0;}
                else{p.Hp=p.MaxHp;p.Established=true;if(p.Kind==Facility.Shield)p.Charge=TrialRules.ShieldMax(p.Level);}
            }else if(!abort){
                int old=p.MaxHp;p.Level++;p.Hp+=p.MaxHp-old;
            }
            Journal?.Site(p,abort?(refund?"cancelled":"interrupted"):(p.Building?"built":"upgraded"),p.Side);
            p.Remaining=0;p.Building=false;
        }
        public void AdvancePost(Post p,double dt){
            if(!p.Busy)return;
            double rate=1;
            if(p.Building){
                rate=0;
                foreach(var u in issuer.Units)if(u.Job==WorkId.Building(p.Id)&&u.Ready&&u.State==Activity.Working&&p.Site.Lot.Contains(u.Position.X,u.Position.Z,u.Spec.Reach)&&Abs(u.Position.Y-p.At.Y)<=3)
                    rate+=u.Spec.Rate/Roster.worker.Rate;
            }
            if(p.Filling&&rate>0){
                double work=p.Duration-p.Remaining+rate*dt;
                while(p.Filled<p.FillSteps.Count&&work+1e-7>=(p.Filled+1)*TrialRules.FoundationSeconds){
                    var point=p.FillSteps[p.Filled];
                    if(!w.CanFill(point.X,point.Y,point.Z)||Abs(w.Top(point.X,point.Z)-point.Y)>.01||
                       w.WaterTop(point.X,point.Z)!=Column.Dry||
                       !w.Set(point.X,point.Y,point.Z,new Piece(Block.Cobble,false,ProjectKind.Fill,Grade.Normal,TrialRules.Material(Stock.Stone).hp))){
                        Finish(p,true,false);return;
                    }
                    p.Filled++;
                    Journal?.Emit("pad",p.Side,"post",p.Id,"at",new Place(point.X,point.Y,point.Z),"progress",p.Filled);
                }
            }
            p.Remaining-=rate*dt;
            if(p.Remaining<=0)Finish(p,false,false);
            else if(p.Building)p.Hp=Max(1,(int)(p.MaxHp*(1-p.Remaining/p.Duration)));
        }
    }
}
