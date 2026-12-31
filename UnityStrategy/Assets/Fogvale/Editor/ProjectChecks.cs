using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fogvale.Editor {
    // Fail the build before shipping a world with broken serialized links.
    public static class ProjectChecks {
        [MenuItem("Fogvale/Validate saved world")]
        public static void Verify() {
            const string scenePath="Assets/Scenes/World.unity";
            var loaded=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
            if (loaded.isLoaded && loaded.isDirty)
                throw new InvalidOperationException("Save the edited scene before validation.");
            bool transient=!loaded.isLoaded;
            var scene=transient?EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive):loaded;
            try {
                Workshop.Check();
                ValleyStudio.Check();
                var roots=scene.GetRootGameObjects();
                var games=roots.SelectMany(go=>go.GetComponentsInChildren<FogvaleGame>(true)).ToArray();
                if(games.Length!=1) throw new InvalidDataException("Expected one FogvaleGame");
                var game=new SerializedObject(games[0]);
                foreach(var name in new[]{"mapCamera","terrain","water","outline","cover","ghost"})
                    if(game.FindProperty(name)?.objectReferenceValue==null)
                        throw new InvalidDataException("Missing serialized "+name);
                foreach(var go in roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)))
                    if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go.gameObject)!=0)
                        throw new InvalidDataException("Missing script on "+go.name);
                foreach(var file in Directory.GetFiles("Assets","*.mat",SearchOption.AllDirectories)){
                    var m=AssetDatabase.LoadAssetAtPath<Material>(file.Replace('\\','/'));
                    if(!m||!m.shader||m.shader.name=="Hidden/InternalErrorShader"||ShaderUtil.ShaderHasError(m.shader))
                        throw new InvalidDataException("Missing or invalid shader "+file);
                }
                foreach(var f in new[]{"units.bin","villager.b3d","villager.glb","personnel.engineer.png"})
                    if(!File.Exists("Assets/StreamingAssets/Units/"+f)) throw new FileNotFoundException("Restore local input",f);
                Debug.Log("FOGVALE_LINKS_OK world="+typeof(VoxelWorld).Assembly.GetName().Name+
                    " client="+typeof(FogvaleGame).Assembly.GetName().Name+" dependencies="+AssetDatabase.GetDependencies(scenePath,true).Length);
            }finally { if(transient) EditorSceneManager.CloseScene(scene,true); }
        }
    }
}
