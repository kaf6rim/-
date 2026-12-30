Shader "Fogvale/Workshop" {
 Properties {
    _BaseMap ("Pixel plates", 2D)="white"{}
    _Mark ("Unit insignia", Color)=(.4,.8,.85,1)
    _Relic ("Static scenery", Float)=0
    _Travel ("Track distance", Float)=0
    [HideInInspector] _Cull ("Faces", Float)=2
    [HideInInspector] _SunCull ("Light faces", Float)=2
    [HideInInspector] _ZWrite ("Write", Float)=1
 }
 SubShader {
    Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
    Pass {
        Tags {"LightMode"="UniversalForward"}
        Cull Off
        HLSLPROGRAM
        #pragma target 3.5
        #pragma vertex Vert
        #pragma fragment Frag
        #pragma multi_compile_fog
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
        #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "FieldSight.hlsl"
        half4 _Mark;
        float _Relic, _Travel;
        struct In {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;};
        struct V {float4 p:SV_POSITION;float3 ws:TEXCOORD0;half3 n:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;};
        V Vert(In a){
            V o;
            o.ws=TransformObjectToWorld(a.p);o.p=TransformWorldToHClip(o.ws);o.n=TransformObjectToWorldNormal(a.n);
            o.uv=a.uv;o.fog=ComputeFogFactor(o.p.z);return o;
        }
        half4 Frag(V i):SV_Target {
            float2 uv=i.uv*8, cell=floor(uv);
            int id=int(cell.x+8*(7-cell.y));
            float lod=clamp(log2(max(.01,length(fwidth(uv)*24))),0,4);
            float margin=.51*exp2(ceil(lod))/32;
            float2 local=frac(uv);
            if(id==22)local.y=frac(local.y+_Travel);
            uv=(cell+clamp(local,margin,1-margin))/8;
            half3 c=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,uv,lod).rgb;
            if(id==0)c=_Mark.rgb*(.67+.46*c.g);
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
            half3 n=normalize(i.n);
            half3 ambient=max(SampleSH(n),half3(.25,.28,.32))*(.88+.12*n.y);
            half3 lit=c*(ambient+sun.color*saturate(dot(sun.direction,n))*sun.shadowAttenuation);
            if(id==0||id==6||id==44)lit+=c*.28;
            if(id==19||id==20||id==41)lit+=c*.4+.18*pow(saturate(dot(n,normalize(sun.direction+GetWorldSpaceNormalizeViewDir(i.ws)))),16);
            if(_Relic>.5&&_ReconSize>0){
                clip(IntelAt(i.ws.xz).r-.5);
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
