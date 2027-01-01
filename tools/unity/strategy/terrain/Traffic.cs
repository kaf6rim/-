using System;
using System.Linq;
using System.IO;
using System.Globalization;
using Fogvale;
using static System.Math;

namespace Fogvale {
    // Test-only setup. No test membership or columns enter the shipping assemblies.
    public sealed partial class Army {
        internal static Army TrafficFixture(string name){
            const int size=192;
            var cells=new Column[size*size];
            for(int i=0;i<cells.Length;i++){
                int x=i%size-size/2,z=i/size-size/2;
                int h=0;
                if((name=="bridge"&&Abs(z)<=12||name=="closed")&&Abs(x)<=4)h=-5;
                if(name=="dig"&&Abs(z)<=10&&x==0)h=3;
                if(name=="ramp"&&x>=4)h=4;
                if(name=="tunnel"&&Abs(x)<=3&&Abs(z)<=12)h=7;
                cells[i]=new Column(h,Block.Grass);
            }
            var camps=new CampPlan(new CampPlan.Site(73,72,true,1,1,0,0,0),
                new CampPlan.Site(-73,72,true,1,1,0,0,0),new (int,int)[0],0,0);
            camps.Mines.Add(new Place(76,0,0));
            var w=new VoxelWorld(size,180,cells,38,camps);
            var a=new Army(w);
            a.Battle=new Engagement(a);
            for(int side=0;side<2;side++){
                int x=side==0?73:-73;
                var lot=new Barrier(x,72,9,9,w.Top(x,72),8);
                var gate=new Place(x,w.Top(x,78),78);
                a.Map.Register(lot);
                a.Battle.Register(side,new Compound(Facility.Command,lot,0,gate,gate));
                a.Battle.Intel[side]=new Recon(w);
            }
            a.Missions=new MissionDirector(a);
            a.Works.WorkChanged+=a.Missions.SyncWorks;
            a.Battle.Observe();
            return a;
        }
    }
}

