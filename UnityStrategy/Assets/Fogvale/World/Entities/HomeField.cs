using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    // A read-only sample of one team's emergency grid. Its footprint is fixed at deployment.
    public readonly struct HomeField
    {
        public readonly Place Center;
        readonly int side;
        public readonly double Radius,Strength;
        public readonly int Remaining;
        internal HomeField(Place center,IReadOnlyList<Post> opening){
            side=opening[0].Side;Center=center;Radius=TrialRules.GridRadius;Strength=1;Remaining=TrialRules.GridEnd;
            foreach(var p in opening){
                p.OpeningSite=true;
                var lot=p.Site.Lot;
                double x=Abs(center.X-lot.X)+lot.HalfX,z=Abs(center.Z-lot.Z)+lot.HalfZ;
                Radius=Max(Radius,Ceiling(Sqrt(x*x+z*z))+TrialRules.GridMargin);
            }
        }
        HomeField(HomeField grid,double seconds){
            side=grid.side;Center=grid.Center;Radius=grid.Radius;
            double t=Max(0,seconds-TrialRules.GridStable)/(TrialRules.GridEnd-TrialRules.GridStable);
            Remaining=Max(0,(int)Ceiling(TrialRules.GridEnd-seconds-1e-8));
            Strength=Remaining==0?0:Max(0,1-t*t);
        }
        internal HomeField AtTime(double seconds)=>Radius>0?new HomeField(this,seconds):default;
        public bool Covers(Place at)=>Strength>0&&Center.Distance(at)<=Radius;
        public double Reduction(Post p)=>p.Side==side&&p.OpeningSite&&p.Live?Strength*TrialRules.GridReduction:0;
        double Support(Contact target){
            if(Strength<=0||!target.Live||target.Side!=side)return 0;
            if(target.P!=null)return target.P.Live&&target.P.Spec.Gun!=null&&Covers(target.At)?Strength:0;
            if(target.U.Type==null)return 0;
            return Strength*Max(0,Min(1,(Radius-Center.Distance(target.At))/(Radius-TrialRules.GridCore)));
        }
        public double FireBonus(Contact source){
            bool Direct(Weapon w)=>w!=null&&w.Type!=Fire.HE;
            if(source.U!=null&&!Direct(source.U.Type?.Gun)&&!Direct(source.U.Type?.Second))return 0;
            return Support(source)*(source.U!=null?TrialRules.GridUnitBonus:TrialRules.GridGunBonus);
        }
        public int Capacity(Contact target){
            double factor=Support(target);
            return factor<=0?0:(int)Floor((target.P?.MaxHp??target.U.Type.Health)*TrialRules.GridBuffer*factor+1e-8);
        }
        public int Buffer(Contact target)=>Max(0,Capacity(target)-(target.P?.GridSpent??target.U?.GridSpent??0));

        // Absorbed HP is never restored by leaving the perimeter, upgrading, or rebuilding.
        internal int Absorb(Contact target,int incoming){
            if(Strength<=0)return incoming;
            int saved=Min(incoming,Buffer(target));
            if(target.U!=null){target.U.GridSpent+=saved;return incoming-saved;}
            var post=target.P;
            post.GridSpent+=saved;
            int rest=incoming-saved;
            double fraction=Reduction(post);
            if(fraction==0||rest==0)return rest;
            double exact=post.GridFraction+rest*(1-fraction);
            int loss=(int)Floor(exact+1e-8);
            post.GridFraction=exact-loss;
            return loss;
        }
    }
}
