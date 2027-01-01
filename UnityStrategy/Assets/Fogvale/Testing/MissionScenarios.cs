using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;

namespace Fogvale
{
    // Isolated test worlds only. The host owns output, so this runs in a
    // standalone Unity player as well as against the public simulation DLLs.
    internal static class MissionScenarios
    {
        static Place P(int x,int z)=>new Place(x,0,z);
        static Army Arena(string terrain="plain"){
            const int n=384;
            var tiles=new Column[n*n];
            for(int i=0;i<tiles.Length;i++){
                int x=i%n-n/2,z=i/n-n/2;
                int height=(terrain=="ridge"&&x==10&&Abs(z)<=9)?6:
                    terrain=="slope"&&x<6?Min(3,6-x):0;
                bool water=terrain=="river"&&x>=6&&x<=10&&Abs(z)<7;
                tiles[i]=new Column(water?-5:height,Block.Grass,water:water?0:Column.Dry);
            }
            var a=new CampPlan.Site(-132,0,true,1,1,0,0,0);
            var b=new CampPlan.Site(132,0,false,-1,-1,0,0,0);
            var plan=new CampPlan(a,b,new[]{(-132,0),(132,0)},0,1);
            var army=new Army(new VoxelWorld(n,256,tiles,38,plan));
            army.DeployRules();
            // Remove incidental village props from the central measurement lane.
            foreach(var lot in army.Map.Barriers.ToArray())
                if(Abs(lot.X)<70&&Abs(lot.Z)<70)army.Map.Unregister(lot);
            return army;
        }

        static void Advance(Army a,double seconds){
            int steps=(int)Round(seconds/Engineering.Tick);
            for(int i=0;i<steps;i++)a.Works.Tick();
        }

        static MissionRequest Area(string key,int count,int x0,int z0,int x1,int z1){
            var request=new MissionRequest{Kind=MissionKind.Guard,A=P(x0,z0),B=P(x1,z1)};
            request.Counts[TrialRules.Find(key)]=count;
            return request;
        }

        static void Deploy(Action<string,bool,string> check){
            var a=Arena();var d=a.Missions;
            var rifle=TrialRules.Find("rifle");var units=new List<Unit>();
            for(int i=0;i<4;i++)units.Add(a.Spawn(rifle.Spec,P(-18,i)));
            var special=a.Spawn(TrialRules.Find("special").Spec,P(-18,5));
            var request=Area("rifle",4,0,-12,24,12);
            request.Counts[special.Type]=1;
            var first=d.Submit(0,request,out string msg);
            check("11.Mixed",first!=null&&first.Units.Count==5&&d.Assigned(0,rifle)==4,msg);
            if(first==null)return;
            var duplicate=d.Submit(0,request,out _);
            check("11.Exclusive",duplicate==null&&units.All(u=>u.MissionId==first.Id),"active="+first.Id);
            Advance(a,16);
            double spread=units.Max(u=>u.Position.Distance(P(12,0)));
            check("12.Uniform",spread>7&&units.All(u=>u.Arrived&&u.Position.I>=0&&u.Position.I<=24&&Abs(u.Position.J)<=12),
                $"maxRadius={spread:F1} {first.Status}");
            request.Concentrated=true;
            var second=d.Submit(0,request,out msg,first.Id);
            Advance(a,11);
            double tight=units.Max(u=>u.Position.Distance(P(12,0)));
            check("13.Concentrated",second!=null&&first.State==MissionState.Cancelled&&tight<spread*.5&&
                units.All(u=>u.Arrived&&u.MissionId==second.Id),$"old={first.State} maxRadius={tight:F1}");
            if(second==null)return;
            var blocked=new Barrier(-12,0,7,7,0,5);a.Map.Add(blocked);
            var bad=Area("rifle",4,-13,-1,-11,1);
            var invalid=d.Submit(0,bad,out msg,second.Id);
            check("15.NoPositions",invalid==null&&!second.Terminal&&units.All(u=>u.MissionId==second.Id),msg);
            var mixed=Area("rifle",4,-21,-9,-3,9);mixed.Concentrated=true;
            var third=d.Submit(0,mixed,out msg,second.Id);
            Advance(a,18);
            check("14.Relocate",third!=null&&units.All(u=>u.Arrived&&a.Map.Stand(u.Position,u.Spec)&&
                !blocked.Contains(u.Position.X,u.Position.Z,u.Spec.Radius)&&u.Position.I>=-21&&u.Position.I<=-3),
                string.Join(" ",units.Select(u=>u.Position.ToString())));
            if(third==null)return;
            bool other=d.Cancel(1,third.Id,out _);
            bool cancel=d.Cancel(0,third.Id,out msg);
            check("27.Cancel",!other&&cancel&&units.All(u=>u.MissionId==0)&&d.Available(0,rifle)==4,msg);
            var tiny=Area("rifle",4,0,0,0,0);
            var partial=d.Submit(0,tiny,out msg);
            check("15.Partial",partial!=null&&partial.Units.Count==1&&d.Available(0,rifle)==3,msg);
            if(partial!=null)d.Cancel(0,partial.Id,out _);
            foreach(var edge in new[]{new Barrier(8,15,1,9,0,6),new Barrier(16,15,1,9,0,6),
                new Barrier(12,11,9,1,0,6),new Barrier(12,19,9,1,0,6)})a.Map.Add(edge);
            var island=d.Submit(0,Area("rifle",1,12,15,12,15),out msg);
            Advance(a,4);
            check("28.Unreachable",island!=null&&island.State==MissionState.Failed&&units.All(u=>u.MissionId==0),island?.Reason??msg);
        }

