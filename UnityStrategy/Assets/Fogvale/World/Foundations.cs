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
    public sealed partial class Engagement
    {
        public Foundation PreviewBuild(Facility kind,int x,int z,Grade grade,Post ruin=null)
            =>PreviewBuild(PlayerCrew,kind,x,z,grade,ruin);
        public Foundation PreviewBuild(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null){
            var s=TrialRules.Buildings[kind];var q=new Foundation();
            Foundation No(string why){q.Error=why;return q;}
            if(!CanIssue(actor)||Teams[actor.Side].Level(Facility.Command)<s.Level)return No("指挥基地等级不足");
            if(ruin!=null&&(!Owns(actor,ruin)||ruin.Kind!=kind||ruin.Hp>0||ruin.At.I!=x||ruin.At.J!=z||!ruin.Established))return No("遗址无效");
            int count=0;
            foreach(var p in Teams[actor.Side].Sites)if(p.Kind==kind&&p!=ruin&&(p.Hp>0||p.Established&&kind!=Facility.Extractor))count++;
            if(count>=s.Limit)return No("已达上限，请选原址重建");
            if(kind==Facility.Extractor&&!w.Camps.Mines.Exists(p=>p.I==x&&p.J==z))return No("采集器需对准矿点");
            int r=s.Half,low=int.MaxValue,high=int.MinValue;
            if(kind!=Facility.Extractor&&w.Camps.Mines.Exists(p=>Abs(p.I-x)<=r+4&&Abs(p.J-z)<=r+4))return No("占用矿点开采区");
            for(int i=x-r;i<=x+r;i++)for(int j=z-r;j<=z+r;j++){
                if(!Visible(actor.Side,i,j))return No("需看清完整施工区");
                if(army.Protected(i,j))return No("占用建筑或障碍物");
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
            q.Cost=(int)Ceiling(s.Cost*TrialRules.Strength[(int)grade])+q.Extra;
            foreach(var job in army.Works.Jobs)if(!job.Terminal)foreach(var op in job.Plan.Actions)
                if(Abs(op.Point.X-x)<=r&&Abs(op.Point.Z-z)<=r)return No("与在建工程冲突");
            var lot=q.Lot=new Barrier(x,z,2*r+1,2*r+1,high,kind==Facility.MachineGun?2:9);
            var center=new Place(x,high,z);
            double rate=0;
            foreach(var u in army.Units){
                if(!u.Ready||u.Spec.Air)continue;
                if(lot.Contains(u.Position.X,u.Position.Z,u.Spec.Radius))return No("先移开地基内的人员车辆");
                if(u.Side!=actor.Side||u.Job.Assigned||u.Spec.Rate<=0||!actor.Allows(u.Id))continue;
                var gate=army.Map.Nearest(center,u.Spec,r+4,g=>!lot.Contains(g.X,g.Z,u.Spec.Radius+.05)&&Abs(g.Y-high)<=3&&lot.Contains(g.X,g.Z,u.Spec.Reach));
                if(gate.HasValue){q.Crew.Add((u,gate.Value));rate+=u.Spec.Rate/Roster.worker.Rate;}
            }
            if(q.Crew.Count==0)return No("没有空闲工程人员或工位");
            q.Seconds=(s.Seconds+q.Work)/rate;
            return q;
        }
        void Eliminate(int side){
            var f=Teams[side];f.Defeated=true;
            Journal?.Emit("eliminated",side,"at",f.Sites.Find(p=>p.Kind==Facility.Command).At);
            foreach(var j in army.Works.Jobs)if(j.Side==side&&!j.Terminal)army.Works.Fail(j.Id);
            foreach(var p in f.Sites){
                if(p.Busy)Finish(p,true,false);
                if(p.Hp<=0)continue;
                army.Map.Unregister(p.Site.Lot);p.Hp=0;
                Journal?.Site(p,"retired",side);
            }
            foreach(var u in army.Units)if(u.Side==side&&u.Hp>0){
                army.ReleaseOrder(u,"eliminated");u.Hp=0;u.Transport=null;u.Cargo.Clear();
            }
            f.Queue.Clear();f.Rescue=f.Training=0;
        }
    }
}
