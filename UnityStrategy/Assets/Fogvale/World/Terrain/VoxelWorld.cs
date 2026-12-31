using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public static class WorldLimits { public const int FloorY=-64; }
    public readonly struct Column
    {
        public const short Dry=short.MinValue;
        public readonly short Base,Water;
        public readonly Block Skin;
        public readonly Cover Cover;
        public readonly byte Forest,Humidity;
        public Column(int height,Block skin,Cover cover=Cover.None,int water=Dry,byte forest=0,byte humidity=128)
        {
            Forest=forest; Humidity=humidity;
            Base=checked((short)height); Skin=skin; Cover=cover; Water=checked((short)water);
        }
        public Block Natural(int y)
        {
            if(y>=Base||y<WorldLimits.FloorY) return Block.Air;
            if(Skin==Block.Stone) return Block.Stone;
            return (Base-y) switch {1=>Block.Grass,2=>Block.Dirt,3=>Block.Sand,4=>Block.Gravel,_=>Block.Stone};
        }
    }

    // X and Z denote block centres. Top is exclusive. Natural geology and its
    // surface skin are immutable. Only authored voxels occupy the sparse map.
    public sealed partial class VoxelWorld
    {
        public const int FloorY=WorldLimits.FloorY,ChunkSize=32;
        public readonly int Size,MinXZ,MaxY;
        public readonly int LandscapeSeed;
        public int MaxXZ=>MinXZ+Size-1;
        public int Across=>Size/ChunkSize;
        public long Revision { get; private set; }
        public event Action<int> ChunkChanged,WaterChanged;
        public event Action<int,int,int,Block,Block> BlockChanged;
        public event Action<GridPoint,Piece,Piece> PieceChanged;
        public Func<int,int,int,bool> RootSupport { private get; set; }
        public WaterSimulation Water {get;}
        public static int AtlasTile(int layer)=>Baseline.Tiles[layer];
        readonly Column[] columns;
        readonly Dictionary<int,Dictionary<int,Piece>> edits=new Dictionary<int,Dictionary<int,Piece>>();
        readonly int[] editedCounts;
        readonly long[] versions;
        public VoxelWorld(int size,int maxY,Column[] initial,int landscapeSeed=0,CampPlan camps=null)
        {
            if(size<=0||size%ChunkSize!=0||initial.Length!=size*size) throw new ArgumentException("Invalid grid");
            Camps=camps; LandscapeSeed=landscapeSeed;
            Size=size; MinXZ=-size/2; MaxY=maxY; columns=(Column[])initial.Clone();
            versions=new long[Across*Across]; editedCounts=new int[versions.Length];
            Water=new WaterSimulation(this);
            // Finalize natural beds once, after initial flow and before observers
            // or vegetation exist. Spill cells stay flowing, never new sources.
            for(int i=0;i<columns.Length;i++){
                var c=columns[i];
                if(c.Skin>=Block.Path||Water.Top(i%Size+MinXZ,i/Size+MinXZ)<=c.Base+.01)continue;
                var bed=c.Skin<Block.Clay?Block.Sand:c.Skin;
                columns[i]=new Column(c.Base,bed,Cover.None,c.Water,0,c.Humidity);
            }
        }
        public bool Inside(int x,int z)=>(uint)(x-MinXZ)<Size&&(uint)(z-MinXZ)<Size;
        int Index(int x,int z)=>(z-MinXZ)*Size+x-MinXZ;
        public int ChunkAt(int x,int z)=>(z-MinXZ)/ChunkSize*Across+(x-MinXZ)/ChunkSize;
        public long Version(int chunk)=>versions[chunk];
        public bool HasEdits(int x,int z)=>Inside(x,z)&&edits.ContainsKey(Index(x,z));
        public bool Edited(int chunk)=>editedCounts[chunk]>0;
        public Column Original(int x,int z)=>Inside(x,z)?columns[Index(x,z)]:throw new ArgumentOutOfRangeException();
        public Block At(int x,int y,int z,bool display=false)
        {
            if(!Inside(x,z)||y<FloorY||y>=MaxY) return Block.Air;
            int i=Index(x,z);
            if(edits.Count>0&&edits.TryGetValue(i,out var map)&&map.TryGetValue(y,out var block)) return block.Material;
            var c=columns[i];
            return display&&y==c.Base-1?c.Skin:c.Natural(y);
        }
        public bool SurfaceIntact(int x,int z)
        {
            if(!Inside(x,z)) return false;
            int i=Index(x,z);
            return !edits.TryGetValue(i,out var map)||!map.ContainsKey(columns[i].Base-1);
        }
        public Piece Get(int x,int y,int z)
        {
            if(!Inside(x,z)||y<FloorY||y>=MaxY) return Piece.Air;
            int i=Index(x,z);
            if(edits.TryGetValue(i,out var map)&&map.TryGetValue(y,out var b)) return b;
            var m=columns[i].Natural(y);
            return m==Block.Air?Piece.Air:new Piece(m,true);
        }
        public Block CubeAt(int x,int y,int z,bool display=false)
        {
            if(Inside(x,z)&&edits.TryGetValue(Index(x,z),out var map)&&map.TryGetValue(y,out var b)&&b.Shape!=Shape.Cube)
                return Block.Air;
            return At(x,y,z,display);
        }
        public IEnumerable<(int row,Piece value)> Shapes(int x,int z)
        {
            if(Inside(x,z)&&edits.TryGetValue(Index(x,z),out var map))
                foreach(var pair in map) if(pair.Value.Shape!=Shape.Cube) yield return (pair.Key,pair.Value);
        }
        public double WaterTop(int x,int z)=>Water.Top(x,z);
        public bool Set(int x,int y,int z,Block block)=>Set(x,y,z,new Piece(block));
        public bool Set(int x,int y,int z,Piece piece)
        {
            Block block=piece.Material;
            if(!Inside(x,z)||y<FloorY||y>=MaxY||(block>Block.Iron&&block!=Block.Air)) return false;
            if(RootSupport!=null&&RootSupport(x,y,z))return false;
            Block surface=BlockChanged==null?Block.Air:At(x,y,z,true);
            int i=Index(x,z),chunk=ChunkAt(x,z);
            if(!edits.TryGetValue(i,out var map)){
                if(block==Block.Air&&y>=columns[i].Base) return false;
                edits[i]=map=new Dictionary<int,Piece>(); editedCounts[chunk]++;
            }
            var previous=Get(x,y,z);
            if(map.TryGetValue(y,out var old)&&old.Matches(piece)&&old.Grade==piece.Grade&&old.Hp==piece.Hp) return false;
            // Air below the natural surface is an explicit excavation.
            if(block==Block.Air&&y>=columns[i].Base){
                if(!map.Remove(y)) return false;
                if(map.Count==0){ edits.Remove(i); editedCounts[chunk]--; }
            }else map[y]=piece;
            int lo=Min(y,(int)Floor(Min(previous.MinY(y),piece.MinY(y))));
            int hi=Max(y,(int)Ceiling(Max(previous.MaxY(y),piece.MaxY(y)))-1);
            for(int row=lo;row<=hi;row++) Water.OnEdit(x,row,z);
            Touch(x,z,true);
            PieceChanged?.Invoke(new GridPoint(x,y,z),previous,piece);
            if(previous.Material!=block)BlockChanged?.Invoke(x,y,z,surface,block);
            return true;
        }
        public long LandRevision {get;private set;}
        public void Touch(int x,int z,bool land)
        {
            Revision++;
            if(land)LandRevision++;
            int left=(Max(MinXZ,x-2)-MinXZ)/ChunkSize,right=(Min(MaxXZ,x+2)-MinXZ)/ChunkSize;
            int near=(Max(MinXZ,z-2)-MinXZ)/ChunkSize,far=(Min(MaxXZ,z+2)-MinXZ)/ChunkSize;
            for(int b=near;b<=far;b++) for(int a=left;a<=right;a++){
                int id=b*Across+a;
                versions[id]=Revision;
                if(land) ChunkChanged?.Invoke(id); else WaterChanged?.Invoke(id);
            }
        }
        public bool Dig(int x,int y,int z)=>At(x,y,z)!=Block.Air&&Set(x,y,z,Block.Air);
        public bool CanFill(int x,int y,int z){
            if(!Inside(x,z)||y<FloorY||y>=MaxY||!Get(x,y,z).Empty)return false;
            if(edits.TryGetValue(Index(x,z),out var map))
                foreach(var pair in map){
                    var b=pair.Value;
                    if(b.Shape!=Shape.Cube&&b.MinY(pair.Key)<y+1&&b.MaxY(pair.Key)>y)return false;
                }
            return true;
        }
        public bool Fill(int x,int y,int z,Block block)=>block!=Block.Air&&CanFill(x,y,z)&&Set(x,y,z,block);

        // Only this interval may contain non-natural faces, including ceilings.
        public void Extent(int x,int z,out int low,out int high)
        {
            if(!Inside(x,z)){low=high=FloorY; return;}
            int i=Index(x,z);
            low=high=columns[i].Base;
            if(edits.Count==0||!edits.TryGetValue(i,out var map)) return;
            foreach(int y in map.Keys){low=Min(low,y); high=Max(high,y+1);}
            while(high>FloorY&&CubeAt(x,high-1,z)==Block.Air) high--;
        }
    }
}
