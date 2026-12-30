using System;
using System.Collections.Generic;
using System.IO;

namespace Fogvale
{
    public sealed partial class VoxelWorld
    {
        internal void ExistingEdits(Action<GridPoint,Piece> send){
            foreach(var col in edits)foreach(var kv in col.Value)
                send(new GridPoint(MinXZ+col.Key%Size,kv.Key,MinXZ+col.Key/Size),kv.Value);
        }
    }
    public sealed partial class WaterSimulation
    {
        internal void ExistingWater(Action<GridPoint> send){
            for(int i=0;i<columns.Length;i++){
                var col=columns[i];if(col==null)continue;
                int x=world.MinXZ+i%world.Size,z=world.MinXZ+i/world.Size;
                foreach(var kv in col.Cells)send(new GridPoint(x,kv.Key,z));
                foreach(int y in col.Sources)if(!col.Cells.ContainsKey(y))send(new GridPoint(x,y,z));
            }
        }
    }
    public sealed partial class MatchRecord
    {
        readonly HashSet<int> affected=new HashSet<int>();
        int[] version;
        byte[][] seen;
        float[][] height;
        bool[][] wet;
        List<int>[] lastLit;
        static void Grid(BinaryWriter dst,GridPoint p){dst.Write(p.X);dst.Write(p.Y);dst.Write(p.Z);}
        static void Cell(BinaryWriter dst,Piece p){
            dst.Write((byte)p.Material);dst.Write((byte)p.Shape);dst.Write(p.AlongX);dst.Write(p.Natural);
            dst.Write(p.Low);dst.Write(p.High);dst.Write(p.Thickness);dst.Write((byte)p.Grade);
            dst.Write((byte)p.Kind);dst.Write((byte)p.Role);dst.Write(p.Hp);
        }
        void InitialTerrain(){
            int n=world.Size*world.Size,sides=battle.Teams.Length;
            version=new int[sides];seen=new byte[sides][];height=new float[sides][];
            wet=new bool[sides][];lastLit=new List<int>[sides];
            for(int s=0;s<sides;s++){
                version[s]=-1;lastLit[s]=new List<int>();
                seen[s]=new byte[n];height[s]=new float[n];wet[s]=new bool[n];
            }
            // Commit an actual generated raster. A seed alone does not encode the
            // selected layout pass, meshes, edits, or post-settling water levels.
            for(int z=world.MinXZ;z<=world.MaxXZ;z++){
                Tag('M');w.Write(z);
                for(int x=world.MinXZ;x<=world.MaxXZ;x++){
                    var c=world.Original(x,z);
                    w.Write(c.Base);w.Write(c.Water);w.Write((byte)c.Skin);w.Write((byte)c.Cover);
                    w.Write(c.Forest);w.Write(c.Humidity);w.Write(army.Scene.Roads[(z-world.MinXZ)*world.Size+x-world.MinXZ]);
                }
                var marks=army.Scene.Scorch;
                if(marks!=null){
                    int first=(z-world.MinXZ)*world.Size;
                    for(int i=0;i<world.Size;i++)if(marks[first+i]!=0){
                        Tag('S');w.Write(z);w.Write(marks,first,world.Size);break;
                    }
                }
                stream.Flush();
            }
            foreach(var obj in army.Scene.Objects){
                Tag('L');w.Write(obj.Model??"");Pos(w,new Place(obj.X,obj.Y,obj.Z));w.Write(obj.Turns);
                w.Write(obj.Scale);w.Write(obj.Small);w.Write(obj.Tree!=null);
                if(obj.Tree!=null)Box(w,obj.Tree.Foot);
            }
            foreach(var box in army.Map.Barriers)BarrierDelta(box,true);
            world.ExistingEdits((p,v)=>{Tag('X');Grid(w,p);Cell(w,v);});
            world.Water.ExistingWater(WaterDelta);stream.Flush(true);
        }
        void Signal(Feedback e){
            if(Error!=null)return;
            Tag('F');w.Write(Shot);w.Write((byte)e.Kind);Pos(w,e.At);w.Write((byte)e.Material);w.Write(e.Scale);
        }
        void BarrierDelta(Barrier b,bool add){
            if(Error!=null)return;
            Tag('B');w.Write(add);Box(w,b);w.Write(CurrentOrder);w.Write(Shot);
        }
        void VoxelDelta(GridPoint at,Piece before,Piece after){
            if(Error!=null)return;
            Tag('D');Grid(w,at);Cell(w,before);Cell(w,after);w.Write(Shot);w.Write(CurrentOrder);
            affected.Add((at.Z-world.MinXZ)*world.Size+at.X-world.MinXZ);
        }
        void WaterDelta(GridPoint p){
            if(Error!=null)return;
            var a=world.Water.Get(p.X,p.Y,p.Z);
            Tag('W');Grid(w,p);w.Write(a.Level);w.Write(a.Dx);w.Write(a.Dz);w.Write(a.Source);w.Write(a.Falling);
            w.Write(a.Bottom);w.Write(a.Height);w.Write(world.Water.IsSource(p.X,p.Y,p.Z));w.Write(Shot);
            if(inside&&world.HasEdits(p.X,p.Z))affected.Add((p.Z-world.MinXZ)*world.Size+p.X-world.MinXZ);
            stream.Flush();
        }
        void TerrainStatus(){
            foreach(var i in affected){
                int x=i%world.Size+world.MinXZ,z=i/world.Size+world.MinXZ;
                Tag('G');w.Write(x);w.Write(z);w.Write(world.WaterTop(x,z));
                foreach(double y in world.Surfaces(x,z)){
                    var p=new Place(x,y,z);
                    w.Write(true);w.Write(y);w.Write(army.Map.Stand(p,Roster.worker));
                    w.Write(army.Map.Stand(p,Roster.car));w.Write(army.Map.Stand(p,Roster.tank));
                }
                w.Write(false);
            }
            affected.Clear();
            foreach(var t in army.Scene.FallingTrees){
                Tag('A');Pos(w,t.Root);w.Write(t.X);w.Write(t.Z);w.Write(t.Progress);w.Write(t.Height);
            }
        }
        void WritePlan(Project job){
            var p=job.Plan;
            Tag('Q');w.Write(job.Id);w.Write(job.Side);w.Write(job.Crew);w.Write((int)p.Kind);
            w.Write((int)p.Material);w.Write((int)p.Grade);w.Write(p.Width);w.Write(p.Thickness);w.Write(p.SupportSpan);
            w.Write(p.Cost);w.Write(p.Excavated);w.Write(p.Work);w.Write(p.Actions.Count);
            foreach(var op in p.Actions){
                Grid(w,op.Point);Cell(w,op.Expected);Cell(w,op.Value);w.Write(op.Cost);w.Write(op.Work);
            }
        }
        void Sight(int s){
            var r=battle.Intel[s];
            if(full||r.Revision!=version[s]){
                Tag('I');w.Write(s);w.Write(r.Revision);w.Write(full);
                version[s]=r.Revision;
                var old=lastLit[s];var a=seen[s];var h=height[s];var sea=wet[s];
                if(!full)foreach(int i in old)if(r.State[i]!=2){
                    a[i]=r.State[i];w.Write(i);w.Write(a[i]);w.Write(h[i]);w.Write(sea[i]);
                }
                var cells=full?r.Explored:r.Lit;
                foreach(int i in cells){
                    if(!full&&a[i]==r.State[i]&&h[i]==r.Surface[i]&&sea[i]==r.Water[i])continue;
                    a[i]=r.State[i];h[i]=r.Surface[i];sea[i]=r.Water[i];
                    w.Write(i);w.Write(a[i]);w.Write(h[i]);w.Write(sea[i]);
                }
                w.Write(-1);old.Clear();old.AddRange(r.Lit);
            }
            row.Write(r.Known.Count);
            foreach(var v in r.Known){
                row.Write(v.Key);row.Write(v.Value.level);row.Write(v.Value.hp);Box(row,v.Value.site.Lot);row.Write(v.Value.site.Turns);
            }
            Save('K',s);
        }
    }
}
