using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Fogvale
{
    // Local metres. B takes the centre in plan and the bottom elevation.
    // One indexed, flat-shaded mesh per type and tier, never a GameObject per brick.
    internal sealed partial class FortMesh
    {
        const int coal=0x242f37,steel=0x50616a,edge=0x94a3a2,ivory=0xede6c3,
            olive=0x72784a,moss=0x454f38,sage=0x9c9f71,khaki=0xb99c65,canvas=0xd3bb82,
            brick=0xa44230,red=0xe35532,yellow=0xffb132,wood=0x975d34,pine=0xd89b58,
            stone=0x878579,cement=0xb0afa1,glass=0x284858,sky=0x67c3d1,cyan=0x62f6ff,
            blue=0x326778,navy=0x223c4b,black=0x131d25;
        readonly List<Vector3> p=new(),n=new();
        readonly List<Color32> colors=new();
        readonly List<Vector4> uv=new();
        readonly List<int> indices=new();
        readonly int tier;
        internal FortMesh(int level){tier=level;}
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        static Quaternion Yaw(float degrees)=>Quaternion.Euler(0,degrees,0);
        void Face(Vector3 center,Vector3 u,Vector3 v,int tint){
            var normal=Vector3.Cross(u,v).normalized;
            int k=p.Count;
            float w=u.magnitude,h=v.magnitude;
            int finish=tint==cyan?4:tint==glass||tint==sky?3:tint==pine||tint==wood?2:
                tint==olive||tint==moss||tint==blue||tint==navy||tint==brick||tint==sage?1:0;
            var c=new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,(byte)finish);
            void Corner(float x,float y){
                p.Add(center+u*(x-.5f)+v*(y-.5f));n.Add(normal);
                uv.Add(new Vector4(x*w,y*h,w,h));colors.Add(c);
            }
            Corner(0,0);Corner(1,0);Corner(1,1);Corner(0,1);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }
        void Block(Vector3 center,Vector3 dim,Quaternion rot,int c){
            Vector3 x=rot*Vector3.right*dim.x,y=rot*Vector3.up*dim.y,z=rot*Vector3.forward*dim.z;
            Face(center+x*.5f,-z,y,c);Face(center-x*.5f,z,y,c);
            Face(center+y*.5f,x,-z,c);Face(center-y*.5f,x,z,c);
            Face(center+z*.5f,x,y,c);Face(center-z*.5f,-x,y,c);
        }
        void B(float x,float y,float z,float w,float h,float d,int c,float yaw=0)=>
            Block(P(x,y+h*.5f,z),P(w,h,d),Yaw(yaw),c);
        void Beam(Vector3 a,Vector3 b,float width,int c,float depth=0){
            var dir=b-a;
            var along=Abs(dir.normalized.y)>.999f?Quaternion.FromToRotation(Vector3.forward,dir):Quaternion.LookRotation(dir);
            Block((a+b)*.5f,P(width,depth>0?depth:width,dir.magnitude+.018f),along,c);
        }
        void Hoop(float x,float y,float z,float r,float width,float h,int c,int sides=12,int skip=0){
            for(int i=skip;i<sides-skip;i++){
                float a=(i+.5f)*360/sides;
                B(x+r*Sin(a*Deg2Rad),y,z+r*Cos(a*Deg2Rad),2*r*Tan(PI/sides)+.012f,h,width,c,a);
            }
        }
        void Drum(float x,float y,float z,float r,float h,int c){
            // Interlocking slabs form a stepped octagonal casting.
            B(x,y,z,2*r,h,1.12f*r,c);
            foreach(int s in new[]{-1,1}){
                B(x,y,z+s*r*.67f,1.62f*r,h,.22f*r,c);
                B(x,y,z+s*r*.89f,1.12f*r,h,.22f*r,c);
            }
        }
        void Crate(float x,float y,float z,float s=1){
            B(x,y,z,s,.86f*s,s,wood);
            foreach(int i in new[]{-1,1}){
                B(x+i*s*.35f,y,z,.105f*s,.9f*s,s*1.04f,pine);
                B(x,y+.13f*s,z+i*.508f*s,.97f*s,.09f*s,.035f,pine);
                B(x,y+.67f*s,z+i*.508f*s,.97f*s,.09f*s,.035f,pine);
            }
            Beam(P(x-.29f*s,y+.19f*s,z+.522f*s),P(x+.29f*s,y+.69f*s,z+.522f*s),s*.08f,pine);
            B(x,y+.865f*s,z,.36f*s,.012f,.27f*s,ivory);
        }
        void Vent(float x,float y,float z,float w){
            B(x,y,z,w,.29f,.78f,steel);
            for(int k=-2;k<=2;k++)B(x,y+.29f,z+k*.13f,w*.83f,.046f,.065f,coal);
        }
        void Pane(float x,float y,float z,float w,float h,int count,float yaw=0){
            void Panel(float dx,float dy,float dz,float a,float b,float d,int c){
                var v=P(x,y,z)+Yaw(yaw)*P(dx,dy,dz);
                B(v.x,v.y,v.z,a,b,d,c,yaw);
            }
            Panel(0,0,0,w+.12f,h+.12f,.11f,coal);
            for(int k=0;k<count;k++){
                float dx=w*((k+.5f)/count-.5f);
                Panel(dx,.06f,.06f,w/count-.07f,h,.04f,glass);
                Panel(dx,h*.67f,.09f,w/count-.085f,h*.29f,.03f,sky);
            }
            Panel(0,-.06f,.05f,w+.21f,.11f,.21f,edge);
        }
        void Door(float x,float z,int c){
            B(x,0,z,1.51f,2.26f,.16f,coal);
            B(x,.06f,z+.09f,1.23f,2.03f,.075f,c);
            B(x,1.42f,z+.14f,.87f,.36f,.05f,glass);
            B(x+.39f,.98f,z+.15f,.17f,.12f,.14f,ivory);
            B(x,2.24f,z+.08f,1.77f,.13f,.48f,steel);
        }
        void Rails(float x,float y,float z,float w,int c){
            for(int i=-1;i<=1;i++)B(x+i*(w-.09f)*.5f,y,z,.09f,.77f,.09f,c);
            B(x,y+.76f,z,w,.09f,.09f,c);
            B(x,y+.36f,z,w,.06f,.06f,c);
        }
        void Stripes(float x,float y,float z,int count){
            B(x,y,z,count*.4f,.32f,.14f,coal);
            for(int i=0;i<count;i++)Block(P(x+(i-(count-1)*.5f)*.4f,y+.16f,z+.08f),P(.18f,.34f,.035f),Quaternion.Euler(0,0,-31),yellow);
        }
        internal Mesh Build(Facility type){
            switch(type){
                case Facility.Command:Command();break;
                case Facility.Quarters:Quarters();break;
                case Facility.Arsenal:Arsenal();break;
                case Facility.Extractor:Extractor();break;
                case Facility.Depot:Depot();break;
                case Facility.Flak:Flak();break;
                case Facility.Battery:Battery();break;
                case Facility.Shield:Shield();break;
                case Facility.MachineGun:Nest();break;
                case Facility.Watch:Lookout();break;
            }
            return Bake(type+" / "+tier);
        }
        internal Mesh Bake(string name){
            var mesh=new Mesh{name=name};
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
