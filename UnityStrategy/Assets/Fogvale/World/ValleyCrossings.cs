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
        internal bool TryCrossing(ProjectPlan plan,Passage path,Place a,Place b){
            foreach(var op in plan.Actions)if(HasEdits(op.Point.X,op.Point.Z))return false;
            bool open;
            try{
                foreach(var op in plan.Actions){
                    var p=op.Point;int id=Index(p.X,p.Z);
                    if(!edits.TryGetValue(id,out var rows))edits[id]=rows=new Dictionary<int,Piece>();
                    rows[p.Y]=op.Value;
                }
                open=path.Sweep(a,b,Roster.worker)&&path.Sweep(a,b,Roster.car);
            }finally{
                foreach(var op in plan.Actions)edits.Remove(Index(op.Point.X,op.Point.Z));
            }
            if(!open)return false;
            foreach(var op in plan.Actions){
                var p=op.Point;var part=op.Value;
                if(plan.Kind==ProjectKind.Bridge){
                    part=new Piece(part.Material,false,part.Kind,part.Grade,part.Hp,part.Shape,part.AlongX,part.Low,
                        part.High,part.Thickness,Part.Deck);
                    int lateral=part.AlongX?p.Z-a.J:p.X-a.I;
                    if(Abs(lateral)==plan.Width/2)CableEdges[p]=((int)a.Distance(b)-6,(part.AlongX?p.X-a.I:p.Z-a.J)-3,Sign(lateral));
                }
                Set(p.X,p.Y,p.Z,part);
            }
            return true;
        }
    }
    public sealed partial class Landscape
    {
        public readonly List<(ProjectKind kind,Place start,Place end)> Spans=new List<(ProjectKind,Place,Place)>();
        void SurveyShortcuts(CampPlan camps){
            // Scan both axes, choosing banks from the actual profile. A ramp
            // follows a sustained rise. A bridge requires a hollow or channel.
            var options=new List<(double score,int x,int z,int dx,int length,ProjectKind kind)>();
            int stride=w.Size/128;
            for(int z=w.MinXZ+8;z<w.MaxXZ-8;z+=stride)for(int x=w.MinXZ+8;x<w.MaxXZ-8;x+=stride){
                if(occupied[Index(x,z)]!=0||!Dry(x,z))continue;
                int h=w.Original(x,z).Base;
                for(int dx=0;dx<=1;dx++){
                    int dz=1-dx;
                    for(int len=12;len<=64;len+=4){
                        int u=x+dx*len,v=z+dz*len;
                        if(!w.Inside(u+7,v+7))break;
                        if(!Dry(u,v)||occupied[Index(u,v)]!=0)continue;
                        var delta=w.Original(u,v).Base-h;
                        if(Abs(delta)>.42*len)continue;
                        int midX=(x+u)/2,midZ=(z+v)/2;
                        double drop=h+delta*.5-w.Original(midX,midZ).Base;
                        bool bridge=drop>=3||!Dry(midX,midZ);
                        if(bridge?Abs(delta)>.22*len:Abs(delta)<4||Abs(delta)<len*.16||len>36)continue;
                        if(!bridge&&Abs(drop)>2)continue;
                        bool clear=true;
                        for(int k=-3;k<=len+3&&clear;k++){
                            int px=x+k*dx,pz=z+k*dz;
                            if(occupied[Index(px,pz)]!=0||!bridge&&Abs(h+delta*k/(double)len-w.Original(px,pz).Base)>2.1)clear=false;
                        }
                        if(!clear)continue;
                        double d=w.Size;
                        foreach(var p in camps.Sites)d=Min(d,Abs(p.X-midX)+Abs(p.Z-midZ));
                        if(d<59)continue;
                        double value=(bridge?Min(drop,18)-Abs(delta)*.6:Abs(delta))-.07*len-.064*d+H(x,z,1145)*3;
                        options.Add((value,x,z,dx,len,bridge?ProjectKind.Bridge:ProjectKind.Ramp));
                    }
                }
            }
            options.Sort((a,b)=>b.score.CompareTo(a.score));
            int bridges=0,ramps=0,wanted=w.Size/256;
            foreach(var option in options){
                var (_,x,z,dx,len,kind)=option;
                bool bridge=kind==ProjectKind.Bridge;
                if((bridge?bridges:ramps)>=wanted)continue;
                int dz=1-dx;
                int u=x+dx*len,v=z+dz*len;
                var a=new Place(x-3*dx,w.Top(x-3*dx,z-3*dz),z-3*dz);
                var b=new Place(u+3*dx,w.Top(u+3*dx,v+3*dz),v+3*dz);
                if(Spans.Exists(s=>Min(s.start.Distance(a),s.end.Distance(b))<65))continue;
                bool free=true;
                for(int i=-4;i<=len+4&&free;i++)for(int j=-3;j<=3;j++){
                    int p=x+i*dx+j*dz,q=z+i*dz+j*dx;
                    if(occupied[Index(p,q)]!=0||(!bridge||i<=0||i>=len)&&!Dry(p,q)){free=false;break;}
                }
                if(!free||army.Map.Sweep(a,b,Roster.worker)&&army.Map.Sweep(a,b,Roster.car))continue;
                ProjectPlan proposal;
                try{
                    proposal=Engineering.Plan(w,new ProjectRequest{Start=new Site(x,z),End=new Site(u,v),
                        Kind=kind,Material=bridge?Stock.Wood:Stock.Stone,Width=5,Thickness=1},true);
                }catch(ArgumentException){continue;}
                if(!w.TryCrossing(proposal,army.Map,a,b))continue;
                Spans.Add((kind,a,b));
                for(int i=-4;i<=len+4;i++)Reserve(x+i*dx,z+i*dz,4,4);
                if(bridge)bridges++;else ramps++;
                if(bridges==wanted&&ramps==wanted)break;
            }
            if(Spans.Count!=0)w.Water.Settle();
        }
    }
}