static class Traffic {
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static Project Build(Army a,ProjectRequest request){
        var quote=a.Works.Preview(request);
        Check(quote.Reason=="",quote.Reason);
        int balance=a.Works.Ore;
        var job=a.Works.Create(request,quote);
        Check(balance-a.Works.Ore==quote.Cost,"payment");
        for(int i=0;i<16000&&!job.Terminal;i++)a.Works.Tick();
        Check(job.State==ProjectState.Completed&&job.Spent==quote.Cost,
            $"incomplete {job.State} {job.Completed}/{quote.Actions.Count} {job.Reason}");
        return job;
    }
    static (double length,int expanded) MeasureRoute(Army a,Place from,Place to,UnitSpec spec){
        var route=new Route(a.Map,spec,from,to);
        while(!route.Advance(128)){}
        if(route.Path.Count==0)return (-1,route.Expanded);
        double length=0;
        foreach(var leg in route.Path){length+=from.Distance(leg.End);from=leg.End;}
        return (length,route.Expanded);
    }
    static void Work(string name,StreamWriter w,bool requireLayerContact){
        var a=Army.TrafficFixture(name);
        var map=a.Map;var world=a.World;
        var t=TrialRules.Find("rifle");
        var eye=new Recon(world);
        var from=new Place(-10,0,0);var to=new Place(10,world.Top(10,0),0);
        // A second, faction-owned observation pair tests actual unit contacts
        // independently of the top-surface mask. Its side has no other local eye.
        a.Spawn(Roster.worker,from,side:1);
        var target=a.Spawn(Roster.worker,to,side:0);
        (bool link,bool seen,bool route,bool contact) State(string phase,Project work=null){
            // Same independent eye slot before and after each edit. Builder and
            // observation aircraft never contribute to the measured mask.
            eye.Source(from,.9*t.Spec.Height,t.Sight);eye.Refresh();
            bool pass=map.Link(from,to,Roster.worker);
            bool visible=eye.At(to.I,to.J)==2;
            a.Battle.Observe();
            bool contact=a.Battle.Seen(1,new Contact(target));
            var route=MeasureRoute(a,from,to,Roster.worker);
            w.WriteLine($"{name},{phase},{world.Revision},{eye.Revision},{work?.Completed??0},{work?.Spent??0},{a.Works.Time:F2},{pass},{map.Link(from,to,Roster.tank)},{route.length:F2},{route.expanded},{visible},{eye.Lit.Count},{world.Top(0,0):F2},{eye.Surface[eye.Index(0,0)]:F2},{contact}");
            w.Flush();
            return (pass,visible,route.length>=0,contact);
        }
        var before=State("before");
        var worker=a.Spawn(Roster.worker,new Place(-10,0,3));
        a.SelectedCrew.Add(worker.Id);
        a.Spawn(Roster.spotter,new Place(0,0,0));
        if(name=="tunnel"){
            a.Spawn(Roster.worker,new Place(6,0,5));
            a.Spawn(Roster.spotter,new Place(6,0,0));
            a.Spawn(Roster.spotter,new Place(-6,0,0));
        }
        a.Battle.Observe();
        var request=new ProjectRequest{Kind=name=="dig"?ProjectKind.Dig:name=="fill"?ProjectKind.Fill:
            name=="ramp"?ProjectKind.Ramp:name=="tunnel"?ProjectKind.Tunnel:ProjectKind.Bridge,
            Material=Stock.Wood,Width=5,Thickness=1,Depth=3,Crew=1,
            Start=new Site(-6,0,0),End=new Site(6,0,to.Y),
            Area=Enumerable.Range(-2,5).Select(z=>new Site(0,z)).ToList()};
        var job=Build(a,request);
        var after=State("built",job);
        if(name=="ramp")Check(!before.route&&after.route,"no route created");
        else Check(before.link!=after.link&&after.link==(name!="fill"),"unexpected support result");
        if(name=="tunnel"&&requireLayerContact)
            Check(!before.contact&&!before.seen&&!after.seen&&after.contact,"tunnel contact or surface mask");
        if(name=="ramp"||name=="tunnel"){
            var test=a.Spawn(Roster.worker,from);
            Check(a.Move(test,to),"movement rejected");
            for(int i=0;i<600&&test.Position.Distance(to)>.1;i++)a.Works.Tick();
            Check(test.Position.Distance(to)<=.1&&Abs(test.Position.Y-to.Y)<.1,"movement failed "+test.State);
            State("arrived",job);
        }
        if(name=="fill"||name=="dig")Check(before.seen!=after.seen,"stale line of sight");
        if(name!="bridge"&&name!="closed")return;
        a.Battle.Bomb(new Place(0,0,0),25,.4);
        Check(State("damaged",job).link,"nonlethal hit removed support");
        a.Battle.Bomb(new Place(0,0,0),185,6);
        Check(!State("broken",job).link,"central break retained a direct link");
        Check((MeasureRoute(a,from,to,Roster.worker).length<0)==(name=="closed"),"detour topology");
    }
    static void Ai(string name,bool destroy,StreamWriter log){
        var a=Army.TrafficFixture(name);var world=a.World;
        // A test engineer builds a real span. The other side starts only with
        // its HQ and one scout. Its only unknown deposit lies beyond the bridge.
        var w=a.Spawn(Roster.worker,new Place(-10,0,3));a.SelectedCrew.Add(w.Id);
        a.Spawn(Roster.spotter,new Place(0,0,0));a.Battle.Observe();
        Build(a,new ProjectRequest{Kind=ProjectKind.Bridge,Width=5,Thickness=1,Start=new Site(-6,0),End=new Site(6,0)});
        var scout=a.Spawn(TrialRules.Find("scout").Spec,new Place(-42,0,0),side:1);
        var commander=new TrialCommander(a,1,Doctrine.Recon);
        var goal=world.Camps.Mines[0];
        commander.Tick();a.Works.Tick();
        Check(scout.Target.HasValue&&scout.Target.Value.Distance(goal)<.1,"AI did not order a deposit survey");
        for(int step=1;step<24;step++){commander.Tick();a.Works.Tick();}
        Check(scout.State==Fogvale.Activity.Moving&&scout.Path.Count==1,"initial path is not direct");
        long ticket=scout.CommandId;int initial=scout.Plans;
        double start=a.Works.Time;
        if(destroy)a.Battle.Bomb(new Place(0,0,0),185,6);
        double cross=-1,replan=-1,lateral=0,observed=-1;bool same=true;
        for(int i=0;i<700;i++){
            commander.Tick();a.Works.Tick();
            double since=a.Works.Time-start;
            if(scout.Plans>initial&&replan<0)replan=since;
            if(cross<0){
                if(ticket!=scout.CommandId)same=false;
                if(scout.Position.X>5)cross=since;
            }
            if(a.Battle.Visible(1,goal.I,goal.J)&&observed<0)observed=since;
            lateral=Max(lateral,Abs(scout.Position.Z));
            if(observed>=0&&cross>0)break;
        }
        log.WriteLine($"{name},{destroy},{initial},{scout.Plans},{replan:F2},{cross:F2},{observed:F2},{lateral:F2},{scout.Travel:F2},{same},{commander.Reroutes},{scout.State}");
        log.Flush();
        if(name=="closed"&&destroy)Check(cross<0&&observed<0&&replan>0,"crossed sealed gap");
        else {
            Check(cross>0&&observed>=cross&&same,"scout did not follow its original ticket");
            Check(destroy?replan>0&&lateral>12:replan<0&&lateral<.25,"unexpected reroute");
        }
    }
    static void Guard(bool contact,StreamWriter log){
        var a=Army.TrafficFixture("flat");
        var u=a.Spawn(TrialRules.Find("rifle").Spec,new Place(0,0,0));
        var target=a.Spawn(Roster.worker,new Place(25,0,0),side:1);
        var order=new MissionRequest{Kind=MissionKind.Guard,A=new Place(-6,0,-6),B=new Place(contact?18:3,0,6)};
        order.Counts[u.Type]=1;a.Battle.Observe();
        Check(a.Battle.Seen(0,new Contact(target))&&u.Type.Gun.Range<25,"opening contact not seen outside range");
        Check(a.Missions.Submit(0,order,out var reason)!=null,reason);
        double hit=-1,maxX=0;
        for(int i=0;i<300;i++){
            a.Works.Tick();maxX=Max(maxX,u.Position.X);
            if(target.Hp<target.Type.Health&&hit<0)hit=a.Works.Time;
        }
        log.WriteLine($"{contact},{order.B.X},{maxX:F2},{hit:F2},{target.Hp}");
        log.Flush();
        Check(maxX<=order.B.X+.5&&(hit>0)==contact,"boundary or approach");
    }
    public static int Main(string[] args){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        var dir=args[0];
        if(Directory.Exists(dir))throw new IOException("Select unused output");
        Directory.CreateDirectory(dir);
        using var works=File.CreateText(Path.Combine(dir,"traffic.csv"));
        using var ai=File.CreateText(Path.Combine(dir,"scout.csv"));
        using var guard=File.CreateText(Path.Combine(dir,"guard.csv"));
        works.WriteLine("name,phase,world,vision,actions,spent,time,worker,tank,routeM,expanded,farVisible,lit,centerTop,seenTop,workerContact");
        ai.WriteLine("name,bomb,initialPlans,plans,replanSec,crossSec,depositSeenSec,lateralM,travelM,sameTicketToCross,aiReroutes,state");
        guard.WriteLine("reachable,sectorEnd,maxX,hitSec,hp");
        int failed=0;
        void Run(string title,Action test){
            try{test();Console.WriteLine("PASS "+title);}
            catch(Exception ex){
                failed++;Console.WriteLine("FAIL "+title+" "+ex.Message);
                File.WriteAllText(Path.Combine(dir,title+".fail.txt"),ex.ToString());
            }
        }
        foreach(var name in new[]{"dig","fill","ramp","tunnel","bridge","closed"})
            Run(name,()=>Work(name,works,args.Contains("--require-layer-contact")));
        foreach(var name in new[]{"bridge","closed"})foreach(bool bomb in new[]{false,true})
            Run($"scout-{name}-{bomb}",()=>Ai(name,bomb,ai));
        foreach(bool inside in new[]{true,false})Run("guard-"+inside,()=>Guard(inside,guard));
        return failed==0?0:1;
    }
}
