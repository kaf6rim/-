using System;
using UnityEngine;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    internal sealed partial class RulesDesk
    {
        static string GridClock(HomeField field)=>$"{field.Remaining/60:00}:{field.Remaining%60:00}";
        bool GridReadable=>session.Game.Result==0&&!miniMap.TacticalMapExpanded&&
            desk!=Desk.Plan&&desk!=Desk.Place&&desk!=Desk.Works&&!onTarget;

        bool GridHeader(){
            var field=session.Game.HomeField(Side);
            if(field.Radius==0||session.Game.Result!=0||session.Works.Time>TrialRules.GridEnd+8)return false;
            var tint=field.Remaining<=60?hot:gold;
            var box=new Rect(24,21,166,47);
            if(GridReadable&&field.Remaining>0){
                canvas.RegisterControl("护罩倒计时",box);
                if(box.Contains(canvas.pointer)){
                    canvas.FrameBox(box,tile,tint);
                    if(canvas.clicking){ToggleGrid();return true;}
                }
            }
            canvas.Text(68,20,127,26,field.Remaining==0?"护罩已破碎":"护罩   "+GridClock(field),tint,17,true);
            canvas.Text(68,44,127,20,field.Remaining==0?"备用电源熔断":
                $"{Livery.Label(Side)}  {(field.Strength<1?"衰减":"稳压")}  {field.Strength:0%}",soft,13);
            return true;
        }
        void ToggleGrid(){
            if(canvas.sound)canvas.strike?.Invoke(false);
            if(desk==Desk.Grid)CloseDesk();else OpenDesk(Desk.Grid);
        }

        // The marker follows the physical crown, independent of camera pitch and HUD scale.
        Rect GridBeacon(float w,float h){
            if(!GridReadable||desk==Desk.Book)return default;
            var field=session.Game.HomeField(Side);
            if(field.Strength<=0)return default;
            var at=field.Center;
            var v=session.mapCamera.WorldToScreenPoint(new Vector3((float)at.X,(float)(at.Y+.3+field.Radius*.62),(float)at.Z));
            if(v.z<=0)return default;
            float x=v.x/canvas.HudScale,y=(Screen.height-v.y)/canvas.HudScale;
            float baseY=Dot(at).y;
            y=Mathf.Min(y,baseY-77);
            if(baseY>=191&&baseY<h)y=Mathf.Max(114,y);
            var box=new Rect(x-25,y-23,50,46);
            if(y>=145){box.x-=31;box.width+=62;box.y-=31;box.height+=31;}
            if(box.x<6||box.xMax>w-6||box.y<76||box.yMax>=h-8||
               box.x<236&&box.yMax>=h-259||WatchHit(box.center)||desk!=Desk.Map&&box.Overlaps(Sheet(w,h)))return default;
            return box;
        }
        float gridHover;
        Rect GridLabel(Rect box,float w){
            float width=112+98*Mathf.SmoothStep(0,1,gridHover);
            return new Rect(Mathf.Clamp(box.center.x-width/2,5,w-width-5),box.y,width,27);
        }
        Rect GridDot(Rect box)=>new Rect(box.center.x-23,box.yMax-45,46,44);
        bool OnGrid(Rect box,float w)=>box.width>0&&(GridDot(box).Contains(canvas.pointer)||
            box.height>46&&GridLabel(box,w).Contains(canvas.pointer));
        void PaintBeacon(float w,float h){
            var box=GridBeacon(w,h);
            if(box.width<=0)return;
            Vector2 c=new Vector2(box.center.x,box.yMax-23);
            bool over=OnGrid(box,w);
            canvas.RegisterControl("阵列波纹",GridDot(box));
            if(canvas.clicking){if(over)ToggleGrid();return;}
            var field=session.Game.HomeField(Side);
            var color=SquadOrders.SideColor(Side);
            float power=(float)field.Strength;
            // The ripple is a visual hover cue. Pausing does not spend simulation time.
            float phase=Mathf.Repeat(Time.unscaledTime*.73f,1);
            canvas.Pulse(c,color,power,phase,over||desk==Desk.Grid);
            if(box.height>46){
                gridHover=Mathf.MoveTowards(gridHover,over?1:0,Time.unscaledDeltaTime*9);
                var hint=GridLabel(box,w);
                float width=hint.width;
                string text=$"护罩  {field.Strength:0%}";
                if(gridHover>.89f)text+=desk==Desk.Grid?"   ·   收起详情":"   ·   查看详情";
                canvas.FrameBox(hint,panel,color);
                canvas.Text(hint.x,hint.y,width,27,text,ink,14,true,true);
                canvas.Shade(new Rect(hint.x+2,hint.yMax-2,(width-4)*power,2),color);
            }
        }

        const int GridRows=7;
        bool roster;
        void GridDetails(float x,float y){
            var field=session.Game.HomeField(Side);
            bool live=field.Strength>0;
            string phase=!live?"熔断":field.Strength>=1?"稳压":"衰减";
            Row(x,y,$"{phase}   {field.Strength:0%}     /     半径 {field.Radius} m",live?mint:hot,16,true);
            canvas.Text(x+242,y,122,28,live?"破碎 "+GridClock(field):"供电终止",gold,16,true,true);
            canvas.Rail(x,y+32,body,(float)field.Strength,SquadOrders.SideColor(Side));
            Row(x,y+42,live?$"初始建筑减伤 {TrialRules.GridReduction*field.Strength:0.#%}     阵地火力 +{TrialRules.GridGunBonus*field.Strength:0.#%}":"旧矿区母线已烧毁，驻防加成解除。",gold,14,true);
            Row(x,y+68,live?$"驻军距总部 {TrialRules.GridCore} m 内火力 +{TrialRules.GridUnitBonus*field.Strength:0.#%}，向边界递减":"临时生命已失效，基础生命保持原值。",soft,14);
            int sites=0,units=0;
            foreach(var p in Team.Sites)if(p.OpeningSite||p.Live&&p.Spec.Gun!=null&&p.At.Distance(field.Center)<=field.Radius)sites++;
            foreach(var u in session.Troops.Units)if(u.Side==Side&&u.Ready&&u.Position.Distance(field.Center)<=field.Radius)units++;
            if(ActionKey(x,y+104,178,"防区建筑    "+sites,!roster)){roster=false;page=0;return;}
            if(ActionKey(x+186,y+104,178,"驻防部队    "+units,roster)){roster=true;page=0;return;}
            int count=roster?units:sites;
            int pages=Math.Max(1,(count+GridRows-1)/GridRows);
            page=Math.Min(page,pages-1);
            float top=y+149;
            void Cells(float at,string name,string hp,string buffer,string boost,Color tone){
                canvas.Text(x+5,at,109,28,name,tone,13,true);
                canvas.Text(x+112,at,96,28,hp,tone,13,false,true);
                canvas.Text(x+210,at,85,28,buffer,live?gold:soft,13,false,true);
                canvas.Text(x+296,at,67,28,boost,tone,13,false,true);
            }
            canvas.Shade(new Rect(x,top,body,28),rail);
            Cells(top,"对象","基础生命","临时生命","火力",soft);
            int index=0;
            void Entry(Contact t,string name,int hp,int max){
                int slot=index++-page*GridRows;
                if(slot<0||slot>=GridRows)return;
                float at=top+30+slot*31;
                int extra=field.Buffer(t),cap=field.Capacity(t);
                double bonus=field.FireBonus(t);
                Cells(at,name,$"{hp}/{max}",cap>0?$"{extra}/{cap}":"—",bonus>0?$"+{bonus:0.#%}":"—",hp==0?hot:ink);
                canvas.Shade(new Rect(x+111,at+26,94f*hp/max,2),mint);
                if(cap>0)canvas.Shade(new Rect(x+212,at+26,81f*extra/cap,2),gold);
            }
            if(roster){
                foreach(var u in session.Troops.Units)
                    if(u.Side==Side&&u.Ready&&u.Position.Distance(field.Center)<=field.Radius)
                        Entry(new Contact(u),u.Spec.Name+" #"+u.Id,u.Hp,u.Type.Health);
            }else foreach(var p in Team.Sites)
                if(p.OpeningSite||p.Live&&p.Spec.Gun!=null&&p.At.Distance(field.Center)<=field.Radius)
                    Entry(new Contact(p),p.Spec.Name+" #"+p.Id,p.Hp,p.MaxHp);
            if(count==0)Row(x+8,top+40,"此刻没有驻防部队",soft);
            if(pages>1){
                if(ActionKey(x,y+400,94,"上一页",false,page==0))page=Math.Max(0,page-1);
                canvas.Text(x+100,y+400,164,36,$"{page+1}  /  {pages}",ink,14,true,true);
                if(ActionKey(x+270,y+400,94,"下一页",false,page==pages-1))page=Math.Min(pages-1,page+1);
            }
            Row(x,y+441,"火力加成仅对罩内敌军生效。金条为剩余临时生命。",soft,13);
            Row(x,y+468,live?"旧矿区应急供电   /   03:00 开始衰减   ·   05:00 熔断":"残骸无法重启。新建和重建均不会重置计时。",gold,13);
        }
    }
}
