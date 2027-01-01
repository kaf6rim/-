using System;
using System.IO;
using UnityEngine;

namespace Fogvale
{
    public static class Meadow
    {
        // Keep the particle, leaf and vanilla meadow indices stable. New pairs
        // share a single atlas, sampler and mesh with the existing crossed cards.
        internal const int Wheat=21,Reeds=23,Shrub=25,Stubble=27;
        const int n=32;
        static void Draw(Color32[] pixels,int layer){
            Array.Clear(pixels,0,pixels.Length);
            void Box(int x,int y,int w,int h,int rgb){
                var c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                for(int j=Math.Max(0,y);j<Math.Min(n,y+h);j++)
                for(int i=Math.Max(0,x);i<Math.Min(n,x+w);i++)pixels[i+n*j]=c;
            }
            void Stem(int foot,int tip,int height,int width,int color){
                for(int y=0;y<height;y++)Box(foot+(tip-foot)*y/height,y,width,1,color);
            }
            int variant=(layer-Wheat)&1;
            if(layer==Shrub||layer==Shrub+1){
                // Split woody stems and compact, stepped crowns. Leave small
                // skylights in the outer leaves so neighbouring clumps can merge.
                for(int i=0;i<7;i++){
                    int x=4+i*4,y=18-Math.Abs(i-3)*3+(i+variant)%3*2;
                    Stem(12+i,x,y,2,0x674627);
                    Box(x-4,y-5,8,8,0x294528);
                    Box(x-5,y-2,10,6,variant==0?0x3B6835:0x556D31);
                    Box(x-3,y+3,6,3,variant==0?0x658C43:0x879843);
                    for(int t=0;t<6;t++){
                        int a=x-4+(i*5+t*3+variant)%8,b=y-3+(t*5+i)%9;
                        Box(a,b,2,2,t%3==0?0x345229:variant==0?0x82A544:0xA19D49);
                    }
                }
                return;
            }
            bool wheat=layer<=Wheat+1,charred=layer>=Stubble;
            for(int i=0;i<(wheat?6:7);i++){
                int x=2+(wheat?5:4)*i;
                int foot=6+(x*2)/3;
                int top=19+(i*5+variant*3)%7+(i%3)*2;
                if(charred){
                    top=6+(i*7+variant*5)%23;
                    Stem(foot,x,top,3,0x352A23);
                    Box(x,top-2,3,3,i%2==0?0x785842:0x554D44);
                    Box(foot-2,0,5,3+i%4,0x282420);
                    continue;
                }
                if(wheat&&variant==1){
                    // Wind-broken straw. Only two of six stems retain a head.
                    top=10+(i*7)%15;
                    Stem(foot,x,top,2,i%2==0?0x8D703E:0xAE9258);
                    for(int j=0;j<5;j++)Box(x-j,top-3-j,2,1,0xB8995F);
                    if(i==2||i==4){
                        Box(x-2,top-2,4,5,0x94723B);Box(x-1,top,2,4,0xD1B472);
                    }
                    continue;
                }
                int stalk=wheat?(i%2==0?0x967339:0xBE9E52):(i%2==0?0x588035:0x7D9034);
                Stem(foot,x,top,2,stalk);
                int dir=(i+variant)%2==0?1:-1;
                for(int j=0;j<10;j++){
                    int blade=foot+(x-foot)*(5+j)/top;
                    Box(blade+dir*(j/2),5+j,2,1,wheat?0xC49937:0x486E35);
                    Box(blade-dir*(j/2),9+j,2,1,wheat?0xE0B54D:0x8B9E42);
                }
                if(wheat){
                    Box(x-1,top-3,4,6,0xB8873E);
                    for(int j=0;j<4;j++)
                        Box(x-1+2*(j%2),top-3+j*2,2,2,0xDAB264);
                    Box(x,top+4,1,2,0xE5CC85);
                }else if((i+variant)%3==0){
                    Box(x-1,top-2,3,6,0x754729);
                    Box(x-1,top+2,2,2,0xAB7041);
                    Box(x,top+4,1,2,0xC8B97B);
                }
            }
        }
        public static Texture2DArray Species(Material terrain){
            string[] ids={"default_grass_1","default_grass_2","default_grass_3","default_grass_4","default_grass_5",
                "default_dry_grass_3","default_dry_grass_5","default_marram_grass_3","default_fern_1","default_fern_2","default_fern_3",
                "default_junglegrass","flowers_dandelion_white","flowers_dandelion_yellow","flowers_geranium","flowers_rose","flowers_tulip","flowers_viola",
                "default_leaves","default_item_smoke","bubble"};
            var meadow=new Texture2DArray(n,n,Stubble+2,TextureFormat.RGBA32,true,false){
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=4,name="Meadow"};
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var buffer=new Color32[n*n];
            for(int i=0;i<ids.Length;i++){
                if(!image.LoadImage(File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Meadow",ids[i]+".png"))))throw new InvalidDataException(ids[i]);
                var colors=image.GetPixels32();
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)buffer[x+n*y]=colors[x*image.width/n+(y*image.height/n)*image.width];
                meadow.SetPixels32(buffer,i);
            }
            for(int i=Wheat;i<Stubble+2;i++){
                Draw(buffer,i);
                meadow.SetPixels32(buffer,i);
            }
            UnityEngine.Object.Destroy(image);meadow.Apply(true,true);
            Shader.SetGlobalTexture("_Meadow",meadow);Shader.SetGlobalTexture("_DebrisTiles",terrain.GetTexture("_Tiles"));
            return meadow;
        }
    }
}
