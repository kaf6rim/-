using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class WorkInterrupt : IWorkInterrupt {
        readonly Construction terrain;
        readonly BuildingWorks sites;
        readonly Func<int,Post> resolve;
        public WorkInterrupt(Construction terrain,BuildingWorks sites,Func<int,Post> resolve){
            this.terrain=terrain;this.sites=sites;this.resolve=resolve;
        }
        public void Interrupt(WorkId task){
            switch(task.Kind){
                case WorkKind.None:return;
                case WorkKind.Terrain:terrain.Fail(task.Id);return;
                case WorkKind.Building:
                    var post=resolve(task.Id);
                    if(post.Busy)sites.Finish(post,true,false);
                    return;
                default:throw new ArgumentException("Unknown work assignment");
            }
        }
    }
}
