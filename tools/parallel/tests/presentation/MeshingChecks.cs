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
        // Entire field is level. Expose one side on a natural step and a
        // different side by excavation. Neither may use the grass fringe.
        int K(int x,int z)=>(z+32)*64+x+32;
        var farm=new byte[64*64];
        for(int x=-17;x<=-10;x++)for(int z=-17;z<=-10;z++)farm[K(x,z)]=(byte)(x==-17?4:1);
        cells[K(-18,-14)]=new Column(9,Block.Grass);
        var field=new VoxelWorld(64,128,cells);
        foreach(bool cut in new[]{false,true}){
            if(cut)Require(field.Dig(-14,9,-14),"crater");
            foreach(bool coarse in new[]{false,true}){
                var quads=ChunkMesher.Build(field,0,coarse,farm).Solid;
                Require(quads.Where(q=>q.Tile>=ChunkMesher.Bed&&q.Tile<ChunkMesher.SoilWall)
                    .Sum(q=>q.W*q.H)==(cut?63:64),"lost cultivated cap or re-covered crater");
                Require(quads.Where(q=>q.Tile==ChunkMesher.SoilWall).Sum(q=>q.W)==(cut?5:1),"missing soil bank");
                Require(!quads.Any(q=>q.Tile==10&&farm[K(q.X,q.Z)]!=0),"grass side on tilled earth");
            }
        }
        Console.WriteLine("PASS presentation");
    }
}
