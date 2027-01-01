using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    // A shared builder for the true top/bottom planes, including previews.
    // Vertices are in world coordinates. Chunks retain ownership of the meshes.
    public class SurfaceMesh
    {
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<Vector3> uv=new List<Vector3>();
        readonly List<int> indices=new List<int>();
        protected void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 ta,Vector3 tb,Vector3 tc,Vector3 td)
        {
            int first=positions.Count;
            positions.Add(a); positions.Add(b); positions.Add(c); positions.Add(d);
            uv.Add(ta); uv.Add(tb); uv.Add(tc); uv.Add(td);
            indices.Add(first); indices.Add(first+1); indices.Add(first+2);
            indices.Add(first); indices.Add(first+2); indices.Add(first+3);
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float tile)
        {
            Quad(a,b,c,d,new Vector3(0,0,tile),new Vector3(0,1,tile),new Vector3(1,1,tile),new Vector3(1,0,tile));
        }
        public void Add(GridPoint p,Piece value,bool preview=false)
        {
            Vector3 Point(float x,float z,bool top){
                double y=top?value.Top(p.Y,x,z):value.Bottom(p.Y,x,z);
                // Separate coplanar abutments from the natural bank in the rasterizer.
                return new Vector3(p.X+x,(float)y+(preview?0:.004f),p.Z+z);
            }
            var a=Point(-.5f,-.5f,true); var b=Point(-.5f,.5f,true);
            var c=Point(.5f,.5f,true); var d=Point(.5f,-.5f,true);
            var e=Point(-.5f,-.5f,false); var f=Point(-.5f,.5f,false);
            var g=Point(.5f,.5f,false); var h=Point(.5f,-.5f,false);
            float tile=(int)value.Material;
            Face(a,b,c,d,tile); Face(h,g,f,e,tile);
            Face(e,f,b,a,tile); Face(f,g,c,b,tile);
            Face(g,h,d,c,tile); Face(h,e,a,d,tile);
        }
        public Mesh Finish(string label)
        {
            if(positions.Count==0) return null;
            var result=new Mesh{name=label};
            if(positions.Count>65535) result.indexFormat=IndexFormat.UInt32;
            result.SetVertices(positions); result.SetUVs(0,uv);
            result.SetTriangles(indices,0); result.RecalculateNormals();
            result.UploadMeshData(true);
            positions.Clear(); uv.Clear(); indices.Clear();
            return result;
        }
        public Mesh Structures(VoxelWorld world,int id)
        {
            if(!world.Edited(id)) return null;
            int n=VoxelWorld.ChunkSize;
            int x0=world.MinXZ+id%world.Across*n,z0=world.MinXZ+id/world.Across*n;
            for(int z=z0;z<z0+n;z++) for(int x=x0;x<x0+n;x++){
                if(!world.HasEdits(x,z)) continue;
                foreach(var (row,b) in world.Shapes(x,z)){
                    Add(new GridPoint(x,row,z),b);
                }
            }
            return Finish("Structures");
        }
    }
}
