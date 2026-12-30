using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class VoxelWorld
    {
        // Decorative rigging is anchored to a specific surviving bridge slab.
        public readonly Dictionary<GridPoint,(int length,int offset,int side)> CableEdges=new Dictionary<GridPoint,(int,int,int)>();

        // A pre-match dry run. These surveyed columns have no prior edits.
        // No water solving, journal, or world events until the plan is accepted.
        public bool SurveyTrial(IReadOnlyList<(GridPoint Point,Piece Value)> changes,Func<bool> canTraverse){
            foreach(var op in changes)if(HasEdits(op.Point.X,op.Point.Z))return false;
            bool open;
            try{
                foreach(var op in changes){
                    var p=op.Point;int id=Index(p.X,p.Z);
                    if(!edits.TryGetValue(id,out var rows))edits[id]=rows=new Dictionary<int,Piece>();
                    rows[p.Y]=op.Value;
                }
                open=canTraverse();
            }finally{
                foreach(var op in changes)edits.Remove(Index(op.Point.X,op.Point.Z));
            }
            return open;
        }
    }
}
