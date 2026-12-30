using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace Fogvale {
    public sealed partial class FogvaleGame {
        bool compact;
        int formation;
        Foundation quote;
        static readonly string[] formations={"自由","横队","纵队","楔形"};
        static readonly Color oreColor=new Color(1,.68f,.14f);
        static readonly Color[] colors={friendlyInk,enemyInk,new Color(.83f,.52f,1),new Color(.49f,.91f,.28f),new Color(1,.43f,.74f),new Color(.37f,.63f,1)};
        static Color SideColor(int side)=>side==0?friendlyInk:side==1?enemyInk:colors[side%colors.Length];
        void CycleFormation(){formation=(formation+1)%formations.Length;feedback="阵型  "+formations[formation]+"    F 切换";}
        void ReadSquadKeys(Keyboard k){
            if(k.bKey.wasPressedThisFrame)compact=!compact;
            if(k.fKey.wasPressedThisFrame)CycleFormation();
            if(k.mKey.wasPressedThisFrame){LeaveMode();placing=Facility.Extractor;quote=null;}
            for(int i=0;i<9;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){
                if(k.ctrlKey.isPressed){
                    commandGroups[i]=new HashSet<Unit>(selection);
                    feedback=$"编队 {i+1}   ·   {selection.Count} 人车";return;
                }
                var g=commandGroups[i];if(g==null)return;
                if(!k.shiftKey.isPressed)selection.Clear();
                foreach(var u in g)if(u.Ready&&u.Side==Game.Active)selection.Add(u);
                SelectCrew();feedback=$"已选编队 {i+1}    ·    {selection.Count} 人车";
            }
        }
        void SquadMove(Place at){
            int n=0;
            if(formation==0&&!attackWalk)n=Troops.MoveGroup(selection,at);
            else{
                var list=new List<Unit>(selection);list.Sort((a,b)=>a.Id.CompareTo(b.Id));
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
                    var legal=u.Spec.Air?point:Troops.Map.Nearest(point,u.Spec,9);
                    if(legal.HasValue&&(attackWalk?Game.March(u,legal.Value):Troops.MoveGroup(new[]{u},legal.Value)>0))n++;
                }
            }
            feedback=$"{(attackWalk?"攻击移动":"移动")}  {n}/{selection.Count}    ·    {at.I}, {at.J}";attackWalk=false;
        }
        Vector2 AtHud(Place p){
            var pt=mapCamera.WorldToScreenPoint(new Vector3((float)p.X,(float)p.Y+.4f,(float)p.Z));
            return new Vector2(pt.x,Screen.height-pt.y)/HudScale;
        }
        void FieldOrdersHud(float w,float h){
            foreach(var m in World.Camps.Mines){
                var p=AtHud(m);if(p.x<15||p.y<94||p.x>w-15||p.y>h-20)continue;
                if(Game.Visible(Game.Active,m.I,m.J)&&Game.Posts.Exists(b=>b.Hp>0&&b.Kind==Facility.Extractor&&b.At.Distance(m)<1))continue;
                FrameBox(new Rect(p.x-19,p.y-11,38,22),panel,oreColor);
                Text(p.x-18,p.y-11,36,22,"矿",oreColor,14,true,true);
            }
            if(placing.HasValue&&quote!=null){
                foreach(var step in quote.Steps){
                    var p=AtHud(new Place(step.X,step.Y+1,step.Z));Shade(new Rect(p.x-3,p.y-3,6,6),oreColor);
                }
                cursor.startColor=cursor.endColor=quote.Error!=""||quote.Cost>Game.Current.Ore?enemyInk:friendlyInk;
            }else cursor.startColor=cursor.endColor=Color.white;
            int count=0;
            foreach(var u in selection){
                if(!u.Ready||!u.Target.HasValue)continue;
                if(count++>=16)break;
                Color c=u.Retreating?gold:u.Attacking?enemyInk:friendlyInk;
                var start=AtHud(u.Position);
                for(int j=0;j<=u.Path.Count&&j<48;j++){
                    var dest=j==u.Path.Count?u.Target.Value:u.Path[j].End;
                    var p=AtHud(dest);
                    if(j==u.Path.Count){FrameBox(new Rect(p.x-4,p.y-4,8,8),panel,c);break;}
                    var d=p-start;
                    var old=GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,start);
                    Shade(new Rect(start.x,start.y,d.magnitude,1.45f),c);GUI.matrix=old;
                    start=p;
                }
            }
            if(Game.Current.Defeated)Text(35,79,430,34,"己方总部已失守  ·  可生成新战区",gold,18,true);
        }
    }
}
