using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class VisionOrders
    {
        readonly Recon[] Intel;
        Recon.Layers layers;
        public VisionOrders(Recon[] intel){Intel=intel;}
        public bool Visible(int side,int x,int z)=>Intel[side].At(x,z)==2;
        public void Observe(IReadOnlyList<Unit> units,IReadOnlyList<Post> Posts,Func<int,IReadOnlyList<Post>> sites){
            for(int side=0;side<Intel.Length;side++){
                var info=Intel[side];
                foreach(var p in sites(side))if(p.Live)info.Source(p.At,p.Kind==Facility.Watch?8:4,TrialRules.Sight(p.Spec,p.Level));
                foreach(var u in units)if(u.Side==side&&u.Ready)info.Source(u.Position,u.Spec.Height*.9,u.Type.Sight);
                info.Refresh();
                if(side==0){
                    layers??=new Recon.Layers(info);
                    layers.Update();
                }
                info.ObserveLayers(layers,side,units);
                foreach(var p in Posts){
                    if(p.Side==side||Visible(side,p.At.I,p.At.J)){
                        if(p.Hp>0)info.Known[p.Id]=(p.Site,p.Level,p.Hp);
                        else info.Known.Remove(p.Id);
                    }
                }
            }
        }
    }
}
