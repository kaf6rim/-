using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        public Army Troops {get;private set;}
        Doctrine? opponent;
        TrialCommander commander;
        TrialCommander[] commanders=System.Array.Empty<TrialCommander>();
        int aiCount=1;
        const int MaxBots=5;
        ArmyView bodies;
        readonly HashSet<Unit> selection=new HashSet<Unit>();
        Vector2 leftStart,rightStart;
        bool draggingBox,pointOrder;
        string feedback="";
        readonly string[] states={"待命","规划中","移动","转向","受阻","下落","受困","施工","巡航","驻守"};

        void Deploy(){
            bodies?.Dispose();selection.Clear();draggingBox=pointOrder=false;feedback="";
            Troops=new Army(World);
            if(rules)Troops.DeployRules();else if(summit!=null)Troops.DeploySummit(summit);else Troops.Deploy(range,garden);
            Works=Troops.Works;View.roads=Troops.Scene?.Roads;
            commanders=opponent.HasValue?new TrialCommander[Troops.Battle.Teams.Length-1]:System.Array.Empty<TrialCommander>();
            for(int i=0;i<commanders.Length;i++)commanders[i]=new TrialCommander(Troops,i+1,(Doctrine)(((int)opponent.Value+i)%6));
            commander=commanders.Length>0?commanders[0]:null;
            View.SetPlants(Troops.Scene,rules?Troops.Map:null);
            if(rules)View.BindRecon(Troops.Battle);
            if(CrowdCapture)PrepareCrowd();
            bodies=new ArmyView(Troops,cover,outline);
            if(!range)Rig.Snap((float)Troops.Base.X,(float)Troops.Base.Z,43,152);
            bodies.Present(1,1,Rig.Distance,selection);
        }
        void SelectCrew(){
            Troops.SelectedCrew.Clear();
            foreach(var u in selection)if(u.Spec.Rate>0)Troops.SelectedCrew.Add(u.Id);
            request.Crew=Troops.SelectedCrew.Count==0?1:Troops.SelectedCrew.Count;
        }
        Vector3 Center(Unit u)=>new Vector3((float)u.Position.X,(float)(u.Position.Y+(u.Spec.Air?0:u.Spec.Height*.5)),(float)u.Position.Z);
        static Rect Box(Vector2 a,Vector2 b)=>Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
        void FocusUnit(){
            if(Rig.Strategy){
                foreach(var u in selection){
                    var p=Center(u);
                    Rig.Frame(p.x,p.z,u.Spec.Air?32:Mathf.Min(Rig.Span,20),Rig.Heading);return;
                }
                Station(0);return;
            }
            foreach(var u in selection){var p=Center(u);Rig.Snap(p.x,p.z,u.Spec.Air?55:18,24);return;}
            Rig.Snap((float)Troops.Base.X,(float)Troops.Base.Z,43,152);
        }
        Unit PickUnit(Vector2 pos){
            var ray=mapCamera.ScreenPointToRay(pos);
            float limit=Rig.Pick(ray,out var cell,out _)?Vector3.Distance(ray.origin,(Vector3)cell)+1.5f:mapCamera.farClipPlane;
            return bodies.Pick(ray,mapCamera,pos,limit);
        }
        void ReadOrders(Keyboard k,Mouse mouse,bool blocked=false){
            var pos=mouse.position.ReadValue();
            if(k.escapeKey.wasPressedThisFrame){selection.Clear();feedback="";draggingBox=pointOrder=false;}
            if(!Rig.Strategy&&k.homeKey.wasPressedThisFrame)FocusUnit();
            if(k.ctrlKey.isPressed&&k.aKey.wasPressedThisFrame){
                selection.Clear();foreach(var u in Troops.Units)if(u.Spec.Mobile&&(Rig.Strategy||!u.Spec.Air))selection.Add(u);
            }
            for(int i=0;i<Roster.All.Length;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){
                if(Rig.Strategy){RosterKey(i,k.shiftKey.isPressed,true);continue;}
                if(!k.shiftKey.isPressed)selection.Clear();
                foreach(var u in Troops.Units)if(u.Spec==Roster.All[i])selection.Add(u);
                FocusUnit();
            }
            if(k.zKey.wasPressedThisFrame)StopSelection();
            if(blocked)return;
            if(mouse.leftButton.wasPressedThisFrame){leftStart=pos;draggingBox=true;}
            if(draggingBox&&mouse.leftButton.wasReleasedThisFrame){
                draggingBox=false;feedback="";
                if(!k.shiftKey.isPressed)selection.Clear();
                if(Vector2.Distance(leftStart,pos)>6){
                    var box=Box(leftStart,pos);
                    foreach(var u in Troops.Units){
                        var p=mapCamera.WorldToScreenPoint(Center(u));
                        if(p.z>0&&box.Contains(p))selection.Add(u);
                    }
                }else{
                    var u=PickUnit(pos);
                    if(u!=null&&!selection.Add(u))selection.Remove(u);
                }
            }
            if(mouse.rightButton.wasPressedThisFrame){pointOrder=true;rightStart=pos;}
            if(Vector2.Distance(rightStart,pos)>6)pointOrder=false;
            if(pointOrder&&mouse.rightButton.wasReleasedThisFrame&&selection.Count>0){
                pointOrder=false;
                if(Rig.Pick(mapCamera.ScreenPointToRay(pos),out var hit,out _)){
                    double y=World.Get(hit.x,hit.y,hit.z).Top(hit.y);
                    int count=Troops.MoveGroup(selection,new Place(hit.x,y,hit.z));
                    feedback=count>0?$"{count} 个单位已接令    目标 ({hit.x}, {hit.z})":"无可调动单位，请检查工单或目标";
                }
            }
        }
        void DrawOrders(){
            if(draggingBox&&Mouse.current!=null){
                var b=Box(leftStart,Mouse.current.position.ReadValue());b.y=Screen.height-b.yMax;
                GUI.color=new Color(.27f,.94f,.65f,.25f);GUI.DrawTexture(b,Texture2D.whiteTexture);GUI.color=Color.white;
            }
            float x=Screen.width-302,y=18;
            int lines=Mathf.Clamp(selection.Count,2,10);
            GUI.color=new Color(.035f,.087f,.092f,.9f);GUI.DrawTexture(new Rect(x,y,284,72+lines*24),Texture2D.whiteTexture);GUI.color=Color.white;
            void Text(string msg,bool title=false){GUI.Label(new Rect(x+12,y+5,264,25),msg,title?hud:caption);y+=24;}
            Text($"我方部队    {selection.Count} / {Troops.Units.Count}      矿石 {Works.Ore}",true);
            if(selection.Count==0){
                Text("1 工程兵    2 侦察车    3 装甲车");
                Text("4 坦克    5 工程车    6 / 7 飞机");
            }
            string reason="";int shown=0;
            foreach(var u in selection){
                if(shown++==9&&selection.Count>10){Text($"另有 {selection.Count-9} 个单位");break;}
                int ticket=bodies.NumberOf(u);
                Text($"{(ticket>0?$"〔{ticket}〕":"")}#{u.Id}   {u.Spec.Name}   {states[(int)u.State]}   {(u.Job.IsTerrain?"工单 "+u.Job.Id:$"{u.Speed:0.0} m/s")}");
                if(selection.Count==1)Text($"HP {u.Hp}    标高 {u.Position.Y:0.0} m    水深 {u.Depth:0.0} m");
                if(u.Reason!="")reason=u.Reason;
            }
            Text(reason!=""?reason:feedback!=""?feedback:"8 机枪    9 营地炮    Home 聚焦");
        }
    }
}
