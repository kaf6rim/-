// Compile against either World in a separate process. Only the fixture below
// can place arbitrary combatants. Movement, visibility, fire and production
// always pass through the profile's normal simulation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Fogvale;
using static System.Math;

namespace Fogvale {
    public sealed partial class Army {
        internal static Army Arena(bool economy){
            const int size=192;
            var cells=Enumerable.Repeat(new Column(0,Block.Grass),size*size).ToArray();
            var w=new VoxelWorld(size,512,cells);
            if(economy){
                var a=new CampPlan.Site(-63,9,true,1,1,0,0,0);
                var b=new CampPlan.Site(63,9,false,-1,1,0,0,0);
                w.Camps=new CampPlan(a,b,Array.Empty<(int,int)>(),0,0);
#if STRATEGY
                w.Camps.Mines.Add(new Place(-69,0,-13));w.Camps.Mines.Add(new Place(69,0,-13));
                w.Camps.Mines.Add(new Place(-23,0,-15));w.Camps.Mines.Add(new Place(23,0,-15));
#endif
            }
            var army=new Army(w);
            army.Battle=new Engagement(army);
            for(int s=0;s<2;s++){
                int dir=s==0?-1:1;
                if(economy){
                    army.FixturePost(s,Facility.Command,54*dir,0);
                    army.FixturePost(s,Facility.Arsenal,69*dir,0);
                    army.FixturePost(s,Facility.Quarters,69*dir,13);
                    army.FixturePost(s,Facility.Depot,54*dir,16);
                    army.FixturePost(s,Facility.Extractor,69*dir,-13);
                    army.FixturePost(s,Facility.MachineGun,40*dir,-5);
                    army.FixturePost(s,Facility.MachineGun,40*dir,5);
                    for(int n=0;n<5;n++)army.Spawn(Roster.worker,new Place((45+n*2)*dir,0,-14),PI/2,s);
                }else army.FixturePost(s,Facility.Command,74*dir,72);
                army.Battle.Intel[s]=new Recon(w);
            }
            army.Battle.Observe();
            return army;
        }
        internal Post FixturePost(int side,Facility kind,int x,int z){
#if STRATEGY
            int half=TrialRules.Buildings[kind].Half;
#else
            int half=TrialRules.Buildings[(int)kind].Half;
#endif
            var lot=new Barrier(x,z,2*half+1,2*half+1,0,kind==Facility.MachineGun?2:9);
            var gate=new Place(x-Sign(x)*(half+2),0,z);
            Map.Register(lot);
            return Battle.Register(side,new Compound(kind,lot,0,gate,gate));
        }
    }
}

