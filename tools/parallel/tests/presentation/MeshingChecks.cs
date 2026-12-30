using System;
using System.Linq;
using Fogvale;
public static class MeshingChecks {
    static void Require(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Main(){
        var cells=Enumerable.Repeat(new Column(10,Block.Grass),64*64).ToArray();
        var world=new VoxelWorld(64,128,cells);
        var r=world.Revision;
        var mesh=ChunkMesher.Build(world,0,false);
        Require(mesh.Solid.Count>0&&world.Revision==r,"render mutated world");
        Require(world.Dig(-16,9,-16),"dig");
        var next=world.Revision;
        var edited=ChunkMesher.Build(world,0,false);
        Require(edited.Solid.Count!=mesh.Solid.Count&&world.Revision==next,"surface invalidation");
        Console.WriteLine("PASS presentation");
    }
}