        static void Patrol(Action<string,bool,string> check){
            var a=Arena();var b=a.Battle;
            var request=Area("scout",1,-36,-32,36,32);
            request.Counts[TrialRules.Find("car")]=1;
            request.Counts[TrialRules.Find("spotter")]=1;
            var team=new[]{a.Spawn(TrialRules.Find("scout").Spec,P(0,0)),a.Spawn(Roster.car,P(-4,4)),a.Spawn(Roster.spotter,P(5,-5))};
            b.Observe();int before=b.Intel[0].Revision,seen=b.Intel[0].Explored.Count;
            var m=a.Missions.Submit(0,request,out string msg);
            var switches=new int[3];var last=new long[3];
            var samples=new HashSet<int>[3]{new HashSet<int>(),new HashSet<int>(),new HashSet<int>()};
            for(int step=0;step<1200;step++){
                a.Works.Tick();
                for(int j=0;j<3;j++){
                    var u=team[j];
                    if(u.CommandId==0||last[j]==u.CommandId)continue;
                    last[j]=u.CommandId;switches[j]++;
                    if(u.Target is Place goal)samples[j].Add(goal.I*1000+goal.J);
                }
            }
            for(int j=0;j<team.Length;j++)check((16+j)+"."+team[j].Spec.Key,
                m!=null&&m.Request.Kind==MissionKind.Patrol&&!m.Terminal&&switches[j]>=5&&samples[j].Count>=3,
                $"orders={switches[j]} points={samples[j].Count} moved={team[j].Travel:F1}");
            check("19.Recon",b.Intel[0].Revision>before+10&&b.Intel[0].Explored.Count>seen,
                $"scans={b.Intel[0].Revision-before} newCells={b.Intel[0].Explored.Count-seen}");
        }

        static void Assault(Action<string,bool,string> check,bool early){
            var a=Arena();var b=a.Battle;
            // Test late-game tank retargeting after the emergency grid has burnt out.
            if(!early){
                Advance(a,TrialRules.GridEnd);
                check("assault-grid-off",b.HomeField(1).Strength==0,"time="+a.Works.Time);
            }
            var enemy=b.Teams[1];
            var target=enemy.Get(Facility.Extractor);
            var next=enemy.Get(Facility.Depot);
            var request=new MissionRequest{Kind=MissionKind.Assault,TargetPost=target.Id};
            var type=TrialRules.Find("tank");request.Counts[type]=3;
            for(int i=0;i<3;i++){
                var landing=a.Map.Nearest(target.Site.Gate,type.Spec,15);
                if(!landing.HasValue)throw new InvalidOperationException("tank fixture");
                a.Spawn(type.Spec,landing.Value);
            }
            var hidden=a.Missions.Submit(0,request,out string msg);
            check("20.Unseen",hidden==null&&!b.Intel[0].Known.ContainsKey(target.Id),msg);
            // Three hostile AP guns fire a simultaneous damaging volley. A
            // low-health tank must stay attached after the first local loss.
            for(int i=0;i<3;i++)
                a.Spawn(TrialRules.Find("lancer").Spec,a.Units.First(u=>u.Type==type).Position,side:1);
            a.Spawn(Roster.spotter,target.At);
            b.Observe();
            request.Priorities.Add(Facility.Extractor);request.Priorities.Add(Facility.Depot);
            var m=a.Missions.Submit(0,request,out msg);
            if(m==null){check("23.Assault",false,msg);return;}
            var attackers=a.Units.Where(u=>u.MissionId==m.Id).ToArray();
            request.Priorities.Clear();
            Advance(a,.5);
            bool wounded=attackers.Any(u=>u.Hp>0&&u.Hp<u.Type.Health*.5&&u.MissionId==m.Id&&!u.Retreating);
            check(early?"grid-early-priority":"23.Priority",m.Request.Priorities.Count==2&&attackers.Any(u=>u.Focus?.P==target),
                $"selected={m.Request.TargetPost} extractor={target.Id} hp={target.Hp}");
            double elapsed=0;
            while(elapsed<42&&target.Hp>0){Advance(a,.5);elapsed+=.5;}
            Advance(a,.5);
            if(early){
                check("grid-early-assault",target.Hp>0&&attackers.All(u=>u.Hp==0)&&m.Terminal,
                    $"protected mine={target.Hp}/{target.MaxHp} surviving attackers={attackers.Count(u=>u.Hp>0)}");
                return;
            }
            check("26.Retarget",target.Hp==0&&m.Request.TargetPost==next.Id,
                $"elapsed={elapsed:F1} next={m.Request.TargetPost} depot={next.Id} hp={target.Hp}");
            check("25.HoldOrder",wounded&&!m.Terminal&&attackers.All(u=>!u.Retreating)&&attackers.Any(u=>u.MissionId==m.Id&&u.Hp>0),
                $"status={m.Status} hp={string.Join(",",attackers.Select(u=>u.Hp))}");
            a.Missions.Cancel(0,m.Id,out msg);
            check("27.CancelAttack",m.State==MissionState.Cancelled&&attackers.All(u=>u.MissionId==0&&!u.Focus.HasValue),msg);
        }

