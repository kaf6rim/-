using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public interface ICrewOrders {
        ProjectPlan Preview(OrderContext actor,ProjectRequest request);
        Project Create(OrderContext actor,ProjectRequest request,ProjectPlan approved);
        bool Cancel(OrderContext actor,int id);
    }
    // Synchronous services of a running match. A standalone engineering range
    // has no session and keeps its own ore balance.
    public interface IWorkSession {
        bool CanIssue(OrderContext actor);
        bool Visible(int side,int x,int z);
        int Balance(int side);
        void Credit(int side,int delta);
        int Result {get;}
        void Step(double seconds);
        IWorkLog Log {get;}
    }
    public interface IWorkLog {
        void Request(OrderContext actor,ProjectRequest request,string action);
        void Cancel(OrderContext actor,int id);
        void End(int side,bool ok,string reason);
        void Ore(int side,int delta,string reason,int job,string key);
        void Job(Project job);
        void Emit(string kind,int side,params object[] fields);
    }
}
