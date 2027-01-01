using System;
using System.IO;
using System.Linq;
using System.Globalization;
using Fogvale;
using static System.Math;

namespace Fogvale {
    // Test-only camp fixture. Both sides keep their own starter extractor.
    public sealed partial class Army {
        internal static Army OreFixture(int capacityLevel) {
            const int size=192;
            var cells=new Column[size*size];
            for(int i=0;i<cells.Length;i++)
                cells[i]=new Column(Abs(i%size-size/2)<=4?-5:0,Block.Grass);
            var camps=new CampPlan(new CampPlan.Site(-32,8,true,1,1,0,0,0),
                new CampPlan.Site(64,8,true,1,1,0,0,0),new (int,int)[0],0,0);
            camps.Mines.Add(new Place(16,0,0));
            var w=new VoxelWorld(size,180,cells,38,camps);
            var army=new Army(w);
            army.Battle=new Engagement(army);
            for(int side=0;side<2;side++) {
                int x=side==0?-32:64;
                void Add(Facility kind,int z,int level) {
                    int width=TrialRules.Buildings[kind].Half*2+1;
                    var lot=new Barrier(x,z,width,width,0,8);
                    var gate=new Place(x,0,z-8);
                    army.Map.Register(lot);
                    var p=army.Battle.Register(side,new Compound(kind,lot,0,gate,gate));
                    p.Level=level;p.Hp=p.MaxHp;
                    if(kind==Facility.Extractor)camps.Mines.Add(p.At);
                }
                Add(Facility.Command,8,capacityLevel);
                Add(Facility.Depot,26,capacityLevel);
                Add(Facility.Extractor,-16,1);
                army.Battle.Intel[side]=new Recon(w);
            }
            army.Missions=new MissionDirector(army);
            army.Works.WorkChanged+=army.Missions.SyncWorks;
            return army;
        }
    }
}

