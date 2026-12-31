using System.Collections.Generic;
using UnityEngine;

namespace Fogvale
{
    // The list covers the whole battlefield. Only the visible rows own GPU resources.
    internal sealed class RemoteWatch
    {
        internal const int Slots=4;
        const float AlertTime=3.2f,Cluster=12;
        internal sealed class Track
        {
            internal Unit unit;
            internal int hp;
            internal bool fielded;
            internal float hit=-100;
            internal Vector3 point,incident;
            internal Track next,leader;
            internal readonly List<Track> members=new List<Track>();
            internal bool Alarm(float now)=>now-hit<AlertTime;
            internal Vector3 Site(float now)=>Alarm(now)?incident:point;
            internal int priority;
        }
        internal sealed class Feed
        {
            internal Track subject;
            internal int count,enemies,posts;
            internal bool mixed;
            internal float strength,updated=-100;
            internal RenderTexture image;
            internal bool pending;
            internal float capturedHit=-100;
            internal Vector3 site,center;
            internal Quaternion orientation;
            internal Vector2 marker;
            internal float size,jumpSpan;
            internal void BindSubject(Track t){
                if(subject==t)return;
                subject=t;pending=true;capturedHit=-100;updated=-100;
            }
            internal void Dispose(){
                if(image!=null){image.Release();Object.Destroy(image);image=null;}
                BindSubject(null);
            }
        }
        internal readonly Feed[] feeds={new Feed(),new Feed(),new Feed(),new Feed()};
        readonly Dictionary<int,Track> history=new Dictionary<int,Track>();
        readonly List<Track> outside=new List<Track>(),groups=new List<Track>();
        readonly Dictionary<(int,int),Track> buckets=new Dictionary<(int,int),Track>();
        readonly HashSet<int> engaged=new HashSet<int>();
        Engagement battle;
        int side=-1;
        double tick=-1;
        float next;
        internal int Count {get;private set;}
        internal int Total=>groups.Count;
        internal int First {get;private set;}
        internal int Alerts {get;private set;}
        internal int LastStart=>Mathf.Max(0,Total-Count);
        internal bool Bound(Engagement game)=>game!=null&&battle==game&&side==game.Active;
        internal void Refocus()=>next=0;
        internal void ScrollTo(int index){
            int start=Mathf.Clamp(index,0,LastStart);
            if(start==First)return;
            First=start;Refocus();
        }
        internal void ReleaseImages(){
            foreach(var feed in feeds)feed.Dispose();
        }
        internal void Reset(){
            ReleaseImages();
            history.Clear();outside.Clear();groups.Clear();buckets.Clear();engaged.Clear();
            Count=First=Alerts=0;battle=null;side=-1;tick=-1;next=0;
        }
        static Vector3 Point(Unit u){
            var p=u.Position;
            return new Vector3((float)p.X,(float)(p.Y+u.Spec.Height*.5),(float)p.Z);
        }
        internal void Observe(BattleSession session,float now,int capacity,bool dragging,bool collapsed){
            if(!Bound(session.Game)){
                Reset();battle=session.Game;side=battle.Active;
            }
            var main=session.mapCamera;
            bool due=now>=next||Count!=Mathf.Min(capacity,Total);
            if(tick!=session.Works.Time){
                tick=session.Works.Time;
                foreach(var u in session.Troops.Units){
                    if(u.Side!=side)continue;
                    if(!history.TryGetValue(u.Id,out var t)){
                        if(u.Hp<=0)continue;
                        history.Add(u.Id,t=new Track{unit=u,hp=u.Hp});
                    }
                    if(t.fielded&&u.Hp<t.hp){
                        t.hit=now;t.incident=Point(u);due=true;
                    }
                    if(t.fielded!=u.Ready)due=true;
                    t.hp=u.Hp;t.fielded=u.Ready;
                }
            }
            if(!due)return;
            next=now+(collapsed?.25f:.10f);
            // Keep the current page under the pointer when new alarms arrive above it.
            Track anchor=!dragging&&First>0&&First<Total?groups[First]:null;
            outside.Clear();
            float span=2*main.orthographicSize,aspect=main.aspect;
            foreach(var u in session.Troops.Units){
                if(u.Side!=side||!history.TryGetValue(u.Id,out var t))continue;
                t.members.Clear();t.leader=t.next=null;
                bool alarm=t.Alarm(now);
                if(!u.Ready&&!(alarm&&u.Hp==0))continue;
                t.point=Point(u);
                Vector3 v=main.WorldToViewportPoint(t.point);
                float extent=(float)System.Math.Max(u.Spec.Radius,u.Spec.Height*.5)/span;
                float across=extent/aspect;
                if(v.z>=main.nearClipPlane&&v.z<=main.farClipPlane&&
                    v.x>=-across&&v.x<=1+across&&v.y>=-extent&&v.y<=1+extent)continue;
                t.priority=alarm?4:u.Attacking?3:u.MissionId>0?2:u.State==Activity.Idle?0:1;
                outside.Add(t);
            }
            Group();
            Count=Mathf.Min(capacity,Total);
            if(anchor?.leader!=null)First=groups.IndexOf(anchor.leader);
            First=Mathf.Clamp(First,0,LastStart);
            // Keep the page and alarms current, but skip all enemy searches and framing.
            if(collapsed)return;
            // Reuse the last capture if a row moves, including while scrolling.
            for(int i=0;i<Count;i++){
                var t=groups[First+i];
                for(int j=0;j<Slots;j++)if(feeds[j].subject==t){
                    (feeds[i],feeds[j])=(feeds[j],feeds[i]);break;
                }
            }
            for(int i=0;i<Slots;i++){
                var f=feeds[i];
                if(i>=Count){f.BindSubject(null);continue;}
                f.BindSubject(groups[First+i]);
                Compose(f,session,now);
            }
        }
        static int Rank(Track a,Track b){
            int rank=b.priority.CompareTo(a.priority);
            if(rank==0&&a.priority==4)rank=b.hit.CompareTo(a.hit);
            return rank!=0?rank:a.unit.Id.CompareTo(b.unit.Id);
        }
        void Group(){
            outside.Sort(Rank);groups.Clear();buckets.Clear();Alerts=0;
            foreach(var t in outside){
                int x=Mathf.FloorToInt(t.point.x/Cluster),z=Mathf.FloorToInt(t.point.z/Cluster);
                Track nearest=null;
                float best=Cluster*Cluster;
                for(int j=z-1;j<=z+1;j++)for(int i=x-1;i<=x+1;i++){
                    if(!buckets.TryGetValue((i,j),out var head))continue;
                    for(var other=head;other!=null;other=other.next){
                        var delta=t.point-other.point;
                        float d=delta.x*delta.x+delta.z*delta.z;
                        if(Mathf.Abs(delta.y)>=7||d>best)continue;
                        nearest=other;best=d;
                    }
                }
                if(nearest==null){
                    groups.Add(t);
                    if(t.priority==4)Alerts++;
                    buckets.TryGetValue((x,z),out t.next);buckets[(x,z)]=t;nearest=t;
                }
                nearest.members.Add(t);t.leader=nearest;
            }
        }
        // Include the visible opponent and the actual incident location. Project
        // bounds into the camera plane before fitting, so cliffs and aircraft count.
        void Compose(Feed f,BattleSession session,float now){
            var lead=f.subject;
            Vector3 site=lead.Site(now);
            Quaternion rotation=Quaternion.Euler(62,180+session.Rig.Heading*Mathf.Rad2Deg,0);
            var inverse=Quaternion.Inverse(rotation);
            var area=new Bounds(Vector3.zero,Vector3.one*2);
            float reach=0;
            void Include(Vector3 center,float radius){
                var d=center-site;
                area.Encapsulate(new Bounds(inverse*d,Vector3.one*(2*radius)));
                reach=Mathf.Max(reach,d.magnitude+radius);
            }
            void IncludeUnit(Unit u){
                var s=u.Spec;
                Include(Point(u),(float)System.Math.Max(System.Math.Max(s.Length,s.Width)*.55,
                    System.Math.Max(s.Radius,s.Height*.65)));
            }
            f.count=f.enemies=f.posts=0;f.strength=0;f.mixed=false;
            engaged.Clear();
            foreach(var member in lead.members){
                if(member.hp<=0)continue;
                var u=member.unit;
                f.count++;f.strength+=Mathf.Clamp01(member.hp/(float)Mathf.Max(1,u.Type?.Health??member.hp));
                if(u.Spec!=lead.unit.Spec)f.mixed=true;
                IncludeUnit(u);
                if(u.Focus is Contact target)engaged.Add(target.RefId);
            }
            foreach(var round in battle.Rounds){
                // An ID is only a candidate. Visibility is required below before
                // it affects counts, zoom, the event bounds or any label.
                if(round.Target.U is Unit victim&&victim.Side==side&&
                   history.TryGetValue(victim.Id,out var t)&&t.leader==lead)
                    engaged.Add(round.Source.RefId);
            }
            bool Nearby(Vector3 p,float range){
                var d=p-site;
                float radius=Mathf.Max(28,range+Cluster);
                return d.x*d.x+d.z*d.z<=radius*radius;
            }
            foreach(var enemy in session.Troops.Units){
                if(enemy.Side==side||!battle.See(enemy))continue;
                float range=(float)System.Math.Max(enemy.Type?.Gun?.Range??0,enemy.Type?.Second?.Range??0);
                if(!engaged.Contains(enemy.Id)&&!Nearby(Point(enemy),range))continue;
                IncludeUnit(enemy);f.enemies++;
            }
            foreach(var post in battle.Posts){
                if(post.Side==side||!battle.Visible(side,post.At.I,post.At.J)||post.Hp<=0)continue;
                var lot=post.Site.Lot;
                var p=new Vector3((float)lot.X,(float)(lot.Bottom+lot.Height/2),(float)lot.Z);
                if(!engaged.Contains(-post.Id)){
                    if(post.Spec.Gun!=null){
                        if(!Nearby(p,(float)post.Spec.Gun.Range))continue;
                    }else if(Mathf.Abs(p.x-site.x)>lot.HalfX+Cluster||Mathf.Abs(p.z-site.z)>lot.HalfZ+Cluster)continue;
                }
                Include(p,(float)System.Math.Sqrt(lot.HalfX*lot.HalfX+lot.HalfZ*lot.HalfZ+lot.Height*lot.Height*.25));
                f.posts++;
            }
            f.site=site;f.orientation=rotation;
            f.center=site+rotation*area.center;
            f.size=Mathf.Max(8,Mathf.Max(area.extents.x*.5f,area.extents.y)*1.24f+1);
            f.jumpSpan=Mathf.Max(18,reach*1.15f+4);
        }
    }
}
