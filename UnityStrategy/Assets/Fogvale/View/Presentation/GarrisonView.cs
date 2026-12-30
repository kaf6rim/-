using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        internal Mesh Footing(Compound site,VoxelWorld w){
            var b=site.Lot;
            int x=(int)b.X,z=(int)b.Z,r=(int)b.HalfX,s=(int)b.HalfZ;
            float width=(float)b.HalfX*2-.09f,depth=(float)b.HalfZ*2-.09f;
            bool round=site.Type==Facility.Shield||site.Type==Facility.Flak||site.Type==Facility.Battery;
            if(round){
                B(0,-.26f,0,width,.26f,depth-2,stone);
                for(int k=-1;k<=1;k+=2)B(0,-.26f,k*(depth*.5f-.5f),width-2,.26f,1,stone);
            }else{
                B(0,-.26f,0,width,.26f,depth,stone);
                // Drain grilles and painted loading limits stay inside the lot.
                int dir=site.Gate.I==x?0:site.Gate.I>x?1:-1;
                var q=Yaw(site.Turns*90);
                float side=(dir==0?depth:width)*.5f;
                float front=(dir==0?width:depth)*.5f;
                for(int k=-1;k<=1;k+=2){
                    var mark=q*P(k*(front-.58f),.012f,side-.38f);
                    Block(mark,P(.95f,.022f,.12f),q,ivory);
                    Block(mark+q*P(k*.41f,0,-.45f),P(.12f,.018f,.84f),q,ivory);
                    var grate=q*P(k*(front-.26f),.01f,-.78f);
                    Block(grate,P(.29f,.02f,1.48f),q,coal);
                    for(int m=-3;m<=3;m++)Block(grate+q*P(0,.02f,m*.19f),P(.29f,.025f,.07f),q,steel);
                }
            }
            // A skirt follows the original columns. Never change the height field.
            for(int j=-s;j<=s;j++)for(int i=-r;i<=r;i++){
                if(Mathf.Abs(i)<r&&Mathf.Abs(j)<s)continue;
                if(round&&Mathf.Abs(i)==r&&Mathf.Abs(j)==s)continue;
                float h=(float)(b.Bottom-w.Top(x+i,z+j));
                if(h<=0)continue;
                B(i,-h-.36f,j,1,h+.12f,1,(i+j)%3==0?steel:stone);
            }
            return Bake("Ground supports");
        }
        internal Mesh Screen(){
            int step=48,rows=16;
            for(int j=0;j<=rows;j++)for(int k=0;k<=step;k++){
                float v=j*Mathf.PI/(2*rows),a=k*2*Mathf.PI/step;
                p.Add(P(Mathf.Cos(a)*Mathf.Cos(v),Mathf.Sin(v),Mathf.Sin(a)*Mathf.Cos(v)));
                if(j==0||k==0)continue;
                int b=p.Count-1;
                indices.Add(b-step-2);indices.Add(b-1);indices.Add(b);
                indices.Add(b-step-2);indices.Add(b);indices.Add(b-step-1);
            }
            var mesh=new Mesh{name="Protection field (preview)"};
            mesh.SetVertices(p);mesh.SetTriangles(indices,0);mesh.UploadMeshData(true);return mesh;
        }
        internal Mesh Stand(int level){
            B(0,-.79f,0,10.5f,.51f,10.5f,navy);B(0,-.28f,0,10.18f,.27f,10.18f,stone);
            for(int k=0;k<level;k++)B((k-(level-1)*.5f)*.46f,-.01f,4.73f,.29f,.032f,.48f,yellow);
            foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
                B(i*4.59f,-.01f,j*4.89f,.85f,.028f,.097f,ivory);
                B(i*4.89f,-.01f,j*4.59f,.097f,.029f,.84f,ivory);
            }
            return Bake("Display stand "+level);
        }
    }
    public sealed partial class ArmyView
    {
        readonly Dictionary<(Facility,int),Mesh> designs=new();
        readonly List<MeshFilter> forts=new();
        Material enamel,buildingPaint;
        Mesh Design(Facility type,int level){
            if(!designs.TryGetValue((type,level),out var mesh)){
                var source=ModelCatalog.WorkshopModel(type.ToString()+level).transform.Find("body");
                mesh=designs[(type,level)]=source.GetComponent<MeshFilter>().sharedMesh;
                buildingPaint=source.GetComponent<MeshRenderer>().sharedMaterial;
                Debug.Log($"Facility {type} L{level} bounds {mesh.bounds} vertices {mesh.vertexCount}");
            }
            return mesh;
        }
        MeshFilter PartAt(Mesh mesh,Vector3 pos,Quaternion rot,Material material,int layer=0){
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)){layer=layer};
            go.transform.SetParent(root,false);go.transform.SetPositionAndRotation(pos,rot);
            var f=go.GetComponent<MeshFilter>();f.sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return f;
        }
        public int Tier {get;private set;}=1;
        public void TierView(int level){
            Tier=Mathf.Clamp(level,1,3);
            for(int i=0;i<forts.Count;i++)forts[i].sharedMesh=Design(army.Scene.Facilities[i].Type,Tier);
        }
        void BuildGarrison(){
            enamel=Own(new Material(Resources.Load<Shader>("Garrison")));
            if(army.Battle!=null)return;
            foreach(var f in army.Scene.Facilities){
                var b=f.Lot;
                var pos=new Vector3((float)b.X,(float)b.Bottom+.18f,(float)b.Z);
                var q=Quaternion.Euler(0,90*f.Turns,0);
                PartAt(Own(new FortMesh(1).Footing(f,army.World)),pos,Quaternion.identity,enamel);
                forts.Add(PartAt(Design(f.Type,1),pos,q,buildingPaint));
                Debug.Log($"Lot {f.Type} {pos} turn {f.Turns}");
                if(f.Type==Facility.Shield){
                    var mat=Own(new Material(Resources.Load<Shader>("AirScreen")));
                    var field=PartAt(Own(new FortMesh(1).Screen()),pos,q,mat);
                    field.transform.localScale=new Vector3(14,9,14);
                    field.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
                }
            }
        }
    }
}
