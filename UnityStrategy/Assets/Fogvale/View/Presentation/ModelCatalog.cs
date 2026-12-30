using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Fogvale
{
        internal sealed class ModelPart {public string Name;public Vector3 Pivot;public Mesh Mesh;public Material Material;}
    // Model import never reads simulation state. Runtime objects belong to the caller's lifetime.
    internal static class ModelCatalog {
        static int Finish(string key,string name,string map,string color){
            if(name=="tread")return 8;
            if(map=="personnel.engineer")return 1;
            if(map=="vehicle.scout")return 2;
            if(map=="air")return 3;
            if(map=="woodland")return key=="apc"?10:0;
            return color switch{"395460"=>5,"3b4041"=>6,"858783"=>7,"c59144"=>9,_=>4};
        }
        internal static void Import(Material template,Dictionary<string,List<ModelPart>> models,List<Object> owned){
            T Own<T>(T asset) where T:Object{owned.Add(asset);return asset;}
            string dir=Path.Combine(Application.streamingAssetsPath,"Units");
            using var f=new BinaryReader(File.OpenRead(Path.Combine(dir,"units.bin")));
            string Name()=>Encoding.UTF8.GetString(f.ReadBytes(f.ReadInt32()));
            Vector3 Point()=>new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
            var paints=new Dictionary<string,Material>();
            var maps=new Dictionary<string,Texture2D>();
            if(f.ReadInt32()!=0x464734)throw new InvalidDataException("Run node tools/unity/units.mjs");
            Shader gear=Resources.Load<Shader>("Equipment");
            if(gear==null||!gear.isSupported)throw new InvalidOperationException("Equipment shader unavailable");
            for(int m=f.ReadInt32();m>0;m--){
                string key=Name();
                var list=models[key]=new List<ModelPart>();
                for(int count=f.ReadInt32();count>0;count--){
                    string name=Name(),map=Name(),color=Name();
                    if(!maps.TryGetValue(map,out var image)){
                        image=Own(new Texture2D(2,2,TextureFormat.RGBA32,map!="vehicle.scout"));
                        if(!image.LoadImage(File.ReadAllBytes(Path.Combine(dir,map+".png")),true))throw new InvalidDataException(map);
                        image.filterMode=map=="vehicle.scout"||map=="personnel.engineer"?FilterMode.Point:FilterMode.Trilinear;
                        image.wrapMode=map.Contains(".")?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
                        maps.Add(map,image);
                    }
                    int kind=Finish(key,name,map,color);
                    string id=map+color+"/"+kind;
                    if(!paints.TryGetValue(id,out var paint)){
                        paint=Own(map=="world.atlas"?new Material(template):new Material(gear));
                        paint.name=id;
                        paint.SetFloat("_Cull",template.GetFloat("_Cull"));
                        if(map!="world.atlas")paint.SetFloat("_Metallic",kind);
                        paint.SetTexture("_BaseMap",image);
                        ColorUtility.TryParseHtmlString("#"+color,out var tint);
                        paint.SetColor("_BaseColor",tint);
                        paints.Add(id,paint);
                    }
                    var pivot=Point();int n=f.ReadInt32();
                    var vertices=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];var indices=new int[n];var panel=new Vector4[n];
                    for(int i=0;i<n;i++){
                        vertices[i]=Point();normals[i]=Point();uv[i]=new Vector2(f.ReadSingle(),f.ReadSingle());indices[i]=i;
                        panel[i]=new Vector4(f.ReadSingle(),f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
                    }
                    var mesh=Own(new Mesh{name=key+"."+name,indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16});
                    mesh.vertices=vertices;mesh.normals=normals;mesh.uv=uv;if(map!="world.atlas")mesh.SetUVs(1,panel);mesh.triangles=indices;mesh.UploadMeshData(true);
                    list.Add(new ModelPart{Name=name,Mesh=mesh,Material=paint,Pivot=pivot});
                }
            }
            var finish=Own(new Texture2D(2,2,TextureFormat.RGBA32,true,true));
            if(!finish.LoadImage(File.ReadAllBytes(Path.Combine(dir,"finish.png")),true))throw new InvalidDataException("finish");
            finish.filterMode=FilterMode.Trilinear;
            Shader.SetGlobalTexture("_Finish",finish);
            Shader.SetGlobalTexture("_Pattern",maps["woodland"]);
        }
        internal static GameObject WorkshopModel(string key){
            var source=Resources.Load<GameObject>("Workshop/"+key);
            if(!source)throw new InvalidOperationException("Missing Workshop prefab "+key);
            return source;
        }
        internal static List<ModelPart> ArtParts(GameObject prefab){
            var parts=new List<ModelPart>();
            foreach(Transform child in prefab.transform)
                parts.Add(new ModelPart{Name=child.name,Pivot=child.localPosition,Mesh=child.GetComponent<MeshFilter>().sharedMesh,
                    Material=child.GetComponent<MeshRenderer>().sharedMaterial});
            return parts;
        }
    }
}