        static void ContactTest(Action<string,bool,string> check,string surface,bool moving){
            var a=Arena(surface);var b=a.Battle;
            var u=a.Spawn(TrialRules.Find("rifle").Spec,new Place(0,a.World.Top(0,0),0));
            var enemy=a.Spawn(Roster.worker,P(24,0),side:1);
            var start=u.Position;
            b.Observe();
            bool seen=b.See(enemy);
            if(surface=="ridge"){
                check("32.Cover",!seen,"ridge sight="+seen);
                return;
            }
            var m=a.Missions.Submit(0,Area("rifle",1,-42,-42,42,42),out string msg);
            // Opposing-side orders must use the issuing faction's own context.
            if(moving)a.MoveGroup(new OrderContext(1),new[]{enemy},P(24,15));
            double took=0;
            while(took<24&&enemy.Hp==enemy.Type.Health){Advance(a,.25);took+=.25;}
            string info=$"{surface} seen={seen} after={took:F2} travelled={u.Travel:F2} enemyHP={enemy.Hp} at={enemy.Position} plans={u.Plans}";
            bool hit=enemy.Hp<enemy.Type.Health;
            if(surface=="plain"&&!moving){
                check("24.Default",m!=null&&u.Focus?.U==enemy,info);
                check("30.Close",seen&&start.Distance(P(24,0))>u.Type.Gun.Range&&u.Travel>4,info);
                check("31.Fire",hit&&u.Position.Distance(enemy.Position)<=u.Type.Gun.Range,info);
            }else if(moving)check("34.Track",hit&&enemy.Travel>2,info);
            else if(surface=="slope")check("33.Height",hit&&start.Y>enemy.Position.Y,info);
            else check("35.River",hit&&u.Travel>5&&u.Plans<=5,info);
        }

        static void LastSeen(Action<string,bool,string> check){
            var a=Arena();var b=a.Battle;
            var scout=a.Spawn(Roster.spotter,b.Teams[1].Get(Facility.Command).At);
            var order=new MissionRequest{Kind=MissionKind.Assault,TargetPost=b.Teams[1].Get(Facility.Command).Id};
            var u=a.Spawn(TrialRules.Find("rifle").Spec,P(-36,0));
            order.Counts[u.Type]=1;
            b.Observe();
            var mission=a.Missions.Submit(0,order,out string msg);
            a.Move(scout,P(-120,-12));
            Advance(a,12);
            var goal=b.Teams[1].Get(Facility.Command);
            check("28.LastSeen",mission!=null&&!mission.Terminal&&
                !b.Visible(0,goal.At.I,goal.At.J)&&!u.Focus.HasValue&&u.MissionId==mission.Id&&
                mission.Request.A.Distance(goal.At)<.01,
                $"state={mission?.State} status={mission?.Status} focus={u.Focus.HasValue}");
        }

