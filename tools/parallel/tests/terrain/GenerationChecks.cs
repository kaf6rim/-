using System;
using System.Linq;
using Fogvale;
public static class GenerationChecks {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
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
        Console.WriteLine("PASS terrain");
    }
}
