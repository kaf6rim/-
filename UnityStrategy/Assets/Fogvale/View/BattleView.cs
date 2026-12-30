using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
namespace Fogvale
{
    internal sealed partial class ArmyView
    {
        readonly Dictionary<string,Mesh> kit=new();
        readonly Dictionary<int,(MeshFilter body,MeshFilter basePlate)> lots=new();
        readonly Dictionary<int,Transform> parachutes=new();
        readonly List<Transform> domes=new();
        readonly List<LineRenderer> tracers=new();
        int usedFields,usedTraces;
        Material domeInk,escortInk,traceInk;
        Mesh canopy;
        Mesh Kit(string key){
            if(!kit.TryGetValue(key,out var mesh))mesh=kit[key]=Own(new FortMesh(1).Asset(key));
            return mesh;
        }
        void InitBattleView(){
            foreach(var t in TrialRules.Units){
                var key=t.Spec.Key;
                if(models.ContainsKey(key))continue;
                var parts=models[key]=new List<Part>();
                void Put(string name,string asset,float x,float y,float z){
                    parts.Add(new Part{Name=name,Mesh=Kit(asset),Pivot=new Vector3(x,y,z),Material=enamel});
                }
                Put("body",key,0,0,0);
                if(t.Armor==Armor.Personnel){
                    void Legs(float x,float z){Put("legleft","leg",x-.126f,.73f,z);Put("legright","leg",x+.126f,.73f,z);}
                    if(key=="special"){Legs(0,.38f);Legs(-.53f,-.31f);Legs(.53f,-.31f);}
                    else if(key=="lancer"){Legs(-.34f,.18f);Legs(.34f,-.14f);}
                    else Legs(0,0);
                }else if(!t.Spec.Air){
                    foreach(int i in new[]{-1,1})foreach(float z in new[]{-1.98f,-.74f,1.84f})Put("wheel","wheel",i*1.18f,.53f,z);
                }else if(key=="airlift")foreach(int x in new[]{-5,-3,3,5})Put("propeller","prop",x,.18f,2.29f);
            }
            domeInk=Own(new Material(Resources.Load<Shader>("AirScreen")));
            escortInk=Own(new Material(domeInk));escortInk.SetVector("_FieldColor",new Vector4(1,.48f,.075f,1));
            traceInk=Own(new Material(selected));traceInk.SetColor("_BaseColor",new Color(1,.68f,.21f));
            canopy=Own(new FortMesh(1).Screen());
            InitRecon();
        }
        void Field(Vector3 pos,float radius,bool escort=false){
            if(usedFields==domes.Count){
                var f=PartAt(canopy,pos,Quaternion.identity,domeInk);
                f.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;domes.Add(f.transform);
            }
            var dome=domes[usedFields++];dome.gameObject.SetActive(true);dome.position=pos;
            dome.GetComponent<MeshRenderer>().sharedMaterial=escort?escortInk:domeInk;
            dome.localScale=new Vector3(radius,radius*(escort?.39f:.64f),radius);
        }
        void BattleView(){
            var battle=army.Battle;Fog(battle);
            bool play=ReconDisplay.Mode==0;
            usedFields=usedTraces=0;
            foreach(var u in army.Units){
                if(!actors.ContainsKey(u))AddActor(u);
                bool seen=play&&battle.See(u);
                if(seen&&u.Ready&&u.Charge>0)Field(V(u.Position),TrialRules.FieldRadius,u.Spec.Key=="escort");
                if(seen&&u.Drop>0&&!parachutes.ContainsKey(u.Id)){
                    var obj=PartAt(Kit("chute"),V(u.Position),Quaternion.identity,enamel).transform;
                    obj.SetParent(actors[u].Root,false);obj.localPosition=Vector3.zero;parachutes[u.Id]=obj;
                }
                if(parachutes.TryGetValue(u.Id,out var chute))chute.gameObject.SetActive(u.Drop>0);
            }
            foreach(var p in battle.Posts){
                bool local=p.Side==battle.Active;
                bool show=play&&!p.Filling&&p.Hp>0&&(local||battle.Visible(battle.Active,p.At.I,p.At.J));
                lots.TryGetValue(p.Id,out var pair);
                if(!show){
                    if(pair.body!=null){pair.body.gameObject.SetActive(false);pair.basePlate.gameObject.SetActive(false);}
                    continue;
                }
                var site=p.Site;
                var at=V(p.At)+Vector3.up*.18f;
                int stage=TrialRules.Stage(p.Level);
                if(pair.body==null){
                    var body=PartAt(Design(site.Type,stage),at,Quaternion.Euler(0,90*site.Turns,0),enamel);
                    var plate=PartAt(Own(new FortMesh(1).Footing(site,army.World)),at,Quaternion.identity,enamel);
                    lots[p.Id]=pair=(body,plate);
                }
                pair.body.gameObject.SetActive(show);pair.basePlate.gameObject.SetActive(show);
                pair.body.sharedMesh=Design(site.Type,stage);
                pair.body.transform.localScale=new Vector3(1,p.Building?Mathf.Max(.12f,1-(float)(p.Remaining/p.Duration)):1,1);
                if(p.Live&&p.Charge>0)Field(at,TrialRules.DomeRadius);
            }
            for(int i=usedFields;i<domes.Count;i++)domes[i].gameObject.SetActive(false);
            foreach(var shot in battle.Rounds){
                if(!play||!battle.Visible(battle.Active,shot.From.I,shot.From.J)||!battle.Visible(battle.Active,shot.To.I,shot.To.J))continue;
                if(usedTraces==tracers.Count){
                    var go=new GameObject("Fire trace",typeof(LineRenderer));go.transform.SetParent(root,false);
                    var l=go.GetComponent<LineRenderer>();l.sharedMaterial=traceInk;l.positionCount=2;l.shadowCastingMode=ShadowCastingMode.Off;
                    tracers.Add(l);
                }
                var beam=tracers[usedTraces++];beam.enabled=true;
                float f=1-(float)(shot.Time/shot.Total);
                bool instant=shot.Type==Fire.Bullet;
                beam.widthMultiplier=instant?.052f:shot.Type==Fire.HE?.45f:.2f;
                Vector3 Trail(float t)=>Vector3.Lerp(V(shot.From),V(shot.To),t)+Vector3.up*(shot.Type==Fire.HE?7*t*(1-t):0);
                beam.SetPosition(0,Trail(instant?0:Mathf.Max(0,f-.09f)));beam.SetPosition(1,Trail(instant?1:f));
            }
            for(int i=usedTraces;i<tracers.Count;i++)tracers[i].enabled=false;
        }
    }
}
