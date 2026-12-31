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
        var road=new ProjectRequest{Kind=ProjectKind.Road,Width=2,Start=new Site(-6,4),End=new Site(-2,4),Material=Stock.Stone};
        var pave=Engineering.Plan(world,road,true);
        Require(pave.Actions.Count==10&&pave.Cost==30&&pave.Work==600,"road material quote");
        foreach(var action in pave.Actions){
            var pos=action.Point;
            Require(world.Set(pos.X,pos.Y,pos.Z,action.Value)&&world.Top(pos.X,pos.Z)==10&&
                action.Value.Material==Block.Path,"road changed support height");
        }
        Console.WriteLine("PASS construction");
    }
}
