using System;
using System.Collections.Generic;
using System.Linq;
using Fogvale;

// Only public combat dependencies. The field observes synchronous callbacks.
// Construction owns cancellation and the ledger, so this fixture never simulates a refund.
public static class CombatChecks
{
    static void Require(bool value,string claim)
    {
        if(!value)throw new InvalidOperationException(claim);
    }

    sealed class Field : ICombatField, ICombatLog, IWorkInterrupt
    {
        public readonly Passage Map;
        public readonly FireControl Fire;
        readonly List<Post> posts=new();
        public readonly List<string> Events=new();
        public readonly Dictionary<string,object> LastImpact=new();
        public readonly List<(WorkId id,int before)> Stops=new();
        public Field(){
            var cells=new Column[64*64];
            Array.Fill(cells,new Column(0,Block.Grass));
            Map=new Passage(new VoxelWorld(64,128,cells));
            Fire=new FireControl(this,Map);
        }
        public Post Add(Facility kind,int x,int z,int side=1){
            int half=TrialRules.Buildings[kind].Half;
            var lot=new Barrier(x,z,half*2,half*2,0,4);
            var post=new Post(side,posts.Count+1,new Compound(kind,lot,0,default,default));
            posts.Add(post);
            Map.Register(lot);
            return post;
        }
        public IReadOnlyList<Unit> Units=>Array.Empty<Unit>();
        public IReadOnlyList<Post> Posts=>posts;
        public IReadOnlyList<Post> Sites(int side)=>posts.FindAll(p=>p.Side==side);
        public int Sides=>2;
        public HomeField HomeField(int side)=>default;
        public bool Visible(int side,int x,int z)=>Map.World.Inside(x,z);
        public bool Protected(int x,int z)=>Map.Protected(x,z);
        public ICombatLog Log=>this;
        public long Shot {get;set;}
        public IWorkInterrupt Interrupt=>this;
        void IWorkInterrupt.Interrupt(WorkId id){
            var site=posts.Single(p=>WorkId.Building(p.Id)==id);
            Require(site.Busy,"Only interrupt a busy building");
            Stops.Add((id,site.Hp));
            Events.Add("stop");
            site.Remaining=0;
        }
        public void Emit(string kind,int side,params object[] fields){
            Events.Add(kind);
            if(kind!="impact")return;
            LastImpact.Clear();
            for(int i=0;i<fields.Length;i+=2)LastImpact.Add((string)fields[i],fields[i+1]);
            Require((long)LastImpact["id"]==Shot,"Impact belongs to active shot");
        }
        public void AirHit(int side)=>Events.Add("air");
        public void Impact(Place point,Block material)=>Events.Add("contact");
        public void Explosion(Place point,float radius)=>Events.Add("blast");
        public void Destroyed(Post post){
            Require(post.Hp==0,"Destruction follows HP exhaustion");
            Events.Add("destroyed");
        }
        public void Destroyed(Unit unit)=>throw new NotSupportedException();
        public bool MoveInternal(Unit unit,Place goal)=>throw new NotSupportedException();
        public bool StopInternal(Unit unit)=>throw new NotSupportedException();
        public void Expect(params string[] expected){
            Require(Events.SequenceEqual(expected),"Unexpected event order: "+string.Join(",",Events));
            Events.Clear();
        }
    }

    static void StructureHit(){
        var f=new Field();
        var site=f.Add(Facility.Watch,0,0);
        var target=new Contact(site);
        site.Remaining=5;
        int hp=site.Hp;
        f.Fire.Hit(target,Fire.Bullet,0,false);
        f.Expect();
        Require(site.Busy&&site.Hp==hp,"No-op hit changed the site");
        f.Fire.Hit(target,Fire.Bullet,10,false);
        f.Expect("stop","damage","contact");
        Require(f.Stops.Single()==(WorkId.Building(site.Id),hp),"Wrong interrupt ID or pre-damage HP");
        Require(site.Hp==hp-4&&!site.Busy,"10 bullet damage against structure must round up from 3.3");
        f.Fire.Hit(target,Fire.AP,10,false);
        f.Expect("damage","contact");
        Require(site.Hp==hp-14,"AP must pass full damage without a second interrupt");
        f.Fire.Hit(target,Fire.AP,hp,false);
        f.Expect("damage","destroyed","contact");
        f.Fire.Hit(target,Fire.AP,1,false);
        f.Expect();
        Require(site.Hp==0&&!target.Live,"Destroyed building was hit twice");
    }

