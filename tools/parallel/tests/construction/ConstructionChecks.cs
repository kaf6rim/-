using System;
using System.Linq;
using Fogvale;
public static class ConstructionChecks {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Main(){
        var cells=Enumerable.Repeat(new Column(10,Block.Grass),64*64).ToArray();
        var world=new VoxelWorld(64,128,cells);
        var request=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(0,0),new Site(1,0)}};
        var revision=world.Revision;
        var price=Engineering.Plan(world,request,true);
        Require(price.Matches(Engineering.Plan(world,request,true))&&price.Cost>0&&price.Work>0,"quote");
        Require(world.Revision==revision,"preview wrote terrain");
        var op=price.Actions[0];Require(world.Set(op.Point.X,op.Point.Y,op.Point.Z,op.Value),"install");
        Require(!price.Matches(Engineering.Plan(world,request,true)),"stale quote");
        Require(WorkId.Building(1)!=WorkId.Terrain(1),"shared identifier");
        Console.WriteLine("PASS construction");
    }
}
