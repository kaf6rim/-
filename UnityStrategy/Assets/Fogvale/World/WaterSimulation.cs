using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public readonly struct WaterCell
    {
        public readonly int Level,Dx,Dz;
        public readonly bool Source,Falling;
        public readonly double Bottom,Height;
        public bool Wet=>Height-Bottom>.01;
        internal WaterCell(int level,bool source,bool falling,int dx,int dz,double bottom,double height){
            Level=level; Source=source; Falling=falling; Dx=dx; Dz=dz; Bottom=bottom; Height=height;
        }
        internal bool Same(WaterCell w)=>Level==w.Level&&Source==w.Source&&Falling==w.Falling&&
            Dx==w.Dx&&Dz==w.Dz&&Bottom==w.Bottom&&Height==w.Height;
    }

    // FIFO order, source precedence and neighbor order match water-simulation.js.
    // Each column indexes its own sparse vertical stack. Dry columns cost one reference.
    public sealed partial class WaterSimulation
    {
        public event Action<GridPoint> FluidChanged;
        public const int PerTick=450,HorizontalRange=7;
        sealed class Stack
        {
            public readonly Dictionary<int,WaterCell> Cells=new Dictionary<int,WaterCell>();
            public readonly HashSet<int> Sources=new HashSet<int>();
            public double Top=Column.Dry;
            public void Refresh(){
                Top=Column.Dry;
                foreach(var pair in Cells) Top=Max(Top,pair.Key+pair.Value.Height);
            }
        }
        readonly VoxelWorld world;
        readonly Stack[] columns;
        readonly Queue<GridPoint> queue=new Queue<GridPoint>();
        readonly HashSet<GridPoint> scheduled=new HashSet<GridPoint>();
        readonly Dictionary<int,bool> changed=new Dictionary<int,bool>();
        static readonly (int x,int z)[] Sides={(1,0),(-1,0),(0,1),(0,-1)};
        public int Pending=>queue.Count;
        public int Count {get;private set;}
        public long Updates {get;private set;}
        public long Revision {get;private set;}
        public int SourceCount {get;private set;}
        int Index(int x,int z)=>(z-world.MinXZ)*world.Size+x-world.MinXZ;
        Stack At(int x,int z)=>world.Inside(x,z)?columns[Index(x,z)]:null;
        public double Top(int x,int z)=>At(x,z)?.Top??Column.Dry;
        public double DesignLevel(int x,int z)
        {
            var col=At(x,z);
            if(col==null) return double.NegativeInfinity;
            double top=col.Top==Column.Dry?double.NegativeInfinity:col.Top;
            foreach(int y in col.Sources) top=Max(top,y+1);
            return top;
        }
        public WaterCell Get(int x,int y,int z)
        {
            var col=At(x,z);
            return col!=null&&col.Cells.TryGetValue(y,out var c)?c:default;
        }
        public bool IsSource(int x,int y,int z)=>At(x,z)?.Sources.Contains(y)??false;
        public IEnumerable<KeyValuePair<int,WaterCell>> Cells(int x,int z)
        {
            var col=At(x,z);
            if(col!=null) foreach(var pair in col.Cells) yield return pair;
        }
        public double Depth(int x,int z,double foot)
        {
            double top=foot;
            for(int y=(int)Floor(foot+.01);y<=world.MaxY;y++){
                var w=Get(x,y,z);
                if(!w.Wet||y+w.Bottom>top+.02) break;
                top=Max(top,y+w.Height);
            }
            return Max(0,top-foot);
        }
        internal WaterSimulation(VoxelWorld map)
        {
            world=map; columns=new Stack[map.Size*map.Size];
            var sources=new List<GridPoint>();
            for(int z=map.MinXZ;z<=map.MaxXZ;z++) for(int x=map.MinXZ;x<=map.MaxXZ;x++){
                Column c=map.Original(x,z);
                if(c.Water<=c.Base) continue;
                var col=columns[Index(x,z)]=new Stack{Top=c.Water};
                int source=c.Water-1;
                col.Sources.Add(source); SourceCount++; sources.Add(new GridPoint(x,source,z));
                for(int y=c.Base;y<=source;y++){
                    col.Cells[y]=new WaterCell(0,y==source,y!=source,0,0,0,1); Count++;
                }
            }
            // Queue exposed banks only after all generated sources exist.
            foreach(var p in sources) foreach(var (dx,dz) in Sides){
                int x=p.X+dx,z=p.Z+dz;
                if(!map.Inside(x,z)) continue;
                int floor=map.Original(x,z).Base,bed=map.Original(p.X,p.Z).Base;
                if(floor<=p.Y&&!Get(x,p.Y,z).Wet) Schedule(x,p.Y,z);
                if(floor<=bed&&!Get(x,bed,z).Wet) Schedule(x,bed,z);
            }
            Settle(1600);
        }
        void Schedule(int x,int y,int z)
        {
            if(!world.Inside(x,z)||y<VoxelWorld.FloorY||y>world.MaxY) return;
            var p=new GridPoint(x,y,z);
            if(scheduled.Add(p)) queue.Enqueue(p);
        }
        void Around(int x,int y,int z)
        {
            Schedule(x,y,z); Schedule(x+1,y,z); Schedule(x-1,y,z);
            Schedule(x,y+1,z); Schedule(x,y-1,z); Schedule(x,y,z+1); Schedule(x,y,z-1);
        }
        public void SetSource(int x,int y,int z,bool enabled=true)
        {
            if(!world.Inside(x,z)||y<VoxelWorld.FloorY||y>=world.MaxY) throw new ArgumentOutOfRangeException();
            int i=Index(x,z);
            var col=columns[i];
            if(col==null&&!enabled)return;
            col??=columns[i]=new Stack();
            if(!(enabled?col.Sources.Add(y):col.Sources.Remove(y)))return;
            SourceCount+=enabled?1:-1; Revision++;
            // A source may be withdrawn before its first queued update.
            if(col.Cells.Count==0&&col.Sources.Count==0)columns[i]=null;
            // Bridge clearance reads DesignLevel synchronously. Invalidate
            // cached routes here even if no fluid cell changes during Step.
            if(world.HasEdits(x,z))world.Touch(x,z,false);
            FluidChanged?.Invoke(new GridPoint(x,y,z));
            Around(x,y,z);
        }
        internal void OnEdit(int x,int y,int z)
        {
            if(IsSource(x,y,z)&&!Open(x,y,z)) SetSource(x,y,z,false);
            else Around(x,y,z);
        }
        bool Open(int x,int y,int z){
            var r=world.FluidRange(x,y,z);
            return r.top-r.bottom>.01;
        }
        WaterCell Desired(int x,int y,int z)
        {
            var (bottom,top)=world.FluidRange(x,y,z);
            if(top-bottom<=.01) return default;
            if(IsSource(x,y,z)) return new WaterCell(0,true,false,0,0,bottom,top);
            var above=Get(x,y+1,z);
            if(above.Wet) return new WaterCell(0,false,true,above.Dx,above.Dz,bottom,top);
            WaterCell best=default;
            foreach(var (dx,dz) in Sides){
                var w=Get(x+dx,y,z+dz);
                if(!w.Wet||w.Level>=HorizontalRange||(!w.Source&&Open(x+dx,y-1,z+dz))) continue;
                int level=w.Level+1;
                double h=Min(top,1-level/8.0);
                if(h>bottom+.01&&(!best.Wet||level<best.Level)) best=new WaterCell(level,false,false,-dx,-dz,bottom,h);
            }
            return best;
        }
        public int Step(int budget=PerTick)
        {
            int done=0;
            while(done<budget&&queue.Count>0){
                var p=queue.Dequeue(); scheduled.Remove(p); done++;
                int x=p.X,y=p.Y,z=p.Z,i=Index(x,z);
                var old=Get(x,y,z); var next=Desired(x,y,z);
                if(old.Same(next)) continue;
                var col=columns[i]??=new Stack();
                if(!changed.ContainsKey(i)) changed.Add(i,col.Cells.Count>0);
                if(next.Wet){
                    if(!old.Wet) Count++;
                    col.Cells[y]=next;
                    if(y+old.Height>=col.Top&&old.Height>next.Height) col.Refresh();
                    else col.Top=Max(col.Top,y+next.Height);
                }else{
                    col.Cells.Remove(y); Count--;
                    if(y+old.Height>=col.Top) col.Refresh();
                    if(col.Cells.Count==0&&col.Sources.Count==0) columns[i]=null;
                }
                FluidChanged?.Invoke(p);
                Around(x,y,z);
            }
            Updates+=done;
            if(changed.Count!=0) Revision++;
            foreach(var pair in changed){
                int i=pair.Key;
                bool wet=columns[i]!=null&&columns[i].Cells.Count>0;
                world.Touch(world.MinXZ+i%world.Size,world.MinXZ+i/world.Size,wet!=pair.Value);
            }
            changed.Clear();
            return done;
        }
        public int Settle(int limit=1000)
        {
            int steps=0;
            while(Pending>0&&steps<limit){ Step(4000); steps++; }
            if(Pending>0) throw new InvalidOperationException("水体未收敛");
            return steps;
        }
    }
}
