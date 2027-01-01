using System.Collections.Generic;
using UnityEngine;

namespace Fogvale
{
    // Only fire is mutable. Remember sparse observations separately, including
    // while the commander is viewing the comparison map or a different side.
    sealed class FieldMemory : System.IDisposable
    {
        readonly Landscape scene;
        readonly GroundCover cover;
        readonly Texture2D atlas;
        readonly int size;
        readonly byte[] data;
        readonly HashSet<int> changed=new();
        readonly List<int> accepted=new();
        readonly HashSet<int> refresh=new();
        sealed class History {
            internal int scan=-1;
            internal readonly HashSet<int> pending=new();
            internal readonly Dictionary<int,byte> known=new();
        }
        Engagement battle;
        History[] histories;
        int shown=-1;
        bool upload;

        internal FieldMemory(VoxelWorld w,Landscape scene,GroundCover cover){
            size=w.Size;this.scene=scene;this.cover=cover;
            cover.Crops=scene?.Crops;
            cover.Burn=new byte[size*size];
            data=new byte[2*size*size];
            if(scene!=null){
                scene.BurnChanged+=Record;
                for(int k=0;k<cover.Burn.Length;k++){
                    int kind=scene.Crops?[k]??0;
                    if(kind>0)data[k*2]=GroundCover.BedCover(k%size+w.MinXZ,k/size+w.MinXZ,w.LandscapeSeed,kind);
                    if(scene.Burn[k]!=0)Record(k);
                }
            }
            atlas=new Texture2D(size,size,TextureFormat.RG16,false,true){
                name="Cultivation and observed fire",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp
            };
            atlas.SetPixelData(data,0);atlas.Apply(false,false);
            Shader.SetGlobalTexture("_FieldHistory",atlas);
        }
        internal void Bind(Engagement game){
            battle=game;
            shown=-2;
            histories=new History[game.Intel.Length];
            for(int i=0;i<histories.Length;i++){
                histories[i]=new History();
                histories[i].pending.UnionWith(changed);
            }
        }
        void Record(int k){
            changed.Add(k);
            if(histories==null){Write(k,scene.Burn[k]);return;}
            // An impact may deepen the crater before the next render. Capture
            // what was visible at impact, even if the new lip blocks sight.
            for(int i=0;i<histories.Length;i++){
                var side=histories[i];
                if(battle.Intel[i].State[k]==2){
                    side.known[k]=scene.Burn[k];side.pending.Remove(k);
                    if(i==shown)Write(k,scene.Burn[k]);
                }else side.pending.Add(k);
            }
        }
        void Write(int k,byte value){
            if(cover.Burn[k]==value)return;
            data[k*2+1]=cover.Burn[k]=value;
            upload=true;
            int n=VoxelWorld.ChunkSize;
            refresh.Add(k/size/n*(size/n)+k%size/n);
        }
        internal HashSet<int> Refresh(){
            if(histories!=null){
                int next=ReconDisplay.Mode==0?battle.Active:-1;
                for(int i=0;i<histories.Length;i++){
                    var h=histories[i];var sight=battle.Intel[i];
                    if(h.scan==sight.Revision||h.pending.Count==0)continue;
                    h.scan=sight.Revision;
                    accepted.Clear();
                    foreach(int k in h.pending)if(sight.State[k]==2){
                        h.known[k]=scene.Burn[k];accepted.Add(k);
                        if(i==next)Write(k,scene.Burn[k]);
                    }
                    foreach(int k in accepted)h.pending.Remove(k);
                }
                if(next!=shown){
                    shown=next;
                    foreach(int k in changed)
                        Write(k,next>=0&&histories[next].known.TryGetValue(k,out byte b)?b:(byte)0);
                }
            }
            if(upload){
                atlas.SetPixelData(data,0);atlas.Apply(false,false);upload=false;
            }
            return refresh;
        }
        public void Dispose(){
            if(scene!=null)scene.BurnChanged-=Record;
            UnityEngine.Object.Destroy(atlas);
        }
    }
}
