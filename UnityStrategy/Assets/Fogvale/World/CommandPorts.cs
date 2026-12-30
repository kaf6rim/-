using System.Collections.Generic;

namespace Fogvale {
    // One actor per request. Never store a process-wide or thread-local "current order".
    public interface IFactionOrders {
        bool Train(OrderContext actor,Troop type);
        bool CancelTraining(OrderContext actor);
        bool Upgrade(OrderContext actor,Post site);
        Foundation PreviewBuild(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null);
        bool Build(OrderContext actor,Facility kind,int x,int z,Grade grade,Post ruin=null);
        bool Cancel(OrderContext actor,Post site);
        bool Retreat(OrderContext actor,Unit unit);
        bool DeployResident(OrderContext actor);
        bool Attack(OrderContext actor,Unit unit,Contact target);
        bool March(OrderContext actor,Unit unit,Place destination);
    }
    public interface ICrewOrders {
        ProjectPlan Preview(OrderContext actor,ProjectRequest request);
        Project Create(OrderContext actor,ProjectRequest request,ProjectPlan approved);
        bool Cancel(OrderContext actor,int id);
    }
    public interface IMovementOrders {
        int MoveGroup(OrderContext actor,IEnumerable<Unit> group,Place goal);
        bool Stop(OrderContext actor,Unit unit);
    }
}