static class EngineeringOre {
    static void Check(bool pass,string why){if(!pass)throw new InvalidOperationException(why);}
    static double Length(Army a,Place from,Place to){
        var route=new Route(a.Map,Roster.worker,from,to);
        while(!route.Advance(1024)){}
        if(route.Path.Count==0)return -1;
        double d=0;
        foreach(var leg in route.Path){d+=from.Distance(leg.End);from=leg.End;}
        return d;
    }
    static ProjectRequest Bridge(Site from,Site to)=>new ProjectRequest{
        Kind=ProjectKind.Bridge,Material=Stock.Wood,Width=5,Thickness=1,Crew=1,Start=from,End=to
    };
    static Project Construct(Army a,OrderContext actor,ProjectRequest req,Action step){
        var quote=a.Works.Preview(actor,req);
        Check(quote.Reason=="",quote.Reason);
        var team=a.Battle.Teams[actor.Side];
        int before=team.Ore;
        var job=a.Works.Create(actor,req,quote);
        Check(before-team.Ore==quote.Cost,"Bridge payment");
        for(int i=0;i<20000&&!job.Terminal;i++)step();
        Check(job.State==ProjectState.Completed&&job.Spent==quote.Cost,
            $"Bridge {job.Completed}/{quote.Actions.Count} {job.Reason}");
        return job;
    }
    static Post Extract(Army a,OrderContext actor,Place mine,Foundation q,Action step){
        var team=a.Battle.Teams[actor.Side];
        int before=team.Ore;
        Check(a.Battle.Build(actor,Facility.Extractor,mine.I,mine.J,Grade.Normal),a.Battle.FeedbackFor(actor.Side));
        Check(before-team.Ore==q.Cost,"Extractor payment");
        var post=team.Sites.Single(p=>p.At.I==mine.I&&p.At.J==mine.J);
        for(int i=0;i<12000&&post.Building;i++)step();
        Check(post.Live&&!team.Starter(post),"No live outside mine");
        return post;
    }
    static void SurveyGap(StreamWriter log){
        var a=Army.OreFixture(1);
        var mine=a.World.Camps.Mines[0];
        var worker=a.Spawn(Roster.worker,a.Battle.Teams[0].Get(Facility.Command).Site.Gate);
        var actor=new OrderContext(0,new[]{worker.Id});
        a.Spawn(Roster.spotter,mine);a.Battle.Observe();
        Check(a.Battle.PreviewBuild(actor,Facility.Extractor,mine.I,mine.J,Grade.Normal).Error=="","Lost ore view");
        try{a.Works.Preview(actor,Bridge(new Site(-6,0),new Site(6,0)));}
        catch(ArgumentException ex)when(ex.Message.Contains("视野")){
            log.WriteLine("Scout above ore, extractor visible, crossing rejected. "+ex.Message);
            return;
        }
        throw new InvalidOperationException("Survey no longer obstructed");
    }
    static void Test(int level,string trial,StreamWriter summary,StreamWriter trace){
        var a=Army.OreFixture(level);
        bool direct=trial=="direct",closed=trial=="blocked",cut=trial=="cut";
        int side=direct?1:0;
        var team=a.Battle.Teams[side];var idle=a.Battle.Teams[1-side];
        var from=team.Get(Facility.Command).Site.Gate;
        var mine=a.World.Camps.Mines[0];
        var worker=a.Spawn(Roster.worker,from,side:side);
        var actor=new OrderContext(side,new[]{worker.Id});
        a.Spawn(Roster.spotter,new Place(0,0,0),side:side);a.Battle.Observe();
        int start=team.Income;
        Check(start==TrialRules.Income[0]&&idle.Income==start&&from.Distance(mine)==48,"Starting conditions");
        var q=a.Battle.PreviewBuild(actor,Facility.Extractor,mine.I,mine.J,Grade.Normal);
        Check(q.Error=="",q.Error);
        var gate=q.Crew.Single().goal;
        double before=Length(a,from,gate);
        Check((before>=0)==direct,"Route before construction");
        double ready=-1,online=-1,broken=-1,after=before,postCut=-1,paid=-1,positive=-1;
        int tick=0,span=0,station=0,boards=0,delta180=0;
        void Step(){
            a.Works.Tick();tick++;
            if(tick%200==0){
                trace.WriteLine($"{level},{trial},{a.Works.Time:F2},{team.Income},{team.Ore},{idle.Ore},{team.Ore-idle.Ore},{worker.Position.X:F2}");
                if(tick==3600)delta180=team.Ore-idle.Ore;
            }
            if(online>=0&&paid<0&&team.Ore>=idle.Ore&&idle.Ore<idle.Capacity)paid=a.Works.Time;
            if(online>=0&&positive<0&&team.Ore>idle.Ore)positive=a.Works.Time;
        }
        if(!direct&&!closed){
            var req=Bridge(new Site(-6,0),new Site(6,0));
            var job=Construct(a,actor,req,Step);
            ready=a.Works.Time;span=job.Spent;boards=job.Completed;
            after=Length(a,from,gate);Check(after>0,"No access via span");
        }
        if(!closed){
            q=a.Battle.PreviewBuild(actor,Facility.Extractor,mine.I,mine.J,Grade.Normal);
            Check(q.Error==""&&q.Crew.Single().goal.Distance(gate)==0,"Gate changed "+q.Error);
            station=q.Cost;
            var post=Extract(a,actor,mine,q,Step);
            online=a.Works.Time;
            Check(team.Rate(post)==TrialRules.FrontIncome[0],"Front rate");
            Check(Length(a,from,gate)>0,"Extractor footprint alone blocked access");
            if(cut){
                for(int i=0;i<200;i++)Step();
                broken=a.Works.Time;
                a.Battle.Bomb(new Place(0,0,0),185,6);a.World.Water.Settle();
                postCut=Length(a,from,gate);
                Check(postCut<0&&post.Live,"Bridge cut failure");
            }
        }
        Check(tick<6000,"Late construction");
        while(tick<6000)Step();
        Check(team.Income==start+(closed?0:TrialRules.FrontIncome[0]),"Lost production");
        if(level==5&&!closed)Check(positive>0&&team.Ore<team.Capacity,"Open capacity");
        summary.WriteLine($"{level},{team.Capacity},{trial},{from.Distance(mine)},{gate.I},{gate.J},{before:F2},{after:F2},{postCut:F2},{boards},{span},{station},{ready:F2},{online:F2},{broken:F2},{start},{team.Income},{paid:F2},{positive:F2},{delta180},{team.Ore-idle.Ore},{team.Ore},{idle.Ore}");
        summary.Flush();trace.Flush();
    }
    static void SkipBridge(string land,long seed,Place origin,Place center,Place c,
        Place gate,Foundation expected,StreamWriter control){
        var g=new MapGenerator(seed,land,512,640){OpposingBases=true,Factions=2};
        var a=new Army(g.Generate());a.DeployRules();
        var worker=a.Units.First(p=>p.Side==0&&p.Spec==Roster.worker&&p.Position.Distance(origin)==0);
        var actor=new OrderContext(0,new[]{worker.Id});
        a.Spawn(Roster.spotter,center);a.Spawn(Roster.spotter,c);
        a.World.Camps.Mines.Add(c);a.Battle.Observe();
        var q=a.Battle.PreviewBuild(actor,Facility.Extractor,c.I,c.J,Grade.Normal);
        Check(q.Error==""&&q.Fill==expected.Fill&&q.Cost==expected.Cost&&q.Crew.Single().goal.Distance(gate)==0,
            "Mismatched natural counterfactual "+q.Error);
        double length=Length(a,origin,gate);
        Check(length>0,"No no-bridge control route");
        var post=Extract(a,actor,c,q,a.Works.Tick);
        Account(a,post,0,q.Cost,length,control);
    }
    static void Account(Army a,Post post,int span,int cost,double length,StreamWriter control){
        var team=a.Battle.Teams[0];var idle=a.Battle.Teams[1];
        double online=a.Works.Time;
        int rate=team.Rate(post);
        double parity=online+(span+cost)*60.0/rate;
        double first=-1;
        while(a.Works.Time<600-1e-6){
            if(team.Ore>idle.Ore&&first<0)first=a.Works.Time;
            a.Works.Tick();
        }
        Check(post.Live&&idle.Income==TrialRules.Income[0],"Natural control compromised");
        double nominal=(600-online)*rate/60-span-cost;
        control.WriteLine($"{span},{cost},{length:F2},{online:F2},{parity:F2},{nominal:F2},{first:F2},{team.Ore},{idle.Ore},{team.Ore-idle.Ore}");
        control.Flush();
    }
    static bool Natural(string land,long seed,StreamWriter log,StreamWriter result,StreamWriter control){
        var g=new MapGenerator(seed,land,512,640){OpposingBases=true,Factions=2};
        var a=new Army(g.Generate());a.DeployRules();
        var w=a.World;
        var home=a.Battle.Teams[0].Get(Facility.Command).At;
        var foe=a.Battle.Teams[1].Get(Facility.Command).At;
        Place At(int x,int z)=>new Place(x,w.Top(x,z),z);
        bool Pad(Place c,out int fill){
            fill=0;
            if(!w.Inside(c.I-6,c.J-6)||!w.Inside(c.I+6,c.J+6)||c.Distance(foe)<105||
                c.Distance(home)<54||w.Camps.Mines.Exists(p=>p.Distance(c)<33))return false;
            int lo=int.MaxValue,hi=int.MinValue,sum=0;
            for(int i=-6;i<=6;i++)for(int j=-6;j<=6;j++){
                int x=c.I+i,z=c.J+j;
                if(w.WaterTop(x,z)!=Column.Dry||a.Protected(x,z)||w.HasEdits(x,z))return false;
                if(Abs(i)>4||Abs(j)>4)continue;
                int y=(int)w.Top(x,z);
                lo=Min(lo,y);hi=Max(hi,y);sum+=y;
                if(hi-lo>2)return false;
            }
            fill=hi*81-sum;
            return fill<=TrialRules.MaxFill;
        }
        // Only physical columns already present in the deployed map are eligible.
        // No removal of pre-existing bridges, flattening or free construction.
        int water=0,open=0,pads=0;
        for(int n=12;n<=40;n+=4)for(int x=w.MinXZ+6;x<w.MaxXZ-6;x+=4)
        for(int z=w.MinXZ+6;z<w.MaxXZ-6;z+=4){
            if(w.WaterTop(x,z)==Column.Dry)continue;
            foreach(var (dx,dz) in new[]{(1,0),(-1,0),(0,1),(0,-1)}){
                Place Along(int s)=>At(x+s*dx,z+s*dz);
                int h=n/2;
                if(!w.Inside(x-dx*(h+5),z-dz*(h+5))||!w.Inside(x+dx*(h+34),z+dz*(h+34)))continue;
                var near=Along(-h-3);var far=Along(h+3);
                if(near.Distance(home)>165||near.Distance(home)<45||far.Distance(home)<near.Distance(home)||
                    far.Distance(foe)<100||near.Distance(foe)<100||Abs(near.Y-far.Y)>n*.22)continue;
                var start=Along(-h);var end=Along(h);
                if(w.WaterTop(start.I,start.J)!=Column.Dry||w.WaterTop(end.I,end.J)!=Column.Dry||
                    !a.Map.Stand(near,Roster.worker)||!a.Map.Stand(far,Roster.worker)||a.Map.Sweep(near,far,Roster.worker))continue;
                water++;
                var req=Bridge(new Site(start.I,start.J),new Site(end.I,end.J));
                ProjectPlan plan;
                try{plan=Engineering.Plan(w,req,true);}catch(ArgumentException){continue;}
                if(plan.Actions.Any(op=>a.Protected(op.Point.X,op.Point.Z))||
                    !w.SurveyTrial(plan.Actions.Select(op=>(op.Point,op.Value)).ToArray(),()=>a.Map.Sweep(near,far,Roster.worker)))continue;
                open++;
                for(int d=12;d<=30;d+=2)for(int offset=-12;offset<=12;offset+=2){
                    var c=At(end.I+dx*d+dz*offset,end.J+dz*d+dx*offset);
                    if(!Pad(c,out int fill)||fill>24||!a.Map.Sweep(far,c,Roster.worker))continue;
                    pads++;
                    var worker=a.Units.Where(p=>p.Side==0&&p.Spec==Roster.worker).OrderBy(p=>p.Position.Distance(near)).First();
                    var origin=worker.Position;
                    double supply=Length(a,origin,near);
                    if(supply<0)continue;
                    var actor=new OrderContext(0,new[]{worker.Id});
                    var scout=a.Spawn(Roster.spotter,At(x,z));
                    var second=a.Spawn(Roster.spotter,c);
                    w.Camps.Mines.Add(c);
                    a.Battle.Observe();
                    bool used=false;
                    try{
                        var q=a.Battle.PreviewBuild(actor,Facility.Extractor,c.I,c.J,Grade.Normal);
                        var offer=a.Works.Preview(actor,req);
                        if(q.Error!=""||offer.Reason!="")throw new ArgumentException(q.Error+offer.Reason);
                        var gate=q.Crew.Single().goal;
                        double local=Length(a,near,gate),before=Length(a,origin,gate);
                        if(local>=0&&local<1.25*near.Distance(gate))continue;
                        log.WriteLine($"{land}-{seed} crew {origin.I},{origin.J} bridge {start.I},{start.J} to {end.I},{end.J} candidate {c.I},{c.J}, cost {offer.Cost}+{q.Cost}, local {local:F2} home {before:F2}");
                        log.Flush();
                        used=true;
                        var job=Construct(a,actor,req,a.Works.Tick);
                        double ready=a.Works.Time;
                        double after=Length(a,origin,gate),fast=Length(a,near,gate);
                        Check(a.Map.Sweep(near,far,Roster.worker)&&after>0&&fast>0,"Physical crossing");
                        q=a.Battle.PreviewBuild(actor,Facility.Extractor,c.I,c.J,Grade.Normal);
                        Check(q.Error==""&&q.Crew.Single().goal.Distance(gate)==0&&fill==q.Fill,"Pad changes "+q.Error);
                        var post=Extract(a,actor,c,q,a.Works.Tick);
                        double online=a.Works.Time;
                        var team=a.Battle.Teams[0];int rate=team.Rate(post);
                        double nominal=online+(job.Spent+q.Cost)*60.0/rate;
                        result.WriteLine($"{land},{seed},{origin.I},{origin.J},{start.I},{start.J},{end.I},{end.J},{x},{z},{w.WaterTop(x,z)},{c.I},{c.J},{gate.I},{gate.J},{supply:F2},{local:F2},{fast:F2},{before:F2},{after:F2},{job.Completed},{job.Spent},{q.Fill},{q.Cost},{ready:F2},{online:F2},{rate},{nominal:F2}");
                        result.Flush();
                        Account(a,post,job.Spent,q.Cost,after,control);
                        if(before>0)SkipBridge(land,seed,origin,At(x,z),c,gate,q,control);
                        return true;
                    }catch(ArgumentException ex)when(!used){log.WriteLine($"{land}-{seed} {c.I},{c.J} {ex.Message}");}
                    finally{if(!used){scout.Hp=0;second.Hp=0;w.Camps.Mines.Remove(c);}}
                }
            }
        }
        log.WriteLine($"{land}-{seed} tested {water} wet sections, {open} crossings, {pads} pads with <=24 fill");
        log.Flush();
        return false;
    }
    static void Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        string folder=args[0];
        if(Directory.Exists(folder))throw new IOException("Use an empty output directory");
        Directory.CreateDirectory(folder);
        using var summary=File.CreateText(Path.Combine(folder,"controlled.csv"));
        using var trace=File.CreateText(Path.Combine(folder,"ledger.csv"));
        summary.WriteLine("level,capacity,case,gateToOre,standX,standZ,pathBefore,pathAfter,pathBroken,boards,spanCost,extractorCost,bridgeAt,onlineAt,cutAt,startIncome,finalIncome,parityUncappedAt,positiveAt,delta180,delta300,stock300,idle300");
        trace.WriteLine("level,case,seconds,income,stock,idle,delta,workerX");
        foreach(int level in new[]{1,5})foreach(string trial in new[]{"blocked","direct","bridge","cut"})
            Test(level,trial,summary,trace);
        using var log=File.CreateText(Path.Combine(folder,"search.txt"));
        SurveyGap(log);
        using var result=File.CreateText(Path.Combine(folder,"natural.csv"));
        using var control=File.CreateText(Path.Combine(folder,"counterfactual.csv"));
        control.WriteLine("spanCost,extractorCost,pathFromBase,onlineAt,nominalParityAt,nominalNet600,positiveAt,stock600,idle600,delta600");
        result.WriteLine("land,seed,workerX,workerZ,startX,startZ,endX,endZ,waterX,waterZ,waterTop,mineX,mineZ,standX,standZ,approach,bankBefore,bankAfter,baseBefore,baseAfter,boards,spanCost,fill,extractorCost,bridgeAt,onlineAt,frontRate,nominalParityAt");
        foreach(var (land,seed) in new[]{("lake",7),("plains",38),("mixed",101),("canyon",93),("lake",101),("plains",17)})
            if(Natural(land,seed,log,result,control))return;
        throw new InvalidOperationException("No crossing");
    }
}
