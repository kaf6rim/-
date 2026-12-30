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
        internal readonly Barrier Foot;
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
        internal IReadOnlyList<TreeState> FallingTrees=>falling;
        internal int BreakRoots(Place p,double radius){
            int affected=0;
            int r=(int)Ceiling(radius);
            for(int z=p.J-r;z<=p.J+r;z++)for(int x=p.I-r;x<=p.I+r;x++){
                if(!roots.TryGetValue((x,z),out var tree)||tree.Phase!=TreePhase.Standing)continue;
                double dx=x-p.X,dz=z-p.Z,dy=tree.Root.Y+.17-p.Y,d=Sqrt(dx*dx+dz*dz);
                if(d*d+dy*dy>radius*radius)continue;
                double a=d<.001?(x*7+z*13)*.71:Atan2(dx,dz);
                tree.X=Sin(a);tree.Z=Cos(a);tree.Phase=TreePhase.Falling;
                falling.Add(tree);affected++;
                army.Emit(Cue.Crack,tree.Root,Block.Wood,1);
            }
            return affected;
        }
        internal void AdvanceTrees(double dt){
            bool removed=false;
            for(int i=falling.Count-1;i>=0;i--){
                var t=falling[i];
                double old=t.Progress;
                t.Progress=Min(1,old+dt/TreeState.Duration);
                if((int)(old*6)!=(int)(t.Progress*6))army.Emit(Cue.Leaves,t.Tip(t.Progress),Block.Grass,.87f);
                if(t.Progress<1)continue;
                t.Phase=TreePhase.Removed;
                var root=t.Root;roots.Remove((root.I,root.J));falling.RemoveAt(i);TreeCount--;removed=true;
                army.Map.RemoveTree(t.Foot);
                var tip=t.Tip(1);
                army.Emit(Cue.Fall,tip,Block.Wood,1.35f);
                double water=w.WaterTop(tip.I,tip.J);
                if(water>=tip.Y-1)army.Splash(new Place(tip.X,water,tip.Z),2.4,7);
            }
            if(removed)Objects.RemoveAll(obj=>obj.Tree?.Phase==TreePhase.Removed);
        }
    }
    public sealed partial class Army
    {
        public event Action<Feedback> Signal;
        internal void Emit(Cue kind,Place at,Block material,float scale)=>Signal?.Invoke(new Feedback(kind,at,material,scale));
        public void Impact(Place p,Block material)=>Emit(Cue.Strike,p,material,.78f);
        public int Explosion(Place p,float radius){
            if(!(radius>0)||!World.Inside(p.I,p.J))return 0;
            radius=Min(radius,12);
            Works.Blast(p,radius,Units);
            var mat=World.At(p.I,(int)Floor(p.Y-.05),p.J,true);
            Emit(Cue.Blast,p,mat==Block.Air?Block.Dirt:mat,radius);
            return Scene?.BreakRoots(p,radius)??0;
        }
        public void Splash(Place point,double width,double speed)=>
            Emit(Cue.Splash,point,Block.Air,(float)Min(3.4,.3+width*.32+Abs(speed)*.095));
        readonly Dictionary<int,(bool wet,double next,double vertical)> wakes=new Dictionary<int,(bool,double,double)>();
        void WaterContact(Unit u){
            if(Signal==null)return;
            wakes.TryGetValue(u.Id,out var last);
            var p=u.Position;double depth=World.Water.Depth(p.I,p.J,p.Y);
            bool wet=depth>.045;
            if(wet&&(!last.wet||u.Speed>1.2&&u.Travel>=last.next)){
                double width=Max(u.Spec.Width,u.Spec.Radius*2);
                Splash(new Place(p.X,p.Y+depth,p.Z),width*(last.wet?.61:1),Max(u.Speed,Abs(last.vertical)));
                last.next=u.Travel+Max(.93,u.Speed*.18);
            }
            wakes[u.Id]=(wet,last.next,u.Vertical);
        }
    }
}
