using System;
using System.Collections.Generic;
namespace Fogvale.Testing
{
    // A fixed set of player inputs for validation only. No resource grants or injected units.
    public static class RulesSortie
    {
        public static IEnumerable<string> Run(Army a){
            var game=a.Battle;var f=game.Current;var w=a.Works;
            var h=f.Get(Facility.Command);var factory=f.Get(Facility.Arsenal);
            double deadline=w.Time+1500;
            void Wait(Func<bool> predicate){
                while(!predicate()&&w.Time<deadline&&game.Result==0)w.Tick();
                if(!predicate())throw new InvalidOperationException("test deadline "+w.Time);
            }
            foreach(var site in new[]{factory,h,factory}){
                int cost=TrialRules.UpgradeCost(site.Spec,site.Level);
                Wait(()=>f.Ore>=cost);
                if(!game.Upgrade(site))throw new InvalidOperationException(game.Message);
                Wait(()=>!site.Busy);
                yield return $"{w.Time:F1} {site.Kind} L{site.Level} ore={f.Ore}";
            }
            var force=new List<Unit>();
            var type=TrialRules.Find("lancer");
            for(int i=0;i<7;i++){
                Wait(()=>f.Ore>=type.Cost);
                if(!game.Train(type))throw new InvalidOperationException(game.Message);
                Wait(()=>f.Queue.Count==0);
                force.Add(a.Units[a.Units.Count-1]);
            }
            var target=game.Teams[1].Get(Facility.Command);
            var destination=target.At;
            int orders=a.MoveGroup(force,destination);
            yield return $"{w.Time:F1} march={orders} pop={game.Used(0)}/{f.Population} ore={f.Ore} d={force[0].Position.Distance(destination):F1}";
            int sent=0;bool sighted=false;
            for(int i=0;i<6000&&game.Result==0;i++){
                if(!sighted&&game.Visible(0,destination.I,destination.J)){
                    sighted=true;
                    foreach(var u in force)if(game.Attack(u,new Contact(target)))sent++;
                    yield return $"{w.Time:F1} first sight, orders={sent}";
                }
                w.Tick();
                if(sighted&&i%4==0||!sighted&&i%200==0)yield return null;
            }
            yield return $"{w.Time:F1} result={game.Result} hp={target.Hp} survivors={force.FindAll(u=>u.Ready).Count} ore={f.Ore} closest={force.ConvertAll(u=>u.Position.Distance(destination)).FindAll(d=>d<31).Count}";
        }
    }
}
