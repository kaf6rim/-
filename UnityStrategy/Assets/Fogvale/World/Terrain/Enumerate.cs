using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class VoxelWorld
    {
        public void ExistingEdits(Action<GridPoint,Piece> send){
            foreach(var col in edits)foreach(var kv in col.Value)
                send(new GridPoint(MinXZ+col.Key%Size,kv.Key,MinXZ+col.Key/Size),kv.Value);
        }
    }
    public sealed partial class WaterSimulation
    {
        public void ExistingWater(Action<GridPoint> send){
            for(int i=0;i<columns.Length;i++){
                var col=columns[i];if(col==null)continue;
                int x=world.MinXZ+i%world.Size,z=world.MinXZ+i/world.Size;
                foreach(var kv in col.Cells)send(new GridPoint(x,kv.Key,z));
                foreach(int y in col.Sources)if(!col.Cells.ContainsKey(y))send(new GridPoint(x,y,z));
            }
        }
    }
}
