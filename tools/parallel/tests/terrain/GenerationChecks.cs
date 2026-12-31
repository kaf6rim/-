using System;
using System.Linq;
using Fogvale;
public static class GenerationChecks {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    static void CheckWatershed(int seed,string kind,int height,int teams){
        var generator=new MapGenerator(seed,kind,1024,height){OpposingBases=true,Factions=teams};
        var world=generator.Generate();
        Require(world.Camps.Fits(world)&&world.Water.Pending==0,"settled, connected watershed");
        int wet=0,spill=0;
        for(int z=world.MinXZ;z<=world.MaxXZ;z++)for(int x=world.MinXZ;x<=world.MaxXZ;x++){
            var c=world.Original(x,z);
            if(world.WaterTop(x,z)<=c.Base+.01)continue;
            wet++;
            if(c.Water<=c.Base)spill++;
            Require(c.Skin>=Block.Clay&&c.Skin<=Block.Stone,"land skin below water");
            Require(c.Cover==Cover.None&&c.Forest==0,"submerged growth");
        }
        Require(world.Water.SourceCount>0&&wet>=world.Water.SourceCount,"lost river");
        Require(spill*100<wet,"river flooded the hillside");
        if(kind=="lake")Require(generator.LakeCount>0,"missing basin");
        Console.WriteLine($"PASS {seed} {kind} sources={world.Water.SourceCount}, wet={wet}, spill={spill}");
    }
    static void CheckFlow(){
        var cells=Enumerable.Repeat(new Column(5,Block.Grass),32*32).ToArray();
        int centre=16*32+16;
        cells[centre]=new Column(3,Block.Gravel,water:5);
        cells[centre+1]=new Column(4,Block.Podzol,Cover.Fern,forest:200);
        var world=new VoxelWorld(32,64,cells);
        var bed=world.Original(1,0);
        Require(world.WaterTop(1,0)>4&&bed.Skin==Block.Sand&&bed.Forest==0&&bed.Cover==Cover.None,"flow bed");
        Require(cells[centre+1].Skin==Block.Podzol&&bed.Water==Column.Dry&&world.Water.SourceCount==1,"source mutation");
        Require(world.WaterTop(2,0)==Column.Dry&&world.Dig(2,4,0),"open bank");
        world.Water.Settle();
        Require(world.WaterTop(2,0)>4&&world.Fill(2,4,0,Block.Dirt),"flow through open bank");
        world.Water.Settle();
        Require(world.WaterTop(2,0)==Column.Dry&&world.Water.SourceCount==1,"restored bank");
        Console.WriteLine("PASS spill bed, digging and refilling");
    }
    public static void Main(){
        VoxelWorld Generate()=>new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=3}.Generate();
        var a=Generate();var b=Generate();
        Require(a.Camps.Sites.Length==3&&a.Camps.Fits(a),"valid bases");
        for(int x=a.MinXZ;x<=a.MaxXZ;x++)for(int z=a.MinXZ;z<=a.MaxXZ;z++)
            Require(a.Original(x,z).Equals(b.Original(x,z)),"seed mismatch");
        int n=0;a.PieceChanged+=(p,before,after)=>n++;
        int y=(int)a.Top(0,0);
        var revision=a.Revision;
        Require(a.Dig(0,y-1,0)&&n==1&&a.Revision>revision,"edit notification");
        CheckFlow();
        CheckWatershed(7,"mountains",640,5);
        CheckWatershed(38,"lake",480,4);
        Console.WriteLine("PASS terrain");
    }
}
