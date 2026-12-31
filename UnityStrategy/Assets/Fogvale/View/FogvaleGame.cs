using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug=UnityEngine.Debug;

namespace Fogvale
{
    public sealed class FogvaleGame : MonoBehaviour
    {
        public static int Detail=>FieldStyle.Detail;
        public VoxelWorld World=>session?.World;
        public MapCamera Rig=>session?.Rig;
        public ChunkView View=>session?.View;
        public Army Troops=>session?.Troops;
        public Construction Works=>session?.Works;
        public int Paint(Vector3Int cell,bool add,int radius)=>terrainTools.Paint(cell,add,radius);

        LaunchOptions options;
        HudCanvas canvas;
        BattleSession session;
        MatchRecording recording;
        FieldStyle lighting;
        MapTools terrainTools;
        UnitOrders unitOrders;
        ProjectControls worksUI;
        PlayerSettings preferences;
        SquadOrders squads;
        TacticalMap miniMap;
        FortGallery gallery;
        ArtGardenView gardenLab;
        FieldHud overlay;
        StrategyInput input;
        CommandHud commands;
        RulesDesk rulesDesk;
        UnitCheckProbe unitProbe;

        // Only this scene component owns the Unity lifecycle and wires input to the active match.
        void Compose(){
            options=new LaunchOptions();
            options.seed=seed;options.landscape=landscape;options.size=size;options.heightRange=heightRange;
            canvas=new HudCanvas();
            session=new BattleSession(options);
            recording=new MatchRecording(options, session);
            lighting=new FieldStyle(options, session);
            terrainTools=new MapTools(session);
            unitOrders=new UnitOrders(canvas, session);
            worksUI=new ProjectControls(options, canvas, session, terrainTools, unitOrders);
            preferences=new PlayerSettings(options, canvas, session, terrainTools, unitOrders);
            squads=new SquadOrders(canvas, session, terrainTools, unitOrders, worksUI);
            miniMap=new TacticalMap(canvas, session, unitOrders, squads);
            gallery=new FortGallery(canvas, session, unitOrders);
            gardenLab=new ArtGardenView(canvas, session, lighting, terrainTools, NewWorld);
            overlay=new FieldHud(options, canvas, session, unitOrders, worksUI, preferences, squads, miniMap, NewWorld);
            rulesDesk=new RulesDesk(options, canvas, session, lighting, terrainTools, unitOrders,
                worksUI, preferences, squads, miniMap, overlay);
            input=new StrategyInput(options, canvas, session, lighting, terrainTools, unitOrders,
                worksUI, preferences, miniMap, gallery, overlay, rulesDesk, NewWorld);
            commands=new CommandHud(options, canvas, session, lighting, terrainTools, unitOrders, worksUI, overlay, input);
            unitOrders.BindNavigation(input.Station,input.RosterKey);
        }

