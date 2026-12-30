using System;
using System.Collections.Generic;
using Fogvale;
public static class IdTests {
    public static void Run(){
        if(WorkId.Terrain(7)==WorkId.Building(7)||WorkId.None.Assigned)throw new Exception("Task identity");
        try{WorkId.Building(-1);throw new Exception("Invalid ID accepted");}catch(ArgumentOutOfRangeException){}
        var workerIds=new List<int>{1,4};var request=new OrderContext(2,workerIds);workerIds.Clear();
        if(request.Side!=2||request.Allows(3)||!request.Allows(4))throw new Exception("Crew aliasing");
        if(TrialRules.Strength(Grade.Light)!=.75||TrialRules.Strength(Grade.Normal)!=1||TrialRules.Strength(Grade.Reinforced)!=1.6||
            TrialRules.PlacedCost(3,Grade.Light)!=2||TrialRules.PlacedCost(3,Grade.Reinforced)!=5)throw new Exception("Grade or rounding");
        try{TrialRules.Strength((Grade)9);throw new Exception("Invalid grade accepted");}catch(ArgumentException){}
        var ordered=new List<Facility>(TrialRules.Buildings.Keys);ordered.Reverse();
        var map=new Dictionary<Facility,FacilitySpec>();
        foreach(var key in ordered)map.Add(key,TrialRules.Buildings[key]);
        var checkedMap=TrialRules.ValidateBuildings(map);
        map.Remove(Facility.Extractor);
        if(checkedMap[Facility.Extractor]!=TrialRules.Buildings[Facility.Extractor])throw new Exception("Positional configuration");
        try{TrialRules.ValidateBuildings(map);throw new Exception("Missing extractor accepted");}
        catch(ArgumentException e)when(e.Message.Contains("Extractor")){}
    }
}
