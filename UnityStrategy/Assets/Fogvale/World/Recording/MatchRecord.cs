using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fogvale
{
    // Read-only observer. Command events retain their position between adjacent
    // simulation steps. Events inside a step are bracketed by '[' and ']'.
    public sealed partial class MatchRecord : ActionJournal,IDisposable
    {
        // Historical FVR2 wire representation only. Never route game logic on this value.
        static int EncodeAssignment(WorkId job)=>job.Kind==WorkKind.Building?-job.Id:job.Id;

        readonly Army army;
        readonly Engagement battle;
        readonly VoxelWorld world;
        readonly MatchStream stream;
        BinaryWriter w=>stream.Current;
        readonly MemoryStream temp=new MemoryStream();
        readonly BinaryWriter row;
        readonly Dictionary<(byte,int),byte[]> previous=new Dictionary<(byte,int),byte[]>();
        readonly HashSet<int> dead=new HashSet<int>();
        readonly Dictionary<int,(int plans,int length,long command)> paths=new Dictionary<int,(int,int,long)>();
        int plansRecorded;
        bool closed,inside,full;
        public int Tick {get;private set;}
        public string Filename {get;}
        public string Error=>fault??stream.Error;
        public long BytesWritten=>stream.BytesWritten;
        public long UncompressedBytes=>stream.UncompressedBytes;
        public int Blocks=>stream.Blocks;
        public int QueueWaits=>stream.QueueWaits;
        string fault;
        public MatchRecord(Army a,string path,string game,string engine,long seed,string landscape,int range,
            int pass,double angle,string blue,string red,string run,string[] identities=null){
            army=a;battle=a.Battle??throw new ArgumentException("Requires DeployRules");world=a.World;
            if(identities!=null&&identities.Length!=battle.Teams.Length)throw new ArgumentException("Missing commander identity");
            Filename=path;stream=new MatchStream(path);row=new BinaryWriter(temp,Encoding.UTF8,true);
            try{
                Tag('H');w.Write(DateTime.UtcNow.ToString("O"));w.Write(game);w.Write(engine);w.Write(TrialRules.Version);
                w.Write(seed);w.Write(landscape);w.Write(world.Size);w.Write(range);w.Write(world.MinXZ);w.Write(VoxelWorld.FloorY);
                w.Write(world.MaxY);w.Write(world.LandscapeSeed);w.Write(pass);w.Write(angle);w.Write(Engineering.Tick);
                w.Write(run);w.Write(TrialRules.StartOre);
                w.Write(battle.Teams.Length);
                for(int i=0;i<battle.Teams.Length;i++)
                    w.Write(identities?[i]??(i==0?blue:i==1?red:"player"));
                var mines=world.Camps?.Mines;
                w.Write(mines?.Count??0);
                if(mines!=null)foreach(var mine in mines)Pos(w,mine);
                InitialTerrain();
                a.Journal=this;
                a.Works.TickBegan+=StartTick;a.Works.TickEnded+=EndTick;
                a.Map.BarrierChanged+=BarrierDelta;world.PieceChanged+=VoxelDelta;
                world.Water.FluidChanged+=WaterDelta;a.Signal+=Signal;
                OpenFrame();EndTick();
            }catch{Detach();stream.Dispose();throw;}
        }
        void Detach(){
            if(army.Journal==this)army.Journal=null;
            army.Works.TickBegan-=StartTick;army.Works.TickEnded-=EndTick;
            army.Map.BarrierChanged-=BarrierDelta;world.PieceChanged-=VoxelDelta;
            world.Water.FluidChanged-=WaterDelta;army.Signal-=Signal;
        }
        void Tag(char t)=>w.Write((byte)t);
        static void Pos(BinaryWriter dst,Place p){dst.Write(p.X);dst.Write(p.Y);dst.Write(p.Z);}
        static void Optional(BinaryWriter dst,Place? p){dst.Write(p.HasValue);if(p.HasValue)Pos(dst,p.Value);}
        static void Box(BinaryWriter dst,Barrier b){
            dst.Write(b.X);dst.Write(b.Bottom);dst.Write(b.Z);dst.Write(b.HalfX);dst.Write(b.Height);dst.Write(b.HalfZ);
        }
        void Value(object x){
            switch(x){
                case null: Tag('n');break;
                case int i: Tag('i');w.Write(i);break;
                case long l: Tag('l');w.Write(l);break;
                case double d: Tag('d');w.Write(d);break;
                case float f: Tag('f');w.Write(f);break;
                case bool b: Tag('b');w.Write(b);break;
                case Place p: Tag('p');Pos(w,p);break;
                case string t: Tag('s');w.Write(t);break;
                default: Tag('s');w.Write(Convert.ToString(x,System.Globalization.CultureInfo.InvariantCulture));break;
            }
        }
        public override void Emit(string kind,int side,params object[] fields){
            if(closed||Error!=null)return;
            try{
                // Snapshot what this commander can actually use, before applying
                // the order. This also disambiguates multiple orders while paused.
                if((kind=="think"||kind=="order")&&(uint)side<battle.Teams.Length)Observation(side);
                Tag('E');w.Write(kind);w.Write(side);w.Write(fields.Length/2);
                for(int i=0;i<fields.Length;i+=2){w.Write((string)fields[i]);Value(fields[i+1]);}
                if(kind=="outcome"&&!inside){Capture(false);stream.Flush();}
            }catch(Exception e){fault=e.ToString();}
        }
        void Observation(int side){
            var f=battle.Teams[side];
            Tag('@');w.Write(side);w.Write(battle.Intel[side].Revision);w.Write(f.Ore);
            w.Write(f.Population);w.Write(battle.Used(side));w.Write(f.Income);w.Write(f.Capacity);
            foreach(var u in army.Units){
                if(u.Hp<=0||u.Side!=side&&(!u.Ready||!battle.Visible(side,u.Position.I,u.Position.J)))continue;
                w.Write(u.Id);Pos(w,u.Position);w.Write(u.Hp);w.Write(u.Heading);w.Write(u.Spec.Key);
            }
            foreach(var p in battle.Posts){
                if(p.Side!=side&&(p.Hp<=0||!battle.Visible(side,p.At.I,p.At.J)))continue;
                w.Write(-p.Id);Pos(w,p.At);w.Write(p.Hp);w.Write(p.Site.Turns*Math.PI/2);w.Write(p.Spec.Name);
            }
            w.Write(0);
        }
        void StartTick(){if(Error==null){Tick++;OpenFrame();}}
        void OpenFrame(){inside=true;Tag('[');w.Write(Tick);w.Write(army.Works.Time);}
        void EndTick(){
            if(Error!=null)return;
            try{
                Capture(Tick%600==0||battle.Result!=0);
                Tag(']');w.Write(Tick);w.Write(battle.Result);w.Write(army.Units.Count);w.Write(battle.Posts.Count);
                w.Write(army.Works.Jobs.Count);foreach(var f in battle.Teams)w.Write(f.Ore);
                w.Write(world.Revision);w.Write(world.Water.Revision);w.Write(world.Water.Count);w.Write(army.Map.Barriers.Count);
                inside=false;
                stream.Flush(Tick%40==0);
                if(battle.Result!=0)Finish(battle.Result<0?"draw":"victory");
            }catch(Exception e){fault=e.ToString();}
        }
        // Suppress exact duplicates only. No rounding, distance thresholds or frame sampling.
        void Save(char tag,int id){
            int n=(int)temp.Position;
            temp.Position=0;
            var src=temp.GetBuffer();var key=((byte)tag,id);
            if(previous.TryGetValue(key,out var data)&&data.Length==n){
                if(!full){
                    int i=0;while(i<n&&data[i]==src[i])i++;
                    if(i==n)return;
                }
            }else previous[key]=data=new byte[n];
            Buffer.BlockCopy(src,0,data,0,n);
            Tag(tag);w.Write(id);w.Write(n);w.Write(src,0,n);
        }
        void Capture(bool checkpoint){
            full=checkpoint;
            if(full)Tag('=');
            if(!inside){Tag('~');w.Write(Tick);}
            TerrainStatus();
            for(int i=0;i<battle.Teams.Length;i++){
                var f=battle.Teams[i];
                row.Write(f.Ore);row.Write(f.Fraction);row.Write(f.Training);
                row.Write(f.Income);row.Write(f.Capacity);row.Write(f.Population);row.Write(battle.Used(i));Pos(row,f.Mine);
                row.Write(f.Queue.Count);foreach(var item in f.Queue)row.Write(item.Spec.Key);
                row.Write(f.Defeated);row.Write(f.Rescue);row.Write(f.LastAirHit);
                Save('T',i);
                Sight(i);
            }
            foreach(var u in army.Units){
                if(u.Hp<=0&&!dead.Add(u.Id)&&!full)continue;
                row.Write(u.Side);row.Write(u.Spec.Key);Pos(row,u.Position);
                row.Write(u.Heading);row.Write(u.Pitch);row.Write(u.Bank);row.Write(u.Speed);row.Write(u.Acceleration);
                row.Write(u.YawRate);row.Write(u.Travel);row.Write(u.Vertical);row.Write(u.Depth);
                row.Write(u.Hp);row.Write(u.Ammo);row.Write(EncodeAssignment(u.Job));row.Write((int)u.State);row.Write(u.CommandId);row.Write(u.Plans);
                row.Write(u.Sheltered);row.Write(u.Retreating);row.Write(u.Transport?.Id??0);row.Write(u.Focus?.RefId??0);
                Optional(row,u.Target);Optional(row,u.Assault);Pos(row,u.Landing);
                row.Write(u.Drop);row.Write(u.Charge);row.Write(u.Recharge);row.Write(u.Reload);row.Write(u.Boost);
                row.Write(u.Cooldown);row.Write(u.Secondary);row.Write(u.Reorder);row.Write(u.Reason??"");
                row.Write(u.Cargo.Count);foreach(var c in u.Cargo)row.Write(c.Id);
                Save('U',u.Id);
                var key=(u.Plans,u.Path.Count,u.CommandId);
                if(full||!paths.TryGetValue(u.Id,out var last)||!last.Equals(key)){
                    paths[u.Id]=key;
                    row.Write(u.Path.Count);
                    foreach(var leg in u.Path){
                        Pos(row,leg.End);row.Write(leg.Cuts?.Count??0);
                        if(leg.Cuts!=null)foreach(var cut in leg.Cuts)Grid(row,cut);
                    }
                    Save('Y',u.Id);
                }
            }
            foreach(var p in battle.Posts){
                row.Write(p.Side);row.Write((int)p.Kind);row.Write(p.Level);row.Write(p.Hp);row.Write(p.MaxHp);row.Write((int)p.Grade);
                row.Write(p.Cost);row.Write(p.Building);row.Write(p.Established);
                Box(row,p.Site.Lot);row.Write(p.Site.Turns);Pos(row,p.Site.Gate);Pos(row,p.Site.Link);
                row.Write(p.Remaining);row.Write(p.Duration);row.Write(p.Cooldown);row.Write(p.Charge);row.Write(p.Recharge);
                row.Write(p.Filled);row.Write(p.FillCost);row.Write(p.FillSeconds);row.Write(p.Remainder);
                Save('P',p.Id);
                // A foundation plan stays constant during construction. Write it
                // independently so changing progress does not repeat every voxel.
                row.Write(p.FillSteps?.Count??0);
                if(p.FillSteps!=null)foreach(var grid in p.FillSteps)Grid(row,grid);
                Save('N',p.Id);
            }
            foreach(var j in army.Works.Jobs){
                if(j.Id>plansRecorded){WritePlan(j);plansRecorded=j.Id;}
                row.Write(j.Side);row.Write((int)j.State);row.Write(j.Created);row.Write(j.Spent);row.Write(j.Completed);
                row.Write(j.Worked);row.Write(j.ExternalChange);row.Write(j.Reason??"");
                row.Write(j.Completed<j.Plan.Actions.Count?j.Plan.Actions[j.Completed].Progress:0);
                Save('J',j.Id);
            }
            row.Write(battle.Rounds.Count);
            foreach(var r in battle.Rounds){
                row.Write(r.ShotId);row.Write(r.Source.RefId);row.Write(r.Target.RefId);row.Write((int)r.Type);
                Pos(row,r.From);Pos(row,r.To);row.Write(r.Time);row.Write(r.Total);row.Write(r.Damage);row.Write(r.Radius);row.Write(r.Air);
            }
            Save('R',0);
        }
        public void Finish(string reason){
            if(closed)return;
            Detach();
            try{
                if(Error==null){
                    if(battle.Result==0)Capture(true);
                    Tag('Z');w.Write(Tick);w.Write(army.Works.Time);w.Write(DateTime.UtcNow.ToString("O"));
                    w.Write(battle.Result);w.Write(reason);
                    foreach(var f in battle.Teams)w.Write(f.Ore);
                }
            }catch(Exception ex){fault=ex.ToString();}
            finally{closed=true;stream.Dispose();row.Dispose();}
        }
        public void Dispose()=>Finish("closed");
    }
}
