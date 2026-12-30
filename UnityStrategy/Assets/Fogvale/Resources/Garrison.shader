Shader "Fogvale/Garrison"
{
    Properties
    {
        [HideInInspector] _Cull("RTS faces",Float)=1
        [HideInInspector] _SunCull("Light faces",Float)=2
        [HideInInspector] _ZWrite("Write",Float)=1
        [HideInInspector] _Relic("Static ruin",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Enamel"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../Art/FieldSight.hlsl"
            float _Relic;
            struct A {float3 pos:POSITION;float3 n:NORMAL;float4 uv:TEXCOORD0;float4 c:COLOR;};
            struct V {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float4 uv:TEXCOORD1;half3 n:TEXCOORD2;half fog:TEXCOORD3;half4 c:COLOR;};
            V Vert(A a){
                V o;
                o.ws=TransformObjectToWorld(a.pos);o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(a.n);o.c=half4(SRGBToLinear(a.c.rgb),a.c.a*255);
                o.uv=a.uv;o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            float Grain(float2 p){
                float3 v=frac(float3(p.xyx)*float3(.1031,.103,.0973));
                v+=dot(v,v.yzx+33.33);
                return frac((v.x+v.y)*v.z);
            }
            half4 Frag(V i):SV_Target{
                float2 q=i.uv.xy,dist=min(q,i.uv.zw-q);
                float2 pixel=floor(q*9);
                float grain=Grain(pixel)-.5;
                half fade=saturate(1.35-max(fwidth(q.x),fwidth(q.y))*9);
                half edge=1-step(.043,min(dist.x,dist.y));
                half shape=grain*.22+edge*.25;
                int mat=(int)round(i.c.a);
                if(mat==1){
                    float x=frac(q.x*1.55);
                    shape+=.12*Grain(floor(q*1.55))-.21*step(x,.058)+.08*step(.92,x);
                    if(frac(q.y*1.5)<.072 && x<.11)shape+=.51;
                }
                if(mat==2)shape+=.37*(Grain(floor(q*float2(2,14)))-.5)-.32*step(frac(q.y*4),.086);
                half3 albedo=i.c.rgb*(1+shape*fade);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
                half3 sky=max(SampleSH(i.n),half3(.21,.247,.28))*(.93+.07*i.n.y);
                half3 lit=albedo*(sky+sun.color*saturate(dot(sun.direction,i.n))*sun.shadowAttenuation);
                if(mat==3)lit+=albedo*(.38+.38*step(.77,frac(q.x*.8+q.y*.5)));
                if(mat==4)lit+=albedo*1.22;
                if(_Relic>.5){
                    if(_ReconSize>0)clip(IntelAt(i.ws.xz).r-.5);
                    lit=lerp(lit,lit*half3(.47,.55,.68),Remembered(i.ws.xz));
                }
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Fogvale/Voxel/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
