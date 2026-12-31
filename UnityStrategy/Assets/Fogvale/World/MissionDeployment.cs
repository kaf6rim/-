using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class MissionDirector
    {
        readonly struct Sector
        {
            internal readonly int X,Z,Width,Depth;
            internal Sector(MissionRequest r){
                X=Min(r.A.I,r.B.I);Z=Min(r.A.J,r.B.J);
                Width=Abs(r.A.I-r.B.I)+1;Depth=Abs(r.A.J-r.B.J)+1;
            }
            internal bool Contains(Place p)=>p.I>=X&&p.J>=Z&&p.I<X+Width&&p.J<Z+Depth;
            internal Place Point(double u,double v)=>new Place(
                X+Round((Width-1)*u),0,Z+Round((Depth-1)*v));
        }

        // Only the simulation examines live support and occupancy. The player
        // sees the issued sector, not a map of still-hidden potential positions.
        Place? Landing(Sector sector,Unit u,Place anchor,Predicate<Place> fits=null){
            if(u.Spec.Air){
                double edge=Max(0,army.World.MaxXZ-2*(u.Spec.Speed/u.Spec.Turn+3)-3);
                var orbit=new Place(Max(-edge,Min(edge,anchor.X)),0,Max(-edge,Min(edge,anchor.Z)));
                return sector.Contains(orbit)&& (fits==null||fits(orbit)) ? orbit : (Place?)null;
            }
            var origin=new Place(anchor.I,army.World.Top(anchor.I,anchor.J),anchor.J);
            var q=army.Map.Nearest(origin,u.Spec,Min(14,Max(sector.Width,sector.Depth)),
                p=>sector.Contains(p)&&(fits==null||fits(p)));
            if(q.HasValue||Max(sector.Width,sector.Depth)<=14)return q;
            // A wide drag may include a lake or a plateau. Probe independent
            // neighbourhoods instead of scanning half a million cells at once.
            for(int n=0;n<25;n++){
                var p=sector.Point((n%5+.5)/5,(n/5+.5)/5);
                var top=new Place(p.I,army.World.Top(p.I,p.J),p.J);
                q=army.Map.Nearest(top,u.Spec,3,t=>sector.Contains(t)&&(fits==null||fits(t)));
                if(q.HasValue)return q;
            }
            return null;
        }

        void PreparePositions(Mission m,List<Unit> units){
            var area=new Sector(m.Draft);
            int columns=Min(units.Count,Max(1,(int)Round(Sqrt(units.Count*(double)area.Width/area.Depth))));
            int rows=(units.Count+columns-1)/columns;
            var taken=new List<(Place at,Unit unit)>();
            for(int i=0;i<units.Count;i++){
                Unit u=units[i];
                int row=i/columns,count=Min(columns,units.Count-row*columns);
                var seed=m.Draft.Concentrated?area.Point(.5,.5):
                    area.Point((i%columns+.5)/count,(row+.5)/rows);
                bool Free(Place p){
                    foreach(var pair in taken){
                        if(pair.unit.Spec.Air!=u.Spec.Air)continue;
                        if(pair.at.Distance(p)<u.Spec.Radius+pair.unit.Spec.Radius+.05)return false;
                    }
                    return true;
                }
                var slot=new MissionSlot();
                var home=Landing(area,u,seed,Free);
                if(!home.HasValue&&u.Spec.Air){
                    // Aircraft follow orbits, so use a separate legal orbit
                    // centre rather than a ground stand reserved for a vehicle.
                    for(int j=0;j<16&&!home.HasValue;j++)
                        home=Landing(area,u,area.Point((j%4+.5)/4,(j/4+.5)/4),Free);
                }
                if(!home.HasValue)continue;
                slot.Anchor=home.Value;
                if(IsScout(u.Type)){
                    var turns=new[]{area.Point(.1,.1),area.Point(.9,.1),area.Point(.9,.9),area.Point(.1,.9)};
                    for(int j=0;j<turns.Length;j++){
                        var next=Landing(area,u,turns[(i+j)%turns.Length],
                            p=>!slot.Loop.Exists(q=>q.Distance(p)<Max(1,2*u.Spec.Radius)));
                        if(next.HasValue)slot.Loop.Add(next.Value);
                    }
                    if(slot.Loop.Count<2)continue;
                    slot.Anchor=slot.Loop[0];
                }
                taken.Add((slot.Anchor,u));
                m.Slots.Add(u.Id,slot);
            }
        }

        // Short connections are verified synchronously. Otherwise a distinct
        // budget advances the exact same Route used for execution. This avoids
        // a blocking all-map search on the frame of the mouse click. A small
        // reverse probe detects islands without exhausting the mainland first.
        int routeBudget;
        void CheckRoutes(Mission m){
            var area=new Sector(m.Draft);
            foreach(int id in m.Members){
                var slot=m.Slots[id];
                if(slot.Confirmed||!army.FindUnit(id,out var u)||u.MissionId!=m.Id||!u.Ready)continue;
                if(u.Spec.Air){slot.Confirmed=true;continue;}
                if(routeBudget<=0)break;
                if(slot.TestPath==null){
                    if(u.Position.Distance(slot.Anchor)<24&&army.Map.Link(u.Position,slot.Anchor,u.Spec)){
                        slot.Confirmed=true;routeBudget-=2;continue;
                    }
                    slot.TestPath=new Route(army.Map,u.Spec,u.Position,slot.Anchor);
                    if(!u.Spec.Crush)slot.Backtrack=new Route(army.Map,u.Spec,slot.Anchor,u.Position);
                }
                routeBudget-=16;
                bool done=slot.TestPath.Advance(12);
                bool island=!done&&slot.Backtrack!=null&&slot.Backtrack.Expanded<96&&
                    slot.Backtrack.Advance(4)&&slot.Backtrack.Path.Count==0;
                if(!done&&!island)continue;
                slot.Confirmed=done&&slot.TestPath.Path.Count!=0;
                slot.TestPath=slot.Backtrack=null;
                if(slot.Confirmed)continue;
                slot.Rejected.Add(slot.Anchor);
                bool Free(Place p){
                    foreach(var blocked in slot.Rejected)if(p.Distance(blocked)<1.5)return false;
                    foreach(var pair in m.Slots){
                        if(pair.Key==id||!army.FindUnit(pair.Key,out var other)||other.Spec.Air||other.MissionId!=m.Id)continue;
                        if(p.Distance(pair.Value.Anchor)<u.Spec.Radius+other.Spec.Radius+.05)return false;
                    }
                    return true;
                }
                var retry=slot.Rejected.Count>=5?null:Landing(area,u,slot.Anchor,Free);
                if(retry.HasValue){
                    slot.Anchor=retry.Value;
                    if(slot.Loop.Count>0)slot.Loop[0]=slot.Anchor;
                }else{
                    m.Unreachable++;
                    Unbind(m,u);
                }
            }
        }

        static bool ArrivedAt(Unit u,Place goal){
            // Flight is tangent tracking about an orbit, never Activity.Idle.
            if(u.Spec.Air)return u.Position.Distance(goal)<=u.Spec.Speed/u.Spec.Turn+6;
            return u.Position.Distance(goal)<.25&&Abs(u.Position.Y-goal.Y)<.25;
        }

        bool InSectorOrder(Mission m,Unit u,MissionSlot seat,Sector sector){
            if(u.State==Activity.Stranded||u.State==Activity.Falling)return false;
            if(seat.Intercepting){seat.Intercepting=false;seat.NextOrder=0;seat.Attempts=0;seat.AimingAt=null;}
            if(ArrivedAt(u,seat.Anchor)){
                seat.Attempts=0;
                if(seat.Loop.Count==0){
                    if(!u.Spec.Air&&u.Target.HasValue)army.ReleaseOrder(u,"onStation");
                    return true;
                }
                seat.Cursor=(seat.Cursor+1)%seat.Loop.Count;
                seat.Anchor=seat.Loop[seat.Cursor];seat.NextOrder=0;
            }
            if(u.State==Activity.Blocked||(!u.Spec.Air&&!army.Map.Stand(seat.Anchor,u.Spec))){
                if(Now<seat.NextOrder)return false;
                var before=seat.Anchor;
                if(seat.Loop.Count>0){
                    seat.Cursor=(seat.Cursor+1)%seat.Loop.Count;
                    seat.Anchor=seat.Loop[seat.Cursor];
                }
                var other=Landing(sector,u,seat.Anchor,p=>p.Distance(before)>1);
                seat.NextOrder=Now+2.0;
                if(!other.HasValue||!army.MoveInternal(u,other.Value))return false;
                seat.Anchor=other.Value;
                if(seat.Loop.Count>0)seat.Loop[seat.Cursor]=seat.Anchor;
                seat.Attempts++;
                return true;
            }
            if(!u.Target.HasValue||u.Target.Value.Distance(seat.Anchor)>.3)
                return army.MoveInternal(u,seat.Anchor);
            return true;
        }
    }
}
