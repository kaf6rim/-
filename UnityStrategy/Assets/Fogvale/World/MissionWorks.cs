using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    // An engineering mission is a view of the actual job. Spending, interruption,
    // unit release and refund remain in the two existing construction systems.
    public sealed partial class MissionDirector
    {
        readonly Dictionary<WorkId,Mission> tracking=new Dictionary<WorkId,Mission>();

        internal void SyncWorks(){
            int side=army.Battle.Active;
            foreach(var m in active)
                if(m.Work.Assigned&&!m.Terminal)UpdateWork(m);
            foreach(var job in army.Works.Jobs){
                if(job.Side!=side||job.Terminal)continue;
                var work=WorkId.Terrain(job.Id);
                if(tracking.ContainsKey(work))continue;
                var first=job.Plan.Actions[0].Point;
                int x0=first.X,x1=first.X,z0=first.Z,z1=first.Z;
                foreach(var op in job.Plan.Actions){
                    x0=Min(x0,op.Point.X);x1=Max(x1,op.Point.X);
                    z0=Min(z0,op.Point.Z);z1=Max(z1,op.Point.Z);
                }
                var m=Track(side,work,new Place(x0,first.Y,z0),new Place(x1,first.Y,z1));
                m.Job=job;
            }
            foreach(var post in army.Battle.Teams[side].Sites){
                var work=WorkId.Building(post.Id);
                if(!post.Busy||tracking.ContainsKey(work))continue;
                var m=Track(side,work,post.At,post.At);
                m.Draft.TargetPost=post.Id;
                m.Site=post;m.Upgrading=!post.Building;m.LevelAtStart=post.Level;
            }
        }

        Mission Track(int side,WorkId work,Place a,Place b){
            var m=Start(side,new MissionRequest{Kind=MissionKind.Engineering,A=a,B=b});
            m.Work=work;
            foreach(var u in army.Units){
                if(u.Side!=side||u.Job!=work)continue;
                m.Members.Add(u.Id);
                m.Draft.Counts.TryGetValue(u.Type,out int n);m.Draft.Counts[u.Type]=n+1;
            }
            tracking.Add(work,m);active.Add(m);
            Transition(m,MissionState.Waiting,work.IsTerrain?"工单已受理":"设施工序已受理");
            return m;
        }

        bool CancelWork(Mission m){
            var actor=new OrderContext(m.Side);
            return m.Work.IsTerrain?army.Works.Cancel(actor,m.Work.Id):army.Battle.Cancel(actor,m.Site);
        }

        static string WorkName(ProjectKind kind)=>kind switch{
            ProjectKind.Dig=>"挖掘",ProjectKind.Fill=>"填筑",ProjectKind.Bridge=>"架桥",
            ProjectKind.Ramp=>"坡道",ProjectKind.Tunnel=>"隧道",ProjectKind.Road=>"道路",_=>"工单"
        };

        void UpdateWork(Mission m){
            if(m.Work.IsTerrain){
                var job=m.Job;
                switch(job.State){
                    case ProjectState.Completed:Finish(m,MissionState.Completed,WorkName(job.Plan.Kind)+" 已完工");break;
                    case ProjectState.Cancelled:Finish(m,MissionState.Cancelled,"已取消，退还未施工材料");break;
                    case ProjectState.Failed:Finish(m,MissionState.Interrupted,job.Reason);break;
                    case ProjectState.Blocked:
                    case ProjectState.WaitingClear:
                        m.Reason=job.Reason;Transition(m,MissionState.Waiting,job.Reason);break;
                    default:
                        m.Reason="";
                        string text=job.State==ProjectState.Enroute?"前往工位":"施工中";
                        Transition(m,MissionState.Running,WorkName(job.Plan.Kind)+"  "+text+"  "+job.Completed+"/"+job.Plan.Actions.Count);
                        break;
                }
            }else{
                var p=m.Site;
                string name=p.Spec.Name+(m.Upgrading?"升级":p.Established?"重建":"建造");
                if(p.Busy){
                    Transition(m,MissionState.Running,name+"  "+(int)(100*(1-p.Remaining/p.Duration))+"%");
                }else if(p.WasCancelled)Finish(m,MissionState.Cancelled,"取消"+name);
                else if(p.Live&&(!m.Upgrading||p.Level>m.LevelAtStart))
                    Finish(m,MissionState.Completed,name+"完成");
                else Finish(m,MissionState.Interrupted,name+"中断，材料不退");
            }
            if(m.Terminal)tracking.Remove(m.Work);
        }
    }

    public sealed partial class Mission
    {
        internal Project Job;
        internal Post Site;
        internal int LevelAtStart;
        internal bool Upgrading;
    }
}
