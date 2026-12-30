using System;
using UnityEngine;

namespace Fogvale
{
    internal sealed class LaunchOptions
    {
        internal string seed="12345",landscape="mixed";
        internal int size=512,heightRange=320;
        internal string tour;
        internal string capture;
        internal static readonly string[] terrains={"mixed","mountains","canyon","plains","lake"};
        internal static readonly string[] names={"山川与平原","连续山脉","峡谷与台地","广阔平原","湖盆与山麓"};
        internal static readonly int[] ranges={256,320,480,640};
        internal static string Arg(string key,string fallback)
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,key); return i<0||i+1>=args.Length?fallback:args[i+1];
        }
        internal bool garden;
        internal bool fieldBuild;
        internal Doctrine? opponent;
        internal int aiCount=1;
        internal const int MaxBots=5;
        internal bool range;
        internal bool rules;
        internal void ReadMode(){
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
            bool frontDemo=Application.dataPath.EndsWith("/FogvaleRTS_Data",StringComparison.OrdinalIgnoreCase)||Array.IndexOf(Environment.GetCommandLineArgs(),"-fvRTS")>=0;
            if(frontDemo){seed="38";landscape="mountains";size=512;heightRange=480;}
            if(Application.dataPath.EndsWith("/FogvaleGarrison_Data",StringComparison.OrdinalIgnoreCase)){
                seed="7";landscape="mountains";size=512;heightRange=640;
            }
            tour=Arg("-fvTour",null);
        }
        internal void ReadMap(){
            seed=Arg("-seed",seed); landscape=Arg("-landscape",landscape);
            size=int.Parse(Arg("-size",size.ToString())); heightRange=int.Parse(Arg("-heightRange",heightRange.ToString()));
            range=Array.IndexOf(Environment.GetCommandLineArgs(),"-fvWorks")>=0;
            if(garden){seed="7823";size=192;range=false;}
        }
    }
}
