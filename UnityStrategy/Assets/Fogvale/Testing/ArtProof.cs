using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Fogvale {
    public sealed partial class FogvaleGame {
        // A camera test only. No actors, orders or proxies are added to the match.
        IEnumerator ArtProof(string directory){
            Directory.CreateDirectory(directory);
            var rt=new RenderTexture(1800,1080,24,RenderTextureFormat.ARGB32){antiAliasing=playPipeline.msaaSampleCount};
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
            mapCamera.enabled=false;mapCamera.targetTexture=rt;
            yield return null;
            void Save(string label){
                RenderPipeline.SubmitRenderRequest(mapCamera,request);
                var previous=RenderTexture.active;RenderTexture.active=rt;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();RenderTexture.active=previous;
                File.WriteAllBytes(Path.Combine(directory,label+".png"),tex.EncodeToPNG());Destroy(tex);
                Debug.Log("ART_PROOF "+label);
            }
            void Refresh(){
                View.Focus(mapCamera.transform.position,View.Count);
                bodies.Present(1,.05f,Rig.Distance,selection);bodies.DrawScenery(mapCamera);
            }
            Refresh();yield return null;Save("home");
            Debug.Log("ART_BOUNDS "+bodies.BoundsFit());
            var command=Game.Current.Get(Facility.Command);
            Rig.Frame(command.At.I,command.At.J,9,.53f);Refresh();yield return null;Save("headquarters");
            comparison=1;
            var city=Troops.Scene.Villages.OrderByDescending(v=>Troops.Scene.Objects.Count(o=>!o.Small&&
                (o.Model.StartsWith("ruin.")||o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq")&&
                Mathf.Abs(o.X-v.I)<29&&Mathf.Abs(o.Z-v.J)<29)).Take(3);
            int street=0;
            foreach(var point in city){
                Rig.Frame(point.I,point.J,25,.36f);Refresh();yield return null;Save("district-"+street);
                var nearest=Troops.Scene.Objects.Where(o=>o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq")
                    .OrderBy(o=>Mathf.Abs(o.X-point.I)+Mathf.Abs(o.Z-point.J)).First();
                Rig.Frame(nearest.X,nearest.Z,11,nearest.Turns*Mathf.PI/2+.42f);Refresh();yield return null;Save("facade-"+street++);
            }
            comparison=0;Rig.FrameHome(command.At.I,command.At.J);Refresh();
            yield return null;
            // Staged flyover using the gameplay camera, ground, fog and sun. No simulated units.
            var exhibition=new GameObject("Flight line (proof only)");
            int flyer=0;
            foreach(string id in new[]{"fighter","spotter","airlift","bomber"}){
                var centre=Rig.Focus+Vector3.up*14;
                var marker=Instantiate(Resources.Load<GameObject>("Workshop/"+id),
                    centre+mapCamera.transform.right*((flyer%2==0?1:-1)*10)+mapCamera.transform.up*(flyer<2?8:-7),
                    Quaternion.Euler(0,-12,0),exhibition.transform);
                foreach(var r in marker.GetComponentsInChildren<MeshRenderer>())ArmyView.Insignia(r,flyer);
                flyer++;
            }
            Rig.Frame(command.At.I,command.At.J,20,Mathf.PI/6);Refresh();
            mapCamera.transform.position+=Vector3.up*14;Save("flight-line");
            exhibition.SetActive(false);Destroy(exhibition);
            Rig.FrameHome(command.At.I,command.At.J);Refresh();
            int layer=ArmyView.ExhibitLayer;
            mapCamera.cullingMask=1<<layer;
            mapCamera.backgroundColor=new Color(.21f,.25f,.26f);
            void SetLens(float size){
                mapCamera.orthographicSize=size;
                float w=size*mapCamera.aspect;
                mapCamera.projectionMatrix=Matrix4x4.Ortho(w,-w,-size,size,mapCamera.nearClipPlane,mapCamera.farClipPlane);
            }
            var all=Resources.LoadAll<GameObject>("Workshop").OrderBy(x=>x.name).ToArray();
            int count=0;
            var origin=Rig.Focus;
            var eye=mapCamera.transform;
            var rot=eye.rotation;
            var dist=Vector3.Distance(origin,eye.position);
            RenderSettings.fog=false;
            Shader.SetGlobalFloat("_ReconSize",0);
            foreach(var asset in all){
                var copy=Instantiate(asset,origin,Quaternion.identity);
                Bounds bounds=copy.GetComponentInChildren<MeshRenderer>().bounds;
                foreach(var r in copy.GetComponentsInChildren<MeshRenderer>()){
                    r.gameObject.layer=layer;bounds.Encapsulate(r.bounds);
                    ArmyView.Insignia(r,count%6);
                }
                eye.SetPositionAndRotation(bounds.center-rot*Vector3.forward*dist,rot);
                SetLens(38);Save(asset.name+"-rts");
                var near=Quaternion.Euler(29,218,0);
                eye.SetPositionAndRotation(bounds.center-near*Vector3.forward*dist,near);
                SetLens(bounds.extents.magnitude*.95f);
                Save(asset.name+"-detail");
                copy.SetActive(false);Destroy(copy);count++;
                yield return null;
            }
            void Line(string name,string[] ids,float step,int cols,float scale){
                var parent=new GameObject(name);
                var center=origin+Vector3.up*(name=="sections"?1f:name.StartsWith("facilities")?3:1.1f);
                eye.SetPositionAndRotation(center-rot*Vector3.forward*dist,rot);
                SetLens(scale);
                for(int i=0;i<ids.Length;i++){
                    var prefab=all.FirstOrDefault(a=>a.name==ids[i]);if(!prefab)continue;
                    Vector3 pos=origin-eye.right*step*(i%cols-(cols-1)*.5f)+eye.up*step*((ids.Length/cols-1)*.5f-i/cols);
                    var copy=Instantiate(prefab,pos,Quaternion.identity,parent.transform);
                    foreach(var r in copy.GetComponentsInChildren<MeshRenderer>()){
                        r.gameObject.layer=layer;ArmyView.Insignia(r,cols==6?i%6:i%cols);
                    }
                }
                Save(name);parent.SetActive(false);Destroy(parent);
            }
            Line("aviation",new[]{"fighter","airlift","spotter","bomber"},18,2,17);
            Line("air-rts",new[]{"fighter","airlift","spotter","bomber"},21,4,38);
            if(all.Length>4){
                Line("motors",new[]{"tank","car","apc","carrier","dozer","aa","aegis","escort"},8,4,10.7f);
                Line("sections",new[]{"worker","scout","rifle","special","lancer"},3,5,4.8f);
                Line("insignia",new[]{"rifle","worker","scout"}.SelectMany(k=>Enumerable.Repeat(k,6)).ToArray(),2.6f,6,5);
                Line("sides",new[]{"Command2","tank","airlift","worker"}.SelectMany(k=>Enumerable.Repeat(k,6)).ToArray(),16,6,32);
                foreach(var i in new[]{1,2,3})Line("facilities"+i,System.Enum.GetNames(typeof(Facility)).Select(t=>t+i).ToArray(),12,5,19);
            }
            Debug.Log("ART_COMPLETE "+count+" assets "+street+" districts");
            mapCamera.targetTexture=null;rt.Release();Destroy(rt);Application.Quit(0);
        }
    }
}
