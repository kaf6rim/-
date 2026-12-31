using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using static Fogvale.HudCanvas;

namespace Fogvale
{
    internal sealed partial class RulesDesk
    {
        readonly RemoteWatch watch=new RemoteWatch();
        Camera lens;
        float nextCapture,grabOffset;
        bool draggingWatch,watchCollapsed;
        bool Watching=>TaskMode&&options.rules&&session.Rig.Strategy&&!canvas.hidden&&
            canvas.comparison==0&&!canvas.settingsOpen&&!miniMap.TacticalMapExpanded&&session.Game.Result==0;

        // Positions are logical HUD pixels. Leave space for the command rail
        // above and the existing minimap below, even at the smallest HUD scale.
        readonly struct WatchLayout
        {
            const float Top=114,Gap=9;
            public readonly int rows;
            public readonly float width,height;
            public readonly Rect header,rail,track,thumb,toggle,alert;
            public WatchLayout(float h,RemoteWatch list,bool collapsed){
                float available=h-269-Top;
                rows=Mathf.Clamp(Mathf.FloorToInt((available+Gap+.1f)/175),0,RemoteWatch.Slots);
                float step=Mathf.Min(196,Mathf.Floor((available+Gap+.1f)/Mathf.Max(1,rows)));
                height=step-Gap;
                width=2*(height-48)+10;
                float length=Mathf.Max(0,step*list.Count-Gap);
                header=new Rect(16,84,width,26);
                track=new Rect(16+width+5,Top,17,length);
                toggle=new Rect(header.x,header.y,36,header.height);
                alert=new Rect(header.x,header.y+84,36,26);
                rail=collapsed?new Rect(header.x,header.y,36,list.Alerts>0?110:84):
                    new Rect(16,84,width+(list.LastStart>0?22:0),Top-84+length);
                float grip=Mathf.Max(32,length*list.Count/Mathf.Max(1,list.Total));
                thumb=new Rect(track.x,track.y+(length-grip)*list.First/Mathf.Max(1,list.LastStart),track.width,grip);
            }
            public Rect Row(int index)=>new Rect(16,Top+(height+Gap)*index,width,height);
        }
        WatchLayout WatchBounds()=>new WatchLayout(Screen.height/canvas.HudScale,watch,watchCollapsed);
        bool WatchHit(Vector2 point)=>Watching&&watch.Bound(session.Game)&&watch.Count>0&&WatchBounds().rail.Contains(point);
        bool WatchPointer(Mouse mouse){
            if(!Watching||!watch.Bound(session.Game)||watch.Count==0){
                draggingWatch=false;return false;
            }
            var layout=WatchBounds();
            var left=mouse.leftButton;
            Vector2 p=new Vector2(mouse.position.x.ReadValue(),Screen.height-mouse.position.y.ReadValue())/canvas.HudScale;
            canvas.pointer=p;
            if(!draggingWatch&&!layout.rail.Contains(p))return false;
            if(!draggingWatch&&left.wasPressedThisFrame&&(watchCollapsed||layout.toggle.Contains(p))){
                watchCollapsed=!watchCollapsed;
                if(watchCollapsed){
                    if(lens!=null){lens.enabled=false;lens.targetTexture=null;}
                    watch.ReleaseImages();
                }else if(watch.Alerts>0&&layout.alert.Contains(p))watch.ScrollTo(0);
                nextCapture=0;watch.Refocus();
                if(canvas.sound)canvas.strike?.Invoke(false);
                return true;
            }
            if(!watchCollapsed&&!draggingWatch&&left.wasPressedThisFrame&&watch.LastStart>0&&layout.track.Contains(p)){
                draggingWatch=true;
                grabOffset=layout.thumb.Contains(p)?p.y-layout.thumb.y:layout.thumb.height*.5f;
            }
            if(draggingWatch){
                float travel=layout.track.height-layout.thumb.height;
                int row=Mathf.RoundToInt(watch.LastStart*Mathf.Clamp01((p.y-layout.track.y-grabOffset)/Mathf.Max(1,travel)));
                watch.ScrollTo(row);
                if(!left.isPressed||left.wasReleasedThisFrame||watch.LastStart==0)draggingWatch=false;
                return true;
            }
            float wheel=mouse.scroll.y.ReadValue();
            // Let the normal HUD finish a drag that began on the minimap.
            // ContextHit still blocks the terrain underneath the rail.
            if(wheel==0&&!left.wasPressedThisFrame&&(left.wasReleasedThisFrame||mouse.rightButton.wasReleasedThisFrame))return false;
            if(watchCollapsed)return true;
            if(wheel!=0){
                int amount=Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(wheel)/120f),1,watch.Count);
                watch.ScrollTo(watch.First+(wheel>0?-amount:amount));
            }else if(left.wasPressedThisFrame){
                if(layout.header.Contains(p))watch.ScrollTo(0);
                else for(int i=0;i<watch.Count;i++)if(layout.Row(i).Contains(p)){
                    WatchClick(watch.feeds[i]);break;
                }
            }
            // Own the wheel even at the ends of the list. Never zoom the world
            // or open an order sheet through a window.
            return true;
        }
        internal void ReleaseWatch(){
            if(lens!=null){
                lens.enabled=false;lens.targetTexture=null;
                Object.Destroy(lens.gameObject);lens=null;
            }
            watch.Reset();nextCapture=0;draggingWatch=false;
        }
        internal Camera PrepareWatch(){
            if(lens!=null){lens.enabled=false;lens.targetTexture=null;}
            if(!Watching){
                if(lens!=null||watch.Bound(session.Game))ReleaseWatch();
                return null;
            }
            float now=Time.unscaledTime;
            watch.Observe(session,now,WatchBounds().rows,draggingWatch,watchCollapsed);
            if(watchCollapsed||watch.Count==0||now<nextCapture)return null;
            RemoteWatch.Feed pick=null;
            float best=0;
            for(int i=0;i<watch.Count;i++){
                var f=watch.feeds[i];
                var t=f.subject;
                if(t.hp<=0&&f.count==0)continue;
                bool danger=t.Alarm(now);
                float due=f.pending?(danger?10:5):(now-f.updated)*(danger?10:4);
                if(danger&&t.hit>f.capturedHit)due=Mathf.Max(1.5f,due);
                if(session.paused&&!f.pending&&f.image!=null&&f.image.IsCreated())continue;
                if(due>=1&&due>best){pick=f;best=due;}
            }
            if(pick==null)return null;
            nextCapture=now+.05f;
            if(lens==null){
                var go=new GameObject("Remote unit view"){hideFlags=HideFlags.DontSave};
                go.transform.SetParent(session.root.transform,false);
                lens=go.AddComponent<Camera>();lens.enabled=false;
                lens.orthographic=true;lens.clearFlags=CameraClearFlags.SolidColor;
                lens.nearClipPlane=.1f;lens.farClipPlane=220;
                lens.allowHDR=false;lens.allowMSAA=false;lens.allowDynamicResolution=false;
                var data=lens.GetUniversalAdditionalCameraData();
                data.renderShadows=false;data.renderPostProcessing=false;
                data.requiresColorTexture=false;data.requiresDepthTexture=false;
            }
            if(pick.image==null){
                pick.image=new RenderTexture(320,160,24,RenderTextureFormat.ARGB32){
                    name="Remote unit feed",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,
                    useMipMap=false,autoGenerateMips=false,antiAliasing=1
                };
            }
            if(!pick.image.IsCreated()&&!pick.image.Create())return null;
            var main=session.mapCamera;
            lens.targetTexture=pick.image;
            lens.cullingMask=main.cullingMask;lens.backgroundColor=main.backgroundColor;
            lens.depth=main.depth-1;
            // Use the same mirrored horizontal axis as the strategy camera.
            float size=pick.size,half=size*2,back=Mathf.Max(85,pick.jumpSpan*2+30);
            lens.orthographicSize=size;lens.aspect=2;
            lens.farClipPlane=back*2+40;
            lens.transform.SetPositionAndRotation(pick.center-pick.orientation*Vector3.forward*back,pick.orientation);
            lens.projectionMatrix=Matrix4x4.Ortho(half,-half,-size,size,lens.nearClipPlane,lens.farClipPlane);
            Vector3 delta=Quaternion.Inverse(pick.orientation)*(pick.site-pick.center);
            pick.marker=new Vector2(.5f-delta.x/(2*half),.5f-delta.y/(2*size));
            lens.enabled=true;
            pick.updated=now;pick.capturedHit=pick.subject.hit;pick.pending=false;
            return lens;
        }
        void WatchClick(RemoteWatch.Feed f){
            // Jump to the point of impact, even if the aircraft has moved away.
            var at=f.site;
            picking=areaDraw=worksUI.endDrag=false;
            session.Rig.Frame(at.x,at.z,Mathf.Max(f.jumpSpan,f.subject.unit.Spec.Air?26:18),session.Rig.Heading);
            watch.Refocus();
            session.View.Focus(session.mapCamera.transform.position);
            if(canvas.sound)canvas.strike?.Invoke(false);
        }
        static string ActivityLabel(Unit u){
            if(u.Attacking)return "接敌";
            return u.State switch{
                Activity.Patrol=>"巡逻",Activity.Guarding=>"驻守",Activity.Working=>"施工",
                Activity.Blocked or Activity.Stranded=>"受阻",Activity.Idle=>"待命",_=>"行进"
            };
        }
        void WatchBorder(Rect r,float width,Color tint){
            canvas.Shade(new Rect(r.x,r.y,r.width,width),tint);
            canvas.Shade(new Rect(r.x,r.yMax-width,r.width,width),tint);
            canvas.Shade(new Rect(r.x,r.y+width,width,r.height-2*width),tint);
            canvas.Shade(new Rect(r.xMax-width,r.y+width,width,r.height-2*width),tint);
        }
        void WatchToggle(WatchLayout layout,Color red){
            var r=layout.toggle;
            bool hover=(watchCollapsed?layout.rail:r).Contains(canvas.pointer);
            canvas.RegisterControl(watchCollapsed?"展开战况":"收起战况",r);
            canvas.FrameBox(r,hover?gold:tile,hover?gold:line);
            Color arrow=hover?panel:gold;
            float sign=watchCollapsed?1:-1;
            for(int i=-1;i<=1;i+=2){
                Vector2 mid=r.center+new Vector2(i*4,0);
                var tip=mid+new Vector2(3*sign,0);
                canvas.Segment(mid+new Vector2(-3*sign,-6),tip,arrow,2.5f);
                canvas.Segment(tip,mid+new Vector2(-3*sign,6),arrow,2.5f);
            }
            if(!watchCollapsed)return;
            canvas.Text(r.x,r.y+27,r.width,18,hover?"展":"战",ink,14,true,true);
            canvas.Text(r.x,r.y+44,r.width,18,hover?"开":"况",ink,14,true,true);
            canvas.Text(r.x,r.y+61,r.width,21,watch.Total.ToString(),gold,watch.Total>99?11:14,true,true);
            if(watch.Alerts==0)return;
            var badge=layout.alert;
            canvas.RegisterControl("展开最新警报",badge);
            canvas.Shade(badge,red);
            canvas.Text(badge.x,badge.y,badge.width,badge.height,"! "+watch.Alerts,Color.white,watch.Alerts>9?11:14,true,true);
            WatchBorder(layout.rail,2,red);
        }
        void DrawWatch(){
            if(canvas.clicking||!Watching||!watch.Bound(session.Game)||watch.Count==0)return;
            float now=Time.unscaledTime;
            float pulse=.5f+.5f*Mathf.Cos(now*Mathf.PI*2.5f);
            var red=Color.Lerp(new Color(.68f,.18f,.17f),new Color(1,.30f,.24f),pulse);
            var layout=WatchBounds();
            var h=layout.header;
            canvas.FrameBox(watchCollapsed?layout.rail:h,panel,line);
            WatchToggle(layout,red);
            if(watchCollapsed)return;
            canvas.Text(h.x+41,h.y,60,h.height,layout.toggle.Contains(canvas.pointer)?"收起侧栏":"远方战况",ink,14,true);
            if(watch.Alerts>0){
                canvas.Shade(new Rect(h.x+102,h.y+3,56,20),red);
                canvas.Text(h.x+102,h.y+2,56,22,"警报 "+watch.Alerts,Color.white,watch.Alerts>99?11:13,true,true);
            }
            string page=$"{watch.First+1}–{watch.First+watch.Count} / {watch.Total}";
            canvas.Text(h.xMax-87,h.y,86,h.height,page,soft,page.Length>10?11:13,true,true);
            if(watch.LastStart>0){
                canvas.FrameBox(layout.track,rail,line);
                var grip=layout.thumb;
                canvas.Shade(grip,draggingWatch||grip.Contains(canvas.pointer)?gold:soft);
                for(int j=-1;j<=1;j++)canvas.Shade(new Rect(grip.x+4,grip.center.y+4*j,9,2),tile);
            }
            for(int i=0;i<watch.Count;i++){
                var f=watch.feeds[i];var t=f.subject;
                bool alarm=t.Alarm(now),lost=t.hp<=0;
                var box=layout.Row(i);bool hover=box.Contains(canvas.pointer)&&!draggingWatch;
                float x=box.x,y=box.y,w=box.width;
                var picture=new Rect(x+5,y+43,w-10,box.height-48);
                if(alarm){
                    WatchBorder(new Rect(x-4,y-4,w+8,box.height+8),2,new Color(1,.12f,.08f,.19f*pulse));
                    WatchBorder(new Rect(x-2,y-2,w+4,box.height+4),2,new Color(1,.12f,.08f,.15f+.24f*pulse));
                }
                canvas.Shade(box,alarm?new Color(.36f,.12f,.11f):panel);
                WatchBorder(box,alarm?3:2,alarm?red:hover?gold:line);
                canvas.Shade(new Rect(x+7,y+6,29,18),alarm?hot:tile);
                canvas.Text(x+7,y+4,29,21,(watch.First+i+1).ToString("00"),alarm?panel:gold,13,true,true);
                string title=f.mixed&&!lost?"混编部队":t.unit.Spec.Name;
                canvas.Text(x+43,y+3,w-110,22,title,ink,15,true);
                if(alarm)canvas.Symbol(6,x+w-58,y+7,14,hot);
                canvas.Text(x+w-44,y+3,38,22,lost?"损失":alarm?"受击":ActivityLabel(t.unit),alarm?ink:mint,14,true,true);
                canvas.Text(x+9,y+23,68,19,"我方 "+f.count,mint,13,true);
                string other=f.enemies>0?"可见敌军 "+f.enemies+(f.posts>0?"  设施 "+f.posts:""):
                    f.posts>0?"可见敌方设施 "+f.posts:"敌方未现身";
                canvas.Text(x+78,y+23,w-85,19,other,f.enemies+f.posts==0?soft:gold,13,true);
                if((lost&&f.count==0)||f.pending||f.image==null||!f.image.IsCreated()){
                    canvas.Shade(picture,rail);
                    canvas.Text(picture.x,picture.y,picture.width,picture.height,
                        lost?$"最后位置  X {Place.Cell(f.site.x)}   Z {Place.Cell(f.site.z)}":"接入中",soft,14,true,true);
                }else{
                    GUI.color=Color.white;
                    GUI.DrawTexture(picture,f.image,ScaleMode.StretchToFill,false);
                    if(alarm){
                        float cx=picture.x+Mathf.Clamp(f.marker.x*picture.width,17,picture.width-18);
                        float cy=picture.y+Mathf.Clamp(f.marker.y*picture.height,14,picture.height-15);
                        for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2){
                            float a=cx+sx*15,b=cy+sy*12;
                            canvas.Shade(new Rect(a-(sx>0?6:0),b,8,2),hot);
                            canvas.Shade(new Rect(a,b-(sy>0?6:0),2,8),hot);
                        }
                    }
                }
                var d=f.site-session.Rig.Focus;
                float badgeY=picture.yMax-23;
                canvas.Shade(new Rect(x+9,badgeY,58,19),panel);
                canvas.Text(x+9,badgeY,58,19,Mathf.RoundToInt(Mathf.Sqrt(d.x*d.x+d.z*d.z))+" m",ink,13,true,true);
                if(hover){
                    canvas.Shade(new Rect(box.xMax-80,badgeY,71,19),gold);
                    canvas.Text(box.xMax-80,badgeY,71,19,"点击定位",panel,13,true,true);
                }
                canvas.Shade(new Rect(x+2,picture.yMax,w-4,3),shadow);
                if(f.count>0)canvas.Shade(new Rect(x+2,picture.yMax,(w-4)*f.strength/f.count,3),alarm?hot:mint);
            }
        }
    }
}
