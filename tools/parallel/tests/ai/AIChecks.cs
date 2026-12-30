using System;
using System.Linq;
using Fogvale;
public static class AIChecks {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Main(){
        var world=new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=3}.Generate();
        var army=new Army(world);
        army.DeployRules();
        army.SelectWorkers(army.Units.Where(u=>u.Side==0).Take(1));
        var stock=army.Battle.Teams[0].Ore;
        var actor=new FactionOrders(army,1);
        Require(actor.View.Contacts.Count==0,"start intel");
        var rivals=new[]{new TrialCommander(actor,Doctrine.Air),new TrialCommander(new FactionOrders(army,2),Doctrine.Rush)};
        for(int i=0;i<360;i++){
            foreach(var ai in rivals)ai.Tick();
            Require(army.Battle.Active==0&&army.SelectedCount==1,"player state");
            if(i==0)Require(stock==army.Battle.Teams[0].Ore,"player debit");
            army.Works.Tick();
        }
        Require(rivals.All(ai=>ai.Decisions>0&&ai.Commands>0),"inactive opponents");
        Console.WriteLine("PASS ai");
    }
}
