using UnityEngine;
using UnityEngine.InputSystem;

namespace Fogvale
{
    public sealed partial class MapCamera
    {
        readonly Camera cam;
        readonly VoxelWorld world;
        internal ChunkView Observations;
        Vector3 target,focus;
        float yaw,heading,distance,zoom;
        Vector2 last;
        bool dragging;
        public bool Garden;
        public float Slope=23,Elevation;
        public float Heading=>yaw;
        public float Distance=>distance;
        public Vector3 Focus=>focus;
        public MapCamera(Camera camera,VoxelWorld map)
        {
            cam=camera; world=map;
            cam.orthographic=false;cam.ResetProjectionMatrix();
            cam.nearClipPlane=.18f;cam.farClipPlane=2300;
            Shader.SetGlobalVector("_FieldEye",Vector4.zero);
            float best=float.PositiveInfinity; int cx=0,cz=0;
            for(int z=world.MinXZ+40;z<world.MaxXZ-40;z+=3)
                for(int x=world.MinXZ+40;x<world.MaxXZ-40;x+=3){
                    if(world.WaterTop(x,z)==Column.Dry) continue;
                    float score=x*x+z*z;
                    if(score<best){best=score; cx=x; cz=z;}
                }
            Snap(cx,cz,87,155);
        }
        float Ground(float x,float z)
        {
            int ix=Mathf.FloorToInt(x+.5f),iz=Mathf.FloorToInt(z+.5f);
            if(!world.Inside(ix,iz)) return VoxelWorld.FloorY;
            // Unobserved excavation must not move the camera while panning.
            var ground=Observations?.ObservedMap??world;
            return (float)System.Math.Max(ground.Top(ix,iz),ground.WaterTop(ix,iz));
        }
        public void Snap(float x,float z,float range,float azimuth)
        {
            if(Strategy){Frame(x,z,range*.425f,(180-azimuth)*Mathf.Deg2Rad);return;}
            focus=target=new Vector3(x,Ground(x,z)+Elevation,z);
            yaw=heading=azimuth; distance=zoom=range;
            Pose();
        }
        public void Move(float x,float z,float range,float azimuth,float dt)
        {
            if(Strategy){PlaceView(x,z,range*.425f,(180-azimuth)*Mathf.Deg2Rad,false);return;}
            int limit=world.Size/2-3;
            target.x=Mathf.Clamp(x,-limit,limit); target.z=Mathf.Clamp(z,-limit,limit);
            heading=azimuth; zoom=Mathf.Clamp(range,Garden?2.55f:9,world.Size*.82f);
            float t=1-Mathf.Exp(-13*Mathf.Min(.05f,dt));
            focus.x=Mathf.Lerp(focus.x,target.x,t); focus.z=Mathf.Lerp(focus.z,target.z,t);
            target.y=Ground(focus.x,focus.z)+Elevation;
            focus.y=Mathf.Lerp(focus.y,target.y,t);
            yaw=Mathf.LerpAngle(yaw,heading,t); distance=Mathf.Lerp(distance,zoom,t);
            Pose();
        }
        void Pose()
        {
            float pitch=Garden?Slope:Mathf.Lerp(39,66,Mathf.InverseLerp(15,380,distance));
            var rot=Quaternion.Euler(pitch,yaw,0);
            Vector3 eye=focus-rot*Vector3.forward*distance;
            // Keep the eye above cliffs even while the smoothed target is catching up.
            float safe=Ground(eye.x,eye.z)+(Garden?.48f:3);
            if(eye.y<safe){eye.y=safe; rot=Quaternion.LookRotation(focus-eye);}
            cam.transform.SetPositionAndRotation(eye,rot);
        }
        public void ReadInput(float dt)
        {
            if(Strategy){StrategyInput(dt,true);return;}
            var k=Keyboard.current; var mouse=Mouse.current;
            if(k==null||mouse==null) return;
            int Axis(Key positive,Key negative)=>(k[positive].isPressed?1:0)-(k[negative].isPressed?1:0);
            heading+=Axis(Key.E,Key.Q)*dt*85;
            var move=Vector3.ClampMagnitude(new Vector3(Axis(Key.D,Key.A),0,Axis(Key.W,Key.S)),1)
                *(distance*.76f*dt*(k.shiftKey.isPressed?2:1));
            var pos=mouse.position.ReadValue();
            bool down=mouse.middleButton.isPressed||!Garden&&mouse.rightButton.isPressed;
            if(Garden){
                Vector2 delta=mouse.rightButton.isPressed?mouse.delta.ReadValue():Vector2.zero;
                heading+=delta.x*.21f;
                Elevation=Mathf.Clamp(Elevation+Axis(Key.U,Key.J)*dt*9,0,58);
                Slope=Mathf.Clamp(Slope-delta.y*.17f+Axis(Key.PageDown,Key.PageUp)*dt*47,-14,86);
            }
            if(down&&dragging){
                Vector2 delta=(last-pos)*(distance*.85f/Screen.height);
                move+=new Vector3(delta.x,0,delta.y*1.35f);
            }
            last=pos; dragging=down;
            zoom*=Mathf.Exp(-Mathf.Clamp(mouse.scroll.ReadValue().y,-500,500)*.0012f);
            Vector3 next=target+Quaternion.Euler(0,yaw,0)*move;
            Move(next.x,next.z,zoom,heading,dt);
        }

