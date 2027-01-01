using System.Diagnostics;
using Debug=UnityEngine.Debug;
using System;
using UnityEngine;
using System.Collections.Generic;

namespace Fogvale
{
    internal sealed class BattleSession
    {
        readonly LaunchOptions options;
        internal BattleSession(LaunchOptions options){
            this.options=options;
        }

        internal GameObject root {get;private set;}
        internal Camera mapCamera {get;private set;}
        internal Material terrain {get;private set;}
        internal Material water {get;private set;}
        internal Material cover {get;private set;}
        internal Material outline {get;private set;}
        internal Material ghost {get;private set;}
        internal void Attach(GameObject root,Camera camera,Material terrain,Material water,Material cover,Material outline,Material ghost){
            this.root=root;mapCamera=camera;this.terrain=terrain;this.water=water;
            this.cover=cover;this.outline=outline;this.ghost=ghost;
        }
        public VoxelWorld World {get; private set;}
        public ChunkView View {get; private set;}
        public MapCamera Rig {get; private set;}
        internal bool paused;
        internal SummitPlan summit {get;private set;}
        internal long generationMs,loadMs;
        public Army Troops {get;private set;}
        internal TrialCommander commander {get;private set;}
        internal TrialCommander[] commanders=System.Array.Empty<TrialCommander>();
        internal ArmyView bodies {get;private set;}

        internal void Deploy(HashSet<Unit> selection, Action prepareCrowd){
            bodies?.Dispose();
            Troops=new Army(World);
            if(options.rules)Troops.DeployRules();else if(summit!=null)Troops.DeploySummit(summit);else Troops.Deploy(options.range,options.garden);
            Works=Troops.Works;View.roads=Troops.Scene?.Roads;
            commanders=options.opponent.HasValue?new TrialCommander[Troops.Battle.Teams.Length-1]:System.Array.Empty<TrialCommander>();
            for(int i=0;i<commanders.Length;i++)commanders[i]=new TrialCommander(Troops,i+1,(Doctrine)(((int)options.opponent.Value+i)%6));
            commander=commanders.Length>0?commanders[0]:null;
            View.SetPlants(Troops.Scene,options.rules?Troops.Map:null);
            if(options.rules)View.BindRecon(Troops.Battle);
            prepareCrowd?.Invoke();
            bodies=new ArmyView(Troops,cover,outline);
            if(!options.range)Rig.Snap((float)Troops.Base.X,(float)Troops.Base.Z,43,152);
            bodies.Present(1,1,Rig.Distance,selection);
            fast=false;accumulator=0;
        }
        public Construction Works {get;private set;}
        internal bool fast;
        internal double accumulator {get;private set;}
        internal void TickWorld(double dt)
        {
            accumulator+=Math.Min(dt,.25)*(options.rules?pace:fast?8:1);
            while(accumulator>=Engineering.Tick){
                foreach(var ai in commanders)if(!Game.Teams[ai.Side].Defeated)ai.Tick();
                Works.Tick(); accumulator-=Engineering.Tick;
            }
            View.Flush();
        }
        internal int pace=1;
        internal Engagement Game=>Troops.Battle;
        readonly Stopwatch loadClock=new Stopwatch();
        internal MapGenerator CreateWorld(){
            summit=!options.rules&&!options.garden&&!options.range&&options.seed=="38"&&options.landscape=="mountains"&&options.size==512&&options.heightRange==480?
                JsonUtility.FromJson<SummitPlan>(Resources.Load<TextAsset>("Summit").text):null;
            if(options.fieldBuild&&options.aiCount>3)options.size=1024;
            var gen=options.garden?null:new MapGenerator(long.Parse(options.seed),options.landscape,options.size,options.heightRange);
            if(options.rules&&gen!=null){
                gen.OpposingBases=true;
                gen.Factions=options.fieldBuild?options.aiCount+1:2;
                gen.OriginalMap=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-fvOriginalMap")>=0;
            }
            loadClock.Restart();
            var next=options.garden?ArtGarden.Create():options.range?WorksRange.Create():gen.Generate(summit); generationMs=loadClock.ElapsedMilliseconds;
            View?.Dispose();
            World=next;
            Rig=new MapCamera(mapCamera,World);
            View=new ChunkView(World,new GameObject("World").transform,terrain,water,cover);
            if(options.range) Rig.Snap(1,0,76,10);
            terrain.SetFloat("_Cull",options.garden||options.range?2:1);
            cover.SetFloat("_Cull",options.garden||options.range?0:1);
            return gen;
        }
        internal void LoadView(){
            View.Load(); View.Focus(mapCamera.transform.position,View.Count);
            loadMs=loadClock.ElapsedMilliseconds;
            string mapLabel=options.range?"works 128":$"{options.seed} {options.landscape} {options.size} / {options.heightRange}";
            Debug.Log($"Map {mapLabel} in {loadMs} ms, generation {generationMs} ms, {View.CoarseQuads} quads");
            loadClock.Stop();
        }
        internal void Dispose(){
            bodies?.Dispose();
            View?.Dispose();
        }
    }
}
