using System;
using System.IO;
using UnityEngine;

namespace Fogvale
{
    internal static class Meadow
    {
        internal static Texture2DArray Species(Material terrain){
            const int n=32;
            string[] ids={"default_grass_1","default_grass_2","default_grass_3","default_grass_4","default_grass_5",
                "default_dry_grass_3","default_dry_grass_5","default_marram_grass_3","default_fern_1","default_fern_2","default_fern_3",
                "default_junglegrass","flowers_dandelion_white","flowers_dandelion_yellow","flowers_geranium","flowers_rose","flowers_tulip","flowers_viola",
                "default_leaves","default_item_smoke","bubble"};
            var meadow=new Texture2DArray(n,n,ids.Length,TextureFormat.RGBA32,true,false){
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4,name="Meadow"};
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var buffer=new Color32[n*n];
            for(int i=0;i<ids.Length;i++){
                if(!image.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Meadow",ids[i]+".png"))))throw new InvalidDataException(ids[i]);
                var colors=image.GetPixels32();
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)buffer[x+n*y]=colors[x*image.width/n+(y*image.height/n)*image.width];
                meadow.SetPixels32(buffer,i);
            }
            UnityEngine.Object.Destroy(image);meadow.Apply(true,true);
            Shader.SetGlobalTexture("_Meadow",meadow);Shader.SetGlobalTexture("_DebrisTiles",terrain.GetTexture("_Tiles"));
            return meadow;
        }
    }
}
