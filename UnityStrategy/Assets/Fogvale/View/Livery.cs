using UnityEngine;
namespace Fogvale {
    internal static class Livery {
        static readonly (string name,Color32 color)[] swatches={
            ("蓝方",new Color32(94,191,215,255)),("麦黄",new Color32(238,188,79,255)),
            ("丁香",new Color32(188,147,219,255)),("叶绿",new Color32(147,193,111,255)),
            ("赤陶",new Color32(216,114,89,255)),("象牙",new Color32(236,233,211,255))};
        public static Color ColorFor(int side)=>swatches[Mathf.Max(0,side)%swatches.Length].color;
        public static string Label(int side)=>swatches[Mathf.Max(0,side)%swatches.Length].name;
    }
}
