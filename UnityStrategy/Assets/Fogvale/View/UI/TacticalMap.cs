using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    internal sealed class TacticalMap
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly UnitOrders unitOrders;
        readonly SquadOrders squads;
        internal TacticalMap(HudCanvas canvas, BattleSession session, UnitOrders unitOrders, SquadOrders squads){
            this.canvas=canvas;
            this.session=session;
            this.unitOrders=unitOrders;
            this.squads=squads;
        }

        // Every terrain texel represents an actual world column. The small and
        // enlarged map share the texture, marker projection and inverse picking.
        internal bool TacticalMapExpanded;
        internal Func<Place,bool> taskAt;
        internal bool taskShortcuts;
        Texture2D chart,referenceChart,chartClouds,dot,triangle,diamond;
        bool leftCaptured,panning,rightCaptured,moveCandidate;
        Vector2 moveStart;
        float mapReceiptUntil;
        string mapReceipt;
        Color32[] chartColors;
        int chartSide=-1,chartSight=-1;
        internal void Invalidate()=>chartSide=-1;
        long chartTerrain=-1;
        byte[] chartInk;
        byte[][] canopy;
        readonly List<TreeState> chartTrees=new List<TreeState>();
        readonly HashSet<int>[] fallen={new HashSet<int>(),new HashSet<int>()};

        internal void ToggleTacticalMap(){
            TacticalMapExpanded=!TacticalMapExpanded;
            panning=moveCandidate=false;
            mapReceiptUntil=0;
            unitOrders.draggingBox=unitOrders.pointOrder=false;
        }
        internal void ReleaseTacticalMap(){
            if(chart!=null)UnityEngine.Object.Destroy(chart);
            if(referenceChart!=null)UnityEngine.Object.Destroy(referenceChart);
            if(chartClouds!=null)UnityEngine.Object.Destroy(chartClouds);
            if(dot!=null)UnityEngine.Object.Destroy(dot);
            if(triangle!=null)UnityEngine.Object.Destroy(triangle);
            if(diamond!=null)UnityEngine.Object.Destroy(diamond);
            chart=referenceChart=chartClouds=dot=triangle=diamond=null;
            leftCaptured=panning=rightCaptured=moveCandidate=false;
            mapReceiptUntil=0;
            chartTrees.Clear();
            foreach(var live in fallen)live.Clear();
        }
        internal static Texture2D ChartImage(int n,string label,bool mips=true)=>
            new Texture2D(n,n,TextureFormat.RGBA32,mips){
                name=label,wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear};
        internal void ResetTacticalMap(){
            ReleaseTacticalMap();
            TacticalMapExpanded=false;chartSide=-1;
            int n=session.World.Size;
            chart=ChartImage(n,"Observed relief");
            chartColors=new Color32[n*n];chartInk=new byte[n*n];
            // The generated canopy is immutable in B. In A a fallen tree is
            // removed from each side's chart only when its root is observed.
            var original=new byte[n*n];
            foreach(var obj in session.Troops.Scene.Objects)if(obj.Tree!=null){
                chartTrees.Add(obj.Tree);
                Canopy(original,obj.Tree.Root,1);
            }
            canopy=new[]{(byte[])original.Clone(),(byte[])original.Clone(),original};

            // Procedural cloud backdrop contains no terrain or intel.
            const int k=128;
            chartClouds=ChartImage(k,"Unsurveyed",false);
            var a=new Color32[k*k];
            for(int i=0;i<a.Length;i++){
                float x=(i%k)/24f,z=(i/k)/24f;
                float f=.72f*Mathf.PerlinNoise(x,z)+.28f*Mathf.PerlinNoise(x*3,z*3);
                a[i]=Color.Lerp(new Color32(22,38,33,255),new Color32(52,76,63,255),f);
            }
            chartClouds.SetPixels32(a);chartClouds.Apply(false,true);
            Texture2D Symbol(string label,Func<float,float,float> coverage){
                var symbol=ChartImage(16,label,false);
                var pixels=new Color32[256];
                for(int i=0;i<pixels.Length;i++){
                    float x=i%16-7.5f,y=i/16-7.5f;
                    pixels[i]=new Color(1,1,1,Mathf.Clamp01(coverage(x,y)));
                }
                symbol.SetPixels32(pixels);symbol.Apply(false,true);
                return symbol;
            }
            dot=Symbol("Friendly",(x,y)=>8-Mathf.Sqrt(x*x+y*y));
            triangle=Symbol("Observed contact",(x,y)=>4.5f+y*.5f-Mathf.Abs(x));
            diamond=Symbol("Mineral deposit",(x,y)=>8.5f-Mathf.Abs(x)-Mathf.Abs(y));
        }
        void Canopy(byte[] mask,Place root,int step){
            int n=session.World.Size;
            for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++){
                if(i*i+j*j>5||!session.World.Inside(root.I+i,root.J+j))continue;
                int id=(root.J+j-session.World.MinXZ)*n+root.I+i-session.World.MinXZ;
                mask[id]=(byte)(mask[id]+step);
            }
        }
        // Only query a neighbouring height if it is already charted. In the
        // all-surveyed comparison use the original immutable geology instead.
        float ChartHeight(Recon sight,int x,int z,float fallback){
            if(!session.World.Inside(x,z))return fallback;
            if(sight!=null){
                int i=sight.Index(x,z);
                return sight.State[i]==0?fallback:sight.Surface[i];
            }
            var c=session.World.Original(x,z);return Mathf.Max(c.Base,c.Water);
        }
        Color32 ChartColor(int i,Recon sight,VoxelWorld terrain,byte[] trees){
            int n=session.World.Size,x=i%n+session.World.MinXZ,z=i/n+session.World.MinXZ;
            var baseCol=session.World.Original(x,z);
            bool edit=terrain.HasEdits(x,z);
            float surface=edit?(float)terrain.Top(x,z):baseCol.Base;
            float sea=(float)terrain.WaterTop(x,z),y=Mathf.Max(surface,sea);
            bool wet=sea>surface;
            bool memory=sight==null||sight.State[i]==1;
            float west=ChartHeight(sight,x-2,z,y),east=ChartHeight(sight,x+2,z,y);
            float northY=ChartHeight(sight,x,z-2,y),south=ChartHeight(sight,x,z+2,y);
            float dx=east-west,dz=south-northY;
            float ridge=Mathf.Clamp((4*y-west-east-northY-south)*.031f,-.10f,.10f);
            float shade=1+ridge+Mathf.Clamp((dx+.68f*dz)*.072f,-.30f,.23f);
            Color color;
            if(wet){
                bool shore=Mathf.Max(Mathf.Max(west,east),Mathf.Max(northY,south))>y;
                color=shore?new Color(.39f,.77f,.81f):new Color(.19f,.53f,.73f);
            }else{
                var skin=edit?terrain.At(x,Mathf.CeilToInt(y)-1,z,true):baseCol.Skin;
                bool intact=skin==baseCol.Skin&&Mathf.Abs(y-baseCol.Base)<.01f;
                byte road=intact?session.Troops.Scene.Roads[i]:(byte)0;
                if(road>45||skin==Block.Path){
                    color=road>145?new Color(1f,.84f,.53f):new Color(.85f,.68f,.42f);
                }else if(skin==Block.Wood||skin==Block.Cobble||skin==Block.Iron){
                    color=new Color(.88f,.63f,.38f);
                }else{
                    color=Color.Lerp(new Color(.61f,.74f,.42f),new Color(.47f,.64f,.40f),Mathf.Clamp01(y/135));
                    float rock=skin==Block.Stone||skin==Block.Gravel?1:Mathf.Clamp01((Mathf.Abs(dx)+Mathf.Abs(dz)-2)*.14f);
                    color=Color.Lerp(color,Color.Lerp(new Color(.61f,.56f,.48f),new Color(.88f,.86f,.79f),Mathf.Clamp01(y/235)),rock);
                    if(skin==Block.Sand)color=new Color(.86f,.78f,.54f);
                    if(intact)color=Color.Lerp(color,new Color(.12f,.37f,.25f),
                        trees[i]>0?.96f:baseCol.Forest/330f*(1-rock));
                    color*=shade;color.a=1;
                }
            }
            if(memory)color=Color.Lerp(color,new Color(.11f,.20f,.16f),.31f);
            return color;
        }
        Texture2D ChartTexture(){
            if(canvas.comparison==2)return null;
            int n=session.World.Size;
            if(canvas.comparison==1){
                if(referenceChart==null){
                    var pixels=new Color32[n*n];
                    var initial=session.View.ObservedMap;
                    for(int i=0;i<pixels.Length;i++)
                        pixels[(n-1-i/n)*n+i%n]=ChartColor(i,null,initial,canopy[2]);
                    referenceChart=ChartImage(n,"Original relief");
                    referenceChart.SetPixels32(pixels);referenceChart.Apply(true,true);
                }
                return referenceChart;
            }
            var sight=session.Game.Sight;int side=session.Game.Active;
            var terrain=session.View.ObservedMap;
            bool reset=chartSide!=side;
            if(reset){
                Array.Clear(chartInk,0,chartInk.Length);
                Array.Clear(chartColors,0,chartColors.Length);
            }
            long revision=terrain.Revision;
            bool changed=reset||revision!=chartTerrain;
            if(!changed&&chartSight==sight.Revision&&Time.unscaledTime<canvas.nextMap)return chart;
            canvas.nextMap=Time.unscaledTime+.25f;
            bool treesChanged=false;
            foreach(var tree in chartTrees){
                int i=sight.Index(tree.Root.I,tree.Root.J);
                if(sight.State[i]==2&&tree.Phase==TreePhase.Removed&&fallen[side].Add(i)){
                    Canopy(canopy[side],tree.Root,-1);treesChanged=true;
                }
            }
            if(!changed&&!treesChanged&&chartSight==sight.Revision)return chart;
            bool upload=reset;
            foreach(int i in sight.Explored){
                byte state=sight.State[i];
                if(state==0||chartInk[i]==state&&!treesChanged&&(!changed||state!=2))continue;
                chartInk[i]=state;upload=true;
                chartColors[(n-1-i/n)*n+i%n]=ChartColor(i,sight,terrain,canopy[side]);
            }
            chartSide=side;chartSight=sight.Revision;chartTerrain=revision;
            if(upload){chart.SetPixels32(chartColors);chart.Apply(true,false);}
            return chart;
        }

        Rect ChartRect(float w,float h){
            if(!TacticalMapExpanded)return new Rect(26,h-225,198,198);
            float extent=Mathf.Min(Mathf.Min(w-56,h-132),890);
            return new Rect((w-extent)*.5f,(h-extent)*.5f,extent,extent);
        }
        Rect ChartHeader(Rect map)=>new Rect(map.x,map.y-(TacticalMapExpanded?40:31),map.width,TacticalMapExpanded?38:29);
        Vector2 ChartPosition(Rect map){
            float axis(float t)=>Mathf.Clamp(session.World.MinXZ-.5f+t*session.World.Size,session.World.MinXZ,session.World.MaxXZ);
            return new Vector2(axis((canvas.pointer.x-map.x)/map.width),axis((canvas.pointer.y-map.y)/map.height));
        }
        internal bool TacticalPointer(Mouse m,float w,float h){
            var map=ChartRect(w,h);
            bool expanded=TacticalMapExpanded,inside=map.Contains(canvas.pointer);
            bool header=ChartHeader(map).Contains(canvas.pointer);
            var left=m.leftButton;var right=m.rightButton;
            // Capture the press, including header presses that change the map bounds.
            // Releasing a map drag over the world must not finish a pending work area.
            if(left.wasPressedThisFrame){
                moveCandidate=false;
                leftCaptured=expanded||new Rect(16,h-259,219,243).Contains(canvas.pointer);
                panning=inside;
                if(header||expanded&&!inside)ToggleTacticalMap();
            }
            if(right.wasPressedThisFrame){
                rightCaptured=inside||header||expanded;
                moveCandidate=inside&&!leftCaptured&&!left.isPressed&&!unitOrders.draggingBox;
                moveStart=m.position.ReadValue();
            }
            bool over=leftCaptured||rightCaptured||inside||header||expanded;
            if(panning&&inside&&(left.isPressed||left.wasPressedThisFrame)){
                Vector2 at=ChartPosition(map);
                session.Rig.Frame(at.x,at.y,session.Rig.Span,session.Rig.Heading);
            }
            if(moveCandidate&&(!inside||(moveStart-m.position.ReadValue()).sqrMagnitude>36))moveCandidate=false;
            if(moveCandidate&&right.wasReleasedThisFrame&&canvas.comparison==0&&session.Game.Result==0&&(taskShortcuts||unitOrders.selection.Count>0)){
                Vector2 at=ChartPosition(map);
                int i=Mathf.FloorToInt(at.x+.5f),j=Mathf.FloorToInt(at.y+.5f);
                var goal=new Place(i,session.View.ObservedMap.Top(i,j),j);
                if(taskShortcuts)taskAt?.Invoke(goal);
                else squads.SquadMove(goal);
                if(expanded&&!taskShortcuts){
                    mapReceipt=unitOrders.feedback;
                    mapReceiptUntil=Time.unscaledTime+2;
                }
            }
            if(!left.isPressed)leftCaptured=panning=false;
            if(!right.isPressed)rightCaptured=moveCandidate=false;
            return over;
        }

        void Pip(Vector2 p,float r,Texture2D symbol,Color color){
            GUI.color=color;GUI.DrawTexture(new Rect(p.x-r,p.y-r,2*r,2*r),symbol);GUI.color=Color.white;
        }
        void UnitSymbol(Vector2 p,Color fill,bool friendly,bool selected){
            float r=TacticalMapExpanded?(friendly?4:5.5f):(friendly?2.2f:3.2f);
            var symbol=friendly?dot:triangle;
            if(selected){
                // The ring denotes selection. The core always keeps its faction paint.
                float rim=TacticalMapExpanded?2.3f:1.5f;
                Pip(p,r+rim+2,symbol,HudCanvas.mapShadow);
                Pip(p,r+rim+1,symbol,HudCanvas.ink);
            }
            Pip(p,r+1.2f,symbol,HudCanvas.mapShadow);
            Pip(p,r,symbol,fill);
        }
        void Deposit(Vector2 p){
            float r=TacticalMapExpanded?8:4.6f;
            Pip(p,r+2,diamond,HudCanvas.mapShadow);
            Pip(p,r,diamond,HudCanvas.oreColor);
            Pip(p,r*.41f,diamond,HudCanvas.mapShadow);
        }
        void ChartSite(Vector2 p,float r,Color fill,bool command){
            canvas.FrameBox(new Rect(p.x-r-1,p.y-r-1,2*r+2,2*r+2),fill,HudCanvas.mapShadow);
            if(command){
                canvas.Shade(new Rect(p.x-r+1,p.y-1,2*r-2,2),HudCanvas.mapShadow);
                canvas.Shade(new Rect(p.x-1,p.y-r+1,2,2*r-2),HudCanvas.mapShadow);
            }else if(TacticalMapExpanded)canvas.Shade(new Rect(p.x-2,p.y-2,4,4),HudCanvas.mapShadow);
        }
        void ChartKey(Rect map){
            float x=map.x,y=map.yMax+2;
            float step=Mathf.Min(64,map.width/11f);
            if(canvas.comparison==0){
                int side=session.Game.Active;
                Color mine=SquadOrders.SideColor(side);
                Vector2 Slot(int k,string label){
                    float left=x+step*k;
                    canvas.Text(left+18,y,step-18,20,label,HudCanvas.ink,12);
                    return new Vector2(left+8,y+10);
                }
                UnitSymbol(Slot(0,"己军"),mine,true,false);
                UnitSymbol(Slot(1,"敌军"),HudCanvas.ink,false,false);
                UnitSymbol(Slot(2,"已选"),mine,true,true);
                ChartSite(Slot(3,"建筑"),5,HudCanvas.ink,false);
                ChartSite(Slot(4,"总部"),6,HudCanvas.ink,true);
                Deposit(Slot(5,"矿点"));

                int seats=Mathf.Min(LaunchOptions.MaxBots+1,session.Game.Teams.Length);
                float stride=Mathf.Min(86,(map.width-140)/seats);
                for(int i=0;i<seats;i++){
                    float left=x+i*stride;
                    var color=SquadOrders.SideColor(i);
                    canvas.Shade(new Rect(left+2,y+25,12,10),color);
                    canvas.Text(left+18,y+20,stride-18,20,Livery.Label(i)+(i==side?"·我方":""),i==side?HudCanvas.ink:HudCanvas.soft,12,i==side);
                }
            }
            if(canvas.comparison!=2){
                void Terrain(int k,Color mark,string label){
                    float left=x+((canvas.comparison==0?6:0)+k)*step;
                    canvas.Shade(new Rect(left+4,y+5,10,10),mark);
                    canvas.Text(left+18,y,step-18,20,label,HudCanvas.soft,12);
                }
                Terrain(0,new Color(.16f,.41f,.29f),"林地");
                Terrain(1,new Color(.59f,.72f,.44f),"平原");
                Terrain(2,new Color(.74f,.69f,.61f),"山地");
                Terrain(3,new Color(.24f,.61f,.76f),"水域");
                Terrain(4,new Color(.98f,.81f,.5f),"道路");
            }
            canvas.Text(map.xMax-136,y+20,136,20,"Esc 或点图外收起",HudCanvas.soft,12,false,true);
        }
        void Graticule(Rect map){
            float edge=map.width;
            bool full=TacticalMapExpanded;
            int intervals=full?32:16;
            for(int i=1;i<intervals;i++){
                bool major=i%(intervals/8)==0;
                float v=edge*i/intervals;
                float tick=major?(full?8:4):(full?4:2);
                Color ink=major?HudCanvas.gold:HudCanvas.soft;
                if(major&&full){
                    var grid=new Color(.82f,.88f,.71f,i==intervals/2?.19f:.095f);
                    canvas.Shade(new Rect(0,v,edge,1),grid);
                    canvas.Shade(new Rect(v,0,1,edge),grid);
                }
                canvas.Shade(new Rect(0,v,tick,1),ink);
                canvas.Shade(new Rect(v,0,1,tick),ink);
                canvas.Shade(new Rect(edge-tick,v,tick,1),ink);
                canvas.Shade(new Rect(v,edge-tick,1,tick),ink);
            }
            if(full&&map.Contains(canvas.pointer)){
                Vector2 p=canvas.pointer-map.position;
                canvas.Shade(new Rect(p.x-1,0,2,13),HudCanvas.ink);
                canvas.Shade(new Rect(0,p.y-1,13,2),HudCanvas.ink);
            }
        }
        void ChartTitle(Rect map,Rect title){
            bool full=TacticalMapExpanded;
            float size=full?16:12;
            canvas.Symbol(10,title.x,title.center.y-size*.5f,size,HudCanvas.gold);
            canvas.Text(title.x+size+4,title.y,full?74:57,title.height,"战术地图",HudCanvas.ink,full?17:13,true);
            canvas.Text(title.x+(full?94:74),title.y,66,title.height,session.World.Size+" m",HudCanvas.soft);
            if(full){
                bool hover=map.Contains(canvas.pointer);
                var focus=session.Rig.Focus;
                Vector2 pos=hover?ChartPosition(map):new Vector2(focus.x,focus.z);
                int x=Mathf.FloorToInt(pos.x+.5f),z=Mathf.FloorToInt(pos.y+.5f);
                canvas.Text(title.x+151,title.y,89,title.height,$"主格 {session.World.Size/8f:0.#} m",HudCanvas.soft);
                string guide=canvas.comparison==0?(taskShortcuts?"左键定位　右键派兵":"左键定位　右键调兵 / 选点时取消"):canvas.comparison==1?"B  全部已探明":"C  全部未探明";
                bool receipt=canvas.comparison==0&&Time.unscaledTime<mapReceiptUntil;
                canvas.Text(title.x+242,title.y,Mathf.Max(0,title.width-501),title.height,receipt?mapReceipt:guide,receipt?HudCanvas.gold:HudCanvas.soft,13,receipt);
                canvas.FrameBox(new Rect(title.xMax-255,title.y+4,174,title.height-8),HudCanvas.tile,HudCanvas.line);
                canvas.Text(title.xMax-255,title.y,174,title.height,$"{(hover?"指针":"视点")}   X {x}   Z {z}",HudCanvas.ink,13,true,true);
            }
            // HudPointer owns click dispatch. Never mutate state during repaint.
            canvas.ButtonAt(title.xMax-(full?70:54),title.y+2,full?70:54,title.height-4,full?"收起":"放大",full);
        }
        internal void DrawTacticalMap(float w,float h){
            var map=ChartRect(w,h);var title=ChartHeader(map);
            bool expanded=TacticalMapExpanded;
            if(expanded){
                canvas.Shade(new Rect(0,0,w,h),HudCanvas.shadow);
                canvas.Casing(new Rect(map.x-13,map.y-47,map.width+26,map.height+90),HudCanvas.gold);
                ChartKey(map);
            }else canvas.Casing(new Rect(16,h-259,219,243),HudCanvas.gold);
            ChartTitle(map,title);
            canvas.FrameBox(new Rect(map.x-2,map.y-2,map.width+4,map.height+4),HudCanvas.mapShadow,HudCanvas.line);
            GUI.DrawTexture(map,chartClouds);
            var terrain=ChartTexture();
            if(terrain!=null)GUI.DrawTexture(map,terrain);
            GUI.BeginGroup(map);
            Graticule(map);
            float scale=map.width/session.World.Size;
            Vector2 Point(float x,float z)=>new Vector2(x-session.World.MinXZ+.5f,z-session.World.MinXZ+.5f)*scale;
            for(int i=0;i<4;i++){
                var ray=session.mapCamera.ViewportPointToRay(new Vector3(i==1||i==2?1:0,i>=2?1:0,0));
                var p=ray.GetPoint((session.Rig.Focus.y-ray.origin.y)/ray.direction.y);
                canvas.footprint[i]=Point(p.x,p.z);
            }
            for(int i=0;i<4;i++)canvas.Stroke(canvas.footprint[i],canvas.footprint[(i+1)%4],expanded?1.3f:1f,HudCanvas.ink,map.width-1);
            if(canvas.comparison==0){
                foreach(var m in session.World.Camps.Mines){
                    Deposit(Point((float)m.X,(float)m.Z));
                }
                foreach(var b in session.Game.Posts){
                    bool ally=b.Side==session.Game.Active;
                    if(!ally&&!session.Game.Visible(session.Game.Active,b.At.I,b.At.J)||b.Hp<=0)continue;
                    bool main=b.Kind==Facility.Command;
                    ChartSite(Point((float)b.At.X,(float)b.At.Z),main?(expanded?8:4):(expanded?5:2.5f),
                        SquadOrders.SideColor(b.Side),main);
                }
                foreach(var u in session.Troops.Units)if(session.Game.See(u)&&!unitOrders.selection.Contains(u)){
                    UnitSymbol(Point((float)u.Position.X,(float)u.Position.Z),SquadOrders.SideColor(u.Side),u.Side==session.Game.Active,false);
                }
                // Draw selected units last so a nearby formation cannot cover their rings.
                foreach(var u in unitOrders.selection)if(session.Game.See(u)){
                    UnitSymbol(Point((float)u.Position.X,(float)u.Position.Z),SquadOrders.SideColor(u.Side),u.Side==session.Game.Active,true);
                }
            }
            GUI.EndGroup();
        }
    }
}
