using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fogvale
{
    // A shared builder for the true top/bottom planes, including previews.
    // Vertices are in world coordinates. Chunks retain ownership of the meshes.
    internal class SurfaceMesh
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
                    var at=new GridPoint(x,row,z);
                    Add(at,b);
                    if(b.Kind==ProjectKind.Bridge&&b.Role==Part.Deck&&world.CableEdges.TryGetValue(at,out var cable))
                        Rigging(at,b,cable.length,cable.offset,cable.side);
                }
            }
            return Finish("Structures");
        }
        // Each span owns only the cable over that slab. The chunk rebuild on
        // destruction removes both its floor and the corresponding hanger.
        void Rigging(GridPoint p,Piece b,int length,int offset,int side){
            var along=b.AlongX?Vector3.right:Vector3.forward;
            var outer=(b.AlongX?Vector3.forward:Vector3.right)*side;
            var origin=new Vector3(p.X,0,p.Z)+outer*.41f;
            Vector3 Top(float x)=>origin+along*x+Vector3.up*Mathf.Lerp((float)b.Low,(float)b.High,x+.5f);
            float Cable(float x){
                float t=2*(offset+x)/length-1;
                return 1.06f+Mathf.Min(5.6f,length*.12f)*t*t;
            }
            void Beam(Vector3 a,Vector3 c,float radius,Block material){
                var u=outer*radius;
                var v=Vector3.Cross((c-a).normalized,outer)*radius;
                float tile=(int)material;
                Face(a-u-v,a+u-v,c+u-v,c-u-v,tile);
                Face(a+u+v,a-u+v,c-u+v,c+u+v,tile);
                Face(a-u+v,a-u-v,c-u-v,c-u+v,tile);
                Face(a+u-v,a+u+v,c+u+v,c+u-v,tile);
                Face(c-u-v,c+u-v,c+u+v,c-u+v,tile);
            }
            var left=Top(-.5f);var right=Top(.5f);
            Beam(left-Vector3.up*.17f,right-Vector3.up*.17f,.17f,Block.Wood);
            Beam(left+Vector3.up*Cable(-.5f),right+Vector3.up*Cable(.5f),.08f,Block.Iron);
            bool anchor=offset==0||offset==length;
            if(anchor||offset%3==0)Beam(Top(0),Top(0)+Vector3.up*(Cable(0)+(anchor?.45f:0)),
                anchor?.22f:.065f,anchor?Block.Wood:Block.Iron);
        }
    }
}
