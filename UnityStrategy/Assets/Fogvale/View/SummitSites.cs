using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Fogvale
{
    internal sealed partial class ArmyView
    {
        // Batch the original box primitives by finish, including both bridge rails.
        void BuildSites(SummitPlan field,Material terrain){
            float[] a=field.boxes;
            var batches=new Dictionary<int,List<CombineInstance>>();
            var cube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for(int i=0;i<a.Length;i+=11){
                int color=(int)a[i+10];
                if(!batches.TryGetValue(color,out var list))batches[color]=list=new List<CombineInstance>();
                var tr=Matrix4x4.TRS(new Vector3(a[i],a[i+1],a[i+2]),new Quaternion(a[i+3],a[i+4],a[i+5],a[i+6]),new Vector3(a[i+7],a[i+8],a[i+9]));
                list.Add(new CombineInstance{mesh=cube,transform=tr});
            }
            var tiles=(Texture2DArray)Shader.GetGlobalTexture("_DebrisTiles");
            var tones=new Dictionary<int,Texture2D>();
            Texture2D SurfaceTone(int index){
                if(tones.TryGetValue(index,out var tex))return tex;
                var colors=tiles.GetPixels32(index);
                float average=0;
                foreach(var p in colors)average+=p.r+p.g+p.b;
                average/=colors.Length;
                for(int i=0;i<colors.Length;i++){
                    var p=colors[i];byte g=(byte)Mathf.Clamp(219+((p.r+p.g+p.b)-average)*.63f,124,255);
                    colors[i]=new Color32(g,g,g,255);
                }
                tex=Own(new Texture2D(16,16,TextureFormat.RGBA32,true,false));
                tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;tex.SetPixels32(colors);tex.Apply(true,true);
                tones.Add(index,tex);return tex;
            }
            foreach(var set in batches){
                int c=set.Key;
                var mesh=Own(new Mesh{name="Station parts",indexFormat=IndexFormat.UInt32});
                mesh.CombineMeshes(set.Value.ToArray(),true,true);
                var mat=Own(new Material(terrain));
                var vertices=mesh.vertices;var normals=mesh.normals;var uv=new Vector2[vertices.Length];
                for(int i=0;i<uv.Length;i++){
                    var p=vertices[i];var n=normals[i];
                    uv[i]=new Vector2(Mathf.Abs(n.x)>.5f?p.z:p.x,Mathf.Abs(n.y)>.5f?p.z:p.y);
                }
                mesh.uv=uv;
                int tile=c==0x827e76?13:c==0x614032||c==0xa46a39||c==0x5d4433?12:14;
                mat.SetTexture("_BaseMap",SurfaceTone(tile));
                var tint=(Color)new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                tint*=1.14f;tint.a=1;mat.SetColor("_BaseColor",tint);
                mat.SetFloat("_Smoothness",.14f);
                var go=new GameObject("Station",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(root,false);
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
        }
    }
}
