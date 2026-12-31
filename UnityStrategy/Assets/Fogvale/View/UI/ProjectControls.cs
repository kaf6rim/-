using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class ProjectControls
    {
        readonly LaunchOptions options;
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        internal ProjectControls(
            LaunchOptions options, HudCanvas canvas, BattleSession session, MapTools terrainTools,
            UnitOrders unitOrders){
            this.options=options;
            this.canvas=canvas;
            this.session=session;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
        }

        internal void SelectCrew(){
            session.Troops.SelectWorkers(unitOrders.selection);
            request.Crew=session.Troops.SelectedCount==0?1:session.Troops.SelectedCount;
        }
        internal readonly ProjectRequest request=new ProjectRequest{Kind=ProjectKind.Bridge,Crew=1};
        // Keep the submitted controls, never reuse an accepted plan as a fresh quote.
        readonly Dictionary<Project,ProjectRequest> submitted=new Dictionary<Project,ProjectRequest>();
        internal void Revise(Project p){
            current=p;
            if(!submitted.TryGetValue(p,out var source)){
                request.Width=p.Plan.Width;request.Crew=p.Crew;request.Material=p.Plan.Material;
                request.Grade=p.Plan.Grade;request.Thickness=p.Plan.Thickness;return;
            }
            request.Width=source.Width;request.Depth=source.Depth;request.Thickness=source.Thickness;
            request.Material=source.Material;request.Grade=source.Grade;request.Crew=source.Crew;
            if(session.Game.Visible(session.Game.Active,source.Start.X,source.Start.Z)&&
                session.Game.Visible(session.Game.Active,source.End.X,source.End.Z)){
                Choose(source.Start);Choose(source.End);
            }
        }
        internal ProjectPlan preview {get;private set;}
        internal Action<string,bool> report;
        internal Project current;
        internal bool projects,endDrag;
        internal bool started {get;private set;}
        internal bool chosen {get;private set;}
        internal MeshFilter additions,removals;
        readonly SurfaceMesh previewMesh=new SurfaceMesh();
        internal string message {get;private set;}="";
        internal static readonly string[] KindNames={"","挖掘","填筑","坡道","桥梁","隧道","道路"};
        internal static readonly string[] StockNames={"木材","石材","金属"};
        internal static readonly string[] StrengthNames={"轻型","标准","加固"};
        internal static readonly string[] States={"待到岗","施工中","待撤离","已停工","已完成","已取消","已失败"};
        internal bool AreaMode=>request.Kind==ProjectKind.Dig||request.Kind==ProjectKind.Fill;
        internal bool DeckMode=>request.Kind==ProjectKind.Ramp;
        static readonly Rect ControlBox=new Rect(18,104,350,492);
        internal void InitWorks()
        {
            submitted.Clear();
            SelectCrew();
            projects=options.range; current=null;
            MeshFilter NewPreview(string label,Color color){
                var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(session.root.transform,false);
                var renderer=go.GetComponent<MeshRenderer>(); renderer.sharedMaterial=session.ghost;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var props=new MaterialPropertyBlock(); props.SetColor("_Color",color); renderer.SetPropertyBlock(props);
                return go.GetComponent<MeshFilter>();
            }
            if(additions==null){
                additions=NewPreview("Build preview",new Color(.14f,.94f,.65f,.27f));
                removals=NewPreview("Cut preview",new Color(1,.44f,.09f,.23f));
            }
            ResetSelection();
        }
        internal void ReleasePreview(){Clear(additions);Clear(removals);}
        static void Clear(MeshFilter f){
            if(f!=null&&f.sharedMesh!=null){UnityEngine.Object.Destroy(f.sharedMesh); f.sharedMesh=null;}
        }
        internal void ResetSelection(){
            endDrag=started=chosen=false; preview=null; message="";
            Clear(additions); Clear(removals);
        }
        internal void SelectKind(ProjectKind kind)
        {
            ResetSelection(); request.Kind=kind;
            request.Depth=options.range?2:1;
        }
        internal void RangeExample()
        {
            if(!options.range) return;
            ResetSelection();
            var (a,b)=WorksRange.Points(request.Kind);
            request.Width=4; request.Depth=2; request.Thickness=2;
            Choose(new Site(a.X,a.Z,session.World.Top(a.X,a.Z)));
            Choose(new Site(b.X,b.Z,session.World.Top(b.X,b.Z)));
            float cx=(request.Start.X+request.End.X)*.5f;
            session.Rig.Snap(cx,(request.Start.Z+request.End.Z)*.5f,AreaMode?19:36,18);
        }
        internal void Replan()
        {
            if(!chosen) return;
            if(request.Crew<1)request.Crew=1;
            Clear(additions); Clear(removals); preview=null; message="";
            try{
                if(AreaMode){
                    int x0=Math.Min(request.Start.X,request.End.X),x1=Math.Max(request.Start.X,request.End.X);
                    int z0=Math.Min(request.Start.Z,request.End.Z),z1=Math.Max(request.Start.Z,request.End.Z);
                    var sites=new List<Site>();
                    for(int z=z0;z<=z1;z++) for(int x=x0;x<=x1;x++){
                        if(options.rules&&!session.Game.Visible(session.Game.Active,x,z))throw new ArgumentException("施工范围需要当前视野");
                        sites.Add(new Site(x,z,session.World.GroundAt(x,z,request.Start.Y)));
                    }
                    request.Area=sites;
                }
                preview=session.Works.Preview(request);
                foreach(var a in preview.Actions) if(!a.Value.Empty) previewMesh.Add(a.Point,a.Value,true);
                additions.sharedMesh=previewMesh.Finish("Additions");
                foreach(var a in preview.Actions) if(a.Value.Empty) previewMesh.Add(a.Point,a.Expected,true);
                removals.sharedMesh=previewMesh.Finish("Removals");
                message=preview.Reason.Length>0?preview.Reason:preview.Warning;
            }catch(ArgumentException e){message=e.Message;}
        }
        internal void Commit()
        {
            if(preview==null){
                if(!chosen||string.IsNullOrEmpty(message))message="请先选两个点预览";
                if(options.rules){session.Works.Declined(request,message);report?.Invoke(message+"  /  重新选点",true);}
                return;
            }
            try{
                current=session.Works.Create(request,preview);
                if(options.fieldBuild)submitted[current]=new ProjectRequest{
                    Kind=request.Kind,Start=request.Start,End=request.End,Width=request.Width,Thickness=request.Thickness,
                    Depth=request.Depth,Crew=request.Crew,Grade=request.Grade,Material=request.Material
                };
                report?.Invoke($"工单 #{current.Id} 已登记   /   等待到岗",false);
                ResetSelection();
            }catch(ArgumentException e){message=e.Message;report?.Invoke(message+"  /  重选施工区",true);}
        }
        internal void CancelJob()
        {
            if(current==null||current.Terminal){report?.Invoke("没有可撤销的工单    /    按 N 查看",true);return;}
            int left=current.Plan.Cost-current.Spent;
            if(session.Works.Cancel(current.Id)){ResetSelection(); message=$"已取消，退还 {left} 矿石";report?.Invoke(message,false);}
        }
        internal void CycleJob(){
            if(options.rules){
                int n=session.Works.Jobs.Count,start=current?.Id??0;
                for(int i=0;i<n;i++){var j=session.Works.Jobs[(start+i)%n];if(j.Side==session.Game.Active){current=j;break;}}
                return;
            }
            if(session.Works.Jobs.Count>0) current=session.Works.Jobs[(current?.Id??0)%session.Works.Jobs.Count];
        }
        internal void Choose(Site point)
        {
            if(!started){
                ResetSelection(); request.Start=point; started=true;
            }else{
                request.End=point; started=false; chosen=true; Replan();
            }
        }
        internal void ProjectKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame){
                if(started||chosen) ResetSelection(); else projects=false;
                return;
            }
            for(int i=0;i<(options.fieldBuild?6:5);i++) if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) SelectKind((ProjectKind)(i+1));
            if(!options.rules&&k.vKey.wasPressedThisFrame) RangeExample();
            if(k.enterKey.wasPressedThisFrame) Commit();
            if(k.xKey.wasPressedThisFrame) CancelJob();
            if(k.nKey.wasPressedThisFrame) CycleJob();
        }
        internal void ReadProjects(Keyboard k,Mouse mouse){
            ProjectKeys(k);
            var screen=mouse.position.ReadValue();
            if(!session.Rig.Strategy&&!canvas.hidden&&ControlBox.Contains(new Vector2(screen.x,Screen.height-screen.y))) return;
            if(!session.Rig.Pick(session.mapCamera.ScreenPointToRay(screen),out var hit,out _)||
               options.rules&&!session.Game.Visible(session.Game.Active,hit.x,hit.z)){
                if(mouse.leftButton.wasPressedThisFrame)report?.Invoke("未观察到地表   /   请先侦察再施工",true);
                return;
            }
            var piece=session.World.Get(hit.x,hit.y,hit.z);
            double y=piece.Top(hit.y);
            terrainTools.selected=hit; terrainTools.hovering=true;
            int radius=terrainTools.brushRadius; terrainTools.brushRadius=0; terrainTools.Preview(hit); terrainTools.brushRadius=radius;
            if(mouse.leftButton.wasPressedThisFrame){unitOrders.leftStart=screen;Choose(new Site(hit.x,hit.z,y));endDrag=started;}
            else if(mouse.leftButton.wasReleasedThisFrame){
                if(endDrag&&session.Rig.Strategy&&AreaMode&&started&&Vector2.Distance(screen,unitOrders.leftStart)>6)
                    Choose(new Site(hit.x,hit.z,y));
                endDrag=false;
            }
        }
        internal void DrawProjects()
        {
            GUI.color=new Color(.035f,.087f,.092f,.96f); GUI.DrawTexture(ControlBox,Texture2D.whiteTexture); GUI.color=Color.white;
            GUI.BeginGroup(ControlBox);
            void Label(int y,string s,bool large=false)=>GUI.Label(new Rect(14,y,328,25),s,large?canvas.hud:canvas.caption);
            bool Button(int x,int y,int width,string text,bool selected=false){
                var old=GUI.backgroundColor;
                GUI.backgroundColor=selected?new Color(.31f,.76f,.55f):new Color(.42f,.53f,.55f);
                bool clicked=GUI.Button(new Rect(x,y,width,27),text,canvas.buttons);
                GUI.backgroundColor=old; return clicked;
            }
            int Number(int y,string name,int value,int min,int max){
                Label(y,name+"   "+value);
                if(Button(253,y,37,"−"))return Math.Max(min,value-1);
                if(Button(295,y,37,"+"))return Math.Min(max,value+1);
                return value;
            }
            Label(8,$"工程建设    矿石 {session.Works.Ore}     {(session.fast?"8×":"1×")}    水格 {session.World.Water.Count}",true);
            for(int i=0;i<5;i++) if(Button(14+i%3*108,40+i/3*31,102,$"{i+1}  {KindNames[i+1]}",(int)request.Kind==i+1))
                SelectKind((ProjectKind)(i+1));
            int oldWidth=request.Width,oldDepth=request.Depth,oldThickness=request.Thickness,oldCrew=request.Crew;
            if(AreaMode) request.Depth=Number(107,"层数",request.Depth,1,request.Kind==ProjectKind.Dig?4:8);
            else request.Width=Number(107,"净宽",request.Width,2,12);
            if(DeckMode) request.Thickness=Number(138,"板厚",request.Thickness,1,3);
            else Label(138,request.Kind==ProjectKind.Bridge?"桥板 0.25 m     水面余量 0.5 m":
                request.Kind==ProjectKind.Tunnel?"净高 4 m    仅清理实体":"框选矩形区域的两个对角");
            request.Crew=Number(169,session.Troops.SelectedCount>0?"指定施工人数":"自动派工人数",request.Crew,1,session.Troops.SelectedCount>0?session.Troops.SelectedCount:5);
            bool changed=oldWidth!=request.Width||oldDepth!=request.Depth||oldCrew!=request.Crew||oldThickness!=request.Thickness;
            if(Button(14,201,156,"材料  "+StockNames[(int)request.Material])){
                request.Material=(Stock)(((int)request.Material+1)%3); changed=true;
            }
            if(Button(176,201,156,"强度  "+StrengthNames[(int)request.Grade])){
                request.Grade=(Grade)(((int)request.Grade+1)%3); changed=true;
            }
            if(changed) Replan();
            if(preview!=null){
                double seconds=preview.Work/Math.Max(1,session.Troops.EstimatedRate(preview,request.Crew));
                Label(234,$"{preview.Actions.Count} 道操作    {preview.Cost} 矿石    净工时约 {seconds:0.#} 秒");
            }else Label(234,started?$"起点 ({request.Start.X}, {request.Start.Z})    左键指定终点":
                "左键指定两点    绿色建造    橙色移除");
            Label(256,message.Length>0?message:"Esc 清除选点     P 退出面板");
            if(Button(14,285,156,"Enter  开工",preview!=null)) Commit();
            if(Button(176,285,156,"Esc  清除选点")) ResetSelection();
            if(current!=null){
                Label(320,$"#{current.Id}  {KindNames[(int)current.Plan.Kind]}   {States[(int)current.State]}    {current.Completed}/{current.Plan.Actions.Count}    {current.Progress:P0}",true);
                GUI.color=new Color(.15f,.25f,.24f); GUI.DrawTexture(new Rect(14,349,318,5),Texture2D.whiteTexture);
                GUI.color=new Color(.63f,.86f,.42f); GUI.DrawTexture(new Rect(14,349,318*(float)current.Progress,5),Texture2D.whiteTexture); GUI.color=Color.white;
                Label(357,current.Reason.Length>0?current.Reason:$"已用 {current.Spent} / {current.Plan.Cost} 矿石    {current.Crew} 工位");
            }else Label(326,"尚未创建工单");
            if(Button(14,390,156,"N  切换工单")) CycleJob();
            if(Button(176,390,156,"X  取消工单")) CancelJob();
            if(Button(14,424,156,session.fast?"恢复 1×":"加速 8×")) session.fast=!session.fast;
            if(options.range){if(Button(176,424,156,"V  示例选点")) RangeExample();}
            else if(Button(176,424,156,"重新预览")) Replan();
            if(terrainTools.hovering){
                int x=terrainTools.selected.x,z=terrainTools.selected.z;
                double h=session.World.Get(x,terrainTools.selected.y,z).Top(terrainTools.selected.y);
                Label(457,$"格 ({x}, {z})    标高 {h:0.##}    水深 {session.World.Water.Depth(x,z,h):0.##} m");
            }else Label(457,"水深按实际支撑面计算");
            GUI.EndGroup();
        }
        internal bool blastMode;
        internal void LeaveMode(){
            terrainTools.edit=projects=blastMode=unitOrders.draggingBox=unitOrders.pointOrder=false;
            ResetSelection();terrainTools.cursor.enabled=terrainTools.hovering=false;unitOrders.feedback=terrainTools.notice="";
        }
        internal void ProjectMode(ProjectKind kind){
            LeaveMode();projects=true;SelectCrew();SelectKind(kind);
        }
        internal Rect WorkBounds(float w)=>new Rect(w-302,134,286,190+(chosen?78:0)+(current!=null?78:0)+(DeckMode?32:0));
        internal void WorkPanel(float w){
            var r=WorkBounds(w);
            canvas.Casing(r,HudCanvas.gold);
            float x=r.x+12,y=r.y+8;
            canvas.Text(x,y,150,24,"工程任务  /  1–6",HudCanvas.ink,14,true);
            if(canvas.ButtonAt(x+194,y,67,24,"关闭 P",false,true)){LeaveMode();return;}
            y+=31;
            string what=started?"指定终点":chosen?"已选区域":AreaMode?"点选或框选":"选择起点";
            canvas.Text(x,y,260,24,KindNames[(int)request.Kind]+"    "+what,HudCanvas.gold,14,true);y+=28;
            int Number(string label,int value,int min,int max){
                canvas.Text(x,y,170,25,label+"   "+value,HudCanvas.ink);
                if(canvas.ButtonAt(x+189,y,32,25,"−"))value=Mathf.Max(min,value-1);
                if(canvas.ButtonAt(x+228,y,32,25,"+"))value=Mathf.Min(max,value+1);
                y+=32;return value;
            }
            var before=(request.Depth,request.Width,request.Thickness,request.Crew,request.Material,request.Grade);
            if(AreaMode)request.Depth=Number("层数",request.Depth,1,request.Kind==ProjectKind.Dig?4:8);
            else request.Width=Number("净宽",request.Width,2,12);
            if(DeckMode)request.Thickness=Number("板厚",request.Thickness,1,3);
            request.Crew=Number("施工人数",request.Crew,1,session.Troops.SelectedCount>0?session.Troops.SelectedCount:5);
            if(canvas.ButtonAt(x,y,125,26,"材料   "+StockNames[(int)request.Material]))request.Material=(Stock)(((int)request.Material+1)%3);
            if(canvas.ButtonAt(x+132,y,128,26,"强度   "+StrengthNames[(int)request.Grade]))request.Grade=(Grade)(((int)request.Grade+1)%3);
            y+=32;
            if(before!=(request.Depth,request.Width,request.Thickness,request.Crew,request.Material,request.Grade))Replan();
            if(chosen){
                if(preview!=null)canvas.Text(x,y,262,23,$"{preview.Actions.Count}{(AreaMode?" 立方米":" 道操作")}   {preview.Cost} 矿石   净工时 {preview.Work/Math.Max(1,session.Troops.EstimatedRate(preview,request.Crew)):0.#} 秒",HudCanvas.ink);
                else canvas.Text(x,y,262,23,message,HudCanvas.gold);
                y+=26;
                if(canvas.ButtonAt(x,y,94,28,"清空")){ResetSelection();return;}
                if(canvas.ButtonAt(x+102,y,158,28,"开工  Enter",preview!=null)){Commit();return;}
                y+=36;
            }
            if(current!=null){
                canvas.Text(x,y,262,26,$"#{current.Id}  {States[(int)current.State]}    {current.Progress:P0}",HudCanvas.gold,14);y+=31;
                if(canvas.ButtonAt(x,y,125,26,"切换工单  N"))CycleJob();
                if(canvas.ButtonAt(x+132,y,128,26,"取消工单  X"))CancelJob();
                y+=32;
            }
            if(preview!=null&&message.Length>0)canvas.Text(x,y,262,23,message,HudCanvas.soft);
        }
    }
}
