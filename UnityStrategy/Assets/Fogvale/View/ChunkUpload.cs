using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    // Geometry extraction can run on workers. Only the main thread owns Mesh
    // objects. The Burst job writes directly into Unity's vertex/index buffers.
    static class ChunkUpload
    {
        struct Vertex
        {
            public Vector3 position,normal,uv;
            public Vertex(Vector3 p,Vector3 n,float u,float v,float tile){
                position=p; normal=n; uv=new Vector3(u,v,tile);
            }
        }
        [BurstCompile]
        struct WriteMesh : IJob
        {
            [ReadOnly] public NativeArray<Quad> quads;
            public Mesh.MeshData mesh;
            public void Execute()
            {
                var vertices=mesh.GetVertexData<Vertex>();
                var indices=mesh.GetIndexData<uint>();
                for(int i=0;i<quads.Length;i++){
                    var q=quads[i];
                    bool flat=q.Face==Face.Up||q.Face==Face.Down;
                    bool side=q.Face==Face.West||q.Face==Face.East;
                    var p=new Vector3(q.X-.5f,q.Y,q.Z-.5f);
                    if(q.Face==Face.East) p.x++;
                    if(q.Face==Face.North) p.z++;
                    Vector3 u=side?Vector3.forward:Vector3.right;
                    Vector3 v=flat?Vector3.forward:Vector3.up;
                    bool invert=q.Face==Face.Up||q.Face==Face.East||q.Face==Face.South;
                    var normal=invert?Vector3.Cross(v,u):Vector3.Cross(u,v);
                    u*=q.W; v*=q.H;
                    int a=i*4;
                    vertices[a]=new Vertex(p,normal,0,0,q.Tile);
                    vertices[a+1]=new Vertex(p+u,normal,q.W,0,q.Tile);
                    vertices[a+2]=new Vertex(p+u+v,normal,q.W,q.H,q.Tile);
                    vertices[a+3]=new Vertex(p+v,normal,0,q.H,q.Tile);
                    uint first=(uint)a,b=first+(invert?3u:1u),d=first+(invert?1u:3u);
                    int k=i*6;
                    indices[k]=first; indices[k+1]=b; indices[k+2]=first+2;
                    indices[k+3]=first; indices[k+4]=first+2; indices[k+5]=d;
                }
            }
        }
        static readonly VertexAttributeDescriptor[] layout={
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,3)
        };
        public static Mesh Create(List<Quad> quads)
        {
            if(quads.Count==0) return null;
            var target=new Mesh { name="Terrain patch" };
            var data=Mesh.AllocateWritableMeshData(1);
            var buffer=data[0];
            buffer.SetVertexBufferParams(quads.Count*4,layout);
            buffer.SetIndexBufferParams(quads.Count*6,IndexFormat.UInt32);
            using(var source=new NativeArray<Quad>(quads.ToArray(),Allocator.TempJob)){
                new WriteMesh{quads=source,mesh=buffer}.Run();
            }
            buffer.subMeshCount=1;
            buffer.SetSubMesh(0,new SubMeshDescriptor(0,quads.Count*6),MeshUpdateFlags.DontValidateIndices);
            Mesh.ApplyAndDisposeWritableMeshData(data,target,MeshUpdateFlags.DontValidateIndices);
            target.RecalculateBounds();
            target.UploadMeshData(true);
            return target;
        }
    }
}
