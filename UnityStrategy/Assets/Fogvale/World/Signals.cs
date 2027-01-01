using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed partial class Army
    {
        public event Action<Feedback> Signal;
        internal void Emit(Cue kind,Place at,Block material,float scale)=>Signal?.Invoke(new Feedback(kind,at,material,scale));
        public void Impact(Place p,Block material)=>Emit(Cue.Strike,p,material,.78f);
        public int Explosion(Place p,float radius){
            if(!(radius>0)||!World.Inside(p.I,p.J))return 0;
            radius=Min(radius,12);
            Works.Blast(p,radius,Units);
            Scene?.ScorchBlast(p,radius);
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
