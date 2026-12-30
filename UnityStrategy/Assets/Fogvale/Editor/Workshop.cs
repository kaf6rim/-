using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine.Rendering;
namespace Fogvale.Editor {
    // The plugin exports the triangles of the saved, re-opened Blockbench project.
    [ScriptedImporter(1,"fvmesh")]
    public sealed class Workshop : ScriptedImporter {
        const string Art="Assets/Fogvale/Art/Workshop/", Library="Assets/Fogvale/Resources/Workshop/";
        public override void OnImportAsset(AssetImportContext ctx) {
            using var input=new BinaryReader(File.OpenRead(ctx.assetPath));
            if(new string(input.ReadChars(4))!="FV02")throw new InvalidDataException(ctx.assetPath);
            var root=new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
            Vector3 Read()=>new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            // BB +Z is the nose. Mirroring X also converts the triangle winding to Unity.
            Vector3 Mirror(){var v=Read();v.x=-v.x;return v;}
            for(int j=input.ReadByte();j>0;j--){
                string id=new string(input.ReadChars(input.ReadByte()));
                var pivot=Mirror();
                int n=input.ReadInt32();
                if(n<=0||n%3!=0||n>1500000)throw new InvalidDataException(id);
                var mesh=new Mesh{name=id,indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                var p=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var ix=new int[n];
                for(int i=0;i<n;i++){
                    p[i]=Mirror();normal[i]=Mirror();uv[i]=new Vector2(input.ReadSingle(),input.ReadSingle());ix[i]=i;
                }
                mesh.vertices=p;mesh.normals=normal;mesh.uv=uv;mesh.triangles=ix;mesh.Optimize();
                ctx.AddObjectToAsset(id,mesh);
                var part=new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
                part.transform.SetParent(root.transform,false);part.transform.localPosition=pivot;
                part.GetComponent<MeshFilter>().sharedMesh=mesh;
            }
            if(input.BaseStream.Position!=input.BaseStream.Length)throw new InvalidDataException("Extra data");
            ctx.AddObjectToAsset("model",root);ctx.SetMainObject(root);
        }
        [MenuItem("Fogvale/Refresh Blockbench prefabs")]
        public static void Sync(){
            var texture=(TextureImporter)AssetImporter.GetAtPath(Art+"Enamel.png");
            texture.filterMode=FilterMode.Point;texture.mipmapEnabled=true;texture.wrapMode=TextureWrapMode.Clamp;
            texture.textureCompression=TextureImporterCompression.Uncompressed;texture.SaveAndReimport();
            if(!AssetDatabase.IsValidFolder(Library.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/Fogvale/Resources","Workshop");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Enamel.mat");
            if(!mat){
                mat=new Material(Shader.Find("Fogvale/Workshop"));
                AssetDatabase.CreateAsset(mat,Art+"Enamel.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Enamel.png"));EditorUtility.SetDirty(mat);
            foreach(string f in Directory.GetFiles(Art,"*.fvmesh")){
                string id=Path.GetFileNameWithoutExtension(f);
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+id+".fvmesh");
                if(!model)throw new InvalidDataException(f);
                var go=Instantiate(model);go.name=id;
                foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterial=mat;
                PrefabUtility.SaveAsPrefabAsset(go,Library+id+".prefab",out bool saved);
                DestroyImmediate(go);
                if(!saved)throw new InvalidDataException(id);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("WORKSHOP_SYNC "+Directory.GetFiles(Library,"*.prefab").Length);
        }
        public static void Check(){
            foreach(var t in TrialRules.Units){
                var id=t.Spec.Key;
                var rig=AssetDatabase.LoadAssetAtPath<GameObject>(Library+id+".prefab");
                if(!rig||!File.Exists(Art+id+".fvmesh"))throw new InvalidDataException(id);
                var names=rig.GetComponentsInChildren<MeshFilter>().Select(f=>f.name).ToArray();
                int people=id=="special"?3:id=="lancer"?2:1;
                if(t.Armor==Armor.Personnel)foreach(string group in new[]{"legleft","legright","arm","headcontrol"})
                    if(names.Count(n=>n.StartsWith(group))!=people)throw new InvalidDataException(id+" "+group);
                if(id=="airlift"||id=="spotter"){
                    if(names.Count(n=>n.StartsWith("propeller"))!=(id=="airlift"?4:2))throw new InvalidDataException(id+" propeller");
                }
                if(id=="dozer"||id=="tank")foreach(string group in new[]{"tread",id=="tank"?"turret":"blade"})
                    if(!names.Contains(group))throw new InvalidDataException(id+" "+group);
            }
            foreach(Facility type in Enum.GetValues(typeof(Facility)))for(int i=1;i<=3;i++){
                var id=type.ToString()+i;
                var go=AssetDatabase.LoadAssetAtPath<GameObject>(Library+id+".prefab");
                var b=go.transform.Find("body").GetComponent<MeshFilter>().sharedMesh.bounds;
                float r=TrialRules.Buildings[(int)type].Half+.5f;
                if(Mathf.Abs(b.center.x)+b.extents.x>r||Mathf.Abs(b.center.z)+b.extents.z>(type==Facility.Command?4:r)||
                   b.max.y+.18f>(type==Facility.MachineGun?2:9)||go.transform.childCount!=1)
                    throw new InvalidDataException("Lot overflow "+id+" "+b);
            }
            foreach(var shape in new[]{("city_forge",8,11,8),("city_hall",9,12,9),("city_library",12,12,9),("city_hq",9,8,9),
                ("ruin_house",7,5,4),("ruin_tank",3,5,2),("ruin_truck",3,5,2),("ruin_wall",5,1,2)}){
                for(int j=0;j<(shape.Item1=="ruin_tank"?1:2);j++){
                    string id=shape.Item1+(shape.Item1=="ruin_tank"?"":j.ToString());
                    var go=AssetDatabase.LoadAssetAtPath<GameObject>(Library+id+".prefab");
                    var b=go.transform.Find("body").GetComponent<MeshFilter>().sharedMesh.bounds;
                    if(Mathf.Abs(b.center.x)+b.extents.x>shape.Item2*.5f||Mathf.Abs(b.center.z)+b.extents.z>shape.Item3*.5f||
                       b.max.y>shape.Item4)throw new InvalidDataException("Scenery overflow "+id+" "+b);
                }
            }
            foreach(string key in new[]{"ruin_rubble0","ruin_rubble1","street_cellar","street_cover","street_curb","street_lamp","street_scatter"})
                if(!File.Exists(Art+key+".fvmesh"))throw new InvalidDataException("Missing street detail "+key);
            var files=Directory.GetFiles(Art,"*.fvmesh");
            if(Directory.GetFiles(Library,"*.prefab").Length!=files.Length)throw new InvalidDataException("Stale prefab in "+Library);
            foreach(string path in files){
                string id=Path.GetFileNameWithoutExtension(path);
                var go=AssetDatabase.LoadAssetAtPath<GameObject>(Library+id+".prefab");
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+id+".fvmesh");
                if(!model||!go||!go.transform.Find("body")||go.GetComponentInChildren<Collider>(true)||
                    go.GetComponentsInChildren<MeshFilter>().Any(f=>!f.sharedMesh||!f.GetComponent<Renderer>().sharedMaterial?.GetTexture("_BaseMap")))
                    throw new InvalidDataException("Broken workshop prefab "+id);
                if(go.transform.childCount!=model.transform.childCount)throw new InvalidDataException("Rig mismatch "+id);
                foreach(Transform joint in model.transform){
                    var match=go.transform.Find(joint.name);
                    if(!match||match.localPosition!=joint.localPosition||
                       match.GetComponent<MeshFilter>().sharedMesh!=joint.GetComponent<MeshFilter>().sharedMesh)
                        throw new InvalidDataException("Stale joint "+id+"/"+joint.name);
                }
            }
        }
        public static void Build(){
            Sync();
            ProjectSetup.Build();
        }
    }
}
