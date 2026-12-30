using System;
using System.Collections.Generic;
using System.Diagnostics;
using static System.Math;

namespace Fogvale
{
    public enum Doctrine { Economy, Rush, Recon, Engineering, Armor, Air }

    public sealed partial class Engagement
    {
        // Commands execute synchronously between simulation ticks. Keep the human
        // player's view, selected construction crew and feedback intact.
        internal void CommanderTurn(TrialCommander ai,List<int> saved,List<Contact> targets){
            int previous=Active;
            string notice=Message;
            saved.Clear();saved.AddRange(army.SelectedCrew);
            army.SelectedCrew.Clear();
            try{
                Active=ai.Side;
                targets.Clear();
                foreach(var u in army.Units){
                    var t=new Contact(u);
                    if(Seen(Active,t))targets.Add(t);
                }
                foreach(var post in Posts){
                    var t=new Contact(post);
                    if(Seen(Active,t))targets.Add(t);
                }
                ai.Decide();
            }finally{
                Active=previous;Message=notice;
                army.SelectedCrew.Clear();army.SelectedCrew.UnionWith(saved);
                targets.Clear();
            }
        }
    }

    // One controller per side, called before Works.Tick(). No units, ore, orders
    // or construction progress are injected. The normal game handles all costs.
    public sealed partial class TrialCommander
    {
        sealed class Plan
        {
            public readonly int[] BeforeUpgrade;
            public readonly int Wave;
            public readonly string[] Roster;
            public Plan(int wave,int[] before,params string[] roster){
                Wave=wave;BeforeUpgrade=before;Roster=roster;
            }
        }
        // Population per sortie, training commitments before each tech step,
        // recurring mixed force after reaching this doctrine's preferred tier.
        static readonly Plan[] Plans={
            new Plan(12,new[]{8,2},"apc","lancer","special","lancer","rifle"),
            new Plan(10,new[]{10,8},"rifle","special","lancer","rifle","special","lancer"),
            new Plan(10,new[]{8,3},"special","lancer","special","rifle","apc"),
            new Plan(12,new[]{8,3},"lancer","escort","apc","rifle","lancer"),
            new Plan(13,new[]{8,2,2},"tank","lancer","special","apc","rifle"),
            new Plan(12,new[]{8,2,1,1},"bomber","fighter","lancer","special")
        };
        const double Interval=2;
        public readonly int Side;
        public readonly Doctrine Route;
        public int Decisions,Commands,Trains,Upgrades,Builds,Projects,Sorties,Retreats,Scouts,Attacks;
        public double FirstScout=-1,FirstSortie=-1;
        public long DecisionTicks;
        public Action<string> Log;
        readonly Army army;
        readonly Engagement battle;
        readonly Force team;
        readonly Plan plan;
        public enum Situation { Development, Shortage, Threat, UnderAttack, Counterattack, Recovery, Endgame }
        public Situation State {get;private set;}
        public int Reroutes,Recalls,Claims,Rebuilds,AirResponses,DefenceOrders;
        public int KnownHeadquarters {get;private set;}
        public int FirstContactSide {get;private set;}=-1;
        public double FirstHeadquarters {get;private set;}=-1;
        public double LastAction {get;private set;}=-1;

        readonly Place home;
        readonly List<int> saved=new List<int>();
        readonly List<Contact> targets=new List<Contact>();
        readonly List<Unit> reserves=new List<Unit>(),detachment=new List<Unit>();
        readonly List<Unit> labour=new List<Unit>();
        readonly int[] ordered=new int[TrialRules.MaxLevel+1];
        readonly HashSet<int> ourSites=new HashSet<int>();
        readonly List<Place> mines=new List<Place>();
        readonly Dictionary<Place,double> surveyed=new Dictionary<Place,double>();
        readonly List<(Place at,Facility kind)> memory=new List<(Place,Facility)>();
        readonly Queue<(Place at,double range,double seen)> flightPath=new Queue<(Place,double,double)>();
        readonly List<Post> incomeSites=new List<Post>();
        readonly Dictionary<int,int> priorHp=new Dictionary<int,int>();
        double now,next,nextWave,nextSurvey,lastVehicle=-1000,lastAir=-1000,lastScout=-1000,lastAttack=-1000;
        int pattern,workers,scouts,free,hq,tier,antiAir,fighters,heavy,armed,groundGuns;
        bool alarm,airAlarm,airKnown,armorKnown,attacked;
        Place objective,threat;
        Place? prospect,raid;
        bool hasTarget;
        int gunsAtTarget;
        string spending;

