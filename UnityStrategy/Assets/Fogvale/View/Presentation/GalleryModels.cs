using UnityEngine;
namespace Fogvale
{
    internal sealed partial class FortMesh
    {
        internal Mesh Deck(){
            B(0,-1.1f,0,120,.31f,80,coal);
            for(int k=-12;k<=12;k++){
                B(k*3,-.79f,0,.027f,.015f,68,steel);
                B(0,-.79f,k*3,86,.015f,.027f,steel);
            }
            for(int i=-26;i<=26;i++){
                B(i*.82f,-.786f,7.69f,.066f,.019f,i%5==0?.51f:.23f,i%5==0?khaki:edge);
            }
            return Bake("Survey grid");
        }
    }
    public sealed partial class ArmyView
    {
        public const int ExhibitLayer=30;
        Transform stage;
        readonly MeshFilter[] exhibits=new MeshFilter[3];
        readonly Transform[] stands=new Transform[3];
        public void Catalogue(Facility type,float degrees){
            if(stage==null){
                stage=PartAt(Own(new FortMesh(1).Deck()),new Vector3(0,1250,0),Quaternion.identity,enamel,ExhibitLayer).transform;
                for(int i=0;i<3;i++){
                    var p=stage.position+Vector3.right*((i-1)*14.4f);
                    stands[i]=PartAt(Own(new FortMesh(1).Stand(i+1)),p,Quaternion.identity,enamel,ExhibitLayer).transform;
                    stands[i].SetParent(stage,true);
                    exhibits[i]=PartAt(Design(type,i+1),p,Quaternion.identity,buildingPaint,ExhibitLayer);
                    exhibits[i].transform.SetParent(stands[i],true);
                }
            }
            stage.gameObject.SetActive(true);
            for(int i=0;i<3;i++){
                exhibits[i].sharedMesh=Design(type,i+1);
                stands[i].rotation=Quaternion.Euler(0,degrees,0);
            }
        }
        public void HideCatalogue()=>stage.gameObject.SetActive(false);
        public bool BoundsFit(){
            bool ok=true;
            foreach(var f in army.Scene.Facilities)for(int l=1;l<=3;l++){
                var b=Design(f.Type,l).bounds;
                float x=Mathf.Abs(b.center.x)+b.extents.x,z=Mathf.Abs(b.center.z)+b.extents.z;
                if(f.Turns%2==1)(x,z)=(z,x);
                if(x>f.Lot.HalfX+.001||z>f.Lot.HalfZ+.001||b.max.y+.18>f.Lot.Height){
                    Debug.LogError($"Overflow {f.Type} L{l} {x} / {z} / {b.max.y+.18}");ok=false;
                }
            }
            return ok;
        }
    }
}