        static void LostFirepower(Action<string,bool,string> check){
            var a=Arena();
            var target=a.Battle.Teams[1].Get(Facility.Command);
            a.Spawn(Roster.spotter,target.At);
            var gun=a.Spawn(TrialRules.Find("rifle").Spec,P(0,0));
            var r=new MissionRequest{Kind=MissionKind.Assault,TargetPost=target.Id};
            r.Counts[gun.Type]=1;r.Counts[TrialRules.Find("worker")]=1;
            a.Battle.Observe();
            var m=a.Missions.Submit(0,r,out string msg);
            if(m==null){check("28.Firepower",false,msg);return;}
            var view=m.Request;view.Counts.Clear();
            gun.Hp=0;Advance(a,1);
            check("28.Firepower",m.State==MissionState.Waiting&&m.Reason.Contains("火力")&&
                m.Request.Counts.Count==2&&m.Id>0&&m.Side==0,m.Status+" "+m.Reason);
        }

        static void Boundary(Action<string,bool,string> check){
            var a=Arena();var b=a.Battle;
            var u=a.Spawn(TrialRules.Find("rifle").Spec,P(0,0));
            var enemy=a.Spawn(Roster.worker,P(24,0),side:1);b.Observe();
            var m=a.Missions.Submit(0,Area("rifle",1,-6,-6,8,6),out string info);
            Advance(a,2.5);
            double farthest=u.Position.X;
            bool shot=enemy.Hp<enemy.Type.Health;
            a.MoveGroup(new OrderContext(1),new[]{enemy},P(58,0));
            for(int i=0;i<250;i++){
                a.Works.Tick();farthest=Max(farthest,u.Position.X);
            }
            check("35.Boundary",shot&&farthest<=8.5&&u.Position.Distance(P(1,0))<1,
                $"maxX={farthest:F1} finalX={u.Position.X:F1} fired={shot}");
            if(m!=null)a.Missions.Cancel(0,m.Id,out _);
            a.Missions.AutoDefend=true;
            var fresh=a.Spawn(Roster.worker,P(25,0),side:1);
            b.Observe();Advance(a,3);
            check("30.Reserve",fresh.Hp<fresh.Type.Health&&u.MissionId==0&&a.Missions.Available(0,u.Type)==1,
                $"at={u.Position} hp={fresh.Hp}");
        }

        static void EngineeringMission(Action<string,bool,string> check){
            var a=Arena();var b=a.Battle;
            var p=b.Teams[0].Get(Facility.Command);
            Advance(a,8); // First 20 ore at the normal opening rate.
            int ore=b.Current.Ore;
            bool submitted=b.Upgrade(p);
            var task=a.Missions.For(0).FirstOrDefault();
            bool assigned=task!=null&&task.Work==WorkId.Building(p.Id)&&!task.Terminal;
            bool cancelled=assigned&&a.Missions.Cancel(0,task.Id,out _);
            check("03.CancelUpgrade",submitted&&cancelled&&task.State==MissionState.Cancelled&&!p.Busy&&b.Current.Ore==ore,
                $"ore={b.Current.Ore} order={task?.State}");
            b.Upgrade(p);
            Advance(a,40);
            check("03.Upgrade",p.Level==2&&a.Missions.For(0).Last().State==MissionState.Completed,
                $"level={p.Level} state={a.Missions.For(0).Last().State}");
            var worker=a.Spawn(Roster.worker,P(-2,0));
            b.Observe();
            var x=new Site(0,0,0);
            var req=new ProjectRequest{Kind=ProjectKind.Fill,Crew=1,Start=x,End=x,Area=new[]{x}};
            var quote=a.Works.Preview(req);
            var job=a.Works.Create(req,quote);
            var order=a.Missions.For(0).Last();
            bool bound=order.Work==WorkId.Terrain(job.Id)&&order.Units.Contains(worker.Id);
            Advance(a,15);
            check("08.WorkOrder",bound&&job.State==ProjectState.Completed&&order.State==MissionState.Completed&&!worker.Job.Assigned,
                $"state={order.State} members={order.Units.Count} spent={job.Spent}");
        }

        internal static void Run(Action<string,bool,string> check){
            Deploy(check);
            Patrol(check);
            Assault(check,true);
            Assault(check,false);
            ContactTest(check,"plain",false);
            ContactTest(check,"plain",true);
            ContactTest(check,"ridge",false);
            ContactTest(check,"slope",false);
            ContactTest(check,"river",false);
            LastSeen(check);
            LostFirepower(check);
            Boundary(check);
            EngineeringMission(check);
        }
    }
}
