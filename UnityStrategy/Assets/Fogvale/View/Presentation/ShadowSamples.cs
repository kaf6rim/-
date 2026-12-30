using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace Fogvale
{
    public sealed partial class ArmyView
    {
        public void ProbeCanopy(){
            foreach(var item in groups)if(IsCanopy(item.Key)&&item.Value.material.HasProperty("_Cutoff"))item.Value.material.SetFloat("_Cutoff",0);
        }
        public void ProbeSides(int cull){
            foreach(var item in groups)if(IsCanopy(item.Key))item.Value.material.SetFloat("_Cull",cull);
        }
    }
}
