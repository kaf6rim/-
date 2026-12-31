using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Fogvale.Editor {
    // Uses the existing FV02 importer. Never reserializes the 69 Workshop rigs.
    internal static class ValleyStudio {
        const string Art="Assets/Fogvale/Art/Valley/", Library="Assets/Fogvale/Resources/Valley/";
        // Synchronization and the read-only build check must cover the same variants.
        static void VisitModels(Action<string,float,float,float> visit){
            foreach(var species in new[]{"oak","birch","pine","spruce","willow"})
                for(int i=0;i<3;i++)foreach(string lod in new[]{"","L"})visit(species+i+lod,13,12,13);
            visit("breach",11,10,7);visit("tenement",11,12,7);visit("tower",5,12,5);
            visit("pump",9,9,7);visit("cottage",8,6,5);visit("battery",7,3,7);
            visit("mill",11,7,7);visit("arcade",11,8,7);visit("barn",8,5,5);
            visit("fountain",5,3,5);visit("yard",5,1,3);
        }
        static Mesh ReadBody(GameObject root,string path,Material expected=null){
            var body=root?root.transform.Find("body"):null;
            if(!body||root.transform.childCount!=1||root.GetComponentInChildren<Collider>(true))
                throw new InvalidDataException("Valley requires one body without colliders: "+path);
            var filter=body.GetComponent<MeshFilter>();
            var renderer=body.GetComponent<MeshRenderer>();
            if(!filter||!filter.sharedMesh||!renderer||(expected&&renderer.sharedMaterial!=expected))
                throw new InvalidDataException("Invalid Valley mesh or material: "+path);
            return filter.sharedMesh;
        }
        static GameObject LoadSource(string id,float width,float height,float depth,out Mesh mesh){
            string path=Art+id+".fvmesh";
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            mesh=ReadBody(model,path);
            var b=mesh.bounds;
            if(Mathf.Abs(b.center.x)+b.extents.x>width*.5f||Mathf.Abs(b.center.z)+b.extents.z>depth*.5f||b.max.y>height+.01f||b.min.y>.01f)
                throw new InvalidDataException("Valley envelope "+id+" "+b);
            return model;
        }
        // Resources.Load paths are not serialized in World.unity. Never refresh
        // or overwrite the artist's assets as a side effect of validating them.
        internal static void Check(){
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Enamel.png");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Valley.mat");
            if(!texture||!mat||!mat.shader||mat.shader.name!="Fogvale/Workshop"||
               mat.GetTexture("_BaseMap")!=texture||mat.GetFloat("_Relic")!=1)
                throw new InvalidDataException("Invalid Valley material or atlas: "+Art);
            VisitModels((name,width,height,depth)=>{
                string id="valley_"+name,path=Library+id+".prefab";
                LoadSource(id,width,height,depth,out var mesh);
                var rig=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(ReadBody(rig,path,mat)!=mesh)throw new InvalidDataException("Mismatched Valley mesh: "+path);
            });
        }
        [MenuItem("Fogvale/Refresh Valley scenery")]
        public static void Sync(){
            var texture=(TextureImporter)AssetImporter.GetAtPath(Art+"Enamel.png");
            texture.filterMode=FilterMode.Point;texture.mipmapEnabled=true;texture.wrapMode=TextureWrapMode.Clamp;
            texture.textureCompression=TextureImporterCompression.Uncompressed;texture.SaveAndReimport();
            if(!AssetDatabase.IsValidFolder(Library.TrimEnd('/')))AssetDatabase.CreateFolder("Assets/Fogvale/Resources","Valley");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"Valley.mat");
            if(!mat){
                mat=new Material(Shader.Find("Fogvale/Workshop"));
                AssetDatabase.CreateAsset(mat,Art+"Valley.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Enamel.png"));
            mat.SetFloat("_Relic",1);EditorUtility.SetDirty(mat);
            void Save(string id,float width,float height,float depth){
                id="valley_"+id;
                var model=LoadSource(id,width,height,depth,out var mesh);
                var go=UnityEngine.Object.Instantiate(model);
                try{
                    go.name=id;
                    go.GetComponentInChildren<MeshRenderer>().sharedMaterial=mat;
                    PrefabUtility.SaveAsPrefabAsset(go,Library+id+".prefab",out bool saved);
                    if(!saved)throw new InvalidDataException(id);
                    var rig=AssetDatabase.LoadAssetAtPath<GameObject>(Library+id+".prefab");
                    if(ReadBody(rig,Library+id+".prefab",mat)!=mesh)throw new InvalidDataException("Bad prefab "+id);
                }finally{UnityEngine.Object.DestroyImmediate(go);}
            }
            VisitModels(Save);
            AssetDatabase.SaveAssets();
            Debug.Log("VALLEY_SYNC "+Directory.GetFiles(Library,"valley_*.prefab").Length);
        }
    }
}