    static void Intercept(){
        var f=new Field();
        var screen=f.Add(Facility.Shield,-10,0);
        var site=f.Add(Facility.Watch,0,0);
        var target=new Contact(site);
        site.Remaining=5;
        double charge=screen.Charge;
        f.Fire.Hit(target,Fire.Bullet,17,true);
        f.Expect("air","shield");
        Require(screen.Charge==charge-17&&screen.Recharge==TrialRules.ShieldDelay,"Dome charge or delay");
        Require(site.Busy&&site.Hp==site.MaxHp&&f.Stops.Count==0,"Fully absorbed air hit interrupted work");
        f.Fire.Hit(target,Fire.AP,17,false);
        f.Expect("stop","damage","contact");
        Require(screen.Charge==charge-17&&site.Hp==site.MaxHp-17,"Dome blocked a ground weapon");
    }

    static void Blast(){
        var f=new Field();
        var shield=f.Add(Facility.Shield,-10,0);
        var center=f.Add(Facility.Watch,0,0);
        var half=f.Add(Facility.Watch,5,0);
        var edge=f.Add(Facility.Watch,0,8);
        center.Remaining=edge.Remaining=5;
        shield.Charge=270;
        var point=new Place(0,2,0);
        var deck=new Piece(Block.Wood,false,ProjectKind.Bridge,Grade.Normal,120,Shape.Slab,true,2,2,.5,Part.Deck);
        var world=f.Map.World;
        Require(world.Set(0,1,3,deck),"Cannot create exposed deck");
        long revision=world.Revision;
        f.Fire.Bomb(point,185,6);
        f.Expect("shield","contact");
        Require(shield.Charge==85&&world.Revision==revision&&center.Busy&&center.Hp==center.MaxHp,
            "Fully intercepted bomb affected work, terrain or health");
        f.Fire.Bomb(point,185,6);
        f.Expect("shield","explosion","blast","air","stop","damage","air","damage","terrainHit");
        Require(shield.Charge==0&&center.Hp==center.MaxHp-33&&half.Hp==half.MaxHp-17,
            "Residual 100 damage must fall off from the nearest point on each lot");
        Require(edge.Hp==edge.MaxHp&&edge.Busy&&f.Stops.Single()==(WorkId.Building(center.Id),center.MaxHp),
            "Radius boundary or synchronous interruption failed");
        var hit=world.Get(0,1,3);
        Require(hit.Hp==70&&hit.Matches(deck),"Expected 50 wear without changing bridge shape");
    }

    static void OcclusionAndFlight(){
        var f=new Field();
        var gun=f.Add(Facility.Battery,-12,0,0);
        var site=f.Add(Facility.Watch,12,0);
        var wall=f.Add(Facility.Depot,0,0,0);
        bool Blocked(Place at)=>f.Map.BlocksShot(at,gun.Site.Lot,site.Site.Lot);
        Require(!Blocked(new Contact(gun).Aim)&&!Blocked(new Contact(site).Aim),"Own endpoint blocked shot");
        Require(Blocked(new Contact(wall).Aim)&&!Blocked(new Place(0,5,0)),"Intermediate building height ignored");
        f.Map.Unregister(wall.Site.Lot);
        Require(!Blocked(new Contact(wall).Aim),"Stale barrier after removal");

        // Start after launch to isolate projectile arrival, independently of weapon targeting masks.
        var src=new Contact(gun);
        var dst=new Contact(site);
        f.Fire.Rounds.Add(new Round{ShotId=71,Source=src,Target=dst,From=src.Aim,To=dst.Aim,
            Type=Fire.AP,Damage=122,Total=.1,Time=.1});
        f.Fire.Fight(.05);
        f.Expect();
        Require(site.Hp==site.MaxHp&&f.Fire.Rounds.Count==1,"Shell resolved too early");
        f.Fire.Fight(.05);
        f.Expect("damage","contact","impact");
        Require(site.Hp==site.MaxHp-122&&f.Fire.Rounds.Count==0&&f.Shot==0,"AP shell resolution");
        Require((long)f.LastImpact["id"]==71&&(int)f.LastImpact["target"]==dst.RefId&&
            f.LastImpact["at"] is Place at&&at.Equals(dst.Aim)&&(bool)f.LastImpact["hit"],
            "Missing target, position or outcome");
        f.Fire.Fight(.05);
        f.Expect();
    }

    public static void Main(){
        StructureHit();
        Intercept();
        Blast();
        OcclusionAndFlight();
        Console.WriteLine("PASS combat: building damage, stop before HP, shield, blast boundary, deck wear, occlusion, delayed AP");
    }
}
