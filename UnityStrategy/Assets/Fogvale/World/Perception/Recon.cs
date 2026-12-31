using System;
using System.Collections.Generic;
using static System.Math;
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
            if(terrain==w.Revision&&!dirty)return;
            bool invalidate=terrain!=w.Revision;
            terrain=w.Revision;dirty=false;
            foreach(int i in lit)State[i]=1;
            lit.Clear();Revision++;
            for(int slot=0;slot<eyes.Count;slot++){
                var eye=eyes[slot];var mask=masks[slot];
                if(invalidate||changed[slot]){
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
        internal void Scan(Place p,double height,int range){
            int px=p.I,pz=p.J;
            if(!w.Inside(px,pz))return;
            int r=range+Min(18,range/3);
            double eye=p.Y+height;
            Mark(Index(px,pz),w.Top(px,pz),w.WaterTop(px,pz));
            int min=w.MinXZ,size=w.Size;
            double low=-range*.32,high=r-range;
            // Sweep four sides of a square. Each ray maintains the highest slope seen.
            for(int side=0;side<4;side++)for(int j=-r;j<r;j++){
                double slope=-1e5,scale=Sqrt(1.0+(double)j*j/(r*r));
                for(int k=1;k<=r;k++){
                    int a=(j*k+r*r+r/2)/r-r;
                    int x=px+(side==0?k:side==1?-a:side==2?-k:a);
                    int z=pz+(side==0?a:side==1?k:side==2?-a:-k);
                    double d=k*scale;
                    if((uint)(x-min)>=size||(uint)(z-min)>=size||d>r)break;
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
                    double y=top>=sea?top:sea;
                    if(seenBy[i]!=stamp){
                        double lift=(p.Y-y)*.62;
                        double reach=range+(lift<low?low:lift>high?high:lift);
                        if(d<=reach&&(y+1.45-eye)/d>=slope-.0001)Mark(i,top,sea);
                    }
                    double next=(y-eye)/d;
                    if(next>slope)slope=next;
                }
            }
        }
    }
}
