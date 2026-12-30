using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    internal sealed class WorkSession : IWorkSession, IWorkLog {
        readonly Engagement match;
        public WorkSession(Engagement match){this.match=match;}
        public IWorkLog Log=>match.Journal==null?null:this;
        public bool CanIssue(OrderContext actor)=>match.CanIssue(actor);
        public bool Visible(int side,int x,int z)=>match.Visible(side,x,z);
        public int Balance(int side)=>match.Teams[side].Ore;
        public void Credit(int side,int delta)=>match.Teams[side].Adjust(delta);
        public int Result=>match.Result;
        public void Step(double seconds)=>match.Step(seconds);
        public void Cancel(OrderContext actor,int id)=>match.Journal.Begin(match,actor,"cancelProject",job:id);
        public void End(int side,bool ok,string reason)=>match.Journal.End(side,ok,reason);
        public void Ore(int side,int delta,string reason,int job,string key)=>match.Journal.Ore(match,side,delta,reason,job:job,key:key);
        public void Job(Project p){
            var log=match.Journal;
            log.Emit("project",p.Side,"job",p.Id,"key",p.Plan.Kind.ToString(),"state",p.State.ToString(),
                "reason",p.Reason,"steps",p.Plan.Actions.Count,"done",p.Completed,"cost",p.Plan.Cost,
                "spent",p.Spent,"work",p.Plan.Work,"worked",p.Worked,"grade",p.Plan.Grade.ToString(),
                "material",p.Plan.Material.ToString(),"crew",p.Crew,"order",log.CurrentOrder,"shot",log.Shot);
        }
        public void Emit(string kind,int side,params object[] fields)=>match.Journal.Emit(kind,side,fields);
        public void Request(OrderContext actor,ProjectRequest r,string action)
        {
            var j=match.Journal;
            if(j==null)return;
            var b=match;int side=actor.Side;var sight=b.Intel[side];
            bool area=r.Kind==ProjectKind.Fill||r.Kind==ProjectKind.Dig;
            Place? Position(Site s){
                if(!double.IsNaN(s.Y))return new Place(s.X,s.Y,s.Z);
                if(!b.Visible(side,s.X,s.Z))return null;
                return new Place(s.X,sight.Surface[sight.Index(s.X,s.Z)],s.Z);
            }
            int count=area?r.Area?.Count??0:0;
            var a=count==0?r.Start:r.Area[0];
            var z=count==0?r.End:r.Area[count-1];
            j.Begin(b,actor,action,key:r.Kind.ToString(),at:Position(a),goal:Position(z),grade:r.Grade.ToString());
            j.Emit("request",side,"order",j.CurrentOrder,"material",r.Material.ToString(),"width",r.Width,
                "thickness",r.Thickness,"depth",r.Depth,"crew",r.Crew,"area",count,
                "x0",a.X,"z0",a.Z,"x1",z.X,"z1",z.Z,"selected",actor.CrewIds);
            for(int i=0;i<count;i++){
                var s=r.Area[i];
                j.Emit("requestCell",side,"order",j.CurrentOrder,"index",i,"at",Position(s),"x",s.X,"z",s.Z);
            }
        }
    }
}
