using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace Fogvale {
    internal sealed class SquadOrders
    {
        readonly HudCanvas canvas;
        readonly BattleSession session;
        readonly MapTools terrainTools;
        readonly UnitOrders unitOrders;
        readonly ProjectControls worksUI;
        internal SquadOrders(
            HudCanvas canvas, BattleSession session, MapTools terrainTools, UnitOrders unitOrders,
            ProjectControls worksUI){
            this.canvas=canvas;
            this.session=session;
            this.terrainTools=terrainTools;
            this.unitOrders=unitOrders;
            this.worksUI=worksUI;
        }
        internal System.Action<string,bool> report;
        internal bool attackWalk;
        internal Facility? placing;
        internal bool compact,defence;
        internal int formation;
        internal Foundation quote;
        internal static readonly string[] formations={"自由","横队","纵队","楔形"};
        internal static Color SideColor(int side)=>Livery.ColorFor(side);
        internal void CycleFormation(){formation=(formation+1)%formations.Length;unitOrders.feedback="阵型  "+formations[formation]+"    F 切换";}
        internal void ReadSquadKeys(Keyboard k){
            if(k.bKey.wasPressedThisFrame){compact=!compact;canvas.panelStart=Time.unscaledTime;}
            if(k.fKey.wasPressedThisFrame)CycleFormation();
            for(int i=0;i<9;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){
                if(k.ctrlKey.isPressed){
                    unitOrders.commandGroups[i]=new HashSet<Unit>(unitOrders.selection);
                    unitOrders.feedback=$"编队 {i+1}   ·   {unitOrders.selection.Count} 人车";report?.Invoke(unitOrders.feedback,false);return;
                }
                var g=unitOrders.commandGroups[i];if(g==null)return;
                if(!k.shiftKey.isPressed)unitOrders.selection.Clear();
                foreach(var u in g)if(u.Ready&&u.Side==session.Game.Active)unitOrders.selection.Add(u);
                worksUI.SelectCrew();unitOrders.feedback=$"已选编队 {i+1}    ·    {unitOrders.selection.Count} 人车";report?.Invoke(unitOrders.feedback,false);
            }
        }
        internal void SquadMove(Place at){
            int n=0;
            if(formation==0&&!attackWalk)n=session.Troops.MoveGroup(unitOrders.selection,at);
            else{
                var list=new List<Unit>(unitOrders.selection);list.Sort((a,b)=>a.Id.CompareTo(b.Id));
                var dir=Vector2.zero;
                foreach(var u in list)dir+=new Vector2((float)(at.X-u.Position.X),(float)(at.Z-u.Position.Z));
                dir=dir.sqrMagnitude>.001f?dir.normalized:Vector2.up;
                var flank=new Vector2(dir.y,-dir.x);
                for(int i=0;i<list.Count;i++){
                    var u=list[i];int slot=i%10,row=i/10;
                    float side=slot-(Mathf.Min(10,list.Count-row*10)-1)*.5f;
                    var d=formation==1?side*flank-row*dir:formation==2?row*flank-slot*dir:
                        formation==3?side*flank-(Mathf.Abs(side)+row*2)*dir:Vector2.zero;
                    var point=new Place(at.X+3.7*d.x,at.Y,at.Z+3.7*d.y);
                    var legal=u.Spec.Air?point:session.Troops.Map.Nearest(point,u.Spec,9);
                    if(legal.HasValue&&(attackWalk?session.Game.March(u,legal.Value):session.Troops.MoveGroup(new[]{u},legal.Value)>0))n++;
                }
            }
            unitOrders.feedback=$"{(attackWalk?"攻击移动":"移动")}  {n}/{unitOrders.selection.Count}    ·    {at.I}, {at.J}";attackWalk=false;
            report?.Invoke(unitOrders.feedback+(n==0?"  /  请换一个落点":""),n==0);
        }
        Vector2 AtHud(Place p){
            var pt=session.mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y+.4f,(float)p.Z));
            return new Vector2(pt.x,Screen.height-pt.y)/canvas.HudScale;
        }
        internal void FieldOrdersHud(float w,float h){
            foreach(var m in session.World.Camps.Mines){
                var p=AtHud(m);if(p.x<15||p.y<94||p.x>w-15||p.y>h-20)continue;
                if(session.Game.Visible(session.Game.Active,m.I,m.J)&&session.Game.Posts.Exists(b=>b.Hp>0&&b.Kind==Facility.Extractor&&b.At.Distance(m)<1))continue;
                canvas.FrameBox(new Rect(p.x-19,p.y-11,38,22),HudCanvas.panel,HudCanvas.oreColor);
                canvas.Text(p.x-18,p.y-11,36,22,"矿",HudCanvas.oreColor,14,true,true);
            }
            if(placing.HasValue&&quote!=null){
                foreach(var step in quote.Steps){
                    var p=AtHud(new Place(step.X,step.Y+1,step.Z));canvas.Shade(new Rect(p.x-3,p.y-3,6,6),HudCanvas.oreColor);
                }
                terrainTools.cursor.startColor=terrainTools.cursor.endColor=quote.Error!=""||quote.Cost>session.Game.Current.Ore?HudCanvas.enemyInk:HudCanvas.friendlyInk;
            }else terrainTools.cursor.startColor=terrainTools.cursor.endColor=Color.white;
            int count=0;
            foreach(var u in unitOrders.selection){
                if(!u.Ready||!u.Target.HasValue||u.Focus.HasValue)continue;
                if(count++>=16)break;
                Color c=u.Retreating?HudCanvas.gold:u.Attacking?HudCanvas.enemyInk:HudCanvas.friendlyInk;
                var start=AtHud(u.Position);
                for(int j=0;j<=u.Path.Count&&j<48;j++){
                    var dest=j==u.Path.Count?u.Target.Value:u.Path[j].End;
                    var p=AtHud(dest);
                    if(j==u.Path.Count){canvas.FrameBox(new Rect(p.x-4,p.y-4,8,8),HudCanvas.panel,c);break;}
                    var d=p-start;
                    var old=GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,start);
                    canvas.Shade(new Rect(start.x,start.y,d.magnitude,1.45f),c);GUI.matrix=old;
                    start=p;
                }
            }
            if(session.Game.Current.Defeated)canvas.Text(35,79,430,34,"己方总部已失守  ·  可生成新战区",HudCanvas.gold,18,true);
        }
    }
}
