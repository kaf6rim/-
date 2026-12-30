using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        static readonly string[] Profiles={"light","standard","high"};
        static readonly string[] QualityNames={"轻量","标准","高质量"};
        UniversalRenderPipelineAsset sourcePipeline,playPipeline;
        VolumeProfile weather;
        Texture2DArray soil;
        Material horizon;
        Texture2D climate,biome,groundY,street;
        int quality=1;
        public static int Detail {get;private set;}=1;
        void SetupStyle(){
            sourcePipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            Species();
            horizon=new Material(Resources.Load<Shader>("Horizon"));
            RenderSettings.skybox=horizon;
            mapCamera.clearFlags=CameraClearFlags.Skybox;
            playPipeline=Instantiate(sourcePipeline);
            // The RTS haze reconstructs positions from the orthographic camera's
            // depth attachment. Other scenes retain the asset's own setting.
            if(rules)mapCamera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
            // The directional light follows the pipeline settings. Keep the PCF
            // kernel, but avoid shrinking separate crown faces by half a texel.
            playPipeline.shadowNormalBias=.13f;
            playPipeline.name="Fogvale URP";
            var volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=30;
            weather=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=weather;
            weather.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grade=weather.Add<ColorAdjustments>();
            grade.postExposure.Override(.14f);grade.contrast.Override(6);grade.saturation.Override(-5);
            mapCamera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            mapCamera.allowHDR=true;
            var sun=RenderSettings.sun;
            if(sun==null)sun=FindAnyObjectByType<Light>();
            sun.transform.rotation=Quaternion.Euler(34,-38,0);
            sun.intensity=1.53f;sun.color=new Color(1,.935f,.812f);
            sun.shadowStrength=.87f;sun.shadows=LightShadows.Soft;sun.shadowBias=.18f;sun.shadowNormalBias=.39f;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.52f,.66f,.84f);
            RenderSettings.ambientEquatorColor=new Color(.5f,.58f,.68f);
            RenderSettings.ambientGroundColor=new Color(.41f,.426f,.367f);
            mapCamera.backgroundColor=new Color(.77f,.851f,.918f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=mapCamera.backgroundColor;RenderSettings.fogDensity=garden?.0046f:.00126f;
            string arg=Arg("-fvQuality",capture==null&&!garden?PlayerPrefs.GetString("FieldQuality","standard"):"standard");
            SetProfile(arg=="light"?0:arg=="high"?2:1);
            QualitySettings.renderPipeline=playPipeline;
            var buffer=File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Units","soil.bin"));
            soil=new Texture2DArray(32,32,5,TextureFormat.R8,true,true){
                name="Field luminance",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
            for(int i=0;i<5;i++)soil.SetPixelData(buffer,0,i,1024*i);
            soil.Apply(true,true);
            Shader.SetGlobalTexture("_SoilMaps",soil);
        }
        void SetProfile(int id){
            quality=Detail=id;
            playPipeline.msaaSampleCount=id==0?2:id==1?4:8;
            playPipeline.mainLightShadowmapResolution=id==0?2048:4096;
            playPipeline.shadowDistance=id==0?112:id==1?208:288;
            playPipeline.shadowCascadeCount=id==0?2:4;
            playPipeline.cascade2Split=.34f;
            QualitySettings.lodBias=id==0?.86f:id==1?1:1.18f;
            Shader.SetGlobalFloat("_FieldDetail",id);
            playPipeline.supportsCameraOpaqueTexture=id>0;
            mapCamera.GetUniversalAdditionalCameraData().requiresColorTexture=id>0;
            GardenGlobals();
            if(capture==null&&!garden&&tour==null&&Arg("-fvArtProof",null)==null)PlayerPrefs.SetString("FieldQuality",Profiles[id]);
            Debug.Log($"Style {Profiles[id]} {playPipeline.msaaSampleCount}x MSAA, {playPipeline.shadowCascadeCount} cascades, {playPipeline.shadowDistance}m");
        }
        void FieldMaps(){
            if(climate!=null)Destroy(climate);
            if(biome!=null)Destroy(biome);
            int n=World.Size;
            var colors=new Color32[n*n];var masks=new Color32[n*n];
            var paths=Troops.Scene?.Roads;
            var pavement=new Color32[n*n];
            if(Troops.Battle!=null)foreach(var centre in Troops.Scene.Villages){
                // Erode the verge and expose the old paved lanes only inside a former settlement.
                for(int dz=-29;dz<=29;dz++)for(int dx=-29;dx<=29;dx++){
                    int x=centre.I+dx,z=centre.J+dz;
                    if(!World.Inside(x,z))continue;
                    int k=(z-World.MinXZ)*n+x-World.MinXZ;
                    int lane=paths[k];
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                        if(World.Inside(x+i,z+j))lane=Math.Max(lane,paths[k+i+j*n]-42*(i*i+j*j));
                    }
                    pavement[k]=StreetPlan.Pavement(World,centre,dx,dz,lane);
                }
            }
            var level=new ushort[n*n];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                int x=i+World.MinXZ,z=j+World.MinXZ,k=j*n+i;
                var c=World.Original(x,z);int h=c.Base; level[k]=(ushort)(h-VoxelWorld.FloorY);
                int shade=0;bool bank=c.Water!=Column.Dry;
                void Neighbor(int a,int b){
                    if(!World.Inside(a,b))return;
                    var q=World.Original(a,b);
                    shade+=Math.Max(0,Math.Min(2,q.Base-h));
                    if(q.Water!=Column.Dry&&q.Water>=h-1)bank=true;
                }
                Neighbor(x-1,z);Neighbor(x+1,z);Neighbor(x,z-1);Neighbor(x,z+1);
                int ash=Troops.Scene?.Scorch?[k]??0;
                colors[k]=new Color32(c.Humidity,c.Forest,(byte)(255-Math.Max(ash,Math.Min(115,shade*21))),paths?[k]??0);
                masks[k]=new Color32((byte)(c.Skin==Block.Grass||c.Skin==Block.Moss?255:0),
                    (byte)(c.Skin==Block.Stone||c.Skin==Block.Gravel?255:0),
                    (byte)(bank?255:0),(byte)(c.Skin==Block.Sand?255:0));
            }
            Texture2D Surface(string label,Color32[] pixels){
                var tex=new Texture2D(n,n,TextureFormat.RGBA32,true,true){
                    name=label,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
            }
            if(groundY!=null)Destroy(groundY);
            // Level zero stays point-sampled by the voxel shader. The atmospheric
            // pass reads a low-pass level through its own linear sampler.
            groundY=new Texture2D(n,n,TextureFormat.R16,true,true){name="Surface height",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            groundY.SetPixelData(level,0);groundY.Apply(true,true);
            Shader.SetGlobalTexture("_GroundY",groundY);
            climate=Surface("Moisture / forest / terrain shade / roads",colors);
            biome=Surface("Soil transitions",masks);
            if(street!=null)Destroy(street);
            street=Surface("Abandoned streets",pavement);
            Shader.SetGlobalTexture("_Street",street);
            Shader.SetGlobalTexture("_Climate",climate);Shader.SetGlobalTexture("_Biome",biome);
            Shader.SetGlobalVector("_MapScale",new Vector4(1f/n,(.5f-World.MinXZ)/n,World.LandscapeSeed%1093,VoxelWorld.FloorY));
        }
        void ReleaseStyle(){
            if(playPipeline!=null){QualitySettings.renderPipeline=sourcePipeline;Destroy(playPipeline);}
            if(weather!=null){foreach(var c in weather.components)Destroy(c);Destroy(weather);}
            if(meadow!=null)Destroy(meadow);
            if(horizon!=null)Destroy(horizon);
            if(soil!=null)Destroy(soil);
            if(street!=null)Destroy(street);
            if(groundY!=null)Destroy(groundY);
            if(climate!=null)Destroy(climate);
            if(biome!=null)Destroy(biome);
        }
    }
}
