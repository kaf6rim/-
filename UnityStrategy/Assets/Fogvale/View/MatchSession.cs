using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.IO;

namespace Fogvale
{
    public sealed partial class FogvaleGame
    {
        bool fieldBuild;
        MatchRecord record;
        string recordError;
        int comparison{get=>ReconDisplay.Mode;set=>ReconDisplay.Mode=value;}
        void CycleComparison(){
            comparison=(comparison+1)%3;
            if(additions!=null)additions.gameObject.SetActive(comparison==0);
            if(removals!=null)removals.gameObject.SetActive(comparison==0);
            cursor.enabled=false;
            draggingBox=pointOrder=false;
            DrawTerrainMap();
        }
        void CompareKey(Keyboard k){
            if(rules&&!settingsOpen&&k!=null&&k.f5Key.wasPressedThisFrame)CycleComparison();
        }
        void ReportError(string text){
            if(string.IsNullOrEmpty(text)||recordError!=null)return;
            Debug.LogError("Recording failed: "+text);
            recordError="对局记录异常，请检查磁盘空间和记录目录。对战仍可继续。";
        }
        void StartRecord(MapGenerator gen){
            recordError=null;
            string strategy=Arg("-fvStrategyTest",null),proof=Arg("-fvFieldCheck",null),profile=Arg("-fvBalanceProfile",null);
            var args=Environment.GetCommandLineArgs();
            if((profile!=null||strategy!=null)&&Array.IndexOf(args,"-fvMeasureWithoutRecord")>=0)return;
            string path=strategy??Arg("-fvRecords",null)??proof??profile??Path.Combine(Application.persistentDataPath,"Matches");
            bool auto=Array.IndexOf(args,"-fvAutoplay")>=0;
            string role=auto?"autoplay":strategy!=null||proof!=null?"scripted-input":profile!=null?"profile":"play";
            var identities=new string[Troops.Battle.Teams.Length];
            identities[0]=auto||profile!=null&&Arg("-fvStress","0")=="0"?"Armor":"player";
            if(commanders!=null)foreach(var ai in commanders){
                if(ai!=null)identities[ai.Side]=ai.Route.ToString();
            }
            try{
                Directory.CreateDirectory(path);
                string file=Path.Combine(path,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N")+".fvr");
                record=new MatchRecord(Troops,file,Application.version,Application.unityVersion,long.Parse(seed),landscape,heightRange,
                    gen.LayoutPass,gen.Angle,identities[0],commander?.Route.ToString()??"player",role,identities);
                Debug.Log("Recording "+file);
            }catch(Exception ex){ReportError(ex.ToString());}
        }
        void EndRecord(string reason){
            if(record==null)return;
            record.Finish(reason);ReportError(record.Error);
            Debug.Log($"FVR2 tick={record.Tick} blocks={record.Blocks} disk={record.BytesWritten} raw={record.UncompressedBytes} queueWaits={record.QueueWaits}");
            record=null;
        }
        void OnApplicationQuit()=>EndRecord("exit");
    }
}
