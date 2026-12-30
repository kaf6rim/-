[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.World")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Economy")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.Construction")]
namespace Fogvale
{
    // Recording is opt-in per Army. Callers are synchronous on the simulation thread.
    // The sink receives values, never simulation objects or deferred queries.
    public abstract class ActionJournal : ICombatLog
    {
        public abstract void Emit(string kind,int side,params object[] fields);
        public long CurrentOrder {get;private set;}
        public long Shot {get;internal set;}
        long ICombatLog.Shot {get=>Shot;set=>Shot=value;}
        // Decision numbers are local to each issuer. A player order on a different
        // side must never inherit the previous commander's decision number.
        readonly System.Collections.Generic.Dictionary<int,int> decisions=new System.Collections.Generic.Dictionary<int,int>();
        internal void Decision(int side,int id){
            if(id==0)decisions.Remove(side);else decisions[side]=id;
        }
        internal bool Resolving;
        internal bool External=>CurrentOrder==0&&!Resolving;
        long serial;

        internal void Begin(IOrderFacts b,string action,int unit=0,int post=0,int job=0,
            string key=null,int target=0,Place? goal=null,Place? at=null,string grade=null){
            Begin(b,new OrderContext(b.Active),action,unit,post,job,key,target,goal,at,grade);
        }
        internal void Begin(IOrderFacts b,OrderContext actor,string action,int unit=0,int post=0,int job=0,
            string key=null,int target=0,Place? goal=null,Place? at=null,string grade=null){
            decisions.TryGetValue(actor.Side,out int decision);
            CurrentOrder=++serial;
            Emit("order",actor.Side,"id",CurrentOrder,"actor",decision==0?"player":"ai","decision",decision,
                "vision",b.Vision(actor.Side),"action",action,"unit",unit,"post",post,"job",job,"key",key,
                "target",target,"goal",goal,"at",at,"grade",grade,"ore",b.Balance(actor.Side));
        }
        internal void End(int side,bool ok,string reason,int count=0){
            Emit("outcome",side,"id",CurrentOrder,"ok",ok,"reason",reason,"count",count);
            CurrentOrder=0;
        }
        internal void Ore(IOrderFacts b,int side,int delta,string reason,int unit=0,int post=0,int job=0,string key=null){
            if(delta==0)return;
            Emit("ore",side,"reason",reason,"delta",delta,"balance",b.Balance(side),"unit",unit,
                "post",post,"job",job,"key",key,"order",CurrentOrder,"shot",Shot);
        }
        internal void Site(Post p,string state,int side){
            Emit("construction",side,"post",p.Id,"key",p.Kind.ToString(),"at",p.At,"level",p.Level,
                "grade",p.Grade.ToString(),"hp",p.Hp,"state",state,"cost",p.Cost,"remaining",p.Remaining,
                "duration",p.Duration,"order",CurrentOrder,"shot",Shot);
        }

    }

    public interface IOrderFacts {
        int Active {get;}
        int Vision(int side);
        int Balance(int side);
    }
    public interface ICombatLog {
        void Emit(string kind,int side,params object[] fields);
        long Shot {get;set;}
    }
    public interface IOrderIssuer : IOrderFacts {
        ActionJournal Journal {get;}
        bool CanIssue(OrderContext actor);
        bool Reply(OrderContext actor,bool ok,string reason);
    }
}