        MapGenerator stressMap;
        string windowTest;
        [SerializeField] Material ghost;
        [SerializeField] Camera mapCamera;
        [SerializeField] Material terrain,water,outline,cover;
        [SerializeField] string seed="12345",landscape="mixed";
        [SerializeField] int size=512,heightRange=320;
        void Start()
        {
            try{
                Compose();
                options.ReadMode();
                if(options.fieldBuild)BindSwitch();
                overlay.BindPanel(options.rules?rulesDesk.RulesPanel:commands.LayoutField);
                terrain=Instantiate(terrain);cover=Instantiate(cover);outline=Instantiate(outline);
                outline.SetFloat("_Cull",0);
                session.Attach(gameObject,mapCamera,terrain,water,cover,outline,ghost);
                lighting.SetupStyle();
                terrainTools.cursor=gameObject.AddComponent<LineRenderer>();
                terrainTools.cursor.sharedMaterial=outline; terrainTools.cursor.useWorldSpace=true;
                terrainTools.cursor.shadowCastingMode=ShadowCastingMode.Off;
                terrainTools.cursor.enabled=false; terrainTools.cursor.positionCount=16;
                options.ReadMap();
                if(options.capture!=null)unitProbe=new UnitCheckProbe(options, session, unitOrders, worksUI);
                NewWorld();
                StartProbe();
            }catch(Exception e){
                Debug.LogException(e); terrainTools.notice=e.Message;
                if(options.capture!=null||options.tour!=null||LaunchOptions.Arg("-fvStrategyTest",null)!=null||
                   LaunchOptions.Arg("-fvCommandCheck",null)!=null||LaunchOptions.Arg("-fvMissionCheck",null)!=null) Application.Quit(2);
            }
        }
        // Dry, nonmusical switch noise. No clips, listener or emitter persist across scenes.
        AudioClip press,refuse;
        void BindSwitch(){
            if(FindAnyObjectByType<AudioListener>()==null)mapCamera.gameObject.AddComponent<AudioListener>();
            var speaker=gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;speaker.spatialBlend=0;
            AudioClip Make(bool failure){
                var samples=new float[failure?2426:1058];
                var noise=new System.Random(failure?167:341);
                float damped=0;
                for(int i=0;i<samples.Length;i++){
                    float t=i/44100f;
                    damped=Mathf.Lerp(damped,(float)noise.NextDouble()*2-1,failure?.18f:.37f);
                    float snap=Mathf.Exp(-340*t)+.58f*Mathf.Exp(-530*Mathf.Abs(t-(failure?.032f:.009f)));
                    samples[i]=damped*snap*.28f;
                }
                var clip=AudioClip.Create(failure?"Double detent":"Key press",samples.Length,1,44100,false);
                clip.SetData(samples,0);return clip;
            }
            press=Make(false);refuse=Make(true);
            canvas.strike=failed=>speaker.PlayOneShot(failed?refuse:press);
        }
        void NewWorld()
        {
            recording.EndRecord("restart");canvas.comparison=0;
            if(gallery.catalogue)gallery.EndCatalogue();
            gallery.currentType=0;
            var gen=session.CreateWorld();
            unitOrders.Reset();
            session.Deploy(unitOrders.selection,unitProbe?.CrowdCapture==true?unitProbe.PrepareCrowd:null);
            if(options.fieldBuild&&session.Troops.Missions!=null)
                session.Troops.Missions.AutoDefend=LaunchOptions.Arg("-fvCommandCheck",null)==null&&
                    LaunchOptions.Arg("-fvBalanceProfile",null)==null&&LaunchOptions.Arg("-fvStrategyTest",null)==null&&
                    LaunchOptions.Arg("-fvFieldCheck",null)==null&&LaunchOptions.Arg("-fvRulesWindow",null)==null;
            if(options.fieldBuild&&LaunchOptions.Arg("-fvMissionCheck",null)!=null)CommandProbe.PrepareMission(session.Troops);
            worksUI.InitWorks(); lighting.FieldMaps();
            if(!options.garden&&!options.range){
                session.Rig.StrategyMode(lighting.playPipeline);session.View.RigView=session.Rig;session.bodies.RigView=session.Rig;input.InitFront();
            }else{
                mapCamera.clearFlags=CameraClearFlags.Skybox; RenderSettings.fogMode=FogMode.ExponentialSquared;
                lighting.playPipeline.shadowDistance=lighting.quality==0?112:lighting.quality==1?208:288;
            }
            session.paused=false;
            if(options.rules&&options.fieldBuild){
                // Only the CPU/GPU stress fixture places additional units before tick zero.
                if(LaunchOptions.Arg("-fvBalanceProfile",null)!=null&&LaunchOptions.Arg("-fvStress","0")!="0")stressMap=gen;
                else recording.StartRecord(gen);
            }
            session.LoadView();
            terrainTools.edit=false; terrainTools.cursor.enabled=false; terrainTools.notice="";
            if(options.garden){session.Rig.Garden=true;gardenLab.GardenLens(1);terrainTools.brush=Block.Dirt;terrainTools.brushRadius=0;}
        }
        void Update()
        {
            if(session?.World==null||options.capture!=null||options.tour!=null||windowTest!=null) return;
            var k=Keyboard.current; var mouse=Mouse.current;
            input.CompareKey(k);
            if(!session.paused&&canvas.comparison==0&&(!options.fieldBuild||!canvas.settingsOpen))session.TickWorld(Time.unscaledDeltaTime);
            if(recording.record!=null)recording.ReportError(recording.record.Error);
            if(k==null||mouse==null) return;
            if(session.Rig.Strategy){input.ReadStrategy(k,mouse,Time.unscaledDeltaTime);return;}
            if(options.garden){gardenLab.ReadGarden(k,mouse,Mathf.Min(Time.unscaledDeltaTime,.05f));return;}
            input.ReadClassic(k,mouse);
        }
        void LateUpdate(){
            if(session==null)return;
            if(options.capture==null&&session.bodies!=null){
                var remote=rulesDesk.PrepareWatch();
                session.bodies.DrawScenery(mapCamera,remote);
            }
            if(options.capture==null&&session.bodies!=null)session.bodies.Present((float)(session.accumulator/Engineering.Tick),Mathf.Min(Time.unscaledDeltaTime,.1f),session.Rig.Distance,unitOrders.selection);
        }
        void OnGUI()
        {
            if(recording==null)return;
            canvas.recordFault=recording.recordError;
            if(canvas.hidden&&!string.IsNullOrEmpty(recording.recordError))GUI.Box(new Rect(10,90,690,34),recording.recordError);
            if(canvas.hidden) return;
            canvas.EnsureFont();
            if(session.World==null){HudCanvas.Panel(18,18,680,55); GUI.Label(new Rect(36,26,650,34),terrainTools.notice,canvas.hud); return;}
            if(options.garden){gardenLab.GardenOverlay();return;}
            if(gallery.catalogue){gallery.GalleryHud();return;}
            if(session.Rig.Strategy){
                if(!canvas.profileHud){overlay.FrontOverlay();return;}
                long start=System.Diagnostics.Stopwatch.GetTimestamp();
                overlay.FrontOverlay();
                canvas.hudTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-start;
                return;
            }
            commands.ClassicOverlay();
        }
        void OnDestroy(){
            if(recording==null)return;
            if(press!=null)Destroy(press);
            if(refuse!=null)Destroy(refuse);
            recording.EndRecord("closed");
            rulesDesk?.ReleaseWatch();
            overlay.ReleaseFront();
            worksUI.ReleasePreview();
            session.Dispose();
            lighting.ReleaseStyle();
            Destroy(terrain);Destroy(cover);Destroy(outline);
        }
        void OnApplicationQuit()=>recording?.EndRecord("exit");