        public TrialCommander(Army army,int side,Doctrine route){
            this.army=army;Side=side;Route=route;plan=Plans[(int)route];
            battle=army.Battle??throw new InvalidOperationException("Commander requires DeployRules");
            team=battle.Teams[side];home=team.Get(Facility.Command).At;
            // Public resource locations carry no ownership metadata. Do not use
            // generator order, spawn sites, survey roads or other teams' data.
            foreach(var p in army.World.Camps.Mines)if(p.Distance(home)>1&&!mines.Contains(p))mines.Add(p);
            mines.Sort((a,b)=>{
                int d=a.Distance(home).CompareTo(b.Distance(home));
                return d!=0?d:a.I!=b.I?a.I.CompareTo(b.I):a.J.CompareTo(b.J);
            });
            objective=home;threat=home;
        }
        public void Tick(){
            now=army.Works.Time;
            if(battle.Result!=0||team.Defeated||now+1e-7<next)return;
            long start=Stopwatch.GetTimestamp();
            next=now+Interval;Decisions++;
            battle.CommanderTurn(this,saved,targets);
            DecisionTicks+=Stopwatch.GetTimestamp()-start;
        }
        internal void Decide(){
            Observe();
            var j=army.Journal;
            if(j!=null){
                if(Decisions==1)j.Emit("doctrine",Side,"key",Route.ToString(),"interval",Interval,"wave",plan.Wave,
                    "beforeUpgrade",string.Join(",",plan.BeforeUpgrade),"roster",string.Join(",",plan.Roster),"home",home);
                j.Decision=Decisions;
                j.Emit("think",Side,"decision",Decisions,"vision",battle.Sight.Revision,"targets",targets.Count,
                    "alarm",alarm,"ore",team.Ore,"population",team.Population,"used",battle.Used(Side),
                    "lastVehicle",lastVehicle,"lastAir",lastAir,"lastScout",lastScout,"nextWave",nextWave,
                    "nextSurvey",nextSurvey,"sorties",Sorties,"pattern",pattern,"ordered",string.Join(",",ordered),
                    "state",State.ToString(),"airAlarm",airAlarm,"objective",objective,"knownHQ",KnownHeadquarters,
                    "threat",threat,"prospect",prospect,"guns",gunsAtTarget);
                foreach(var t in targets)j.Emit("sighted",Side,"decision",Decisions,"target",t.RefId,"at",t.At,
                    "key",t.U?.Spec.Key??t.P.Kind.ToString(),"hp",t.U?.Hp??t.P.Hp);
            }
            int before=Commands;
            spending="ready";
            try{
                Maintain();
                Mobilize();
                Develop();
            }finally{
                if(j!=null){
                    j.Emit("decided",Side,"decision",Decisions,"actions",Commands-before,"next",next,
                        "budget",spending,"workers",workers,"guns",armed,"aa",antiAir,"income",team.Income);
                    j.Decision=0;
                }
            }
        }
        void Record(string action){
            Commands++;LastAction=now;Log?.Invoke(action);
            army.Journal?.Emit("intent",Side,"decision",Decisions,"action",action);
        }
        void Note(string reason,Place where,int unit=0){
            army.Journal?.Emit("defer",Side,"decision",Decisions,"unit",unit,"reason",reason,"at",where);
        }
        static bool Scout(Unit u)=>u.Spec.Key=="scout"||u.Spec.Key=="car"||u.Spec.Key=="spotter";
        bool CanTrain(Troop t)=>tier>=t.Level&&free>=t.Pop&&team.Queue.Count<2;
        bool Queued(string key)=>team.Queue.Contains(TrialRules.Find(key));
        bool Have(Facility kind)=>team.Get(kind)!=null;
        int Count(Facility kind){
            int n=0;
            foreach(var p in team.Sites)if(p.Kind==kind&&p.Hp>0)n++;
            return n;
        }
        bool Seen(Place p)=>battle.Sight.At(p.I,p.J)==2;
        Place Point(double x,double z){
            int i=Max(army.World.MinXZ+3,Min(army.World.MaxXZ-3,Place.Cell(x)));
            int j=Max(army.World.MinXZ+3,Min(army.World.MaxXZ-3,Place.Cell(z)));
            var sight=battle.Sight;
            return new Place(i,sight.At(i,j)==0?home.Y:sight.Surface[sight.Index(i,j)],j);
        }
        Place Offset(Place a,Place b,double distance,double lateral){
            double len=Max(.1,a.Distance(b));
            double dx=(b.X-a.X)/len,dz=(b.Z-a.Z)/len;
            return Point(a.X+dx*distance-dz*lateral,a.Z+dz*distance+dx*lateral);
        }
        Place Forward(double distance,double lateral)=>Offset(home,objective,distance,lateral);
        bool Dangerous(Place where,double margin=5){
            // Include the recent arc of a visible patrol. A site may be clear
            // right now but cannot be finished between two passes.
            foreach(var path in flightPath)if(path.at.Distance(where)<path.range+margin)return true;
            foreach(var t in targets){
                var gun=t.U!=null?t.U.Type.Gun:t.P.Spec.Gun;
                if(gun!=null&&(gun.Targets&Targets.Ground)!=0&&t.At.Distance(where)<gun.Range+margin)return true;
            }
            return false;
        }
        void Observe(){
            var sight=battle.Sight;
            hq=team.Level(Facility.Command);tier=team.Level(Facility.Arsenal);
            free=team.Population-battle.Used(Side);
            labour.Clear();incomeSites.Clear();ourSites.Clear();
            workers=scouts=antiAir=fighters=heavy=armed=groundGuns=0;
            foreach(var u in army.Units){
                if(u.Side!=Side||u.Hp<=0)continue;
                if(u.Spec.Rate>0){
                    workers++;
                    if(u.Ready&&!u.Job.Assigned&&u.State!=Activity.Stranded&&u.State!=Activity.Falling)labour.Add(u);
                }
                if(!u.Ready||u.Retreating||u.State==Activity.Stranded)continue;
                if(Scout(u)){scouts++;continue;}
                if(u.Type.Gun==null)continue;
                armed++;
                if((u.Type.Gun.Targets&Targets.Aircraft)!=0)antiAir++;
                if((u.Type.Gun.Targets&Targets.Buildings)!=0)groundGuns++;
                if(u.Spec.Key=="fighter")fighters++;
                if(u.Type.Gun.Type!=Fire.Bullet)heavy++;
            }
            foreach(var p in team.Sites){
                ourSites.Add(p.Id);
                if(priorHp.TryGetValue(p.Id,out int hp)&&hp>p.Hp){
                    lastAttack=now;threat=p.At;
                }
                priorHp[p.Id]=p.Hp;
                if(p.Live&&p.Kind==Facility.Extractor)incomeSites.Add(p);
            }
            alarm=airAlarm=false;
            while(flightPath.Count>0&&now-flightPath.Peek().seen>12)flightPath.Dequeue();
            lastAir=Max(lastAir,team.LastAirHit);
            double closest=double.MaxValue;
            foreach(var t in targets){
                if(FirstContactSide<0)FirstContactSide=t.Side;
                if(t.U==null)continue;
                if(t.Class==Targets.Aircraft){
                    lastAir=now;
                    if(t.U.Type.Gun!=null&&(t.U.Type.Gun.Targets&Targets.Ground)!=0)
                        flightPath.Enqueue((t.At,t.U.Type.Gun.Range,now));
                }
                if(t.Class==Targets.Vehicles&&((int)t.U.Type.Armor>=(int)Armor.Medium))lastVehicle=now;
                if(t.U.Type.Gun==null)continue;
                double d=t.At.Distance(home);
                foreach(var post in incomeSites)d=Min(d,t.At.Distance(post.At)+8);
                if(d>64)continue;
                alarm=true;
                if(t.Class==Targets.Aircraft)airAlarm=true;
                if(d<closest){closest=d;threat=t.At;}
            }
            airKnown=now-lastAir<180;
            armorKnown=now-lastVehicle<130;
            airAlarm|=now-team.LastAirHit<20;
            attacked=now-lastAttack<18||airAlarm;
            if(!alarm&&now-lastAttack>=55)threat=home;

            memory.Clear();KnownHeadquarters=0;
            // Known contains the side's own last observations, including during
            // intervals between two decisions. Never follow a hidden Post.
            foreach(var pair in sight.Known){
                if(ourSites.Contains(pair.Key))continue;
                var known=pair.Value.site;var lot=known.Lot;
                memory.Add((new Place(lot.X,lot.Bottom,lot.Z),known.Type));
                if(known.Type==Facility.Command)KnownHeadquarters++;
            }
            if(KnownHeadquarters>0&&FirstHeadquarters<0)FirstHeadquarters=now;
            double best=double.MaxValue,raidScore=double.MaxValue;
            raid=null;hasTarget=false;
            foreach(var item in memory){
                double dist=home.Distance(item.at);
                double score=dist+(item.kind==Facility.Command?-army.World.Size*2:item.kind==Facility.Extractor?-42:0);
                if(score<best){best=score;objective=item.at;hasTarget=true;}
                if((item.kind==Facility.Extractor||item.kind==Facility.Depot)&&dist<raidScore){
                    raid=item.at;raidScore=dist;
                }
            }
            prospect=null;
            foreach(var p in mines){
                if(Seen(p))surveyed[p]=now;
                if(Owned(p)||Occupied(p)||Cooling(p))continue;
                if(!prospect.HasValue&&!Dangerous(p))prospect=p;
            }
            if(!hasTarget)objective=Explore(0);
            gunsAtTarget=0;
            foreach(var a in memory)
                if(a.at.Distance(objective)<58&&TrialRules.Buildings[a.kind].Gun!=null)gunsAtTarget++;
            State=attacked?Situation.UnderAttack:alarm?Situation.Threat:
                tier==0||team.Population==0||workers==0||incomeSites.Count==0?Situation.Recovery:
                now-lastAttack<55?Situation.Counterattack:
                team.Ore<TrialRules.Find("rifle").Cost||!Have(Facility.Depot)?Situation.Shortage:
                hq>=4||KnownHeadquarters>0&&armed>=12?Situation.Endgame:Situation.Development;
        }
        bool Owned(Place at){
            foreach(var p in team.Sites)
                if(p.Kind==Facility.Extractor&&p.Hp>0&&p.At.Distance(at)<1)return true;
            return false;
        }
        bool Occupied(Place at){
            foreach(var p in memory)if(p.at.Distance(at)<2)return true;
            return false;
        }
        Place Explore(int index){
            // Revisit known deposits after a delay, alternating long-range
            // reconnaissance with nearby claims. Unknown terrain is never queried.
            Place? best=null;double low=double.MaxValue;
            bool far=index%3==1;
            foreach(var p in mines){
                if(Owned(p)||Occupied(p)||Cooling(p))continue;
                double age=surveyed.TryGetValue(p,out double seen)?now-seen:10000;
                if(age<30)continue;
                double score=home.Distance(p)*(far?-.55:1)-Min(age,600)*2;
                foreach(var task in missions.Values)if(task.Role==Role.Scout&&task.Goal.Distance(p)<22)score+=1500;
                if(score<low){low=score;best=p;}
            }
            if(best.HasValue)return best.Value;
            double a=(index+Side*.5)*2.39996,r=army.World.Size*(.16+.075*(index%5));
            return Point(Cos(a)*r,Sin(a)*r);
        }
    }
}
