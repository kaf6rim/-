using System;
using System.Collections.Generic;

namespace Fogvale
{
    // Render-only copies. Share the immutable substrate and initial stacks, never
    // edit a referenced dictionary in place or run the water solver on these maps.
    public sealed partial class WaterSimulation
    {
        internal WaterSimulation(VoxelWorld map, WaterSimulation source, bool initial)
        {
            world=map;
            columns=(Stack[])source.columns.Clone();
            if(!initial)return;
            // Large lakes repeat many identical vertical stacks. Intern each
            // contiguous natural stack once, retaining exact flowing bank cells.
            var lake=new Dictionary<(int,int),Stack>();
            for(int k=0;k<columns.Length;k++){
                var s=columns[k];
                if(s==null)continue;
                int top=(int)s.Top;
                bool still=s.Top==top&&s.Sources.Count==1&&s.Sources.Contains(top-1);
                for(int y=top-s.Cells.Count;still&&y<top;y++)
                    still=s.Cells.TryGetValue(y,out var w)&&w.Same(new WaterCell(0,y==top-1,y!=top-1,0,0,0,1));
                if(!still)columns[k]=Copy(s);
                else if(lake.TryGetValue((top,s.Cells.Count),out var shared))columns[k]=shared;
                else columns[k]=lake[(top,s.Cells.Count)]=Copy(s);
            }
        }
        static Stack Copy(Stack s){
            if(s==null)return null;
            var copy=new Stack{Top=s.Top};
            foreach(var p in s.Cells)copy.Cells.Add(p.Key,p.Value);
            foreach(int y in s.Sources)copy.Sources.Add(y);
            return copy;
        }
        internal void Observe(int index, WaterSimulation source)=>columns[index]=Copy(source.columns[index]);
    }

    public sealed partial class VoxelWorld
    {
        internal VoxelWorld(VoxelWorld source,bool initial){
            CableEdges=source.CableEdges;
            Size=source.Size;MinXZ=source.MinXZ;MaxY=source.MaxY;LandscapeSeed=source.LandscapeSeed;
            columns=source.columns;
            versions=new long[source.versions.Length];editedCounts=(int[])source.editedCounts.Clone();
            foreach(var pair in source.edits)edits.Add(pair.Key,initial?new Dictionary<int,Piece>(pair.Value):pair.Value);
            Water=new WaterSimulation(this,source.Water,initial);
        }
        internal void RememberColumn(VoxelWorld source,int index,bool solid){
            int x=MinXZ+index%Size,z=MinXZ+index/Size;
            if(solid){
                int id=ChunkAt(x,z);
                if(edits.Remove(index))editedCounts[id]--;
                if(source.edits.TryGetValue(index,out var col)){
                    edits[index]=new Dictionary<int,Piece>(col);
                    editedCounts[id]++;
                }
            }
            bool changedShore=(WaterTop(x,z)==Column.Dry)!=(source.WaterTop(x,z)==Column.Dry);
            Water.Observe(index,source.Water);
            Touch(x,z,solid||changedShore);
        }
    }

    // Capture actual observations independently of the camera and the comparison
    // selector. Even debug switching sides cannot merge the two histories.
    public sealed class ReconTerrain : IDisposable
    {
        readonly VoxelWorld source;
        readonly Engagement battle;
        public readonly VoxelWorld Initial;
        readonly VoxelWorld[] memory;
        readonly Dictionary<int,bool>[] pending;
        readonly int[] last;
        readonly List<int> accepted=new List<int>();
        bool changed;
        public VoxelWorld Active=>memory[battle.Active];
        public ReconTerrain(VoxelWorld source,Engagement battle){
            this.source=source;this.battle=battle;
            Initial=new VoxelWorld(source,true);
            // Only local players render terrain. Each AI has its own authoritative Recon.
            int n=battle.Teams.Length;
            memory=new VoxelWorld[n];pending=new Dictionary<int,bool>[n];last=new int[n];
            for(int i=0;i<n;i++){memory[i]=new VoxelWorld(Initial,false);pending[i]=new Dictionary<int,bool>();last[i]=-1;}
            source.PieceChanged+=Solid;source.Water.FluidChanged+=Fluid;
        }
        public void Dispose(){source.PieceChanged-=Solid;source.Water.FluidChanged-=Fluid;}
        void Solid(GridPoint p,Piece before,Piece after)=>Changed(p,true);
        void Fluid(GridPoint p)=>Changed(p,false);
        void Changed(GridPoint p,bool solid){
            int id=battle.Intel[0].Index(p.X,p.Z);
            changed=true;
            foreach(var set in pending)set[id]=solid||set.TryGetValue(id,out bool wasSolid)&&wasSolid;
        }
        public void Refresh(){
            for(int side=0;side<memory.Length;side++){
                var sight=battle.Intel[side];
                if(!changed&&last[side]==sight.Revision)continue;
                last[side]=sight.Revision;
                var set=pending[side];
                accepted.Clear();
                foreach(var p in set)if(sight.State[p.Key]==2){
                    memory[side].RememberColumn(source,p.Key,p.Value);
                    accepted.Add(p.Key);
                }
                foreach(int i in accepted)set.Remove(i);
            }
            changed=false;
        }
    }
}
