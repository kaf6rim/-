using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using System.IO;

namespace Fogvale
{
    public sealed partial class MapCamera
    {
        const float ReferencePitch=51.3f;
        public float PitchDegrees {get;private set;}=ReferencePitch;
        public float HeadingDegrees=>Mathf.Repeat(180+yaw*Mathf.Rad2Deg,360);
        public float EyeHeightAboveFocus=>cam.transform.position.y-focus.y;
        float Elev=>PitchDegrees*Mathf.Deg2Rad;
        [System.Serializable]
        public sealed class ViewSettings
        {
            public float headingFromPositiveZDegrees=210f;
            public float pitchDegrees=ReferencePitch;
            public int aiCount=1;
            public string aiStrategy="Engineering";
        }
        public static int PreferredCount=>view.aiCount;
        static ViewSettings view=new ViewSettings();
        public static ViewSettings FactorySettings {get;private set;}=new ViewSettings();
        public static string ViewSettingsPath {get;private set;}
        // Config measures the horizontal sight vector from +Z towards +X.
        // PlaceView's zero faces -Z. Pitch measures depression below the horizon.
        public static ViewSettings LoadViewSettings(){
            // Use a separate preferences file for unattended player checks.
            var args=System.Environment.GetCommandLineArgs();
            int test=System.Array.IndexOf(args,"-fvFieldCheck");
            if(test<0)test=System.Array.IndexOf(args,"-fvStrategyTest");
            if(test<0)test=System.Array.IndexOf(args,"-fvBalanceProfile");
            var directory=test<0?Application.persistentDataPath:test+1<args.Length?args[test+1]:null;
            ViewSettingsPath=string.IsNullOrEmpty(directory)?null:Path.Combine(directory,"RTSView.json");
            FactorySettings=ReadSettingsFile(Path.Combine(Application.streamingAssetsPath,"RTSView.json"),new ViewSettings());
            view=test<0?ReadSavedViewSettings():FactorySettings;
            Debug.Log($"RTS view heading={view.headingFromPositiveZDegrees:F3} deg from +Z, pitch={view.pitchDegrees:F1} deg");
            return view;
        }
        public static ViewSettings ReadSavedViewSettings()=>ReadSettingsFile(ViewSettingsPath,FactorySettings);
        static ViewSettings ReadSettingsFile(string path,ViewSettings fallback){
            if(!File.Exists(path))return fallback;
            var settings=new ViewSettings{headingFromPositiveZDegrees=fallback.headingFromPositiveZDegrees,
                pitchDegrees=fallback.pitchDegrees,aiStrategy=fallback.aiStrategy,aiCount=fallback.aiCount};
            try{
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path),settings);
                bool Invalid(float x)=>float.IsNaN(x)||float.IsInfinity(x);
                if(Invalid(settings.headingFromPositiveZDegrees)||Invalid(settings.pitchDegrees))
                    throw new System.FormatException("Expected finite camera angles");
                settings.headingFromPositiveZDegrees=Mathf.Repeat(settings.headingFromPositiveZDegrees,360);
                settings.pitchDegrees=Mathf.Clamp(settings.pitchDegrees,25,80);
                if(string.Equals(settings.aiStrategy,"manual",System.StringComparison.OrdinalIgnoreCase))settings.aiStrategy="manual";
                else if(System.Enum.TryParse<Doctrine>(settings.aiStrategy,true,out var plan)&&System.Enum.IsDefined(typeof(Doctrine),plan))
                    settings.aiStrategy=plan.ToString();
                else{
                    Debug.LogWarning("Unknown aiStrategy in RTSView.json. Using default.");
                    settings.aiStrategy=fallback.aiStrategy;
                }
            }catch(System.Exception e){
                Debug.LogWarning($"Cannot read RTSView.json. Using defaults. {e.Message}");
                return fallback;
            }
            return settings;
        }
        public static void SaveViewSettings(float degrees,float pitch,Doctrine? strategy,int count){
            var next=new ViewSettings{aiCount=count,headingFromPositiveZDegrees=Mathf.Repeat(degrees,360),
                pitchDegrees=Mathf.Clamp(pitch,25,80),aiStrategy=strategy?.ToString()??"manual"};
            var file=ViewSettingsPath;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string adjacent=file+".tmp";
            File.WriteAllText(adjacent,JsonUtility.ToJson(next,true));
            if(File.Exists(file))File.Replace(adjacent,file,null);
            else File.Move(adjacent,file);
            view=next;
        }
        public void PreviewView(float degrees,float pitch){
            // Keep the current focus even during a pan. Re-evaluating terrain
            // height here would jump to the sample beyond the smoothed focus.
            scale=1;turn=0;dragging=false;
            PitchDegrees=Mathf.Clamp(pitch,25,80);
            yaw=Mathf.DeltaAngle(180f,degrees)*Mathf.Deg2Rad;
            StrategyPose(Span);
        }
        public void FrameHome(float x,float z){
            PitchDegrees=view.pitchDegrees;
            Frame(x,z,38,Mathf.DeltaAngle(180f,view.headingFromPositiveZDegrees)*Mathf.Deg2Rad);
        }
        float minY,maxY,interval,turn,scale=1;
        int frameWidth,frameHeight;
        UniversalRenderPipelineAsset settings;
        public bool Strategy {get;private set;}
        public float Span=>cam.orthographicSize;
        public float Overview=>Mathf.Max((world.Size*Mathf.Sin(Elev)+(maxY-minY+24)*Mathf.Cos(Elev))*.52f*Screen.height/Mathf.Max(200,Screen.height-270),world.Size*.52f/cam.aspect);
        public void StrategyMode(UniversalRenderPipelineAsset pipeline){
            settings=pipeline;Strategy=true;
            minY=float.MaxValue;maxY=float.MinValue;
            for(int z=world.MinXZ;z<=world.MaxXZ;z++)for(int x=world.MinXZ;x<=world.MaxXZ;x++){
                int y=world.Original(x,z).Base;
                minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);
            }
            cam.orthographic=true;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.109f,.215f,.198f);
            RenderSettings.fogMode=FogMode.Linear;
        }
        public void Frame(float x,float z,float size,float angle){
            scale=1;turn=0;dragging=false;
            PlaceView(x,z,size,angle,true);
        }
        public void Zoom(float factor)=>scale=Mathf.Clamp(scale*factor,7/Span,Mathf.Max(165,Overview)/Span);
        public void Rotate(float radians)=>turn+=radians;
        float Sample(float x,float z,float radius){
            float H(int a,int b)=>Ground(Mathf.Clamp(a,world.MinXZ,world.MaxXZ),Mathf.Clamp(b,world.MinXZ,world.MaxXZ));
            float L(float u,float v){
                int i=Mathf.FloorToInt(u),j=Mathf.FloorToInt(v);
                return Mathf.Lerp(Mathf.Lerp(H(i,j),H(i+1,j),u-i),Mathf.Lerp(H(i,j+1),H(i+1,j+1),u-i),v-j);
            }
            float step=Mathf.Clamp(radius/9,1,12),total=0;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)total+=L(x+i*step,z+j*step)*(i==0?2:1)*(j==0?2:1);
            return total/16;
        }
        void PlaceView(float x,float z,float size,float angle,bool snap){
            frameWidth=Screen.width;frameHeight=Screen.height;
            x=Mathf.Clamp(x,world.MinXZ+3,world.MaxXZ-3);z=Mathf.Clamp(z,world.MinXZ+3,world.MaxXZ-3);
            size=Mathf.Clamp(size,7,Mathf.Max(165,Overview));
            float mid=(minY+maxY)*.5f;
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,size/Overview));
            float y=Mathf.Lerp(Sample(x,z,size),mid,blend);
            if(!snap){
                float limit=.48f*new Vector2(x-focus.x,z-focus.z).magnitude+.42f*Mathf.Abs(size-Span);
                y=Mathf.Lerp(Mathf.MoveTowards(focus.y,y,limit),mid,blend);
            }
            yaw=angle;focus=target=new Vector3(x,y,z);
            distance=zoom=size*2;
            StrategyPose(size);
        }
        void StrategyPose(float size){
            float x=focus.x,y=focus.y,z=focus.z;
            // Vary horizontal standoff as pitch changes. The vertical eye
            // offset at a given orthographic size is the original d*sin(51.3°).
            float d=Mathf.Max(maxY-minY+95,size*1.55f)*(Mathf.Sin(ReferencePitch*Mathf.Deg2Rad)/Mathf.Sin(Elev));
            float extent=(maxY-minY+48)/Mathf.Sin(Elev)+size*1.1f;
            float offset=-96*size/Screen.height*Mathf.SmoothStep(0,1,Mathf.InverseLerp(65,145,size));
            var rot=Quaternion.Euler(PitchDegrees,180+yaw*Mathf.Rad2Deg,0);
            cam.transform.SetPositionAndRotation(focus-rot*Vector3.forward*d,rot);
            cam.orthographicSize=size;cam.nearClipPlane=Mathf.Max(.1f,d-extent);cam.farClipPlane=d+extent+64;
            float w=size*cam.aspect;
            // Three.js and Unity use opposite handedness. Keep east right and north up
            // at heading zero, including screen picks and the minimap outline.
            cam.projectionMatrix=Matrix4x4.Ortho(w,-w,offset-size,offset+size,cam.nearClipPlane,cam.farClipPlane);
            settings.shadowDistance=Mathf.Min(cam.farClipPlane,d+Mathf.Min(175,size*2+22));
            RenderSettings.fogStartDistance=d+Mathf.Max(15,size*.6f);
            RenderSettings.fogEndDistance=d+Mathf.Max(80,size*1.7f);
            Shader.SetGlobalVector("_FieldEye",new Vector4(x,y,z,size));
        }
        public void StrategyInput(float dt,bool pointer){
            var k=Keyboard.current;var m=Mouse.current;
            dt=Mathf.Min(.083f,dt);interval=interval==0?dt:interval*.68f+dt*.32f;
            float speed=interval*Span*.65f;
            int Axis(bool a,bool b)=>(a?1:0)-(b?1:0);
            float dx=Axis(k.dKey.isPressed||k.rightArrowKey.isPressed,k.aKey.isPressed&&!k.ctrlKey.isPressed||k.leftArrowKey.isPressed)*speed;
            float dz=Axis(k.wKey.isPressed||k.upArrowKey.isPressed,k.sKey.isPressed||k.downArrowKey.isPressed)*speed;
            float delta=Axis(k.eKey.isPressed,k.qKey.isPressed)*interval;
            float wheel=m.scroll.y.ReadValue();
            if(pointer&&wheel!=0)Zoom(Mathf.Exp(-wheel*(Mathf.Abs(wheel)<=3?.12f:.001f)));
            float a=1-Mathf.Exp(-Mathf.Min(interval,.075f)/.055f);
            float step=Mathf.Abs(Mathf.Log(scale))<.0003f?scale:Mathf.Pow(scale,a);
            float spin=Mathf.Abs(turn)<.0002f?turn:turn*a;
            scale/=step;turn-=spin;
            float size=Span*step;
            bool resize=frameWidth!=Screen.width||frameHeight!=Screen.height;
            if(resize&&Span>145&&Mathf.Abs(focus.x)+Mathf.Abs(focus.z)<.1f)size=Overview;
            var pos=m.position.ReadValue();
            bool down=m.middleButton.isPressed&&(dragging||pointer);
            if(down&&dragging){
                var pixels=(last-pos)*(size*2/Screen.height);
                dx+=pixels.x;dz+=pixels.y/Mathf.Sin(Elev);
            }
            dragging=down;last=pos;
            if(!resize&&dx==0&&dz==0&&step==1&&delta==0&&spin==0)return;
            float s=Mathf.Sin(yaw),c=Mathf.Cos(yaw);
            PlaceView(focus.x+c*dx-s*dz,focus.z-s*dx-c*dz,size,yaw+delta+spin,false);
        }
    }
}