        // Ray-test the observed voxel data, including walls and overhangs.
        // Hidden earthworks must not displace the target under the cursor.
        public bool Pick(Ray ray,out Vector3Int hit,out Vector3Int prior)
        {
            var terrain=Observations?.ObservedMap??world;
            Vector3 o=ray.origin+new Vector3(.5f,0,.5f),d=ray.direction;
            Vector3Int cell=Vector3Int.FloorToInt(o);
            int Step(float v)=>v<0?-1:1;
            float Delta(float v)=>Mathf.Abs(v)<1e-8f?1e10f:Mathf.Abs(1/v);
            float First(float f,int i,float v)=>((v<0?f-i:i+1-f))*Delta(v);
            float tx=First(o.x,cell.x,d.x),ty=First(o.y,cell.y,d.y),tz=First(o.z,cell.z,d.z);
            hit=prior=cell;
            float enter=0;
            for(int k=0;k<5000&&cell.y>=VoxelWorld.FloorY;k++){
                float leave=Mathf.Min(tx,Mathf.Min(ty,tz));
                if(terrain.CubeAt(cell.x,cell.y,cell.z)!=Block.Air){hit=cell; return true;}
                if(terrain.HasEdits(cell.x,cell.z)){
                    // Intersect the ray interval with both inclined half-spaces,
                    // including decks anchored above or below the inspected cell.
                    var a=ray.GetPoint(enter); var b=ray.GetPoint(leave);
                    double first=2; int row=0;
                    foreach(var pair in terrain.Shapes(cell.x,cell.z)){
                        var shape=pair.value; int y=pair.row;
                        double lo=0,hi=1;
                        bool Clip(double u,double v){
                            if(u<0&&v<0) return false;
                            if(u<0) lo=System.Math.Max(lo,u/(u-v));
                            else if(v<0) hi=System.Math.Min(hi,u/(u-v));
                            return hi>=lo;
                        }
                        if(Clip(shape.Top(y,a.x-cell.x,a.z-cell.z)-a.y,shape.Top(y,b.x-cell.x,b.z-cell.z)-b.y)&&
                           Clip(a.y-shape.Bottom(y,a.x-cell.x,a.z-cell.z),b.y-shape.Bottom(y,b.x-cell.x,b.z-cell.z))&&lo<first){
                            first=lo; row=y;
                        }
                    }
                    if(first<=1){
                        hit=new Vector3Int(cell.x,row,cell.z);
                        if(first>0) prior=new Vector3Int(cell.x,Mathf.Max(row+1,cell.y),cell.z);
                        return true;
                    }
                }
                enter=leave;
                prior=cell;
                if(tx<=ty&&tx<=tz){cell.x+=Step(d.x); tx+=Delta(d.x);}
                else if(ty<=tz){cell.y+=Step(d.y); ty+=Delta(d.y);}
                else {cell.z+=Step(d.z); tz+=Delta(d.z);}
            }
            return false;
        }
    }
}