public sealed class Duels : ActionJournal {
    readonly Army a;
    readonly int[] shots=new int[2],kills=new int[2],received=new int[2],dealt=new int[2];
    readonly double[] first={-1,-1};
    static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
    public Duels(bool economy=false){a=Army.Arena(economy);a.Journal=this;}
    public override void Emit(string kind,int side,params object[] fields){
        int Read(string key){
            for(int i=0;i<fields.Length;i+=2)if((string)fields[i]==key)return (int)fields[i+1];
            throw new ArgumentException(key);
        }
        if(kind=="shot"){
            if(first[side]<0)first[side]=a.Works.Time;
            shots[side]++;
        }
        if(kind=="damage"){
            if(Read("hp")==0)kills[1-side]++;
            dealt[1-side]+=Read("loss");
        }
        if(kind=="ore"&&Read("delta")>0){
            received[side]+=Read("delta");
            if(extraPost!=0&&Read("post")==extraPost)extracted+=Read("delta");
        }
    }
    static void Row(TextWriter output,params object[] values){
        output.WriteLine(string.Join(",",values.Select(x=>x is double f?f.ToString("0.###",CultureInfo.InvariantCulture):x.ToString())));
    }
    sealed class Line {
        readonly List<(Func<int> hp,int full,int ore)> entries=new List<(Func<int>,int,int)>();
        public int Cost=>entries.Sum(e=>e.ore);
        public int Loss=>entries.Where(e=>e.hp()<=0).Sum(e=>e.ore);
        public int Alive=>entries.Count(e=>e.hp()>0);
        public int HP=>entries.Sum(e=>e.hp());
        public double Worn=>entries.Sum(e=>e.ore*(1-(double)e.hp()/e.full));
        public void Add(Post p)=>entries.Add((()=>p.Hp,p.MaxHp,p.Spec.Cost));
        public void Add(Unit u)=>entries.Add((()=>u.Hp,u.Type.Health,u.Type.Cost));
    }
    void Fire(TextWriter output,string defense,string attack,int distance,bool advance){
        var home=new Line();var away=new Line();
        if(defense=="battery"||defense=="supported"){
            home.Add(a.FixturePost(1,Facility.Battery,0,0));
            if(defense=="supported")home.Add(a.Spawn(TrialRules.Find("lancer").Spec,new Place(-6,0,5),-PI/2,1));
        }
        else if(defense=="mg2")foreach(int z in new[]{-4,4})home.Add(a.FixturePost(1,Facility.MachineGun,0,z));
        else{
            int n=int.Parse(defense.Substring(6));
            for(int i=0;i<n;i++)home.Add(a.Spawn(TrialRules.Find("lancer").Spec,new Place(0,0,2*i-(n-1)),-PI/2,1));
        }
        var keys=attack.Split('+');
        for(int i=0;i<keys.Length;i++){
            int z=keys.Length>=6?2*i-(keys.Length-1):(int)Round(3*i-(keys.Length-1)*1.5);
            var p=new Place(-distance-(i>0&&keys[0]=="apc"?5:0),0,z);
            var u=a.Spawn(TrialRules.Find(keys[i]).Spec,p,PI/2,0);
            away.Add(u);
            if(advance)Check(a.Battle.March(u,new Place(-10,0,z)),"approach refused");
        }
        a.Battle.Observe();
        double firstEnd=-1;
        for(int tick=0;tick<1800;tick++){
            a.Works.Tick();
            if(home.Alive==0||away.Alive==0){
                if(firstEnd<0)firstEnd=a.Works.Time;
                if(a.Battle.Rounds.Count==0)break;
            }
        }
        string result=home.Alive==0?(away.Alive==0?"mutual":"attack"):away.Alive==0?"defense":"open";
        Row(output,TrialRules.Version,defense,attack,distance,advance?"approach":"hold",
            away.Cost,home.Cost,first[0],first[1],firstEnd,result,away.Alive,home.Alive,
            away.Loss,home.Loss,away.Worn,home.Worn,away.HP,home.HP,shots[0],shots[1],dealt[0],dealt[1]);
    }
    static void Combat(string output){
        using var writer=File.CreateText(output);
        writer.WriteLine("profile,defense,attack,distance,order,attackerOre,defenderOre,offenseFirst,defenseFirst,firstWipe,verdict,attackersLeft,defendersLeft,offenseLoss,defenseLoss,offenseHPValueLost,defenseHPValueLost,offenseHP,defenseHP,offenseShots,defenseShots,offenseDamage,defenseDamage");
        foreach(var team in new[]{"battery","lancer1","lancer2","lancer3","supported"}){
            new Duels().Fire(writer,team,"tank",27,false);
            new Duels().Fire(writer,team,"tank",44,true);
        }
        new Duels().Fire(writer,"battery","tank",34,false);
        foreach(var wave in new[]{string.Join("+",Enumerable.Repeat("rifle",4)),
            string.Join("+",Enumerable.Repeat("rifle",8)),"special+special","special+special+special",
            "apc","apc+rifle+rifle+rifle","apc+lancer","apc+lancer+rifle+rifle","tank"}){
            new Duels().Fire(writer,"mg2",wave,14,false);
            new Duels().Fire(writer,"mg2",wave,42,true);
        }
    }


