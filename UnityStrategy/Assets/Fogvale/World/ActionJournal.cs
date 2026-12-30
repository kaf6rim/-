namespace Fogvale
{
    // Recording is opt-in per Army. Callers are synchronous on the simulation thread.
    // The sink receives values, never simulation objects or deferred queries.
    public abstract class ActionJournal
    {
        public abstract void Emit(string kind,int side,params object[] fields);
        public long CurrentOrder {get;private set;}
        public long Shot {get;internal set;}
        internal int Decision;
        internal bool Resolving;
        internal bool External=>CurrentOrder==0&&!Resolving;
        long serial;

        internal void Begin(Engagement b,string action,int unit=0,int post=0,int job=0,
            string key=null,int target=0,Place? goal=null,Place? at=null,string grade=null){
            CurrentOrder=++serial;
            Emit("order",b.Active,"id",CurrentOrder,"actor",Decision==0?"player":"ai","decision",Decision,
                "vision",b.Sight.Revision,"action",action,"unit",unit,"post",post,"job",job,"key",key,
                "target",target,"goal",goal,"at",at,"grade",grade,"ore",b.Current.Ore);
        }
        internal void End(int side,bool ok,string reason,int count=0){
            Emit("outcome",side,"id",CurrentOrder,"ok",ok,"reason",reason,"count",count);
            CurrentOrder=0;
        }
        internal void Ore(Engagement b,int side,int delta,string reason,int unit=0,int post=0,int job=0,string key=null){
            if(delta==0)return;
            Emit("ore",side,"reason",reason,"delta",delta,"balance",b.Teams[side].Ore,"unit",unit,
                "post",post,"job",job,"key",key,"order",CurrentOrder,"shot",Shot);
        }
        internal void Site(Post p,string state,int side){
            Emit("construction",side,"post",p.Id,"key",p.Kind.ToString(),"at",p.At,"level",p.Level,
                "grade",p.Grade.ToString(),"hp",p.Hp,"state",state,"cost",p.Cost,"remaining",p.Remaining,
                "duration",p.Duration,"order",CurrentOrder,"shot",Shot);
        }
        internal void Job(Project p){
            Emit("project",p.Side,"job",p.Id,"key",p.Plan.Kind.ToString(),"state",p.State.ToString(),
                "reason",p.Reason,"steps",p.Plan.Actions.Count,"done",p.Completed,"cost",p.Plan.Cost,
                "spent",p.Spent,"work",p.Plan.Work,"worked",p.Worked,"grade",p.Plan.Grade.ToString(),
                "material",p.Plan.Material.ToString(),"crew",p.Crew,"order",CurrentOrder,"shot",Shot);
        }
    }

    public sealed partial class Army
    {
        public ActionJournal Journal;
    }

    public sealed partial class Engagement
    {
        internal ActionJournal Journal=>army.Journal;
    }
}
