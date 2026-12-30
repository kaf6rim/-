using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Fogvale.Editor
{
    public static class ProjectSetup
    {
        const string Art="Assets/Fogvale/Art/", ScenePath="Assets/Scenes/World.unity";
        static T Asset<T>(T fresh,string name) where T:UnityEngine.Object
        {
            var old=AssetDatabase.LoadAssetAtPath<T>(Art+name);
            if(old==null){AssetDatabase.CreateAsset(fresh,Art+name); return fresh;}
            EditorUtility.CopySerialized(fresh,old);
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(old); return old;
        }
        static Texture2DArray Tiles()
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"atlas.png");
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.isReadable=true; importer.npotScale=TextureImporterNPOTScale.None;
            importer.mipmapEnabled=false; importer.SaveAndReimport();
            var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"atlas.png");
            if(atlas.width!=160||atlas.height!=80) throw new Exception("Unexpected field atlas");
            var tiles=new Texture2DArray(16,16,15,TextureFormat.RGBA32,true,false){
                filterMode=FilterMode.Trilinear,anisoLevel=8,wrapMode=TextureWrapMode.Repeat,mipMapBias=-.32f};
            for(int i=0;i<12;i++){
                int k=VoxelWorld.AtlasTile(i);
                var pixels=atlas.GetPixels(20*(k%8)+2,atlas.height-20*(k/8+1)+2,16,16);
                Color tint=i==0?new Color(.88f,.96f,.85f):i==4?new Color(.78f,.85f,.7f):Color.white;
                for(int j=0;j<pixels.Length;j++) pixels[j]*=tint;
                tiles.SetPixels(pixels,i);
            }
            int layer=12;
            foreach(string name in new[]{"wood","cobble","iron"}){
                var image=new Texture2D(16,16,TextureFormat.RGBA32,false);
                if(!image.LoadImage(File.ReadAllBytes(Art+name+".png"))||image.width!=16||image.height!=16)
                    throw new Exception("Invalid tile: "+name);
                tiles.SetPixels(image.GetPixels(),layer++);
                UnityEngine.Object.DestroyImmediate(image);
            }
            tiles.Apply();
            return Asset(tiles,"TerrainTiles.asset");
        }
        [MenuItem("Fogvale/Recreate world scene and materials")]
        public static void Setup()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var tiles=Tiles();
            var land=new Material(Shader.Find("Fogvale/Voxel"));
            land.SetTexture("_Tiles",tiles);
            var river=new Material(Shader.Find("Fogvale/Flow"));
            var ghost=new Material(Shader.Find("Fogvale/ProjectPreview"));
            var groundCover=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            groundCover.enableInstancing=true;
            groundCover.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"atlas.png"));
            groundCover.SetFloat("_Cull",0); groundCover.SetFloat("_Smoothness",0);
            groundCover.SetFloat("_AlphaClip",1); groundCover.SetFloat("_Cutoff",.42f);
            groundCover.EnableKeyword("_ALPHATEST_ON");
            groundCover.SetOverrideTag("RenderType","TransparentCutout");
            groundCover.renderQueue=(int)RenderQueue.AlphaTest;
            var outline=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            outline.SetColor("_BaseColor",new Color(1,.83f,.32f));


            var cam=new GameObject("RTS Camera",typeof(Camera)).GetComponent<Camera>();
            cam.tag="MainCamera"; cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.68f,.79f,.85f);
            cam.fieldOfView=46; cam.nearClipPlane=.18f; cam.farClipPlane=2300;
            cam.allowMSAA=true; cam.GetUniversalAdditionalCameraData().renderShadows=true;
            var sun=new GameObject("Sun",typeof(Light)).GetComponent<Light>();
            sun.type=LightType.Directional; sun.color=new Color(1,.948f,.85f);
            sun.intensity=1.16f; sun.shadows=LightShadows.Soft;
            sun.shadowStrength=.78f; sun.transform.rotation=Quaternion.Euler(48,-32,0);
            RenderSettings.sun=sun;
            var game=new GameObject("Fogvale",typeof(FogvaleGame)).GetComponent<FogvaleGame>();
            var so=new SerializedObject(game);
            so.FindProperty("mapCamera").objectReferenceValue=cam;
            so.FindProperty("terrain").objectReferenceValue=Asset(land,"Terrain.mat");
            so.FindProperty("water").objectReferenceValue=Asset(river,"Water.mat");
            so.FindProperty("outline").objectReferenceValue=Asset(outline,"Cursor.mat");
            so.FindProperty("cover").objectReferenceValue=Asset(groundCover,"GroundCover.mat");
            so.FindProperty("ghost").objectReferenceValue=Asset(ghost,"Preview.mat");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            PlayerSettings.companyName="Fogvale"; PlayerSettings.productName="FogvaleStrategy";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"com.fogvale.strategy");
            PlayerSettings.runInBackground=true;
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Fogvale/Build Windows")]
        public static void Build()
        {
            if(!File.Exists(ScenePath)||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvRecreate")>=0) Setup();
            bool field=Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildField")>=0;
            if(field) ProjectChecks.Verify();
            bool balance=field||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildBalance")>=0;
            bool timing=PlayerSettings.enableFrameTimingStats;
            try{
            if(balance)PlayerSettings.enableFrameTimingStats=true;
            var args=Environment.GetCommandLineArgs();
            int option=Array.IndexOf(args,"-fvArtBuild");
            string destination="Builds/Strategy";
            if(field&&option>=0){
                var name=args[option+1];
                if(!System.Text.RegularExpressions.Regex.IsMatch(name,"^[a-zA-Z0-9_-]+$"))throw new ArgumentException(name);
                destination="Builds/"+name;
                if(Directory.Exists(destination))throw new IOException("Preserve existing build "+destination);
            }
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{ScenePath},target=BuildTarget.StandaloneWindows64,
                locationPathName=field?destination+"/FogvaleStrategy.exe":balance?"Builds/Balance/FogvaleBalance.exe":
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildRules")>=0?"Builds/Rules/FogvaleRules.exe":
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildStability")>=0?"Builds/Stability/FogvaleStability.exe":
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildGarrison")>=0?"Builds/Garrison/FogvaleGarrison.exe":
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildCamps")>=0?"Builds/Camps/FogvaleCamps.exe":
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildRTS")>=0?"Builds/RTS/FogvaleRTS.exe":Array.IndexOf(Environment.GetCommandLineArgs(),"-fvBuildGarden")>=0?
                    "Builds/ArtLab/FogvaleArt.exe":"Builds/Windows/Fogvale.exe",options=BuildOptions.None
            });
            if(result.summary.result!=BuildResult.Succeeded) throw new Exception(result.summary.result.ToString());
            Debug.Log("Windows build complete: "+result.summary.totalSize+" bytes");
            }finally{if(balance)PlayerSettings.enableFrameTimingStats=timing;}
        }
    }
}
