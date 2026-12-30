using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Fogvale
{
    internal sealed class ShadowSurveyProbe
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        readonly FieldStyle lighting;
        internal ShadowSurveyProbe(LaunchOptions options, BattleSession session, FieldStyle lighting){
            this.options=options;
            this.session=session;
            this.lighting=lighting;
        }

        internal IEnumerator SurveyLight(PlayerCheckProbe.Run stats,Action draw,Func<string,float,float,float,float,IEnumerator> shot,Func<int> renders){
            string mode=LaunchOptions.Arg("-fvSurvey","normal");
            var sun=RenderSettings.sun;
            var data=sun.GetUniversalAdditionalLightData();
            int x=options.landscape=="lake"?-200:160,z=options.landscape=="lake"?-32:112;
            if(mode!="normal"){
                session.terrain.SetFloat("_SunCull",mode=="back"||mode=="clean"||mode=="tuned"?2:1);
                lighting.playPipeline.shadowNormalBias=.5f;
                session.bodies.ProbeSides(1);
            }
            if(mode=="two"||mode=="both"){
                foreach(var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                    if(mr.sharedMaterial!=null&&mr.sharedMaterial.shader.name=="Fogvale/Voxel")mr.shadowCastingMode=ShadowCastingMode.TwoSided;
            }
            if(mode=="normal0"||mode=="both")lighting.playPipeline.shadowNormalBias=sun.shadowNormalBias=0;
            if(mode=="depth")lighting.playPipeline.shadowDepthBias=sun.shadowBias=.48f;
            if(mode=="lowres")lighting.playPipeline.mainLightShadowmapResolution=2048;
            if(mode=="splits")lighting.playPipeline.cascade4Split=new Vector3(.36f,.65f,.86f);
            if(mode=="hard")sun.shadows=LightShadows.Hard;
            if(mode=="opaque")session.bodies.ProbeCanopy();
            if(mode=="canopy")session.bodies.ProbeSides(0);
            if(mode=="bias13")lighting.playPipeline.shadowNormalBias=.13f;
            if(mode=="double")session.terrain.SetFloat("_SunCull",0);
            if(mode=="clean"||mode=="double")lighting.playPipeline.shadowNormalBias=0;
            if(mode=="tuned"||mode=="clean"||mode=="double"){
                if(mode=="tuned")lighting.playPipeline.shadowNormalBias=.13f;
                session.bodies.ProbeSides(0);
            }
            Debug.Log($"Shadow test {mode} pipeline {data.usePipelineSettings} bias {lighting.playPipeline.shadowDepthBias}/{lighting.playPipeline.shadowNormalBias} light {sun.shadowBias}/{sun.shadowNormalBias} sunCull {session.terrain.GetFloat("_SunCull")}");
            foreach(var name in new[]{"valley","forest"}){
                int cx=name=="valley"?x:-152,cz=name=="valley"?z:64;
                float range=name=="valley"?67:60,angle=name=="valley"?150:118;
                yield return shot(name,cx,cz,range,angle);
                Shader.SetGlobalFloat("_InspectLight",1);
                yield return shot(name+"-mask",cx,cz,range,angle);
                Shader.SetGlobalFloat("_InspectLight",0);
            }
            if(mode=="normal"||mode=="legacy"){
                var home=session.Troops.Base;
                yield return shot("home",home.I,home.J,56,152);
                var end=new WaitForEndOfFrame();
                var samples=new List<double>();int before=renders();
                for(int i=-60;i<240;i++){
                    var start=Time.realtimeSinceStartupAsDouble;
                    session.Rig.Frame(home.I,home.J,28,.49f+i*.009f);
                    session.View.Focus(session.mapCamera.transform.position);
                    draw();yield return end;
                    if(i>=0)samples.Add(1000*(Time.realtimeSinceStartupAsDouble-start));
                }
                if(renders()-before!=300)stats.invalid++;
                File.WriteAllLines(Path.Combine(options.capture,"frames.csv"),samples.ConvertAll(d=>d.ToString("F5",System.Globalization.CultureInfo.InvariantCulture)));
                samples.Sort();stats.frames=samples.Count;
                foreach(double t in samples)stats.meanMs+=t/samples.Count;
                stats.fps=1000/stats.meanMs;
                stats.p50Ms=samples[119];stats.p95Ms=samples[227];stats.p99Ms=samples[237];stats.worstMs=samples[239];
            }
            stats.rendered=renders();
        }
    }
    internal sealed partial class ArmyView
    {
        internal void ProbeCanopy(){
            foreach(var item in groups)if(IsCanopy(item.Key)&&item.Value.material.HasProperty("_Cutoff"))item.Value.material.SetFloat("_Cutoff",0);
        }
        internal void ProbeSides(int cull){
            foreach(var item in groups)if(IsCanopy(item.Key))item.Value.material.SetFloat("_Cull",cull);
        }
    }
}
