using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Fogvale {
    internal sealed class ArtProofProbe
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        readonly UnitOrders unitOrders;
        internal ArtProofProbe(HudCanvas canvas, BattleSession session, FieldStyle lighting, UnitOrders unitOrders){
            this.canvas=canvas;
            this.session=session;
            this.lighting=lighting;
            this.unitOrders=unitOrders;
        }

        // A camera test only. No actors, orders or proxies are added to the match.
        internal IEnumerator ArtProof(string directory){
            Directory.CreateDirectory(directory);
            var rt=new RenderTexture(1800,1080,24,RenderTextureFormat.ARGB32){antiAliasing=lighting.playPipeline.msaaSampleCount};
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};
            session.mapCamera.enabled=false;session.mapCamera.targetTexture=rt;
            yield return null;
            void Save(string label){
                RenderPipeline.SubmitRenderRequest(session.mapCamera,request);
                var previous=RenderTexture.active;RenderTexture.active=rt;
                var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();RenderTexture.active=previous;
                File.WriteAllBytes(Path.Combine(directory,label+".png"),tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
                Debug.Log("ART_PROOF "+label);
            }
            void Refresh(){
                session.View.Focus(session.mapCamera.transform.position,session.View.Count);
                session.bodies.Present(1,.05f,session.Rig.Distance,unitOrders.selection);session.bodies.DrawScenery(session.mapCamera);
            }
            Refresh();yield return null;Save("home");
            Debug.Log("ART_BOUNDS "+session.bodies.BoundsFit());
            var command=session.Game.Current.Get(Facility.Command);
            session.Rig.Frame(command.At.I,command.At.J,9,.53f);Refresh();yield return null;Save("headquarters");
            if(LaunchOptions.Arg("-fvAtlas",null)!=null){
                var at=session.Game.Current.Get(Facility.Command).At;
                foreach(int zoom in new[]{14,32,75}){
                    session.Rig.Frame(at.I,at.J,zoom,.22f);Refresh();yield return null;Refresh();yield return null;Save("live-"+zoom);
                }
            }
            canvas.comparison=1;
            var city=session.Troops.Scene.Villages.OrderByDescending(v=>session.Troops.Scene.Objects.Count(o=>!o.Small&&
                (o.Model.StartsWith("ruin.")||o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq")&&
                Mathf.Abs(o.X-v.I)<29&&Mathf.Abs(o.Z-v.J)<29)).Take(3);
            int street=0;
            foreach(var point in city){
                session.Rig.Frame(point.I,point.J,25,.36f);Refresh();yield return null;Save("district-"+street);
                var nearest=session.Troops.Scene.Objects.Where(o=>o.Model=="hall"||o.Model=="library"||o.Model=="forge"||o.Model=="hq")
                    .OrderBy(o=>Mathf.Abs(o.X-point.I)+Mathf.Abs(o.Z-point.J)).First();
                session.Rig.Frame(nearest.X,nearest.Z,11,nearest.Turns*Mathf.PI/2+.42f);Refresh();yield return null;Save("facade-"+street++);
            }
            if(LaunchOptions.Arg("-fvAtlas",null)!=null){
                // The same landmarks and camera poses are used to compare render passes.
                var world=session.World;
                int[] best={-1,-1,-1,-1};
                var sites=new Vector2Int[4];
                for(int z=world.MinXZ+45;z<world.MaxXZ-45;z++)
                for(int x=world.MinXZ+45;x<world.MaxXZ-45;x++){
                    var col=world.Original(x,z);
                    int k=(z-world.MinXZ)*world.Size+x-world.MinXZ;
                    int slope=Mathf.Abs(world.Original(x-3,z).Base-world.Original(x+3,z).Base)+Mathf.Abs(world.Original(x,z-3).Base-world.Original(x,z+3).Base);
                    void Rank(int index,int score){
                        if(score<=best[index])return;
                        best[index]=score;sites[index]=new Vector2Int(x,z);
                    }
                    if(col.Water!=Column.Dry)continue;
                    Rank(0,session.Troops.Scene.Roads[k]*4-slope*8-Mathf.Abs(x)/2-Mathf.Abs(z)/2);
                    if(world.Original(x+3,z).Water!=Column.Dry||world.Original(x,z+3).Water!=Column.Dry)
                        Rank(1,col.Forest+col.Humidity-slope*9);
                    Rank(2,slope);
                    Rank(3,col.Forest+world.Original(x+4,z).Forest-world.Original(x-6,z).Forest-slope*5);
                }
                for(int i=0;i<4;i++)if(best[i]>=0){
                    var site=sites[i];string id=new[]{"road","shore","ridge","grove"}[i];
                    Debug.Log($"ATLAS_SITE {id} {site.x} {site.y}");
                    foreach(int zoom in new[]{12,38,93}){
                        session.Rig.Frame(site.x,site.y,zoom,.52f);Refresh();yield return null;Refresh();yield return null;Save(id+"-"+zoom);
                    }
                }
                var edge=session.World.Camps.Point(world,(session.World.Camps.First+session.World.Camps.Last)/2);
                session.Rig.Frame(edge.I,edge.J,13,.62f);Refresh();yield return null;Refresh();yield return null;Save("lane");
                Debug.Log("ATLAS_COMPLETE");
                session.mapCamera.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);Application.Quit(0);yield break;
            }
            canvas.comparison=0;session.Rig.FrameHome(command.At.I,command.At.J);Refresh();
            yield return null;
            // Staged flyover using the gameplay camera, ground, fog and sun. No simulated units.
            var exhibition=new GameObject("Flight line (proof only)");
            int flyer=0;
            foreach(string id in new[]{"fighter","spotter","airlift","bomber"}){
                var centre=session.Rig.Focus+Vector3.up*14;
                var marker=UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Workshop/"+id),
                    centre+session.mapCamera.transform.right*((flyer%2==0?1:-1)*10)+session.mapCamera.transform.up*(flyer<2?8:-7),
                    Quaternion.Euler(0,-12,0),exhibition.transform);
                foreach(var r in marker.GetComponentsInChildren<MeshRenderer>())ArmyView.Insignia(r,flyer);
                flyer++;
            }
            session.Rig.Frame(command.At.I,command.At.J,20,Mathf.PI/6);Refresh();
            session.mapCamera.transform.position+=Vector3.up*14;Save("flight-line");
            exhibition.SetActive(false);UnityEngine.Object.Destroy(exhibition);
            session.Rig.FrameHome(command.At.I,command.At.J);Refresh();
            int layer=ArmyView.ExhibitLayer;
            session.mapCamera.cullingMask=1<<layer;
            session.mapCamera.backgroundColor=new Color(.21f,.25f,.26f);
            void SetLens(float size){
                session.mapCamera.orthographicSize=size;
                float w=size*session.mapCamera.aspect;
                session.mapCamera.projectionMatrix=Matrix4x4.Ortho(w,-w,-size,size,session.mapCamera.nearClipPlane,session.mapCamera.farClipPlane);
            }
            var all=Resources.LoadAll<GameObject>("Workshop").OrderBy(x=>x.name).ToArray();
            int count=0;
            var origin=session.Rig.Focus;
            var eye=session.mapCamera.transform;
            var rot=eye.rotation;
            var dist=Vector3.Distance(origin,eye.position);
            RenderSettings.fog=false;
            Shader.SetGlobalFloat("_ReconSize",0);
            foreach(var asset in all){
                var copy=UnityEngine.Object.Instantiate(asset,origin,Quaternion.identity);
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
                copy.SetActive(false);UnityEngine.Object.Destroy(copy);count++;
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
                    var copy=UnityEngine.Object.Instantiate(prefab,pos,Quaternion.identity,parent.transform);
                    foreach(var r in copy.GetComponentsInChildren<MeshRenderer>()){
                        r.gameObject.layer=layer;ArmyView.Insignia(r,cols==6?i%6:i%cols);
                    }
                }
                Save(name);parent.SetActive(false);UnityEngine.Object.Destroy(parent);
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
            session.mapCamera.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);Application.Quit(0);
        }
    }
}
