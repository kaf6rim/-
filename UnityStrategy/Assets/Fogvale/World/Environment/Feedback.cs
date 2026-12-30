using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public enum Cue { Strike,Blast,Splash,Crack,Leaves,Fall }
    public readonly struct Feedback
    {
        public readonly Cue Kind;
        public readonly Place At;
        public readonly Block Material;
        public readonly float Scale;
        public Feedback(Cue kind,Place at,Block material,float scale){Kind=kind;At=at;Material=material;Scale=scale;}
    }
    public enum TreePhase { Standing,Falling,Removed }
    public sealed class TreeState
    {
        public const double Duration=1.65;
        public readonly Barrier Foot;
        public readonly Place Root;
        public TreePhase Phase {get;internal set;}
        public double Progress {get;internal set;}
        public double X {get;internal set;}
        public double Z {get;internal set;}
        public double Height=>Foot.Height;
        public double Angle(double t)=>1.52*Sin(Min(1,t/.924)*Min(1,t/.924)*PI*.5)
            -.048*Pow(Sin(PI*Max(0,t-.924)/.076),2);
        public Place Tip(double t){
            double a=Angle(t),r=Height*Sin(a);
            return new Place(Root.X+r*X,Root.Y+Height*Cos(a),Root.Z+r*Z);
        }
        internal TreeState(Barrier foot){Foot=foot;Root=new Place(foot.X,foot.Bottom,foot.Z);}
    }
    public sealed partial class Landscape
    {
        readonly Dictionary<(int,int),TreeState> roots=new Dictionary<(int,int),TreeState>();
        readonly List<TreeState> falling=new List<TreeState>();
        public IReadOnlyList<TreeState> FallingTrees=>falling;
        public int BreakRoots(Place p,double radius){
            int affected=0;
            int r=(int)Ceiling(radius);
            for(int z=p.J-r;z<=p.J+r;z++)for(int x=p.I-r;x<=p.I+r;x++){
                if(!roots.TryGetValue((x,z),out var tree)||tree.Phase!=TreePhase.Standing)continue;
                double dx=x-p.X,dz=z-p.Z,dy=tree.Root.Y+.17-p.Y,d=Sqrt(dx*dx+dz*dz);
                if(d*d+dy*dy>radius*radius)continue;
                double a=d<.001?(x*7+z*13)*.71:Atan2(dx,dz);
                tree.X=Sin(a);tree.Z=Cos(a);tree.Phase=TreePhase.Falling;
                falling.Add(tree);affected++;
                field.Emit(Cue.Crack,tree.Root,Block.Wood,1);
            }
            return affected;
        }
        public void AdvanceTrees(double dt){
            bool removed=false;
            for(int i=falling.Count-1;i>=0;i--){
                var t=falling[i];
                double old=t.Progress;
                t.Progress=Min(1,old+dt/TreeState.Duration);
                if((int)(old*6)!=(int)(t.Progress*6))field.Emit(Cue.Leaves,t.Tip(t.Progress),Block.Grass,.87f);
                if(t.Progress<1)continue;
                t.Phase=TreePhase.Removed;
                var root=t.Root;roots.Remove((root.I,root.J));falling.RemoveAt(i);TreeCount--;removed=true;
                field.Map.RemoveTree(t.Foot);
                var tip=t.Tip(1);
                field.Emit(Cue.Fall,tip,Block.Wood,1.35f);
                double water=w.WaterTop(tip.I,tip.J);
                if(water>=tip.Y-1)field.Splash(new Place(tip.X,water,tip.Z),2.4,7);
            }
            if(removed)Objects.RemoveAll(obj=>obj.Tree?.Phase==TreePhase.Removed);
        }
    }
}
