namespace Fogvale {
    public sealed partial class Engagement : IWorkInterrupt {
        internal IWorkInterrupt WorkInterrupt=>this;
        void IWorkInterrupt.Interrupt(WorkId task) {
            switch(task.Kind) {
                case WorkKind.None:return;
                case WorkKind.Terrain: army.Works.Fail(task.Id);return;
                case WorkKind.Building:
                    var post=Posts[task.Id-1];
                    if(post.Busy)Finish(post,true,false);
                    return;
                default: throw new System.ArgumentException("Unknown work assignment");
            }
        }
    }
}
