using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public enum Armor { Personnel=0,Light=1,Medium=2,Heavy=3,Air=4 }
    public enum Fire { None=0,Bullet=1,AP=2,HE=3 }
    [Flags] public enum Targets { None=0,People=1,Vehicles=2,Aircraft=4,Buildings=8,Land=3,Ground=11,All=15 }
    public sealed class Weapon
    {
        public readonly Fire Type;
        public readonly Targets Targets;
        public readonly int Damage;
        public readonly double Delay,Range,Radius;
        public Weapon(Fire type,Targets targets,int damage,double delay,double range,double radius=0){
            Type=type;Targets=targets;Damage=damage;Delay=delay;Range=range;Radius=radius;
        }
    }
    public sealed class Troop
    {
        public readonly UnitSpec Spec;
        public readonly int Level,Health,Cost,Pop,Sight,Seats,Load;
        public readonly Armor Armor;
        public readonly double Seconds;
        public readonly Weapon Gun,Second;
        public Weapon BombWeapon=>Spec.Ammo<=0?null:
            Gun?.Type==Fire.HE&&Gun.Radius>0?Gun:
            Second?.Type==Fire.HE&&Second.Radius>0?Second:null;
        public Troop(UnitSpec s,int tier,Armor armor,int hp,int cost,double time,int pop,int sight,Weapon gun=null,int seats=0,int load=1,Weapon second=null){
            Spec=s;Level=tier;Armor=armor;Health=hp;Cost=cost;Seconds=time;Pop=pop;Sight=sight;Gun=gun;Seats=seats;Load=load;Second=second;
        }
    }
    public sealed class FacilitySpec
    {
        public readonly string Name;
        public readonly int Level,Health,Cost,Seconds,Limit,Half,Sight;
        public readonly Weapon Gun;
        public FacilitySpec(string name,int tier,int hp,int cost,int seconds,int limit,int half,int sight,Weapon gun=null){
            Name=name;Level=tier;Health=hp;Cost=cost;Seconds=seconds;Limit=limit;Half=half;Sight=sight;Gun=gun;
        }
    }
    // Shared by both sides, including the experiment commander.
    public static class TrialRules
    {
        public const string Version="Strategy-1.0";
        public const int FoundationOre=3,MaxFill=114,MaxRelief=4;
        public const double FoundationSeconds=2.4;
        public static readonly int[] FrontIncome={180,215,245,270,290};
        public static readonly int[] Headquarters={740,980,1250,1560};
        static TrialRules(){
            // Adjust movement on the original bodies, preserving turn limits, wading and road rules.
            Roster.worker.Speed=4.2;Roster.car.Speed=13;Roster.dozer.Speed=6.6;
            Roster.tank.Speed=8.2;Roster.apc.Speed=10.2;
        }
        public const int DigWork=85,StoneWork=100,SoilWork=60,DigOre=1,CutOre=1;
        public static (Block tile,int cost,int work,int hp,int span) Material(Stock material)=>material switch{
            Stock.Wood=>(Block.Wood,2,40,120,8),
            Stock.Stone=>(Block.Cobble,3,60,240,10),
            Stock.Metal=>(Block.Iron,5,85,400,12),
            _=>throw new ArgumentException("无效材料")
        };
        public static int PlacedCost(int cost,Grade grade)=>grade==Grade.Light?
            Max(1,(int)Floor(cost*Strength(grade))):(int)Ceiling(cost*Strength(grade));
        public const int StartOre=720,MaxLevel=5,QueueLimit=14,ReserveCapacity=480,BoostCost=35;
        public const int GridStable=180,GridEnd=300,GridRadius=56,GridCore=20,GridMargin=3;
        public const double GridReduction=.9,GridGunBonus=1.5,GridUnitBonus=.75,GridBuffer=1;
        public const double StructureDamageMultiplier=.33,RetreatSpeed=1.35,DropTime=2.5,
            CraterThreshold=65,CraterFactor=.48,ShieldDelay=12,Recovery=18,AmmoPeriod=12,BoostSeconds=32,VisionInterval=.35,Survival=.5;
        public static readonly int[] Income={170,213,250,280,300},Cap={1280,1580,1880,2170,2450},Population={26,42,60,78,96};
        public const int EmergencyIncome=68,MobileShield=440,FieldRadius=12,DomeRadius=14,DomeHealth=650;
        public static double Strength(Grade grade)=>grade switch {
            Grade.Light=>.75,Grade.Normal=>1,Grade.Reinforced=>1.6,
            _=>throw new ArgumentException("无效强度")
        };
        public static readonly double[,] Hit={{1,.68,.36,.09,1},{1,1,1,1.35,1},{1,.9,.7,.45,0}};
        public static double DamageFactor(Fire fire,Armor armor){
            int row=fire switch {
                Fire.Bullet=>0,Fire.AP=>1,Fire.HE=>2,_=>throw new ArgumentException("Unknown fire type")
            };
            int column=armor switch {
                Armor.Personnel=>0,Armor.Light=>1,Armor.Medium=>2,Armor.Heavy=>3,Armor.Air=>4,
                _=>throw new ArgumentException("Unknown armor")
            };
            return Hit[row,column];
        }
        static Weapon B(Targets t,int d,double delay,double range)=>new Weapon(Fire.Bullet,t,d,delay,range);
        static Weapon AP(Targets t,int d,double delay,double range)=>new Weapon(Fire.AP,t,d,delay,range);
        static UnitSpec Variant(UnitSpec body,string key,string name,double speed){
            var s=body.Copy();s.Key=key;s.Name=name;s.Speed=speed;s.Rate=s.Reach=0;s.Ammo=0;return s;
        }
        const Targets ground=Targets.Ground,air=Targets.Aircraft;
        public static readonly Troop[] Units={
            new Troop(Variant(Roster.worker,"rifle","步兵",4.8),1,Armor.Personnel,100,32,4.8,1,28,B(ground,10,.55,19)),
            new Troop(Roster.worker,1,Armor.Personnel,95,40,6,1,24),
            new Troop(Variant(Roster.worker,"scout","侦察兵",6.4),1,Armor.Personnel,70,45,6,1,52,B(ground,6,.82,14)),
            new Troop(Roster.car,2,Armor.Light,185,95,12,2,76,B(ground,9,.56,20),load:5),
            new Troop(Variant(Roster.worker,"special","特战小队",5.3),2,Armor.Personnel,225,112,13,2,42,B(ground,12,.26,22),load:3),
            new Troop(Roster.dozer,3,Armor.Heavy,410,165,18,3,33,load:10),
            new Troop(Roster.apc,3,Armor.Medium,360,175,16,4,38,B(ground,20,.40,24),load:8),
            new Troop(Variant(Roster.apc,"carrier","运兵车",11.5),3,Armor.Medium,280,123,13,3,34,B(ground,9,.74,18),8,8),
            new Troop(Variant(Roster.worker,"lancer","反装甲小组",4.3),3,Armor.Personnel,145,126,14,2,34,AP(ground,112,3.25,30),load:2),
            new Troop(Variant(Roster.apc,"aa","自行高炮",9.2),3,Armor.Medium,320,195,17,4,48,B(air,27,.31,42),load:8),
            new Troop(Variant(Roster.apc,"aegis","机动防空罩车",7),3,Armor.Medium,280,175,17,4,36,load:8),
            new Troop(Variant(Roster.apc,"escort","伴随防护车",7.5),3,Armor.Medium,300,165,16,4,36,load:8),
            new Troop(Roster.tank,4,Armor.Heavy,680,345,32,6,44,AP(ground,166,3.1,35),load:14,second:B(Targets.Land,10,.36,18)),
            new Troop(Roster.spotter,4,Armor.Air,155,155,18,3,115),
            new Troop(Variant(Roster.bomber,"airlift","运兵机",19),4,Armor.Air,320,230,24,5,52,B(air,9,.65,22),18),
            new Troop(Variant(Roster.spotter,"fighter","战斗机",27),4,Armor.Air,280,370,37,5,61,B(Targets.All,17,.27,34)),
            new Troop(Roster.bomber,5,Armor.Air,390,475,48,8,55,new Weapon(Fire.HE,ground,185,5,28,6))
        };
        public static readonly IReadOnlyDictionary<Facility,FacilitySpec> Buildings=ValidateBuildings(
            new Dictionary<Facility,FacilitySpec>{
                {Facility.Command, new FacilitySpec("指挥基地",1,3800,600,48,1,4,45)},
                {Facility.Quarters, new FacilitySpec("兵营",1,1100,230,30,1,4,25)},
                {Facility.Arsenal, new FacilitySpec("兵工厂",1,1350,300,35,1,4,25)},
                {Facility.Extractor, new FacilitySpec("采集器",1,950,185,26,4,4,22)},
                {Facility.Depot, new FacilitySpec("矿石仓库",1,1100,240,32,1,4,22)},
                {Facility.Flak, new FacilitySpec("高射炮",3,740,205,22,5,3,52,B(air,32,.29,46))},
                {Facility.Battery, new FacilitySpec("对地阵地炮",2,740,245,32,5,4,40,AP(Targets.Land,122,3.85,37))},
                {Facility.Shield, new FacilitySpec("防空保护罩",4,850,350,42,3,3,25)},
                {Facility.MachineGun, new FacilitySpec("阵地机枪",1,510,145,21,8,2,30,B(Targets.Land,10,.29,23))},
                {Facility.Watch, new FacilitySpec("观察哨",1,420,95,17,6,2,68)}
            });
        public static IReadOnlyDictionary<Facility,FacilitySpec> ValidateBuildings(IDictionary<Facility,FacilitySpec> entries){
            foreach(Facility key in Enum.GetValues(typeof(Facility)))
                if(!entries.TryGetValue(key,out var spec)||spec==null)
                    throw new ArgumentException("Missing facility specification: "+key);
            if(entries.Count!=Enum.GetValues(typeof(Facility)).Length)
                throw new ArgumentException("Unexpected or aliased facility ID");
            return new System.Collections.ObjectModel.ReadOnlyDictionary<Facility,FacilitySpec>(
                new Dictionary<Facility,FacilitySpec>(entries));
        }
        public static int Stage(int level)=>level<=2?1:level<=4?2:3;
        // Buying the broad mechanized roster is the largest marginal unlock.
        public static readonly double[] UnlockPrice={.90,1.30,1.24,1.30};
        public static int UpgradeCost(FacilitySpec s,int level)=>s==Buildings[Facility.Command]?Headquarters[level-1]:(int)Ceiling(s.Cost*
            (s==Buildings[Facility.Command]||s==Buildings[Facility.Arsenal]?UnlockPrice[level-1]:.5+.35*level));
        public static double UpgradeTime(FacilitySpec s,int level)=>s.Seconds*(.58+.17*level);
        public static double HealthBonus(Facility type,int level)=>type==Facility.Watch||Buildings[type].Gun!=null?1+.18*(level-1):1;
        public static double GunPower(int level)=>1+.12*(level-1);
        public static double GunRate(int level)=>1+.09*(level-1);
        public static int ShieldMax(int level)=>DomeHealth+180*(level-1);
        public static int Sight(FacilitySpec spec,int level)=>spec.Sight+(spec==Buildings[Facility.Watch]?6*(level-1):0);
        public static Troop Find(string key)=>Array.Find(Units,r=>r.Spec.Key==key);
    }
}