        void RestartMap(string nextSeed,string land){
            options.seed=nextSeed;
            options.landscape=land;
            NewWorld();
        }

        // Explicit flags only. Each runner gets its own dependencies and owns its test state.
        void StartProbe(){
            windowTest=options.rules?LaunchOptions.Arg("-fvRulesWindow",null):null;
            string sample=options.rules?LaunchOptions.Arg("-fvBalanceProfile",null):null;
            string proof=options.fieldBuild?LaunchOptions.Arg("-fvFieldCheck",null):null;
            var experiment=LaunchOptions.Arg("-fvStrategyTest",null);
            string art=LaunchOptions.Arg("-fvArtProof",null);
            string command=LaunchOptions.Arg("-fvCommandCheck",null);
            string mission=LaunchOptions.Arg("-fvMissionCheck",null);
            if(mission!=null){
                windowTest=mission;
                StartCoroutine(new CommandProbe(canvas,session,unitOrders,worksUI,squads,miniMap,input)
                    .Run(mission,"missions"));
            }
            else if(command!=null){
                windowTest=command;
                StartCoroutine(new CommandProbe(canvas,session,unitOrders,worksUI,squads,miniMap,input)
                    .Run(command,LaunchOptions.Arg("-fvRevision","final")));
            }
            else if(art!=null){windowTest=art;canvas.hidden=true;
                StartCoroutine(new ArtProofProbe(canvas, session, lighting, unitOrders).ArtProof(art));
            }
            else if(experiment!=null){windowTest=experiment;
                StartCoroutine(new StrategyCheckProbe(options, session, recording, lighting, preferences, miniMap, input, rulesDesk).StrategyCheck(experiment));
            }
            else if(proof!=null){windowTest=proof;
                StartCoroutine(new FieldCheckProbe(options, canvas, session, recording, worksUI, preferences, miniMap, input, RestartMap).FieldCheck(proof));
            }
            else if(sample!=null){windowTest=sample;
                StartCoroutine(new BalanceProfileProbe(options, session, recording, lighting).ProfileBalance(sample,stressMap));
            }
            else if(windowTest!=null)StartCoroutine(new RulesWindowProbe(canvas, session, unitOrders, worksUI, squads, overlay, input, rulesDesk).RulesWindow(windowTest));
            else if(options.capture!=null){canvas.hidden=true;
                StartCoroutine(new PlayerCheckProbe(options, canvas, session, lighting, terrainTools, unitOrders, worksUI, gallery, gardenLab, rulesDesk, unitProbe).Measure());
            }
            else if(options.tour!=null)StartCoroutine(new StrategyTourProbe(options, canvas, session, lighting, terrainTools, unitOrders, worksUI, gallery, input).StrategyTour());
        }
    }
}
