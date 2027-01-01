using System;
using System.Collections.Generic;
using static System.Math;
namespace Fogvale
{
    public sealed class Round
    {
        public long ShotId;
        public Contact Source;
        public Place From,To;
        public Fire Type;
        public double Time,Total,Damage,Radius;
        public Contact Target;
        public bool Air;
    }
    public sealed class FireControl
    {
        readonly ICombatField field;
        readonly Passage map;
        readonly VoxelWorld w;
        ICombatLog Journal=>field.Log;
        public FireControl(ICombatField field,Passage map){
            this.field=field;this.map=map;w=map.World;
        }
        public readonly List<Round> Rounds=new List<Round>();
        long nextShot;
        readonly List<Contact> contacts=new List<Contact>();
        readonly List<Round> volley=new List<Round>();
        readonly Func<int,Unit,bool> visibleUnit;
        public FireControl(ICombatField field,Passage map,Func<int,Unit,bool> visibleUnit):this(field,map){
            this.visibleUnit=visibleUnit??throw new ArgumentNullException(nameof(visibleUnit));
        }
        public bool Seen(int side,Contact t)=>t.Live&&t.Side!=side&&
            (t.U!=null&&visibleUnit!=null?visibleUnit(side,t.U):field.Visible(side,t.At.I,t.At.J));
        bool Clear(Contact source,Contact t){
            var a=source.Aim;var b=t.Aim;
            int n=(int)Ceiling(Max(a.Distance(b),Abs(a.Y-b.Y))*3);
            for(int i=1;i<n;i++){
                double k=(double)i/n;
                var q=new Place(a.X+(b.X-a.X)*k,a.Y+(b.Y-a.Y)*k,a.Z+(b.Z-a.Z)*k);
                if(w.SolidAt(q.I,q.Y,q.J,q.X-q.I,q.Z-q.J)||map.BlocksShot(q,source.P?.Site.Lot,t.P?.Site.Lot))return false;
            }
            return true;
        }
        bool CanHit(Contact a,Contact b,Weapon gun){
            return Seen(a.Side,b)&&(gun.Targets&b.Class)!=0&&a.At.Distance(b.At)<=gun.Range&&
                (gun.Type==Fire.HE||Clear(a,b));
        }
        // Mission steering and weapon resolution share geometry. A cooldown is
        // not a reason to walk past an otherwise valid firing position.
        public bool CanFire(Unit u,Contact t){
            if(u==null||!u.Ready||u.Retreating||u.BombRun||u.Type==null)return false;
            bool Legal(Weapon gun)=>gun!=null&&(gun.Type!=Fire.HE||u.Ammo>0)&&CanHit(new Contact(u),t,gun);
            return Legal(u.Type.Gun)||Legal(u.Type.Second);
        }
        public void Pursue(Unit u,Contact t){
            if(u.Reorder>0)return;
            if(u.Spec.Air||!CanHit(new Contact(u),t,u.Type.Gun)){
                var goal=u.Spec.Air?t.At:map.Nearest(t.At,u.Spec,12);
                if(goal.HasValue&&(!u.Target.HasValue||goal.Value.Distance(u.Target.Value)>4||u.Arrived))field.MoveInternal(u,goal.Value);
                u.Focus=t;
            }else if(!u.Arrived){field.StopInternal(u);u.Focus=t;}
            u.Reorder=.65;
        }
        Contact? Pick(Contact src,Weapon gun){
            if(src.U?.Focus is Contact t&&CanHit(src,t,gun))return t;
            double best=double.MaxValue;Contact? chosen=null;
            foreach(var other in contacts){
                if(!other.Live||src.Side==other.Side||(other.Class&gun.Targets)==0)continue;
                double d=src.At.Distance(other.At);
                if(d>gun.Range)continue;
                if(gun.Type==Fire.AP&&other.Class==Targets.Vehicles)d-=gun.Range;
                if(gun.Type==Fire.HE&&other.P!=null||src.U?.Spec.Key=="fighter"&&other.Class==Targets.Aircraft)d-=gun.Range*2;
                if(d>=best||!CanHit(src,other,gun))continue;
                chosen=other;best=d;
            }
            return chosen;
        }
        // After a limited sortie the aircraft remains on station. Its idle
        // targeting must not immediately spend the player's remaining bombs.
        readonly HashSet<int> holdBombs=new HashSet<int>();
        public bool Drop(Unit u,Place point){
            if(u==null||!u.Ready||!u.BombRun||u.MissionId<=0||u.Retreating||u.Job.Assigned||
               u.Ammo<=0||!w.Inside(point.I,point.J)||!field.Visible(u.Side,point.I,point.J))return false;
            var gun=u.Type.BombWeapon;
            if(gun==null||!(u.Position.Distance(point)<=gun.Range))return false;
            ref double cd=ref (u.Type.Gun==gun?ref u.Cooldown:ref u.Secondary);
            if(cd>0)return false;
            holdBombs.Add(u.Id);
            return Launch(new Contact(u),gun,ref cd,default,point);
        }
        bool Shoot(Contact src,Weapon gun,ref double cd,double dt){
            cd-=dt;if(gun==null||cd>0||gun.Type==Fire.HE&&(src.U.Ammo<=0||src.U.BombRun||holdBombs.Contains(src.U.Id)))return false;
            var hit=Pick(src,gun);
            if(!hit.HasValue){cd=.15;return false;}
            var target=hit.Value;
            return Launch(src,gun,ref cd,target,gun.Type==Fire.HE?target.At:target.Aim);
        }
        bool Launch(Contact src,Weapon gun,ref double cd,Contact target,Place point){
            int level=src.P?.Level??1;
            cd=gun.Delay/TrialRules.GunRate(level);
            double time=gun.Type==Fire.Bullet?.105:gun.Type==Fire.HE?.86:.12+src.At.Distance(target.At)/62;
            var shot=new Round{ShotId=++nextShot,Source=src,From=src.Aim,To=point,Type=gun.Type,Target=target,
                Time=time,Total=time,Damage=gun.Damage*TrialRules.GunPower(level),Radius=gun.Radius,Air=src.U?.Spec.Air==true};
            // Resolve range and power at launch. Never boost structure, terrain or bomb damage.
            if(target.U!=null&&target.Side!=src.Side&&gun.Type!=Fire.HE){
                var home=field.HomeField(src.Side);
                if(home.Covers(target.At))shot.Damage*=1+home.FireBonus(src);
            }
            Rounds.Add(shot);
            if(target.RefId==0)Journal?.Emit("shot",src.Side,"id",shot.ShotId,"source",src.RefId,"target",0,"weapon",shot.Type.ToString(),
                "from",shot.From,"to",shot.To,"damage",shot.Damage,"radius",shot.Radius,"time",shot.Total,
                "secondary",src.U.Type.Second==gun,"air",shot.Air,"mission",src.U.MissionId,"aim",shot.To);
            else Journal?.Emit("shot",src.Side,"id",shot.ShotId,"source",src.RefId,"target",target.RefId,"weapon",shot.Type.ToString(),
                "from",shot.From,"to",shot.To,"damage",shot.Damage,"radius",shot.Radius,"time",shot.Total,
                "secondary",src.U?.Type.Second==gun,"air",shot.Air);
#if BALANCE
            field.Shot();
#endif
            if(gun.Type==Fire.Bullet)volley.Add(shot);
            if(gun.Type==Fire.HE)src.U.Ammo--;
            return true;
        }
        public void Fight(double dt){
            contacts.Clear();
            foreach(var u in field.Units)if(u.Ready)contacts.Add(new Contact(u));
            foreach(var p in field.Posts)if(p.Hp>0)contacts.Add(new Contact(p));
            foreach(var src in contacts){
                if(!src.Live)continue;
                var u=src.U;
                if(u==null){
                    var p=src.P;
                    if(p.Live&&p.Spec.Gun!=null)Shoot(src,p.Spec.Gun,ref p.Cooldown,dt);
                    continue;
                }
                if(u.Type.Gun==null&&u.Type.Second==null||u.Retreating)continue;
                if(u.BombRun)holdBombs.Add(u.Id);
                else if((u.MissionId>0||u.Attacking)&&holdBombs.Count>0)holdBombs.Remove(u.Id);
                u.Reorder-=dt;
                if(u.Focus is Contact focus){
                    if(!Seen(u.Side,focus))u.Focus=null;
                    else if(u.MissionId==0&&u.Type.Gun!=null)Pursue(u,focus);
                }
                bool fired=Shoot(src,u.Type.Gun,ref u.Cooldown,dt);
                if(u.Type.Second!=null)Shoot(src,u.Type.Second,ref u.Secondary,dt);
                if(u.MissionId==0&&u.Assault is Place goal&&!u.Spec.Air&&u.Type.Gun!=null){
                    if(fired&&!u.Arrived){field.StopInternal(u);u.Assault=goal;}
                    else if(u.Arrived&&u.Cooldown<=.16&&u.Position.Distance(goal)>1&&!Pick(src,u.Type.Gun).HasValue){
                        field.MoveInternal(u,goal);u.Assault=goal;
                    }
                }
            }
            // All ready weapons choose from the same snapshot. A lethal first shot does not erase a simultaneous reply.
            foreach(var shot in volley)Resolve(shot);
            volley.Clear();
            for(int i=Rounds.Count-1;i>=0;i--){
                var shot=Rounds[i];shot.Time-=dt;
                if(shot.Type==Fire.AP&&shot.Target.Live)shot.To=shot.Target.Aim;
                if(shot.Time>0)continue;
                Rounds.RemoveAt(i);
                if(shot.Type!=Fire.Bullet)Resolve(shot);
            }
        }
        // The bullet's visible tracer persists after the actual hit. Resolve once at
        // launch, and wait for projectile expiry only for AP and HE.
        Round resolving;
        int affected;
        bool intendedHit,absorbed;
        void Resolve(Round shot){
            var log=Journal;
            bool live=shot.Target.Live;
            if(log!=null){
                log.Shot=shot.ShotId;resolving=shot;
                affected=0;intendedHit=absorbed=false;
            }
            if(shot.Type==Fire.HE)Bomb(shot.To,shot.Damage,shot.Radius);
            else if(live)Hit(shot.Target,shot.Type,shot.Damage,shot.Air);
            if(log!=null){
                string reason=intendedHit?"hit":absorbed?"intercepted":affected>0?"splashOnly":
                    shot.Target.RefId==0?"area":!live?"targetLost":"miss";
                log.Emit("impact",shot.Source.Side,"id",shot.ShotId,"at",shot.To,"hit",intendedHit,
                    "reason",reason,"affected",affected,"source",shot.Source.RefId,"target",shot.Target.RefId);
                log.Shot=0;resolving=null;
            }
        }
        void Shield(int side,int id,double raw,double passed,double charge,Place at){
            if(Journal==null)return;
            if(passed<=0)absorbed=true;
            Journal.Emit("shield",side,"shot",Journal.Shot,"screen",id,"at",at,"amount",raw-passed,
                "passed",passed,"charge",charge);
        }
        static double Drain(ref double charge,ref double delay,double damage){
            double used=Min(charge,damage);charge-=used;delay=TrialRules.ShieldDelay;return damage-used;
        }
        double Intercept(int side,Place at,double damage,bool air){
            if(air)foreach(var p in field.Sites(side))
                if(p.Live&&p.Kind==Facility.Shield&&p.Charge>0&&p.At.Distance(at)<=TrialRules.DomeRadius){
                    double raw=damage;
                    damage=Drain(ref p.Charge,ref p.Recharge,damage);
                    Shield(side,-p.Id,raw,damage,p.Charge,at);if(damage<=0)return 0;
                }
            foreach(var u in field.Units)
                if(u.Side==side&&u.Ready&&u.Screen&&u.Charge>0&&air==(u.Spec.Key=="aegis")&&u.Position.Distance(at)<=TrialRules.FieldRadius){
                    double raw=damage;
                    damage=Drain(ref u.Charge,ref u.Recharge,damage);
                    Shield(side,u.Id,raw,damage,u.Charge,at);if(damage<=0)return 0;
                }
            return damage;
        }
        public static double Net(Fire type,double raw,Contact t)=>raw*(t.P!=null?
            (type==Fire.AP?1:TrialRules.StructureDamageMultiplier):TrialRules.DamageFactor(type,t.U.Type.Armor));
        void ReportDamage(Contact t,Fire type,double raw,int damage,int before,int after){
            if(Journal==null)return;
            affected++;
            if(resolving!=null&&t.Identity==resolving.Target.Identity)intendedHit=true;
            Journal.Emit("damage",t.Side,"shot",Journal.Shot,"source",resolving?.Source.RefId??0,"target",t.RefId,
                "at",t.At,"weapon",type.ToString(),"raw",raw,"damage",damage,"loss",before-after,"hp",after);
        }
        public void Hit(Contact t,Fire type,double raw,bool air){
            if(!t.Live||raw<=0)return;
            if(air)field.AirHit(t.Side);
            if(type!=Fire.HE)raw=Intercept(t.Side,t.At,raw,air);
            if(raw<=0)return;
            int damage=(int)Ceiling(Net(type,raw,t)-1e-8);
            if(damage<=0)return;
            int net=damage;
            damage=field.HomeField(t.Side).Absorb(t,net);
            if(damage<net)Journal?.Emit("homeField",t.Side,"shot",Journal.Shot,"target",t.RefId,
                "at",t.At,"amount",net-damage,"passed",damage);
            if(damage==0){
                int hp=t.P?.Hp??t.U.Hp;
                ReportDamage(t,type,raw,0,hp,hp);
                if(type!=Fire.HE)field.Impact(t.Aim,Block.Iron);
                return;
            }
#if BALANCE
            field.ImpactMetrics(t,damage);
#endif
            if(t.U!=null){
                var u=t.U;
                int hp=u.Hp;
                field.Interrupt.Interrupt(u.Job);
                u.Hp=Max(0,u.Hp-damage);
                ReportDamage(t,type,raw,damage,hp,u.Hp);
                if(u.Hp==0){field.Destroyed(u);}
            }else{
                var p=t.P;
                int hp=p.Hp;
                if(p.Busy)field.Interrupt.Interrupt(WorkId.Building(p.Id));
                if(p.Hp==0){ReportDamage(t,type,raw,damage,hp,0);return;}
                p.Hp=Max(0,p.Hp-damage);
                ReportDamage(t,type,raw,damage,hp,p.Hp);
                if(p.Hp==0){
                    field.Destroyed(p);
                }
            }
            if(type!=Fire.HE)field.Impact(t.Aim,Block.Iron);
        }
        // Intercept the bomb once, before generating any blast, worker or terrain events.
        public void Bomb(Place point,double damage,double radius){
            if(!w.Inside(point.I,point.J))return;
            for(int i=0;i<field.Sides;i++){
                damage=Intercept(i,point,damage,true);
                if(damage<=0){field.Impact(point,Block.Iron);return;}
            }
            Journal?.Emit("explosion",resolving?.Source.Side??-1,"shot",Journal.Shot,"at",point,"radius",radius,"damage",damage);
            field.Explosion(point,(float)radius);
            foreach(var u in field.Units){
                if(!u.Ready||u.Spec.Air)continue;
                double dy=Max(0,Max(point.Y-u.Position.Y-u.Spec.Height,u.Position.Y-point.Y));
                double dx=Max(0,u.Position.Distance(point)-u.Spec.Radius);
                double d=Sqrt(dx*dx+dy*dy);
                if(d<radius)Hit(new Contact(u),Fire.HE,damage*(1-d/radius),true);
            }
            foreach(var p in field.Posts)if(p.Hp>0){
                var b=p.Site.Lot;
                double x=Max(0,Abs(b.X-point.X)-b.HalfX),z=Max(0,Abs(b.Z-point.Z)-b.HalfZ);
                double y=Max(0,Max(b.Bottom-point.Y,point.Y-b.Bottom-b.Height));
                double d=Sqrt(x*x+y*y+z*z);
                if(d<radius)Hit(new Contact(p),Fire.HE,damage*(1-d/radius),true);
            }
            int r=(int)Ceiling(radius);
            for(int x=point.I-r;x<=point.I+r;x++)for(int z=point.J-r;z<=point.J+r;z++){
                if(!w.Inside(x,z)||field.Protected(x,z))continue;
                double dx=x-point.X,dz=z-point.Z;
                for(int y=(int)Floor(point.Y)-r;y<=(int)Ceiling(point.Y)+r+1;y++){
                    var b=w.Get(x,y,z);if(b.Empty)continue;
                    double dy=b.Top(y)-point.Y,d=Sqrt(dx*dx+dz*dz+dy*dy);
                    if(!b.InBlast(new GridPoint(x,y,z),point,radius))continue;
                    int wear=(int)Ceiling(damage*Max(.05,1-d/radius));
                    bool changed;
                    if(b.Natural||b.Hp<=0){
                        changed=d<radius*TrialRules.CraterFactor&&wear>=TrialRules.CraterThreshold&&w.Dig(x,y,z);
                    }else if(b.Hp<=wear)changed=w.Dig(x,y,z);
                    else changed=w.Set(x,y,z,new Piece(b.Material,false,b.Kind,b.Grade,b.Hp-wear,b.Shape,b.AlongX,b.Low,b.High,b.Thickness,b.Role));
                    if(changed&&Journal!=null){
                        var after=w.Get(x,y,z);
                        Journal.Emit("terrainHit",resolving?.Source.Side??-1,"shot",Journal.Shot,
                            "at",new Place(x,b.Top(y),z),"voxel",new Place(x,y,z),"before",b.Hp,"after",after.Hp,
                            "structure",b.Kind.ToString(),"role",b.Role.ToString(),"material",b.Material.ToString(),
                            "grade",b.Grade.ToString(),"wear",wear,"destroyed",after.Empty);
                    }
                }
            }
        }
    }
}
