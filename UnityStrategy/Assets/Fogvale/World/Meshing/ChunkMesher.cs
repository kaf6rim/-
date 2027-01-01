using System;
using System.Collections.Generic;
using static System.Math;
using static Fogvale.VoxelWorld;

namespace Fogvale
{
    public enum Face : byte { Up,Down,East,West,North,South }

    // Quad origin is the first cell, not its corner. W follows X on Z faces,
    // Z on X faces. H follows Z for horizontal quads, Y for vertical ones.
    public struct Quad
    {
        public int X,Y,Z,W,H;
        public Face Face;
        public int Tile;
        public Quad(int x,int y,int z,int w,int h,Face face,int tile){
            X=x; Y=y; Z=z; W=w; H=h; Face=face; Tile=tile;
        }
    }
    public sealed class ChunkMesh
    {
        public readonly List<Quad> Solid=new List<Quad>(512);
    }

    public static class ChunkMesher
    {
        // Mesh tags only, outside the material atlas. Four cap variants
        // correspond to the two row directions, fallow and the headland.
        public const int Bed=15,SoilWall=19;
        const int N=ChunkSize,S=N+2;
        struct Cell {
            public int top,low;
            public double water;
            public Block skin;
            public byte crop;
            public bool changed,used;
        }
        static int I(int x,int z)=>(z+1)*S+x+1;
        static readonly Face[] Sides={Face.East,Face.West,Face.North,Face.South};
        static int Side(Block b)=>b==Block.Grass?10:b==Block.Podzol?11:(int)b;

