using System.Collections.Generic;
using UnityEngine;

namespace Fogvale
{
    // Two crossed faces per plant. World-aligned patches stay continuous across chunks.
    sealed class GroundCover
    {
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>(),stems=new List<Vector2>();
        readonly List<int> indices=new List<int>();
        byte[] plants;
        public Passage Lots;
        public Engagement Battle;
        public void SetPlants(VoxelWorld world,Landscape scene){
            if(scene==null){plants=null;return;}
            plants=new byte[world.Size*world.Size];
            foreach(var p in scene.Objects){
                int k=(p.Z-world.MinXZ)*world.Size+p.X-world.MinXZ;
                if(p.Small)plants[k]=p.Model switch{"bush"=>1,"reeds"=>2,"tuft"=>3,_=>4};
                else if(p.Tree==null){
                    for(int b=p.Z-3;b<=p.Z+3;b++)for(int a=p.X-3;a<=p.X+3;a++)
                        if(world.Inside(a,b))plants[(b-world.MinXZ)*world.Size+a-world.MinXZ]=4;
                }
            }
            foreach(var f in scene.Facilities){
                var b=f.Lot;
                for(int j=(int)(b.Z-b.HalfZ)-1;j<=b.Z+b.HalfZ+1;j++)
                for(int i=(int)(b.X-b.HalfX)-1;i<=b.X+b.HalfX+1;i++)
                    if(world.Inside(i,j))plants[(j-world.MinXZ)*world.Size+i-world.MinXZ]=4;
            }
        }
        static float Hash(int x,int z,int seed){
            unchecked {
                uint v=(uint)(x*374761393+z*668265263+seed*69069);
                v=(v^(v>>13))*1274126177u;return ((v^(v>>16))&65535)/65536f;
            }
        }
        static float Patch(float x,float z,int seed){
            int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);
            float u=Mathf.SmoothStep(0,1,x-i),v=Mathf.SmoothStep(0,1,z-j);
            return Mathf.Lerp(Mathf.Lerp(Hash(i,j,seed),Hash(i+1,j,seed),u),
                Mathf.Lerp(Hash(i,j+1,seed),Hash(i+1,j+1,seed),u),v);
        }
        void Plant(Vector3 p,int layer,float h,float width,float a){
            Vector3 u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(width*.5f);
            var up=Vector3.up*h;
            for(int i=0;i<2;i++){
                int b=points.Count;
                points.Add(p-u);points.Add(p+u);points.Add(p+u+up);points.Add(p-u+up);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                for(int j=0;j<4;j++)stems.Add(new Vector2(j>=2?h:0,layer));
                indices.Add(b);indices.Add(b+1);indices.Add(b+2);indices.Add(b);indices.Add(b+2);indices.Add(b+3);
                u=new Vector3(-u.z,0,u.x);
            }
        }
        public Mesh Build(VoxelWorld w,int id,byte[] roads){
            points.Clear();uv.Clear();stems.Clear();indices.Clear();
            int n=VoxelWorld.ChunkSize,seed=w.LandscapeSeed;
            int x0=w.MinXZ+id%w.Across*n,z0=w.MinXZ+id/w.Across*n;
            for(int z=z0;z<z0+n;z++)for(int x=x0;x<x0+n;x++){
                var c=w.Original(x,z);
                bool shore=c.Skin==Block.Sand;
                if(!shore&&c.Skin!=Block.Grass&&c.Skin!=Block.Moss&&c.Skin!=Block.Podzol&&c.Skin!=Block.CoarseDirt)continue;
                if(roads!=null&&roads[(z-w.MinXZ)*w.Size+x-w.MinXZ]>42||
                    !w.SurfaceIntact(x,z)||w.SolidAt(x,c.Base+.04,z)||w.WaterTop(x,z)>c.Base+.02)continue;
                int mark=plants?[(z-w.MinXZ)*w.Size+x-w.MinXZ]??0;
                if(mark==4||Lots!=null&&(Battle==null||ReconDisplay.Mode==0&&Battle.Visible(Battle.Active,x,z))&&Lots.Protected(x,z))continue;
                float wood=c.Forest/255f;
                float clump=.64f*Patch(x*.082f,z*.082f,seed+301)+.36f*Patch(x*.26f,z*.26f,seed+883);
                float rich=Mathf.SmoothStep(0,1,Mathf.Clamp01((clump-.24f)*2.1f));
                float chance=shore?.11f+.42f*rich:.24f+.72f*rich;
                if(Hash(x,z,seed+97)>chance&&c.Cover==Cover.None&&mark==0)continue;
                float group=Patch(x*.141f,z*.141f,seed+651);
                bool lush=wood>.48f||c.Skin==Block.Podzol;
                float species=Hash(x,z,seed+841);
                int count=rich>.58f&&Hash(x,z,seed+417)<.53f?2:1;
                for(int j=0;j<count;j++){
                    float h=Hash(x,z,seed+j*19+71),v=Hash(x,z,seed+j*71+43);
                    int tile=h<.18?0:h<.51?1:h<.83?2:h<.93?3:4;
                    float size=(.31f+v*.41f+rich*.23f);
                    if(mark==1&&j==0){tile=18;size=.64f+.45f*v;}
                    else if(shore||mark==2){tile=7;size*=1.36f;}
                    else if(lush&&species<.59f){tile=8+(int)(v*3);size*=1.28f;}
                    else if(group<.22f&&species<.33f){tile=5+(int)(h*2);size*=.78f;}
                    else if(j==0&&(group>.64f&&species<.44f||species<.034f||(int)c.Cover>=(int)Cover.Dandelion)){
                        tile=12+(int)(6*Patch(x*.079f,z*.079f,seed+43));
                        if(species<.08f)tile=12+(int)(h*6);
                        size=.55f+.38f*h;
                    }else if(rich>.61f&&species>.8f){tile=11;size=1.05f+.46f*h;}
                    var p=new Vector3(x+(.5f-h)*.81f,c.Base-.012f,z+(v-.5f)*.84f);
                    Plant(p,tile,size,size*(.89f+.32f*species),h*5+v);
                    if(tile==18)Plant(p+new Vector3(.26f,0,.16f),18,size*.74f,size*.92f,h*5+v+.84f);
                }
            }
            if(points.Count==0)return null;
            var mesh=new Mesh{name="Meadow clumps"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetUVs(1,stems);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);return mesh;
        }
    }
}
