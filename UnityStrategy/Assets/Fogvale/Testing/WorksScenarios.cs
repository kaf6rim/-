using System;
using System.Linq;

namespace Fogvale
{
    // Standalone live rules fixture. Terrain preparation is never applied to a player's match.
    internal static class WorksScenarios
    {
        internal static void Run(Action<string,bool,string> check){
            var gen=new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=3};
            var a=new Army(gen.Generate());a.DeployRules();
            var w=a.World;var b=a.Battle;var team=b.Current;
            var home=team.Get(Facility.Command);
            void Until(Func<bool> done,int limit=2400){
                while(!done()&&--limit>0)a.Works.Tick();
                a.Works.Tick();
            }
            var p=Field(a);
            int x=p.I,z=p.J,y=(int)p.Y;
            var worker=a.Spawn(Roster.worker,new Place(x-9,y,z));
            a.SelectWorkers(new[]{worker});
            a.Spawn(Roster.spotter,p);b.Observe();
            ProjectRequest Linear(ProjectKind kind,int dz)=>new ProjectRequest{
                Kind=kind,Start=new Site(x-4,z+dz,y),End=new Site(x+4,z+dz,y),Width=2,Crew=1
            };
            void Build(ProjectRequest r){
                try{
                    b.Observe();int ore=team.Ore;
                    var q=a.Works.Preview(r);
                    if(team.Ore!=ore||q.Reason!="")throw new Exception(q.Reason);
                    var job=a.Works.Create(r,q);
                    bool paid=ore-team.Ore==q.Cost;
                    Until(()=>job.Terminal);
                    var m=a.Missions.For(0).Last();
                    bool all=q.Actions.All(op=>op.Value.Matches(w.Get(op.Point.X,op.Point.Y,op.Point.Z)));
                    check("works-"+r.Kind,paid&&job.State==ProjectState.Completed&&job.Spent==q.Cost&&
                        m.State==MissionState.Completed&&m.Work==WorkId.Terrain(job.Id)&&all,
                        $"id={m.Id} {m.Status} actual={job.Completed}/{q.Actions.Count} cost={q.Cost} work={q.Work} {job.Reason}");
                    if(!job.Terminal)a.Works.Cancel(job.Id);
                }catch(Exception ex){check("works-"+r.Kind,false,ex.Message);}
            }
            Build(Linear(ProjectKind.Road,-6));
            Build(new ProjectRequest{Kind=ProjectKind.Dig,Area=new[]{new Site(x-1,z-3)}});
            Build(new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(x-1,z-3)}});
            for(int i=-2;i<=2;i++)for(int j=0;j<2;j++)for(int d=1;d<=3;d++)w.Dig(x+i,y-d,z+j);
            a.Spawn(Roster.spotter,p);
            Build(Linear(ProjectKind.Bridge,0));
            for(int i=-1;i<=1;i++)for(int j=3;j<=4;j++)for(int d=0;d<5;d++)w.Set(x+i,y+d,z+j,Block.Stone);
            Build(Linear(ProjectKind.Tunnel,3));
            for(int j=6;j<=7;j++)for(int d=0;d<2;d++)w.Set(x+4,y+d,z+j,Block.Stone);
            var ramp=Linear(ProjectKind.Ramp,6);ramp.End=new Site(x+4,z+6,y+2);ramp.Thickness=1;
            Build(ramp);
            var req=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(x+6,z-4)}};
            var quote=a.Works.Preview(req);
            int before=team.Ore;
            var work=a.Works.Create(req,quote);
            a.Works.Blast(new Place(x+6,y,z-4),1,a.Units);
            a.Works.Tick();
            check("works-interrupt",work.State==ProjectState.Failed&&before-team.Ore>=quote.Cost-1&&
                !worker.Job.Assigned&&a.Missions.For(0).Last().State==MissionState.Interrupted,
                $"before={before} cost={quote.Cost} now={team.Ore} {work.Reason}");
            a.SelectWorkers(Array.Empty<Unit>());
            // Upgrade a real installation, then prepare a ruin using the same identity.
            var post=team.Get(Facility.MachineGun);
            Until(()=>team.Ore>=TrialRules.UpgradeCost(home.Spec,home.Level),6500);
            bool hq=b.Upgrade(home);Until(()=>!home.Busy);
            Until(()=>team.Ore>=TrialRules.UpgradeCost(post.Spec,post.Level),3500);
            bool gun=b.Upgrade(post);Until(()=>!post.Busy);
            check("upgrade",hq&&gun&&home.Level==2&&post.Level==2,$"HQ={home.Level} MG={post.Level}");
            int level=post.Level;post.Hp=0;a.Map.Unregister(post.Site.Lot);b.Observe();
            Until(()=>team.Ore>200,3500);
            var restore=b.PreviewBuild(post.Kind,post.At.I,post.At.J,post.Grade,post);
            bool ok=b.Build(post.Kind,post.At.I,post.At.J,post.Grade,post);Until(()=>!post.Busy);
            check("restore",ok&&post.Live&&post.Level==level&&post.Hp==post.MaxHp,
                $"L{level} -> L{post.Level} HP {post.Hp}/{post.MaxHp} cost={restore.Cost} {restore.Error} {b.Message}");
            Until(()=>team.Ore>340,3800);
            bool placed=false;string error="no site";
            foreach(var mine in w.Camps.Mines){
                if(mine.Distance(team.Mine)<4||mine.Distance(b.Teams[1].Mine)<4||mine.Distance(b.Teams[2].Mine)<4)continue;
                var gate=a.Map.Nearest(new Place(mine.I+7,mine.Y,mine.J),Roster.worker,6);
                if(!gate.HasValue)continue;
                var u=a.Spawn(Roster.worker,gate.Value);
                a.Spawn(Roster.spotter,mine);b.Observe();a.SelectWorkers(new[]{u});
                var q=b.PreviewBuild(Facility.Extractor,mine.I,mine.J,Grade.Normal);
                error=q.Error;
                if(q.Error!=""||!b.Build(Facility.Extractor,mine.I,mine.J,Grade.Normal))continue;
                var site=team.Sites.Last();Until(()=>!site.Busy);
                placed=site.Live&&!team.Starter(site);error=$"#{site.Id} live={site.Live} cost={q.Cost} income={team.Income}";
                break;
            }
            check("new-mine",placed,error);
        }

        static Place Field(Army a){
            var w=a.World;
            for(int z=-200;z<=200;z+=8)for(int x=-200;x<=200;x+=8){
                var p=new Place(x,w.Top(x,z),z);
                if(w.Camps.Sites.Any(s=>s.At(w).Distance(p)<105)||w.Camps.Mines.Any(m=>m.Distance(p)<25))continue;
                double level=p.Y;bool clear=true;
                for(int i=x-11;clear&&i<=x+11;i++)for(int j=z-7;j<=z+7;j++){
                    double h=w.Top(i,j);
                    if(a.Protected(i,j)||w.HasEdits(i,j)||w.WaterTop(i,j)!=Column.Dry||Math.Abs(h-p.Y)>2){clear=false;break;}
                    level=Math.Min(level,h);
                }
                if(!clear)continue;
                for(int i=x-11;i<=x+11;i++)for(int j=z-7;j<=z+7;j++)
                    for(int k=(int)w.Top(i,j)-1;k>=level;k--)w.Dig(i,k,j);
                return new Place(x,level,z);
            }
            throw new InvalidOperationException("Missing dry field");
        }
    }
}