    void Economy(TextWriter output,string policy,bool raid){
        var game=a.Battle;
        var f=game.Teams[0];
        var hq=f.Get(Facility.Command);
        var red=raid?new TrialCommander(a,1,Doctrine.Rush):null;
        bool guard=policy.StartsWith("guard_");
        bool attempt=policy.EndsWith("expand");
        bool placed=attempt&&game.Build(Facility.Extractor,-23,-15,Grade.Normal);
        var extra=f.Sites.Find(p=>p.Kind==Facility.Extractor&&p.At.I==-23);
        double open=-1,breakEven=-1,down=-1,armory=-1,hq3=-1;
        int frontOre=0;
        var guns=f.Sites.FindAll(p=>p.Kind==Facility.MachineGun);
        int recruited=0,sent=0;
        var assigned=new HashSet<int>();
        bool Upgrade(Facility type){
            var p=f.Get(type);
            if(p==null||p.Busy)return false;
            return game.Upgrade(p);
        }
        void Invest(){
            if(policy=="passive"||f.Get(Facility.Arsenal)==null||f.Get(Facility.Quarters)==null)return;
            if(guard){
                foreach(var u in a.Units){
                    if(u.Side!=0||u.Hp<=0||u.Spec.Key=="worker"||!assigned.Add(u.Id))continue;
                    // Same rally for both variants so the only policy difference
                    // is whether or not the force buys the exposed mine.
                    if(game.March(u,new Place(-26,0,-6+2*(sent%5))))sent++;
                }
                if(recruited<5){
                    if(game.Train(TrialRules.Find("rifle")))recruited++;
                    return;
                }
            }
            int tier=f.Level(Facility.Arsenal);
            if(hq.Level<3&&hq.Level==tier){Upgrade(Facility.Command);return;}
            if(tier<hq.Level){Upgrade(Facility.Arsenal);return;}
            if(f.Level(Facility.Quarters)<3){Upgrade(Facility.Quarters);return;}
            if(f.Queue.Count>=2)return;
            string unit=recruited%3==0?"apc":recruited%3==1?"lancer":"rifle";
            if(game.Train(TrialRules.Find(unit)))recruited++;
        }
        extraPost=extra?.Id??0;
        for(int tick=0;tick<18000&&game.Result==0;tick++){
            if(tick%40==0)Invest();
            red?.Tick();
            a.Works.Tick();
            if(extra!=null){
                frontOre=extracted;
                if(extra.Live&&open<0)open=a.Works.Time;
                if(frontOre>=extra.Cost&&breakEven<0)breakEven=a.Works.Time;
                if(extra.Hp==0&&down<0)down=a.Works.Time;
            }
            if(hq.Level>=3&&hq3<0)hq3=a.Works.Time;
            if(f.Level(Facility.Arsenal)>=3&&armory<0)armory=a.Works.Time;
        }
        Row(output,TrialRules.Version,policy,raid?"Rush":"quiet",placed,extra?.Cost??0,open,frontOre,breakEven,down,
            a.Works.Time,game.Result,hq.Hp,guns.Count(p=>p.Live),received[0],f.Ore,hq3,armory,recruited,
            shots[0],shots[1],kills[0],kills[1],dealt[0],dealt[1],sent);
    }
    int extraPost,extracted;
    public static void Run(string folder){
        Directory.CreateDirectory(folder);
        Combat(Path.Combine(folder,"combat.csv"));
        using var output=File.CreateText(Path.Combine(folder,"economy.csv"));
        output.WriteLine("profile,policy,opponent,accepted,mineCost,operational,frontActual,breakEven,lostAt,seconds,winner,homeHQ,homeGuns,homeReceipts,homeOre,homeTier3,arsenalTier3,ordered,ownShots,enemyShots,ownKills,enemyKills,ownDamage,enemyDamage,sent");
        foreach(bool raid in new[]{false,true})
            foreach(string policy in new[]{"passive","home","expand","guard_home","guard_expand"})
                new Duels(true).Economy(output,policy,raid);
    }
}
