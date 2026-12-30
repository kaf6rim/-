using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug=UnityEngine.Debug;

namespace Fogvale
{
    public sealed partial class FogvaleGame : MonoBehaviour
    {
        [SerializeField] Camera mapCamera;
        [SerializeField] Material terrain,water,outline,cover;
        [SerializeField] string seed="12345",landscape="mixed";
        [SerializeField] int size=512,heightRange=320;
        public VoxelWorld World {get; private set;}
        public ChunkView View {get; private set;}
        public MapCamera Rig {get; private set;}
        LineRenderer cursor;
        bool edit,hidden,frontDemo,paused;
        SummitPlan summit;
        string tour;
        Block brush=Block.Dirt;
        string capture;
        long generationMs,loadMs;
        int brushRadius;
        Vector3Int selected;
        bool hovering;
        string notice="";
        static readonly string[] terrains={"mixed","mountains","canyon","plains","lake"};
        static readonly string[] names={"山川与平原","连续山脉","峡谷与台地","广阔平原","湖盆与山麓"};
        static readonly int[] ranges={256,320,480,640};
        static string Arg(string key,string fallback)
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,key); return i<0||i+1>=args.Length?fallback:args[i+1];
        }
        void Start()
        {
            try{
                capture=Arg("-fvCapture",null);
                fieldBuild=Application.dataPath.EndsWith("/FogvaleStrategy_Data",StringComparison.OrdinalIgnoreCase)||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvField")>=0;
                bool balance=fieldBuild||Application.dataPath.EndsWith("/FogvaleBalance_Data",StringComparison.OrdinalIgnoreCase);
                rules=balance||Application.dataPath.EndsWith("/FogvaleRules_Data",StringComparison.OrdinalIgnoreCase)||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvRules")>=0;
                string strategy=Arg("-fvAI",fieldBuild?MapCamera.LoadViewSettings().aiStrategy:balance?"Engineering":null);
                if(rules&&strategy!=null&&!strategy.Equals("manual",StringComparison.OrdinalIgnoreCase)){
                    if(!Enum.TryParse<Doctrine>(strategy,true,out var plan)||!Enum.IsDefined(typeof(Doctrine),plan))
                        throw new ArgumentException("Unknown doctrine "+strategy);
                    opponent=plan;
                }
                if(fieldBuild)aiCount=Mathf.Clamp(int.Parse(Arg("-fvOpponents",MapCamera.PreferredCount.ToString())),1,MaxBots);
                if(rules){seed="7";landscape="mountains";size=512;heightRange=640;}
                garden=Application.dataPath.EndsWith("/FogvaleArt_Data",StringComparison.OrdinalIgnoreCase)||
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-fvGarden")>=0;
                Application.runInBackground=true;
                Application.targetFrameRate=capture==null?120:-1;
                QualitySettings.vSyncCount=0;
                frontDemo=Application.dataPath.EndsWith("/FogvaleRTS_Data",StringComparison.OrdinalIgnoreCase)||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvRTS")>=0;
                if(frontDemo){seed="38";landscape="mountains";size=512;heightRange=480;}
                if(Application.dataPath.EndsWith("/FogvaleGarrison_Data",StringComparison.OrdinalIgnoreCase)){
                    seed="7";landscape="mountains";size=512;heightRange=640;
                }
                tour=Arg("-fvTour",null);
                terrain=Instantiate(terrain);cover=Instantiate(cover);outline=Instantiate(outline);
                outline.SetFloat("_Cull",0);
                SetupStyle();
                cursor=gameObject.AddComponent<LineRenderer>();
                cursor.sharedMaterial=outline; cursor.useWorldSpace=true;
                cursor.shadowCastingMode=ShadowCastingMode.Off;
                cursor.enabled=false; cursor.positionCount=16;
                seed=Arg("-seed",seed); landscape=Arg("-landscape",landscape);
                size=int.Parse(Arg("-size",size.ToString())); heightRange=int.Parse(Arg("-heightRange",heightRange.ToString()));
                range=Array.IndexOf(Environment.GetCommandLineArgs(),"-fvWorks")>=0;
                if(garden){seed="7823";size=192;range=false;}
                NewWorld();
                windowTest=rules?Arg("-fvRulesWindow",null):null;
                string sample=rules?Arg("-fvBalanceProfile",null):null;
                string proof=fieldBuild?Arg("-fvFieldCheck",null):null;
                var experiment=Arg("-fvStrategyTest",null);
                string art=Arg("-fvArtProof",null);
                if(art!=null){windowTest=art;hidden=true;StartCoroutine(ArtProof(art));}
                else if(experiment!=null){windowTest=experiment;StartCoroutine(StrategyCheck(experiment));}
                else if(proof!=null){windowTest=proof;StartCoroutine(FieldCheck(proof));}
                else if(sample!=null){windowTest=sample;StartCoroutine(ProfileBalance(sample));}
                else if(windowTest!=null)StartCoroutine(RulesWindow());
                else if(capture!=null){hidden=true; StartCoroutine(Measure());}
                else if(tour!=null)StartCoroutine(StrategyTour());
            }catch(Exception e){
                Debug.LogException(e); notice=e.Message;
                if(capture!=null||tour!=null||Arg("-fvStrategyTest",null)!=null) Application.Quit(2);
            }
        }
        void NewWorld()
        {
            EndRecord("restart");comparison=0;
            if(catalogue)EndCatalogue();
            currentType=0;
            summit=!rules&&!garden&&!range&&seed=="38"&&landscape=="mountains"&&size==512&&heightRange==480?
                JsonUtility.FromJson<SummitPlan>(Resources.Load<TextAsset>("Summit").text):null;
            if(fieldBuild&&aiCount>3)size=1024;
            var gen=garden?null:new MapGenerator(long.Parse(seed),landscape,size,heightRange);
            if(rules&&gen!=null){gen.OpposingBases=true;gen.Factions=fieldBuild?aiCount+1:2;}
            var sw=Stopwatch.StartNew();
            var next=garden?ArtGarden.Create():range?Testing.WorksRange.Create():gen.Generate(summit); generationMs=sw.ElapsedMilliseconds;
            View?.Dispose();
            World=next;
            Rig=new MapCamera(mapCamera,World);
            View=new ChunkView(World,new GameObject("World").transform,terrain,water,cover);
            if(range) Rig.Snap(1,0,76,10);
            terrain.SetFloat("_Cull",garden||range?2:1);
            cover.SetFloat("_Cull",garden||range?0:1);
            InitWorks(); FieldMaps();
            if(!garden&&!range){
                Rig.StrategyMode(playPipeline);View.RigView=Rig;bodies.RigView=Rig;InitFront();
            }else{
                mapCamera.clearFlags=CameraClearFlags.Skybox; RenderSettings.fogMode=FogMode.ExponentialSquared;
                playPipeline.shadowDistance=quality==0?112:quality==1?208:288;
            }
            paused=false;
            if(rules&&fieldBuild){
                // Only the CPU/GPU stress fixture places additional units before tick zero.
                if(Arg("-fvBalanceProfile",null)!=null&&Arg("-fvStress","0")!="0")stressMap=gen;
                else StartRecord(gen);
            }
            View.Load(); View.Focus(mapCamera.transform.position,View.Count);
            loadMs=sw.ElapsedMilliseconds;
            string mapLabel=range?"works 128":$"{seed} {landscape} {size} / {heightRange}";
            Debug.Log($"Map {mapLabel} in {loadMs} ms, generation {generationMs} ms, {View.CoarseQuads} quads");
            edit=false; cursor.enabled=false; notice="";
            if(garden){Rig.Garden=true;GardenLens(1);brush=Block.Dirt;brushRadius=0;}
        }
        static readonly int[] path={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
        void Preview(Vector3Int cell)
        {
            float half=brushRadius+.512f;
            var center=(Vector3)cell+Vector3.up*.5f;
            for(int i=0;i<path.Length;i++){
                int j=path[i];
                cursor.SetPosition(i,center+new Vector3((j&1)==0?-half:half,(j&2)==0?-.512f:.512f,(j&4)==0?-half:half));
            }
            cursor.widthMultiplier=Mathf.Clamp(Rig.Distance*.0012f,.022f,.25f);
        }
        public int Paint(Vector3Int cell,bool add,int radius)
        {
            int count=0;
            for(int dz=-radius;dz<=radius;dz++) for(int dx=-radius;dx<=radius;dx++){
                int x=cell.x+dx,z=cell.z+dz;
                if(Troops.Protected(x,z))continue;
                if(add&&Troops.Units.Exists(u=>!u.Spec.Air&&u.Position.Overlaps(x,z,u.Spec.Radius+.04)&&
                    u.Position.Y<cell.y+1&&u.Position.Y+u.Spec.Height>cell.y))continue;
                if(add?World.Fill(x,cell.y,z,brush):World.Dig(x,cell.y,z)) count++;
            }
            return count;
        }
        void Update()
        {
            if(World==null||capture!=null||tour!=null||windowTest!=null) return;
            var k=Keyboard.current; var mouse=Mouse.current;
            CompareKey(k);
            if(!paused&&comparison==0&&(!fieldBuild||!settingsOpen))TickWorld(Time.unscaledDeltaTime);
            if(record!=null)ReportError(record.Error);
            if(k==null||mouse==null) return;
            if(Rig.Strategy){ReadStrategy(k,mouse,Time.unscaledDeltaTime);return;}
            if(garden){ReadGarden(k,mouse,Mathf.Min(Time.unscaledDeltaTime,.05f));return;}
            if(k.f6Key.wasPressedThisFrame)SetProfile((quality+1)%3);
            if(k.hKey.wasPressedThisFrame) hidden=!hidden;
            if(k.f9Key.wasPressedThisFrame){range=!range; NewWorld(); return;}
            if(k.pKey.wasPressedThisFrame){projects=!projects; edit=false; draggingBox=pointOrder=false; SelectCrew(); ResetSelection();}
            if(k.spaceKey.wasPressedThisFrame) fast=!fast;
            if(k.tabKey.wasPressedThisFrame){edit=!edit; projects=false; ResetSelection(); notice="";}
            if(k.escapeKey.wasPressedThisFrame) edit=false;
            if(k.digit1Key.wasPressedThisFrame) brush=Block.Dirt;
            if(k.digit2Key.wasPressedThisFrame) brush=Block.Stone;
            if(k.digit3Key.wasPressedThisFrame) brush=Block.Grass;
            if(k.bKey.wasPressedThisFrame) brushRadius=1-brushRadius;
            if(!projects&&!range){
            if(k.rKey.wasPressedThisFrame){
                seed=BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0).ToString();
                NewWorld();
            }
            if(k.fKey.wasPressedThisFrame){
                landscape=terrains[(Array.IndexOf(terrains,landscape)+1)%terrains.Length]; NewWorld();
            }
            if(k.mKey.wasPressedThisFrame){size=size==512?1024:512; NewWorld();}
            if(k.gKey.wasPressedThisFrame){heightRange=ranges[(Array.IndexOf(ranges,heightRange)+1)%ranges.Length]; NewWorld();}
            }
            Rig.ReadInput(Mathf.Min(Time.unscaledDeltaTime,.05f));
            View.Focus(mapCamera.transform.position);
            hovering=false;
            if(projects) ReadProjects(k,mouse);
            else if(!edit) ReadOrders(k,mouse);
            if(edit&&Rig.Distance<=105&&Rig.Pick(mapCamera.ScreenPointToRay(mouse.position.ReadValue()),out var hit,out var prior)){
                bool add=k.shiftKey.isPressed;
                selected=add?prior:hit;
                Preview(selected); hovering=true;
                if(k.xKey.wasPressedThisFrame){
                    var point=new Place(hit.x,hit.y+1,hit.z);
                    int trees=Troops.Explosion(point,add?4.1f:1.65f);
                    notice=$"环境爆炸 · {trees} 棵树开始倾倒";
                }else if(k.iKey.wasPressedThisFrame){
                    Troops.Impact(new Place(hit.x,hit.y+1,hit.z),World.At(hit.x,hit.y,hit.z,true));
                    notice="命中反馈";
                }else if(mouse.leftButton.wasPressedThisFrame){
                    int count=Paint(selected,add,brushRadius);
                    View.Flush(); notice=$"{(add?"填筑":"挖掘")} {count} 格    更新 {View.Rebuilt} 个区块";
                }
            }
            cursor.enabled=hovering;
        }
        void LateUpdate(){
            if(capture==null&&bodies!=null)bodies.DrawScenery(mapCamera);
            if(capture==null&&bodies!=null)bodies.Present((float)(accumulator/Engineering.Tick),Mathf.Min(Time.unscaledDeltaTime,.1f),Rig.Distance,selection);
        }
        GUIStyle hud,caption;
        void OnGUI()
        {
            if(!string.IsNullOrEmpty(recordError))GUI.Box(new Rect(10,90,690,34),recordError);
            if(hidden) return;
            if(hud==null){
                var font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},18);
                hud=new GUIStyle(GUI.skin.label){font=font,fontSize=16,alignment=TextAnchor.MiddleLeft};
                buttons=new GUIStyle(GUI.skin.button){font=font,fontSize=14};
                caption=new GUIStyle(hud){fontSize=14};
                caption.normal.textColor=new Color(.8f,.87f,.86f);
            }
            void Panel(float x,float y,float w,float h){
                GUI.color=new Color(.035f,.087f,.092f,.89f);
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture); GUI.color=Color.white;
            }
            if(World==null){Panel(18,18,680,55); GUI.Label(new Rect(36,26,650,34),notice,hud); return;}
            if(garden){GardenOverlay();return;}
            if(catalogue){GalleryHud();return;}
            if(Rig.Strategy){FrontOverlay();return;}
            Panel(18,18,480,78);
            GUI.color=new Color(.72f,.87f,.48f); GUI.DrawTexture(new Rect(18,18,4,78),Texture2D.whiteTexture); GUI.color=Color.white;
            GUI.Label(new Rect(36,26,460,28),range?"雾谷战区    /    工程试验场     128 × 128 m":$"雾谷战区    /    {names[Array.IndexOf(terrains,landscape)]}     {size} × {size} m    高程 {heightRange} m",hud);
            GUI.Label(new Rect(36,55,460,26),$"{(range?"测试地形":"种子  "+seed)}    视距 {Rig.Distance:0} m    {(projects?"工程建设":edit?"地形编辑":"部队指挥")}    {(fast?"8×":"1×")}    F6 {QualityNames[quality]}",caption);
            if(projects) DrawProjects(); else if(!edit) DrawOrders();
            float y=Screen.height-86;
            Panel(18,y,Mathf.Min(890,Screen.width-36),68);
            string tools=brush==Block.Stone?"石材":brush==Block.Dirt?"泥土":"草地";
            string line=edit?$"左键 挖掘     Shift + 左键 填筑     1 / 2 / 3 泥土、石材、草地     B 笔刷   X 爆炸 / Shift 加强   I 命中   Tab 退出     ·    {tools}  {1+2*brushRadius} × {1+2*brushRadius}":
                "WASD 平移     右键或中键 拖动     滚轮 缩放     Q / E 旋转     Tab 地形编辑     H 隐藏界面";
            string info=edit?(Rig.Distance>105?"请拉近至 105 米以内再编辑":(hovering?$"目标  {selected.x}   {selected.y}   {selected.z}       ":"")+notice):
                "以下操作会重开地图      R 随机种子     F 切换地貌     M 切换尺寸     G 切换高程";
            if(!edit){
                line="左键选兵 / 框选    Shift 加选    右键移动    Z 停止    P 工程    Tab 改地    H 隐藏界面";
                if(projects) info="左键选两点    Enter 开工    X 取消工单    空格切换速度    F9 切换地图并清空进度";
                else if(range) info="F9 返回随机战区并清空进度    P 工程面板    V 示例选点";
                else info="WASD / 右拖 平移    Q/E 转向    滚轮缩放    Ctrl+A 地面部队    重开地图 R / F / M / G    F9 试验场";
            }
            GUI.Label(new Rect(34,y+6,860,28),line,hud);
            GUI.Label(new Rect(34,y+34,860,25),info,caption);
        }
        void OnDestroy(){EndRecord("closed");ReleaseFront();Clear(additions); Clear(removals); bodies?.Dispose(); View?.Dispose();ReleaseStyle();Destroy(terrain);Destroy(cover);Destroy(outline);}
    }
}
