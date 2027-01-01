using System;
using System.Collections.Generic;
using static System.Math;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Fogvale.World")]
namespace Fogvale
{
    // A cell first observed remains a snapshot. Only the current footprint is refreshed.
    public interface IObservation {
        int Active {get;}
        Recon[] Intel {get;}
    }
    public sealed class Recon
    {
        readonly VoxelWorld w;
        public readonly byte[] State;
        public readonly float[] Surface;
        public readonly bool[] Water;
        public readonly Dictionary<int,(Compound site,int level,int hp)> Known=new Dictionary<int,(Compound,int,int)>();
        public readonly List<int> Explored=new List<int>();
        readonly List<int> lit=new List<int>();
        public IReadOnlyList<int> Lit=>lit;
        public int Revision {get;private set;}
        public int Index(int x,int z)=>(z-w.MinXZ)*w.Size+x-w.MinXZ;
        public byte At(int x,int z)=>w.Inside(x,z)?State[Index(x,z)]:(byte)0;
        public Recon(VoxelWorld world){
            w=world;State=new byte[w.Size*w.Size];Surface=new float[State.Length];Water=new bool[State.Length];
            seenBy=new int[State.Length];
        }
        // A moving scout previously forced every static post to trace its rays again.
        // Retain only the last footprint for each source slot, never enemy contacts.
        readonly int[] seenBy;
        readonly List<List<int>> masks=new List<List<int>>();
        readonly List<bool> changed=new List<bool>();
        int stamp;
        List<int> recording;
        readonly List<(Place pos,double height,int range)> eyes=new List<(Place,double,int)>();
        int nextEye;
        long terrain=-1;
        bool dirty;
        internal void Source(Place pos,double height,int range){
            var cell=new Place(pos.I,pos.Y,pos.J);
            if(nextEye==eyes.Count){
                eyes.Add((cell,height,range));dirty=true;
                if(nextEye==masks.Count){masks.Add(new List<int>());changed.Add(true);}
                changed[nextEye]=true;
            }
            else if(!eyes[nextEye].pos.Equals(cell)||eyes[nextEye].height!=height||eyes[nextEye].range!=range){
                eyes[nextEye]=(cell,height,range);dirty=true;changed[nextEye]=true;
            }
            nextEye++;
        }
        internal void Refresh(){
            if(nextEye<eyes.Count){eyes.RemoveRange(nextEye,eyes.Count-nextEye);dirty=true;}
            nextEye=0;
            if(terrain!=w.Revision){
                for(int slot=0;slot<eyes.Count;slot++){
                    var src=eyes[slot];
                    if(changed[slot]||!Affected(src.pos,MaxReach(src.range)))continue;
                    changed[slot]=dirty=true;
                }
                terrain=w.Revision;
            }
            if(!dirty)return;
            dirty=false;
            foreach(int i in lit)State[i]=1;
            lit.Clear();Revision++;
            for(int slot=0;slot<eyes.Count;slot++){
                var eye=eyes[slot];var mask=masks[slot];
                if(changed[slot]){
                    if(++stamp==0){Array.Clear(seenBy,0,seenBy.Length);stamp=1;}
                    recording=mask;mask.Clear();changed[slot]=false;
                    Scan(eye.pos,eye.height,eye.range);
                    recording=null;
                }else foreach(int i in mask){
                    if(State[i]==2)continue;
                    State[i]=2;lit.Add(i);
                }
            }
        }
        bool Affected(Place p,int radius){
            int x0=Max(w.MinXZ,p.I-radius),z0=Max(w.MinXZ,p.J-radius);
            int x1=Min(w.MaxXZ,p.I+radius),z1=Min(w.MaxXZ,p.J+radius);
            int first=w.ChunkAt(x0,z0),last=w.ChunkAt(x1,z1),width=w.Across;
            int span=last%width-first%width;
            for(int row=first;row<=last;row+=width)
                for(int id=row;id<=row+span;id++)if(w.Version(id)>terrain)return true;
            return false;
        }
        void Mark(int i,double ground,double sea){
            if(recording!=null&&seenBy[i]!=stamp){seenBy[i]=stamp;recording.Add(i);}
            if(State[i]==2)return;
            if(State[i]==0)Explored.Add(i);
            State[i]=2;lit.Add(i);Surface[i]=(float)Max(ground,sea);Water[i]=sea>ground;
        }
        // Multiple observers and adjacent rays often probe the same occluded
        // column. Cache only raw heights within one synchronous Refresh.
        // Visibility, memory and slope are still evaluated for each observer.
        struct Sample {
            internal int Index, Revision;
            internal double Top, Sea;
        }
        readonly Sample[] probes=new Sample[128*128];
        internal const double Marker=1.45;
        const double Spread=.45;
        internal static int MaxReach(int range)=>range+Min(14,range/4);
        internal static double Reach(int range,double eyeY,double targetY){
            double lift=(eyeY-targetY)*Spread;
            return range+(lift< -1?-1:lift>Min(14,range/4)?Min(14,range/4):lift);
        }
        // The top layer drives fog, construction and ground memory. A second
        // visible surface below it allows a separate unit contact, never a
        // new lit cell. Only geometry is shared between observing factions.
        internal sealed class Layers {
            readonly VoxelWorld world;
            readonly HashSet<int> pending=new HashSet<int>();
            readonly Dictionary<int,double> roofs=new Dictionary<int,double>();
            readonly Dictionary<int,List<(int,Piece)>> faces=new Dictionary<int,List<(int,Piece)>>();
            readonly int[] chunks;
            internal Layers(Recon first){
                world=first.w;
                chunks=new int[world.Across*world.Across];
                world.ExistingEdits((p,_)=>Queue(p));
                world.PieceChanged+=(p,_,__)=>Queue(p);
            }
            void Queue(GridPoint p)=>pending.Add((p.Z-world.MinXZ)*world.Size+p.X-world.MinXZ);
            internal void Update(){
                foreach(int i in pending){
                    int x=i%world.Size+world.MinXZ,z=i/world.Size+world.MinXZ;
                    int chunk=world.ChunkAt(x,z);
                    if(roofs.Remove(i))chunks[chunk]--;
                    faces.Remove(i);
                    if(!world.HasEdits(x,z))continue;
                    List<(int,Piece)> planes=null;
                    foreach(var shape in world.Shapes(x,z))(planes??=new List<(int,Piece)>()).Add(shape);
                    if(planes!=null)faces.Add(i,planes);
                    int count=0;double top=0;
                    foreach(var h in world.Surfaces(x,z)){count++;top=h;}
                    if(count<2)continue;
                    roofs.Add(i,top);chunks[chunk]++;
                }
                pending.Clear();
            }
            internal bool Empty=>roofs.Count==0;
            internal List<(int,Piece)> Faces(int i)=>faces.TryGetValue(i,out var planes)?planes:null;
            internal bool Below(int i,double y)=>roofs.TryGetValue(i,out double top)&&y<top;
            internal bool Near(Place pos,int r){
                int x0=(Max(world.MinXZ,pos.I-r)-world.MinXZ)/VoxelWorld.ChunkSize;
                int x1=(Min(world.MaxXZ,pos.I+r)-world.MinXZ)/VoxelWorld.ChunkSize;
                int z0=(Max(world.MinXZ,pos.J-r)-world.MinXZ)/VoxelWorld.ChunkSize;
                int z1=(Min(world.MaxXZ,pos.J+r)-world.MinXZ)/VoxelWorld.ChunkSize;
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                    if(chunks[z*world.Across+x]!=0)return true;
                return false;
            }
        }
        Layers layers;
        readonly List<int> layeredEyes=new List<int>();
        readonly Dictionary<int,(Place pos,bool seen)> layerContacts=new Dictionary<int,(Place,bool)>();
        int layerRevision=-1;
        internal bool ContactVisible(Unit target){
            var p=target.Position;
            if(!w.Inside(p.I,p.J))return false;
            int i=Index(p.I,p.J);
            if(layers==null||layers.Empty)return State[i]==2;
            if(State[i]==2&&!layers.Below(i,p.Y+target.Spec.Height*.74))return true;
            return layerContacts.TryGetValue(target.Id,out var sample)&&sample.seen&&
                p.I==sample.pos.I&&p.J==sample.pos.J&&Abs(p.Y-sample.pos.Y)<.5;
        }
        internal void ObserveLayers(Layers map,int side,IReadOnlyList<Unit> units){
            layers=map;
            // Mask revisions include source replacement and nearby geometry.
            // Targets can move independently between two unchanged masks.
            if(layerRevision!=Revision){
                layerRevision=Revision;
                layerContacts.Clear();layeredEyes.Clear();
                if(!map.Empty)for(int i=0;i<eyes.Count;i++)
                    if(map.Near(eyes[i].pos,MaxReach(eyes[i].range)))layeredEyes.Add(i);
            }
            if(map.Empty)return;
            if(layeredEyes.Count==0)return;
            for(int j=0;j<units.Count;j++){
                var u=units[j];
                if(u.Side==side||u.Hp<=0||u.Transport!=null||u.Sheltered)continue;
                Place target=new Contact(u).Aim;
                if(!w.Inside(target.I,target.J))continue;
                int i=Index(target.I,target.J);
                if(State[i]==2&&!map.Below(i,target.Y))continue;
                if(layerContacts.TryGetValue(u.Id,out var previous)&&previous.pos.Equals(u.Position))continue;
                bool seen=false;
                foreach(int slot in layeredEyes){
                    var e=eyes[slot];
                    double y=e.pos.Y+e.height;
                    double dx=target.X-e.pos.X,dz=target.Z-e.pos.Z,r=Reach(e.range,y,target.Y);
                    if(dx*dx+dz*dz>r*r)continue;
                    if(!ThroughOpening(new Place(e.pos.X,y,e.pos.Z),target))continue;
                    seen=true;
                    break;
                }
                layerContacts[u.Id]=(u.Position,seen);
            }
        }
        // Traverse whole cell intervals. Sight through a real opening is the
        // only extra permission. A clear ray on a plain cannot override fog.
        bool ThroughOpening(Place a,Place b){
            int x=a.I,z=a.J;
            double dx=b.X-a.X,dy=b.Y-a.Y,dz=b.Z-a.Z;
            int sx=Sign(dx),sz=Sign(dz);
            double t=0;
            bool opening=false;
            while(w.Inside(x,z)){
                double tx=sx==0?double.PositiveInfinity:(x+sx*.5-a.X)/dx;
                double tz=sz==0?double.PositiveInfinity:(z+sz*.5-a.Z)/dz;
                double u=Min(1,Min(tx,tz));
                double y0=a.Y+dy*t,y1=a.Y+dy*u,low=Min(y0,y1);
                if(!w.HasEdits(x,z)){
                    if(w.Original(x,z).Base>low)return false;
                }else{
                    for(int k=(int)Floor(low);k<=(int)Floor(Max(y0,y1));k++)
                        if(w.CubeAt(x,k,z)!=Block.Air)return false;
                    // Both faces are affine on this chord. Testing endpoints
                    // catches thin slabs even on a vertical ray in one column.
                    var faces=layers.Faces(Index(x,z));
                    if(faces!=null)foreach(var (row,piece) in faces){
                        double x0=a.X+dx*t-x,x1=a.X+dx*u-x,z0=a.Z+dz*t-z,z1=a.Z+dz*u-z;
                        if(y0>=piece.Top(row,x0,z0)&&y1>=piece.Top(row,x1,z1))continue;
                        if(y0<piece.Bottom(row,x0,z0)&&y1<piece.Bottom(row,x1,z1))continue;
                        return false;
                    }
                    if(layers.Below(Index(x,z),low))opening=true;
                }
                if(u>=1)return opening;
                if(tx==tz&&w.SolidAt(x+sx,y1,z,-sx*.5,sz*.5)&&
                    w.SolidAt(x,y1,z+sz,sx*.5,-sz*.5))return false;
                if(tx<=tz)x+=sx;
                if(tz<=tx)z+=sz;
                t=u;
            }
            return false;
        }
        // Each face of the existing square sweep is visited row by row.
        // Store the angular interval subtended by each voxel (slope z/x),
        // including its side faces. The template depends only on reach.
        readonly struct Arc {
            internal readonly int J,Dir,From,To,D2;
            internal Arc(int k,int j,int bins){
                J=j;D2=k*k+j*j;
                Dir=bins+(int)Round((double)bins*j/k);
                From=Max(0,bins+(int)Floor(.5+bins*(j-.5)/(j>0?k+.5:k-.5)));
                To=Min(2*bins,bins+(int)Ceiling(-.5+bins*(j+.5)/(j<0?k+.5:k-.5)));
            }
        }
        static readonly Dictionary<int,Arc[][]> templates=new Dictionary<int,Arc[][]>();
        static Arc[][] Template(int radius){
            lock(templates){
                if(templates.TryGetValue(radius,out var old))return old;
                var rows=new Arc[radius+1][];
                for(int k=1;k<=radius;k++){
                    var list=new List<Arc>();
                    for(int j=-k;j<=k;j++)
                        if(k*k+j*j<=radius*radius)list.Add(new Arc(k,j,radius*2));
                    rows[k]=list.ToArray();
                }
                return templates[radius]=rows;
            }
        }
        double[] horizon=Array.Empty<double>(),lip=Array.Empty<double>();
        internal void Scan(Place p,double height,int range){
            int px=p.I,pz=p.J;
            if(!w.Inside(px,pz))return;
            int r=MaxReach(range),bins=4*r+1;
            double eye=p.Y+height,ground=w.Top(px,pz),water=w.WaterTop(px,pz);
            // A two-dimensional fog cell represents the top layer only.
            // Never let an observer inside a tunnel expose the roof above it.
            if(eye<ground)return;
            Mark(Index(px,pz),ground,water);
            int min=w.MinXZ,size=w.Size;
            if(horizon.Length<bins){horizon=new double[bins];lip=new double[2*r+1];}
            var rows=Template(r);
            for(int side=0;side<4;side++){
                Array.Fill(horizon,2*(Max(ground,water)-eye),0,bins);
                for(int k=1;k<=r;k++){
                    var row=rows[k];
                    double front=1/(k-.5),back=1/(k+.5);
                    for(int n=0;n<row.Length;n++){
                        ref readonly var arc=ref row[n];
                        int a=arc.J;
                        int x=px+(side==0?k:side==1?-a:side==2?-k:a);
                        int z=pz+(side==0?a:side==1?k:side==2?-a:-k);
                        if((uint)(x-min)>=size||(uint)(z-min)>=size){lip[n]=double.NegativeInfinity;continue;}
                        int i=(z-min)*size+(x-min);
                        double top,sea;
                        if(State[i]==2){
                            top=Surface[i];sea=Column.Dry;
                        }else{
                            ref var sample=ref probes[((z&127)<<7)|(x&127)];
                            if(sample.Revision!=Revision||sample.Index!=i){
                                sample.Revision=Revision;sample.Index=i;
                                sample.Sea=w.WaterTop(x,z);sample.Top=w.Top(x,z);
                            }
                            top=sample.Top;sea=sample.Sea;
                        }
                        double y=top>=sea?top:sea,dy=y-eye;
                        lip[n]=dy*(dy>0?front:back);
                        if(seenBy[i]==stamp||dy+Marker<k*horizon[arc.Dir]||dy>Marker*(2*k-1))continue;
                        double reach=Reach(range,eye,y+Marker);
                        if(arc.D2<=reach*reach)Mark(i,top,sea);
                    }
                    // Publish after the row to avoid order-dependent shadows.
                    for(int n=0;n<row.Length;n++){
                        ref readonly var arc=ref row[n];
                        double obstruction=lip[n];
                        for(int b=arc.From;b<=arc.To;b++)
                            if(horizon[b]<obstruction)horizon[b]=obstruction;
                    }
                }
            }
        }
    }
}
