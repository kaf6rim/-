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
        static int Ridges(Quad q)=>q.Tile==ChunkMesher.Bed+1?q.H:
            q.Tile==ChunkMesher.Bed||q.Tile==ChunkMesher.Bed+2?q.W:0;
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
            static void FaceAt(NativeArray<Vertex> v,NativeArray<uint> idx,ref int count,
                Vector3 p,Vector3 x,Vector3 y,Vector3 normal,bool invert,int tile,int width=1,int height=1){
                int a=count*4,k=count*6;
                count++;
                v[a]=new Vertex(p,normal,0,0,tile);
                v[a+1]=new Vertex(p+x,normal,width,0,tile);
                v[a+2]=new Vertex(p+x+y,normal,width,height,tile);
                v[a+3]=new Vertex(p+y,normal,0,height,tile);
                uint first=(uint)a,b=first+(invert?3u:1u),d=first+(invert?1u:3u);
                idx[k]=first;idx[k+1]=b;idx[k+2]=first+2;
                idx[k+3]=first;idx[k+4]=first+2;idx[k+5]=d;
            }
            public void Execute()
            {
                var vertices=mesh.GetVertexData<Vertex>();
                var indices=mesh.GetIndexData<uint>();
                int count=0;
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
                    FaceAt(vertices,indices,ref count,p,u,v,normal,invert,q.Tile,q.W,q.H);
                    // Shallow, continuous soil ridges in the terrain batch.
                    // Caps stop at cut voxels. They never enter the height map.
                    int rows=Ridges(q);
                    for(int j=0;j<rows;j++){
                        bool east=q.Tile==ChunkMesher.Bed+1;
                        var corner=p+(east?Vector3.forward:Vector3.right)*(j+.18f);
                        var dx=east?u:Vector3.right*.64f;
                        var dz=east?Vector3.forward*.64f:v;
                        var lip=Vector3.up*.055f;
                        FaceAt(vertices,indices,ref count,corner+lip,dx,dz,Vector3.up,true,q.Tile);
                        FaceAt(vertices,indices,ref count,corner,dx,lip,Vector3.back,true,q.Tile);
                        FaceAt(vertices,indices,ref count,corner+dz,dx,lip,Vector3.forward,false,q.Tile);
                        FaceAt(vertices,indices,ref count,corner,dz,lip,Vector3.left,false,q.Tile);
                        FaceAt(vertices,indices,ref count,corner+dx,dz,lip,Vector3.right,true,q.Tile);
                    }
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
            int faces=quads.Count;
            foreach(var q in quads)faces+=5*Ridges(q);
            buffer.SetVertexBufferParams(faces*4,layout);
            buffer.SetIndexBufferParams(faces*6,IndexFormat.UInt32);
            using(var source=new NativeArray<Quad>(quads.ToArray(),Allocator.TempJob)){
                new WriteMesh{quads=source,mesh=buffer}.Run();
            }
            buffer.subMeshCount=1;
            buffer.SetSubMesh(0,new SubMeshDescriptor(0,faces*6),MeshUpdateFlags.DontValidateIndices);
            Mesh.ApplyAndDisposeWritableMeshData(data,target,MeshUpdateFlags.DontValidateIndices);
            target.RecalculateBounds();
            target.UploadMeshData(true);
            return target;
        }
    }
}
