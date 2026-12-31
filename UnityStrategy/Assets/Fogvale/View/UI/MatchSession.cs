using UnityEngine;
using System;
using System.IO;

namespace Fogvale
{
    internal sealed class MatchRecording
    {
        readonly LaunchOptions options;
        readonly BattleSession session;
        internal MatchRecording(LaunchOptions options, BattleSession session){
            this.options=options;
            this.session=session;
        }

        internal MatchRecord record {get;private set;}
        internal string recordError {get;private set;}
        internal void ReportError(string text){
            if(string.IsNullOrEmpty(text)||recordError!=null)return;
            Debug.LogError("Recording failed: "+text);
            recordError="对局记录异常，请检查磁盘空间和记录目录。对战仍可继续。";
        }
        internal void StartRecord(MapGenerator gen){
            recordError=null;
            string strategy=LaunchOptions.Arg("-fvStrategyTest",null),proof=LaunchOptions.Arg("-fvFieldCheck",null),profile=LaunchOptions.Arg("-fvBalanceProfile",null);
            var args=Environment.GetCommandLineArgs();
            if((profile!=null||strategy!=null)&&Array.IndexOf(args,"-fvMeasureWithoutRecord")>=0)return;
            string path=strategy??LaunchOptions.Arg("-fvRecords",null)??proof??profile??Path.Combine(Application.persistentDataPath,"Matches");
            bool auto=Array.IndexOf(args,"-fvAutoplay")>=0;
            string role=auto?"autoplay":strategy!=null||proof!=null||LaunchOptions.Arg("-fvMissionCheck",null)!=null||LaunchOptions.Arg("-fvCommandCheck",null)!=null||LaunchOptions.Arg("-fvArtProof",null)!=null||LaunchOptions.Arg("-fvRulesWindow",null)!=null?"scripted-input":profile!=null?"profile":"play";
            var identities=new string[session.Troops.Battle.Teams.Length];
            identities[0]=auto||profile!=null&&LaunchOptions.Arg("-fvStress","0")=="0"?"Armor":"player";
            if(session.commanders!=null)foreach(var ai in session.commanders){
                if(ai!=null)identities[ai.Side]=ai.Route.ToString();
            }
            try{
                Directory.CreateDirectory(path);
                string file=Path.Combine(path,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")+".fvr");
                record=new MatchRecord(session.Troops,file,Application.version,Application.unityVersion,long.Parse(options.seed),options.landscape,options.heightRange,
                    gen.LayoutPass,gen.Angle,identities[0],session.commander?.Route.ToString()??"player",role,identities);
                Debug.Log("Recording "+file);
            }catch(Exception ex){ReportError(ex.ToString());}
        }
        internal void EndRecord(string reason){
            if(record==null)return;
            record.Finish(reason);ReportError(record.Error);
            Debug.Log($"FVR2 tick={record.Tick} blocks={record.Blocks} disk={record.BytesWritten} raw={record.UncompressedBytes} queueWaits={record.QueueWaits}");
            record=null;
        }
    }
}
