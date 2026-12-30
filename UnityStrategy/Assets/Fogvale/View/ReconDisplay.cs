using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    public static class ReconDisplay
    {
        // No writes to Recon, map generation, player control or AI.
        public static int Mode { get;set; }
        internal static event System.Action Sync;
        internal static void BeforeDraw()=>Sync?.Invoke();
    }

    internal sealed partial class ArmyView
    {
        int lastVision=-1,lastSide=-1,lastMode=-1;
        Texture2D fog;
        Color32[] mask;
        float maskTime;
        // Seamless, deterministic volume sampled by both the sky and the shore
        // of the fog bank. All randomness here is separate from the simulation.
        static Texture3D Weather(){
            const int size=64;
            var noise=new Texture3D(size,size,size,TextureFormat.R8,true){
                name="Atmospheric density",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat
            };
            var values=new float[size*size*size];
            var rng=new System.Random(2719);
            float amplitude=.52f;
            for(int n=4;n<=64;n*=2){
                int period=size/n;
                var lattice=new float[n*n*n];
                for(int i=0;i<lattice.Length;i++)lattice[i]=(float)rng.NextDouble();
                void Axis(int i,out int a,out int b,out float t){
                    a=i/period;b=(a+1)%n;
                    t=(i%period)/(float)period;
                    t=t*t*(3-2*t);
                }
                for(int z=0;z<size;z++){
                    Axis(z,out int u,out int v,out float f);
                    for(int y=0;y<size;y++){
                        Axis(y,out int j,out int k,out float e);
                        int a=n*(j+n*u),b=n*(k+n*u),c=n*(j+n*v),d=n*(k+n*v);
                        for(int x=0;x<size;x++){
                            Axis(x,out int l,out int r,out float w);
                            float X(int row)=>lattice[row+l]+(lattice[row+r]-lattice[row+l])*w;
                            float lo=X(a),hi=X(c);
                            lo+=(X(b)-lo)*e;hi+=(X(d)-hi)*e;
                            values[x+size*(y+size*z)]+=(lo+(hi-lo)*f)*amplitude;
                        }
                    }
                }
                amplitude*=.5f;
            }
            var raw=new byte[values.Length];
            for(int i=0;i<raw.Length;i++)raw[i]=(byte)Mathf.Clamp(Mathf.RoundToInt(128+(values[i]-.504f)*333),0,255);
            noise.SetPixelData(raw,0);noise.Apply(true,true);
            return noise;
        }
        void InitRecon(){
            int n=army.World.Size;
            mask=new Color32[n*n];
            fog=Own(new Texture2D(n,n,TextureFormat.RGBA32,true,true){
                name="Intel now and last",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            });
            var sky=Own(new Material(Resources.Load<Shader>("ValleyMist")));
            sky.SetTexture("_Vapor",Own(Weather()));
            var screen=Own(new Mesh{name="Cloud volume"});
            screen.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
            screen.triangles=new[]{0,1,2};
            screen.bounds=new Bounds(Vector3.zero,Vector3.one*10000);
            var mr=PartAt(screen,Vector3.zero,Quaternion.identity,sky).GetComponent<MeshRenderer>();
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;mr.allowOcclusionWhenDynamic=false;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }
        void Fog(Engagement battle){
            ReconDisplay.BeforeDraw();
            var sight=battle.Sight;int mode=ReconDisplay.Mode;
            bool snap=lastSide!=battle.Active||lastMode!=mode;
            float t=Time.unscaledTime;
            if(snap||lastVision!=sight.Revision){
                if(snap)foreach(var ps in fx)if(ps!=null)ps.Clear();
                bool changed=false;
                if(lastSide!=battle.Active)System.Array.Clear(mask,0,mask.Length);
                if(mode==0)foreach(int i in sight.Explored){
                    byte lit=(byte)(sight.State[i]==2?255:0);
                    var old=mask[i];
                    if(old.r==255&&old.g==lit&&old.b==old.r&&old.a==old.g)continue;
                    mask[i]=new Color32(255,lit,snap?(byte)255:old.r,snap?lit:old.g);
                    changed=true;
                }
                if(mode==0&&(changed||snap)){
                    fog.SetPixels32(mask);fog.Apply(true,false);
                    maskTime=snap?t-1:t;
                }
                lastSide=battle.Active;lastVision=sight.Revision;lastMode=mode;
            }
            Shader.SetGlobalTexture("_ReconCells",fog);
            Shader.SetGlobalFloat("_ReconSize",army.World.Size);
            Shader.SetGlobalFloat("_ReconMode",mode);
            Shader.SetGlobalFloat("_ReconBlend",Mathf.SmoothStep(0,1,Mathf.Clamp01((t-maskTime)/.29f)));
        }
    }
}
