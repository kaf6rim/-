using System;
using System.Collections.Generic;

namespace Fogvale
{
    // Render-only copies. Share the immutable substrate and initial stacks, never
    // edit a referenced dictionary in place or run the water solver on these maps.
    // Capture actual observations independently of the camera and the comparison
    // selector. Even debug switching sides cannot merge the two histories.
    public sealed class ReconTerrain : IDisposable
    {
        readonly VoxelWorld source;
        readonly IObservation battle;
        public readonly VoxelWorld Initial;
        readonly VoxelWorld[] memory;
        readonly Dictionary<int,bool>[] pending;
        readonly int[] last;
        readonly List<int> accepted=new List<int>();
        bool changed;
        public VoxelWorld Active=>memory[battle.Active];
        public ReconTerrain(VoxelWorld source,IObservation battle){
            this.source=source;this.battle=battle;
            Initial=new VoxelWorld(source,true);
            // Only local players render terrain. Each AI has its own authoritative Recon.
            int n=battle.Intel.Length;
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