        // A one-cell exact rim is shared by *both* levels. Exclude wet cells
        // and their banks from simplification. Edited chunks retain all solids.
        static void Reduce(Cell[] cells)
        {
            for(int z=1;z<N-1;z+=3) for(int x=1;x<N-1;x+=3){
                int sum=0; bool dry=true;
                for(int b=-1;b<=3&&dry;b++) for(int a=-1;a<=3;a++){
                    var c=cells[I(x+a,z+b)];
                    if(c.water!=Column.Dry||c.crop!=0){dry=false; break;}
                    if(a>=0&&a<3&&b>=0&&b<3) sum+=c.top;
                }
                if(!dry) continue;
                int height=Noise.RoundJS(sum/9.0);
                var mat=cells[I(x+1,z+1)].skin;
                for(int b=0;b<3;b++) for(int a=0;a<3;a++){
                    ref Cell c=ref cells[I(x+a,z+b)];
                    c.top=c.low=height; c.skin=mat;
                }
            }
        }
        static bool Matches(Cell c,Cell other)=>!other.used&&c.top==other.top&&c.crop==other.crop&&(c.crop!=0||c.skin==other.skin);
        static void Cap(Cell[] cells,List<Quad> output,int x,int z,int ox,int oz)
        {
            Cell c=cells[I(x,z)];
            if(c.used||c.top<=FloorY) return;
            int w=1,h=1;
            while(x+w<N&&Matches(c,cells[I(x+w,z)])) w++;
            while(z+h<N){
                int j=0;
                while(j<w&&Matches(c,cells[I(x+j,z+h)])) j++;
                if(j<w) break;
                h++;
            }
            for(int a=0;a<w;a++) for(int b=0;b<h;b++) cells[I(x+a,z+b)].used=true;
            output.Add(new Quad(x+ox,c.top,z+oz,w,h,Face.Up,c.crop!=0?Bed+c.crop-1:(int)c.skin));
        }
        static void Wall(List<Quad> output,int x,int z,int bottom,int top,Face face,int tile)
        {
            if(top<=bottom) return;
            if(output.Count>0){
                int last=output.Count-1;
                var prev=output[last];
                bool contiguous=face==Face.East||face==Face.West ?
                    prev.X==x&&prev.Z+prev.W==z:prev.Z==z&&prev.X+prev.W==x;
                if(contiguous&&prev.Face==face&&prev.Y==bottom&&prev.H==top-bottom&&prev.Tile==tile){
                    prev.W++; output[last]=prev; return;
                }
            }
            output.Add(new Quad(x,bottom,z,1,top-bottom,face,tile));
        }
        static void NaturalWall(List<Quad> output,Cell c,int x,int z,int bottom,Face face)
        {
            int y=c.top;
            if(bottom>=y) return;
            if(c.skin==Block.Stone){ Wall(output,x,z,bottom,y,face,(int)Block.Stone); return; }
            Wall(output,x,z,y-1,y,face,c.crop!=0?SoilWall:Side(c.skin));
            if(bottom<y-1) Wall(output,x,z,y-2,y-1,face,(int)Block.Dirt);
            if(bottom<y-2) Wall(output,x,z,y-3,y-2,face,(int)Block.Sand);
            if(bottom<y-3) Wall(output,x,z,y-4,y-3,face,(int)Block.Gravel);
            Wall(output,x,z,bottom,y-4,face,(int)Block.Stone);
        }
        // A neighbor excavation exposes faces of this column too. Scan only
        // potentially exposed intervals and coalesce equal vertical runs.
        static void EditedWall(VoxelWorld world,List<Quad> output,Cell c,Cell other,int x,int z,int dx,int dz,Face face)
        {
            int start=other.low;
            int run=-1;
            for(int y=start;y<=c.top;y++){
                var block=y<c.top&&world.CubeAt(x+dx,y,z+dz)==Block.Air?world.CubeAt(x,y,z,true):Block.Air;
                int tile=block==Block.Air?-1:c.crop!=0&&y==c.top-1?SoilWall:Side(block);
                if(tile==run) continue;
                if(run>=0) Wall(output,x,z,start,y,face,run);
                start=y; run=tile;
            }
        }
        public static ChunkMesh Build(VoxelWorld world,int id,bool coarse)=>Build(world,id,coarse,null);
        public static ChunkMesh Build(VoxelWorld world,int id,bool coarse,byte[] crops)
        {
            var result=new ChunkMesh();
            int ox=world.MinXZ+id%world.Across*N,oz=world.MinXZ+id/world.Across*N;
            var cells=new Cell[S*S];
            for(int z=-1;z<=N;z++) for(int x=-1;x<=N;x++){
                int wx=ox+x,wz=oz+z;
                ref Cell c=ref cells[I(x,z)];
                world.Extent(wx,wz,out c.low,out c.top);
                c.water=world.WaterTop(wx,wz);
                c.skin=world.CubeAt(wx,c.top-1,wz,true);
                c.changed=world.Inside(wx,wz)&&world.Edited(world.ChunkAt(wx,wz))&&world.HasEdits(wx,wz);
                if(crops!=null&&world.Inside(wx,wz)){
                    byte crop=crops[(wz-world.MinXZ)*world.Size+wx-world.MinXZ];
                    if(crop!=0&&world.SurfaceIntact(wx,wz)&&c.top==world.Original(wx,wz).Base)c.crop=crop;
                }
            }
            if(coarse&&!world.Edited(id)) Reduce(cells);
            for(int z=0;z<N;z++) for(int x=0;x<N;x++){
                Cell c=cells[I(x,z)];
                int wx=ox+x,wz=oz+z;
                Cap(cells,result.Solid,x,z,ox,oz);
                if(!c.changed) continue;
                for(int y=Max(c.low,FloorY+1);y<c.top;y++){
                    var below=world.CubeAt(wx,y-1,wz,true); var above=world.CubeAt(wx,y,wz,true);
                    if(below!=Block.Air&&above==Block.Air) result.Solid.Add(new Quad(wx,y,wz,1,1,Face.Up,(int)below));
                    if(above!=Block.Air&&below==Block.Air) result.Solid.Add(new Quad(wx,y,wz,1,1,Face.Down,(int)above));
                }
            }
            foreach(var face in Sides){
                int dx=face==Face.East?1:face==Face.West?-1:0,dz=face==Face.North?1:face==Face.South?-1:0;
                for(int row=0;row<N;row++) for(int col=0;col<N;col++){
                    int x=dx==0?col:row,z=dx==0?row:col;
                    Cell c=cells[I(x,z)],other=cells[I(x+dx,z+dz)];
                    int wx=ox+x,wz=oz+z;
                    if(c.top<=other.low||!world.Inside(wx+dx,wz+dz)) continue;
                    if(c.changed||other.changed) EditedWall(world,result.Solid,c,other,wx,wz,dx,dz,face);
                    else NaturalWall(result.Solid,c,wx,wz,other.top,face);
                }
            }
            return result;
        }
    }
}
