using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Fogvale;

// In-process probes of the live World sources. Only the fixture sets up terrain,
// spawns participants, and supplies a controlled impact. The rules do the rest.
public static class Contracts
{
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    static Army Match(){
        var g=new MapGenerator(38,"plains",512,640){OpposingBases=true,Factions=3};
        var a=new Army(g.Generate());a.DeployRules();return a;
    }
    static void Until(Army a,Func<bool> done,double seconds,string reason){
        int steps=(int)Math.Ceiling(seconds/Engineering.Tick);
        while(!done()&&steps-->0)a.Works.Tick();
        Check(done(),reason+" at "+a.Works.Time.ToString("F2"));
    }

    // Find and shave a clear dry field away from all starting settlements.
    static Place Field(Army a){
        var w=a.World;
        for(int z=-200;z<=200;z+=8)for(int x=-200;x<=200;x+=8){
            var p=new Place(x,w.Top(x,z),z);
            if(w.Camps.Sites.Any(s=>s.At(w).Distance(p)<105)||w.Camps.Mines.Any(m=>m.Distance(p)<25))continue;
            double level=p.Y;bool clear=true;
            for(int i=x-11;clear&&i<=x+11;i++)for(int j=z-7;j<=z+7;j++){
                double h=w.Top(i,j);
                if(a.Protected(i,j)||w.HasEdits(i,j)||w.WaterTop(i,j)!=Column.Dry||Math.Abs(h-p.Y)>2){
                    clear=false;break;
                }
                level=Math.Min(level,h);
            }
            if(!clear)continue;
            for(int i=x-11;i<=x+11;i++)for(int j=z-7;j<=z+7;j++)
                for(int y=(int)w.Top(i,j)-1;y>=level;y--)Check(w.Dig(i,y,j),"fixture excavation failed");
            var center=new Place(x,level,z);
            var worker=a.Spawn(Roster.worker,new Place(x-9,level,z));
            a.SelectedCrew.Add(worker.Id);
            a.Spawn(Roster.spotter,center);a.Battle.Observe();
            return center;
        }
        throw new InvalidOperationException("No dry test field");
    }
    static string Bridge(){
        var a=Match();var w=a.World;var p=Field(a);
        int x=p.I,z=p.J,y=(int)p.Y;
        for(int i=x-4;i<=x+4;i++)for(int j=z-6;j<=z+6;j++)
            for(int k=y-1;k>=y-5;k--)Check(w.Dig(i,k,j),"trench excavation");
        a.Battle.Observe();
        var from=new Place(x-6,y,z);var to=new Place(x+6,y,z);
        bool Link()=>a.Map.Link(from,to,Roster.tank);
        Check(!Link(),"tank crossed bare trench");
        var req=new ProjectRequest{Kind=ProjectKind.Bridge,Grade=Grade.Normal,Material=Stock.Wood,
            Width=7,Crew=1,Start=new Site(x-6,z,y),End=new Site(x+6,z,y)};
        var q=a.Works.Preview(req);
        Check(q.Reason==""&&q.Actions.Count==13*7&&q.Cost==91*TrialRules.Material(Stock.Wood).cost,"unexpected bridge quote "+q.Reason);
        long before=w.Revision;
        int ore=a.Battle.Current.Ore;
        var job=a.Works.Create(req,q);
        Check(ore-a.Battle.Current.Ore==q.Cost,"reservation mismatch");
        Until(a,()=>job.Terminal,210,"bridge unfinished");
        Check(job.State==ProjectState.Completed&&job.Spent==q.Cost,"unexpected completion or material count "+job.Reason);
        var deck=w.Get(x,y,z);
        Check(deck.Kind==ProjectKind.Bridge&&deck.Shape==Shape.Slab&&deck.Hp>0,"no central slab");
        Check(w.SolidAt(x,y-.1,z)&&!w.SolidAt(x,y-.4,z),"slab underside is not clear");
        Check(a.Map.Changed(from,to,before)&&Link(),"new deck not used by cached route");
        var tank=a.Spawn(Roster.tank,p);
        a.Battle.Bomb(p,25,.4);
        var scratched=w.Get(x,y,z);
        Check(scratched.Hp==deck.Hp-25&&Link(),"nonlethal hit changed support");
        long supported=w.Revision;
        a.Battle.Bomb(p,620,3);
        Check(w.Get(x,y,z).Empty&&w.Top(x,z)==y-5,"deck survived or wrong floor removed");
        Check(a.Map.Changed(from,to,supported)&&!Link()&&!a.Map.Stand(p,Roster.tank),"stale support or route");
        a.Works.Tick();
        Check(tank.Hp>0&&tank.State==Activity.Falling&&tank.Position.Y<y,"live tank did not fall");
        Until(a,()=>tank.State!=Activity.Falling,3,"tank failed to settle");
        Check(tank.Hp>0&&Math.Abs(tank.Position.Y-(y-5))<.05,"wrong landing height");
        return $"cells={job.Completed} ore={job.Spent} hp={deck.Hp}>{scratched.Hp}>0 link=closed>open>open>closed tankY={y}>{tank.Position.Y:F2}";
    }
    static string Vision(){
        var a=Match();var b=a.Battle;var w=a.World;
        using var memory=new ReconTerrain(w,b);
        var blue=b.Teams[0].Get(Facility.Command);var red=b.Teams[1].Get(Facility.Command);
        var p=red.At;int id=red.Id;
        var rifle=a.Spawn(TrialRules.Find("rifle").Spec,a.Units[0].Position);
        b.Observe();memory.Refresh();
        byte State(int side)=>b.Intel[side].At(p.I,p.J);
        bool ThirdUnaware()=>State(2)==0&&!b.Intel[2].Known.ContainsKey(id);
        Check(b.Teams.Length==3&&State(0)==0&&State(1)==2&&ThirdUnaware(),"initial visibility leaked");
        Check(w.Camps.Mines.Contains(b.Teams[1].Mine)&&!b.Intel[0].Known.ContainsKey(id),"mine and headquarters not separated");
        Check(!b.Attack(rifle,new Contact(red)),"blind attack accepted");
        var scout=a.Spawn(Roster.spotter,p);
        b.Observe();memory.Refresh();
        int hp=red.Hp;
        Check(State(0)==2&&b.Intel[0].Known[id].hp==hp&&ThirdUnaware(),"spotter vision shared across factions");
        Check(b.Attack(rifle,new Contact(red))&&a.Stop(rifle),"visible target was never actionable");
        int x=p.I+6,z=p.J;
        Check(w.Inside(x,z)&&!a.Protected(x,z)&&b.Visible(0,x,z),"test column unavailable");
        double h=w.Top(x,z);
        Check(a.Move(scout,blue.At),"spotter withdrawal refused");
        Until(a,()=>State(0)==1&&!b.Visible(0,x,z),50,"sight never lost");
        memory.Refresh();
        b.Hit(new Contact(red),Fire.AP,50,false);
        Check(w.Dig(x,(int)h-1,z),"hidden dig failed");
        b.Observe();memory.Refresh();
        Check(red.Hp<hp&&b.Intel[1].Known[id].hp==red.Hp&&b.Intel[0].Known[id].hp==hp,"hidden HP leaked");
        Check(w.Top(x,z)<h&&memory.Active.Top(x,z)==h&&ThirdUnaware(),"hidden terrain leaked");
        Check(!b.Attack(rifle,new Contact(red)),"stale observation authorized attack");
        Check(a.Move(scout,p),"return mission refused");
        Until(a,()=>State(0)==2&&b.Visible(0,x,z),50,"failed to reobserve");
        memory.Refresh();
        Check(b.Intel[0].Known[id].hp==red.Hp&&memory.Active.Top(x,z)==w.Top(x,z)&&ThirdUnaware(),"reobservation failed");
        Check(memory.Initial.Top(x,z)==h,"initial comparison terrain changed");
        return $"sides=3 sight0=0>2>1>2 sight2=0 rememberedHP={hp}>{red.Hp} surface={h}>{w.Top(x,z)}";
    }
    static string Foundation(){
        var a=Match();var b=a.Battle;var w=a.World;var p=Field(a);
        int x=p.I,z=p.J,y=(int)p.Y;
        var kind=Facility.Watch;var spec=TrialRules.Buildings[kind];
        void Lower(int i,int depth){
            for(int j=1;j<=depth;j++)Check(w.Dig(i,y-j,z),"foundation preparation");
        }
        Lower(x,2);Lower(x+1,1);Lower(x+6,TrialRules.MaxRelief+1);
        b.Observe();
        int ore=b.Current.Ore;long rev=w.Revision;
        // From six metres away the rim can conceal the floor. Check visibility
        // rejection first, then give the high-relief case a vertical observer.
        int pit=x+6;
        Check(!b.Visible(0,pit,z),"fixture no longer has an obscured pit");
        Check(!b.Build(kind,pit,z,Grade.Normal)&&b.Current.Ore==ore,"blind construction accepted or charged");
        a.Spawn(Roster.spotter,new Place(pit,y,z));
        b.Observe();
        Check(b.Visible(0,pit,z),"observer cannot see floor");
        var bad=b.PreviewBuild(kind,pit,z,Grade.Normal);
        Check(bad.Relief>TrialRules.MaxRelief,"high-relief fixture did not reach relief validation: "+bad.Error);
        Check(bad.Error!=""&&!b.Build(kind,pit,z,Grade.Normal),"excessive relief allowed");
        var quote=b.PreviewBuild(kind,x,z,Grade.Normal);
        Check(quote.Error==""&&quote.Fill==3&&quote.Relief==2,"wrong earthworks volume "+quote.Error);
        Check(quote.Cost==spec.Cost+3*TrialRules.FoundationOre&&
              Math.Abs(quote.Work-3*TrialRules.FoundationSeconds)<1e-8,"wrong price or work");
        Check(w.Revision==rev&&b.Current.Ore==ore&&!a.Map.Protected(x,z),"rejection or preview mutated world");
        Check(b.Build(kind,x,z,Grade.Normal),b.Message);
        var post=b.Current.Sites.Last();
        Check(post.Kind==kind&&post.Side==0&&post.Filled==0&&b.Current.Ore==ore-quote.Cost&&
              a.Map.Protected(x,z)&&w.Top(x,z)==y-2,"construction reservation invalid");
        Until(a,()=>post.Filled==1,20,"first fill absent");
        Check(w.Top(x,z)==y-1&&!post.Live,"foundation did not progress one layer at a time");
        Until(a,()=>post.Live,45,"watchtower not completed");
        Check(post.Filled==3&&post.At.Y==y&&w.Top(x,z)==y&&w.Top(x+1,z)==y,"bad final elevation");
        Check(quote.Steps.All(t=>w.Get(t.X,t.Y,t.Z).Kind==ProjectKind.Fill),"missing shared fill geometry");
        Check(!a.Map.Stand(p,Roster.worker),"building footprint remained walkable");
        b.Hit(new Contact(post),Fire.AP,5000,false);
        Check(post.Hp==0&&a.Map.Stand(p,Roster.worker),"ruin did not release surface");
        var restore=b.PreviewBuild(kind,x,z,Grade.Normal,post);
        Check(restore.Error==""&&restore.Fill==0&&restore.Cost==spec.Cost,"paid layers billed again");
        return $"blindRejected=true rejectRelief={bad.Relief} relief={quote.Relief} fill={post.Filled} ore={quote.Cost} extraSeconds={quote.Work:F2} rebuild={restore.Cost}";
    }
    static string Wading(){
        const int size=64;
        var fields=new Column[size*size];
        for(int z=0;z<size;z++)for(int x=0;x<size;x++){
            int depth=x<16?0:x<32?1:x<48?2:3;
            fields[z*size+x]=new Column(10-depth,z<32?Block.Path:Block.Grass,water:depth==0?Column.Dry:10);
        }
        var w=new VoxelWorld(size,80,fields);var map=new Passage(w);
        Place At(int depth,int z=0)=>new Place(-24+16*depth,10-depth,z);
        foreach(var spec in new[]{Roster.worker,Roster.tank}){
            Check(map.Factor(At(0,-4),spec)==1&&map.Factor(At(0,4),spec)==1,"dry road altered speed");
            for(int d=1;d<=3;d++){
                var p=At(d);
                Check(w.Water.Depth(p.I,p.J,p.Y)==d,"bad water fixture");
                Check(map.Stand(p,spec)==(d<=spec.Water),"wrong wading limit "+spec.Key);
                Check(map.Factor(p,spec)==spec.Wade&&spec.Wade<1,"wading speed "+spec.Key);
            }
        }
        Check(!map.Stand(At(2),Roster.worker)&&map.Stand(At(2),Roster.tank)&&!map.Stand(At(3),Roster.tank),"capability split missing");
        return $"dry=1 workerWater={Roster.worker.Water} tankWater={Roster.tank.Water} wade={Roster.worker.Wade}/{Roster.tank.Wade}";
    }
    static string GridVolley(){
        var a=Match();var b=a.Battle;var f=b.HomeField(0);
        var pos=a.Units.First(u=>u.Side==0).Position;
        var friendly=a.Spawn(TrialRules.Find("rifle").Spec,pos);
        var invader=a.Spawn(TrialRules.Find("rifle").Spec,pos,side:1);
        friendly.Focus=new Contact(invader);invader.Focus=new Contact(friendly);
        b.Observe();a.Works.Tick();
        var defensive=b.Rounds.Single(r=>r.Source.U==friendly);
        var incoming=b.Rounds.Single(r=>r.Source.U==invader);
        Check(defensive.Damage==17.5&&incoming.Damage==10,"home/away volley");
        Check(friendly.Hp==100&&f.Buffer(new Contact(friendly))==90,"actual temporary damage");
        int before=invader.Hp;
        Check(before<=82,"defensive fire did not hit");
        var p=b.Current.Get(Facility.MachineGun);
        int hp=p.Hp;
        Until(a,()=>b.Current.Ore>=TrialRules.Headquarters[0],12,"ore");
        Check(b.Upgrade(b.Current.Get(Facility.Command)),"upgrade");
        Until(a,()=>b.Current.Level(Facility.Command)>=2,40,"tier 2");
        Until(a,()=>b.Current.Ore>=TrialRules.UpgradeCost(p.Spec,p.Level),90,"gun upgrade price");
        Check(b.Upgrade(p),"gun upgrade");
        b.Hit(new Contact(p),Fire.AP,1,false);
        Check(p.Busy&&p.Hp==hp,"fully absorbed hit stopped upgrade");
        b.Hit(new Contact(p),Fire.AP,p.MaxHp+10,false);
        Check(!p.Busy&&p.Hp<hp,"real damage did not stop upgrade");
        return $"defense={defensive.Damage} incoming={incoming.Damage} enemyHP={before} interrupted=true";
    }
    static string OpeningGrid(){
        var a=Match();var b=a.Battle;
        var grid=b.HomeField(0);var team=b.Current;
        Check(team.Ore==720&&grid.Remaining==300&&grid.Strength==1,"opening defaults");
        int checkedCorners=0;
        for(int i=0;i<b.Teams.Length;i++)foreach(var p in b.Teams[i].Sites){
            var local=b.HomeField(i);
            var lot=p.Site.Lot;
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){
                double r=local.Center.Distance(new Place(lot.X+x*lot.HalfX,lot.Bottom,lot.Z+z*lot.HalfZ));
                Check(local.Radius-r>=3&&p.OpeningSite,"incomplete footprint");checkedCorners++;
            }
            Check(i==0||grid.Reduction(p)==0,"cross-side query");
        }
        var hq=team.Get(Facility.Command);
        int hp=hq.Hp;
        for(int n=0;n<10;n++)b.Hit(new Contact(hq),Fire.AP,1,false);
        Check(hq.Hp==hp-1,"fractional mitigation");
        var turret=team.Get(Facility.MachineGun);
        var gun=new Contact(turret);
        Check(grid.Capacity(gun)==turret.MaxHp&&grid.FireBonus(gun)==1.5,"gun strength");
        b.Hit(gun,Fire.AP,turret.MaxHp+50,false);
        Check(grid.Buffer(gun)==0&&turret.Hp==turret.MaxHp-5,"layer order");
        var added=new Post(0,555,turret.Site);
        Check(grid.Reduction(added)==0&&grid.Buffer(new Contact(added))==added.MaxHp,"new gun classification");
        var rifle=a.Spawn(TrialRules.Find("rifle").Spec,a.Units[0].Position);
        var person=new Contact(rifle);
        Place Point(double distance)=>new Place(grid.Center.X+distance,grid.Center.Y,grid.Center.Z);
        var origin=rifle.Position;
        rifle.Position=Point(20);
        Check(grid.Capacity(person)==100&&grid.FireBonus(person)==.75,"unit strength");
        b.Hit(person,Fire.Bullet,24,false);
        Check(grid.Buffer(person)==76&&rifle.Hp==100,"unit buffer");
        rifle.Position=Point((grid.Radius+20)/2);
        Check(grid.Buffer(person)==26&&grid.FireBonus(person)==.375,"radial attenuation");
        rifle.Position=Point(grid.Radius+1);
        Check(grid.Buffer(person)==0&&grid.FireBonus(person)==0,"boundary");
        rifle.Position=origin;
        rifle.Transport=a.Units[1];
        Check(grid.Buffer(person)==0,"passenger support");
        rifle.Transport=null;
        b.Switch();b.Switch();
        Check(b.HomeField(0).Buffer(person)==76&&grid.FireBonus(new Contact(a.Units[0]))==0,"reentry or unarmed unit");
        var bomber=a.Spawn(Roster.bomber,origin);
        Check(grid.FireBonus(new Contact(bomber))==0,"bomb bonus");
        Until(a,()=>a.Works.Time>=179.99,181,"stable period");
        Check(b.HomeField(0).Remaining==120&&b.HomeField(0).Strength==1,"premature fade");
        Until(a,()=>a.Works.Time>=239.99,61,"quadratic fade");
        Check(Math.Abs(b.HomeField(0).Strength-.75)<1e-7&&b.HomeField(0).Buffer(person)==51,"decay");
        Until(a,()=>a.Works.Time>=299.99,61,"burnout");
        Check(b.HomeField(0).Strength==0&&b.HomeField(0).Buffer(person)==0&&rifle.Hp==100,"expiry changed base HP");
        b.Hit(person,Fire.Bullet,10,false);
        b.Hit(new Contact(hq),Fire.AP,10,false);
        Check(rifle.Hp==90&&hq.Hp==hp-11,"post-expiry damage");
        return $"corners={checkedCorners} radius={grid.Radius} phases=1/0.75/0 spent=24 hp={rifle.Hp}";
    }
    public static void Run(string directory){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var csv=File.CreateText(Path.Combine(directory,"summary.csv"));
        csv.WriteLine("contract,result,evidence");
        int failures=0;
        void Test(string name,Func<string> run){
            try{csv.WriteLine($"{name},PASS,{run()}");}
            catch(Exception ex){
                failures++;
                csv.WriteLine($"{name},FAIL,{ex.Message.Replace(',',';').Replace('\r',' ').Replace('\n',' ')}");
                File.WriteAllText(Path.Combine(directory,name+".txt"),ex.ToString());
            }
            csv.Flush();
        }
        Test("bridge",Bridge);Test("vision",Vision);Test("foundation",Foundation);Test("wading",Wading);
        Test("opening-grid",OpeningGrid);
        Test("grid-volley",GridVolley);
        Check(failures==0,$"{failures} contract(s) failed. See summary.csv");
    }
}
