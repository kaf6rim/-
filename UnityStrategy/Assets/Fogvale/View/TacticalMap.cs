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
        Texture2D chart,referenceChart,chartClouds,dot;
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
            unitOrders.draggingBox=unitOrders.pointOrder=false;
        }
        internal void ReleaseTacticalMap(){
            if(chart!=null)UnityEngine.Object.Destroy(chart);
            if(referenceChart!=null)UnityEngine.Object.Destroy(referenceChart);
            if(chartClouds!=null)UnityEngine.Object.Destroy(chartClouds);
            if(dot!=null)UnityEngine.Object.Destroy(dot);
            chart=referenceChart=chartClouds=dot=null;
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
                a[i]=Color.Lerp(new Color(.15f,.23f,.28f),new Color(.4f,.50f,.55f),f);
            }
            chartClouds.SetPixels32(a);chartClouds.Apply(false,true);
            dot=ChartImage(16,"Unit pip",false);
            var disk=new Color32[256];
            for(int i=0;i<disk.Length;i++){
                float dx=i%16-7.5f,dz=i/16-7.5f;
                disk[i]=new Color(1,1,1,Mathf.Clamp01(8-Mathf.Sqrt(dx*dx+dz*dz)));
            }
            dot.SetPixels32(disk);dot.Apply(false,true);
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
            if(memory)color=Color.Lerp(color,new Color(.11f,.20f,.26f),.31f);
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
        internal bool TacticalPointer(Mouse m,float w,float h){
            var map=ChartRect(w,h);
            bool expanded=TacticalMapExpanded;
            if(ChartHeader(map).Contains(canvas.pointer)){
                if(m.leftButton.wasPressedThisFrame)ToggleTacticalMap();
                return true;
            }
            if(map.Contains(canvas.pointer)){
                if(m.leftButton.isPressed||m.rightButton.wasPressedThisFrame){
                    float axis(float t)=>Mathf.Clamp(session.World.MinXZ-.5f+t*session.World.Size,session.World.MinXZ,session.World.MaxXZ);
                    float x=axis((canvas.pointer.x-map.x)/map.width),z=axis((canvas.pointer.y-map.y)/map.height);
                    if(m.leftButton.isPressed)session.Rig.Frame(x,z,session.Rig.Span,session.Rig.Heading);
                    else if(canvas.comparison==0&&session.Game.Result==0&&unitOrders.selection.Count>0){
                        int i=Mathf.FloorToInt(x+.5f),j=Mathf.FloorToInt(z+.5f);
                        squads.SquadMove(new Place(i,session.View.ObservedMap.Top(i,j),j));
                    }
                }
                return true;
            }
            if(expanded&&m.leftButton.wasPressedThisFrame)ToggleTacticalMap();
            return expanded;
        }
        void ChartDot(Vector2 p,float r,Color fill){
            void Ring(float size,Color color){
                GUI.color=color;GUI.DrawTexture(new Rect(p.x-size,p.y-size,2*size,2*size),dot);
            }
            Ring(r+1.2f,HudCanvas.mapShadow);Ring(r,fill);GUI.color=Color.white;
        }
        void ChartSite(Vector2 p,float r,Color fill,bool command){
            canvas.FrameBox(new Rect(p.x-r-1,p.y-r-1,2*r+2,2*r+2),fill,HudCanvas.mapShadow);
            if(command){
                canvas.Shade(new Rect(p.x-r+1,p.y-1,2*r-2,2),HudCanvas.mapShadow);
                canvas.Shade(new Rect(p.x-1,p.y-r+1,2,2*r-2),HudCanvas.mapShadow);
            }else if(TacticalMapExpanded)canvas.Shade(new Rect(p.x-2,p.y-2,4,4),HudCanvas.mapShadow);
        }
        void ChartKey(Rect map){
            float x=map.x,y=map.yMax+8;
            if(canvas.comparison==0){
                ChartDot(new Vector2(x+6,y+13),4.5f,HudCanvas.gold);canvas.Text(x+17,y,43,26,"部队",HudCanvas.ink);
                ChartSite(new Vector2(x+74,y+13),5,HudCanvas.friendlyInk,false);canvas.Text(x+87,y,43,26,"建筑",HudCanvas.ink);
                ChartDot(new Vector2(x+140,y+13),4.5f,HudCanvas.enemyInk);canvas.Text(x+152,y,80,26,"当前敌情",HudCanvas.ink);
            }
            if(canvas.comparison!=2){
                void KeyColor(float left,Color mark,string caption){
                    canvas.Shade(new Rect(left,y+8,12,12),mark);canvas.Text(left+18,y,46,26,caption,HudCanvas.ink);
                }
                float start=x+(canvas.comparison==0?235:0);
                KeyColor(start,new Color(.16f,.41f,.29f),"林地");
                KeyColor(start+67,new Color(.59f,.72f,.44f),"平原");
                KeyColor(start+134,new Color(.74f,.69f,.61f),"山地");
                KeyColor(start+201,new Color(.24f,.61f,.76f),"水域");
                KeyColor(start+268,new Color(.98f,.81f,.5f),"道路");
            }
            if(map.width>=720)canvas.Text(map.xMax-158,y,158,26,"Esc 或点图外收起",HudCanvas.soft,13,false,true);
        }
        internal void DrawTacticalMap(float w,float h){
            var map=ChartRect(w,h);var title=ChartHeader(map);
            bool expanded=TacticalMapExpanded;
            if(expanded){
                canvas.Shade(new Rect(0,0,w,h),new Color(.017f,.046f,.047f,.73f));
                canvas.FrameBox(new Rect(map.x-13,map.y-47,map.width+26,map.height+90),HudCanvas.panel,HudCanvas.line);
                ChartKey(map);
            }else canvas.FrameBox(new Rect(16,h-259,219,243),HudCanvas.panel,HudCanvas.line);
            canvas.Text(title.x,title.y,80,title.height,"战术地图",HudCanvas.ink,expanded?17:13,true);
            canvas.Text(title.x+82,title.y,66,title.height,session.World.Size+" m",HudCanvas.soft);
            if(expanded)canvas.Text(title.x+153,title.y,map.width-260,title.height,
                canvas.comparison==0?"左键定位　右键调兵　·　琥珀标记为矿点":canvas.comparison==1?"B　全部已探明":"C　全部未探明",HudCanvas.soft);
            // HudPointer owns click dispatch. Never mutate state during repaint.
            canvas.ButtonAt(title.xMax-(expanded?70:54),title.y+2,expanded?70:54,title.height-4,expanded?"收起":"放大",expanded);
            GUI.DrawTexture(map,chartClouds);
            var terrain=ChartTexture();
            if(terrain!=null)GUI.DrawTexture(map,terrain);
            GUI.BeginGroup(map);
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
                    var pt=Point((float)m.X,(float)m.Z);
                    ChartDot(pt,expanded?7:3.6f,HudCanvas.oreColor);
                    ChartDot(pt,expanded?2:1,HudCanvas.mapShadow);
                }
                foreach(var b in session.Game.Posts){
                    bool ally=b.Side==session.Game.Active;
                    if(!ally&&!session.Game.Visible(session.Game.Active,b.At.I,b.At.J)||b.Hp<=0)continue;
                    bool main=b.Kind==Facility.Command;
                    ChartSite(Point((float)b.At.X,(float)b.At.Z),main?(expanded?8:4):(expanded?5:2.5f),
                        SquadOrders.SideColor(b.Side),main);
                }
                foreach(var u in session.Troops.Units)if(session.Game.See(u)){
                    var p=Point((float)u.Position.X,(float)u.Position.Z);
                    bool selectedUnit=unitOrders.selection.Contains(u);
                    ChartDot(p,(expanded?3.8f:2.1f)+(selectedUnit?1:0),
                        selectedUnit?Color.white:SquadOrders.SideColor(u.Side));
                }
            }
            GUI.EndGroup();
        }
    }
}
