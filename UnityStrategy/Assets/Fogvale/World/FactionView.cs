using System;
using System.Collections.Generic;

namespace Fogvale
{
    // Contacts are values at decision time. No hidden entity can be followed
    // through a retained target or a former focus after it leaves this view.
    public readonly struct ObservedContact
    {
        public readonly EntityId Identity;
        public readonly int RefId,Side,Hp;
        public readonly string Key;
        public readonly Place At;
        public readonly Targets Class;
        public readonly Weapon Gun;
        public readonly Armor Armor;
        public readonly Facility? Facility;
        internal ObservedContact(Contact t){
            Identity=t.Identity;RefId=t.RefId;Side=t.Side;At=t.At;Class=t.Class;
            Hp=t.U?.Hp??t.P.Hp;Facility=t.P?.Kind;
            Key=t.U?.Spec.Key??t.P.Kind.ToString();
            Armor=t.U?.Type.Armor??default;
            Gun=t.U!=null?t.U.Type.Gun:t.P.Spec.Gun;
        }
    }

    // Own unit handles keep stable identity across decisions. Read through the
    // handle after an order so a later action sees its effects immediately.
    public sealed class FriendlyUnit
    {
        internal readonly Unit Source;
        internal FriendlyUnit(Unit unit){Source=unit;}
        public int Id=>Source.Id;
        public string Key=>Source.Spec.Key;
        public int Hp=>Source.Hp;
        public int Health=>Source.Type.Health;
        public int Pop=>Source.Type.Pop;
        public bool Air=>Source.Spec.Air;
        public double Radius=>Source.Spec.Radius;
        public double Speed=>Source.Spec.Speed;
        public double Rate=>Source.Spec.Rate;
        public Weapon Gun=>Source.Type.Gun;
        // Call only on a contact already present in the faction snapshot.
        public double ResponseRange(ObservedContact target)=>Recon.Reach(Source.Type.Sight,
            Source.Position.Y+Source.Spec.Height*.9,target.At.Y+Recon.Marker);
        public bool Ready=>Source.Ready;
        public bool Sheltered=>Source.Sheltered;
        public bool Retreating=>Source.Retreating;
        public bool Arrived=>Source.Arrived;
        public Place Position=>Source.Position;
        public Activity State=>Source.State;
        public string Reason=>Source.Reason;
        public WorkId Job=>Source.Job;
        public long CommandId=>Source.CommandId;
        public EntityId? FocusId=>Source.Focus?.Identity;
    }
    public sealed class FriendlySite
    {
        internal readonly Post Source;
        internal FriendlySite(Post site){Source=site;}
        public int Id=>Source.Id;
        public int Hp=>Source.Hp;
        public Facility Kind=>Source.Kind;
        public FacilitySpec Spec=>Source.Spec;
        public Place At=>Source.At;
        public int Level=>Source.Level;
        public bool Live=>Source.Live;
        public bool Busy=>Source.Busy;
        public bool Building=>Source.Building;
        public bool Established=>Source.Established;
        public double Remaining=>Source.Remaining;
    }

    // One side per instance. Do not expose Army, Force, the generator's camp
    // layout, mutable Recon arrays or hidden posts to the decision code.
    public sealed class FactionView
    {
        void ObserveEnemies(int side,List<ObservedContact> targets){
            targets.Clear();
            foreach(var u in army.Units){
                var t=new Contact(u);
                if(battle.Seen(side,t))targets.Add(new ObservedContact(t));
            }
            foreach(var post in battle.Posts){
                var t=new Contact(post);
                if(battle.Seen(side,t))targets.Add(new ObservedContact(t));
            }
        }
        readonly Army army;
        readonly Engagement battle;
        readonly Force team;
        readonly Recon sight;
        readonly List<FriendlyUnit> units=new List<FriendlyUnit>();
        readonly List<FriendlySite> sites=new List<FriendlySite>();
        readonly List<ObservedContact> contacts=new List<ObservedContact>();
        readonly List<(Place at,Facility kind)> memory=new List<(Place,Facility)>();
        readonly HashSet<int> owned=new HashSet<int>();
        int indexedUnits;
        public int Side {get;}
        public IReadOnlyList<FriendlyUnit> Units {get;}
        public IReadOnlyList<FriendlySite> Sites {get;}
        public IReadOnlyList<ObservedContact> Contacts {get;}
        public IReadOnlyList<(Place at,Facility kind)> Known {get;}
        public IReadOnlyList<Place> Mines {get;}
        public int Size=>army.World.Size;
        public int MinXZ=>army.World.MinXZ;
        public int MaxXZ=>army.World.MaxXZ;
        public double Time=>army.Works.Time;
        public bool Finished=>battle.Result!=0||team.Defeated;
        public int Revision=>sight.Revision;
        public byte At(int x,int z)=>sight.At(x,z);
        public float Surface(int x,int z)=>At(x,z)==0?0:sight.Surface[sight.Index(x,z)];
        public bool Water(int x,int z)=>At(x,z)!=0&&sight.Water[sight.Index(x,z)];
        public double LastAirHit=>team.LastAirHit;
        public int Ore=>team.Ore;
        public int Capacity=>team.Capacity;
        public int Income=>team.Income;
        public int Population=>team.Population;
        public int Used=>battle.Used(Side);
        public int QueueCount=>team.Queue.Count;
        public double FirstDuration=>QueueCount==0?0:team.Queue[0].Seconds;
        public double Training=>team.Training;
        public bool Queued(Troop type)=>team.Queue.Contains(type);
        public bool NeedsRescue=>battle.NeedsRescue(Side);
        public double Rescue=>team.Rescue;
        public int Level(Facility kind)=>team.Level(kind);
        public FriendlySite Get(Facility kind)=>sites.Find(p=>p.Live&&p.Kind==kind);
        public FriendlySite FindSite(Predicate<FriendlySite> match)=>sites.Find(match);

        internal FactionView(Army a,int side){
            army=a;Side=side;battle=a.Battle;team=battle.Teams[side];sight=battle.Intel[side];
            Units=units.AsReadOnly();Sites=sites.AsReadOnly();Contacts=contacts.AsReadOnly();
            Known=memory.AsReadOnly();Mines=army.World.Camps.Mines.AsReadOnly();
            Refresh();
        }
        // The simulation appends identities and marks loss in place. Do not
        // reorder the observation lists: the existing doctrine uses stable ties.
        internal void SyncSites(){
            while(sites.Count<team.Sites.Count){
                var site=team.Sites[sites.Count];
                sites.Add(new FriendlySite(site));owned.Add(site.Id);
            }
        }
        internal void Refresh(){
            while(indexedUnits<army.Units.Count){
                var u=army.Units[indexedUnits++];
                if(u.Side==Side)units.Add(new FriendlyUnit(u));
            }
            SyncSites();
            ObserveEnemies(Side,contacts);
            memory.Clear();
            foreach(var pair in sight.Known){
                if(owned.Contains(pair.Key))continue;
                var site=pair.Value.site;var lot=site.Lot;
                memory.Add((new Place(lot.X,lot.Bottom,lot.Z),site.Type));
            }
        }
    }
}
