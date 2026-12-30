Shader "Fogvale/FieldParticle" {
 Properties { _Mode("Mode",Float)=0 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   #include "../Art/FieldSight.hlsl"
   TEXTURE2D_ARRAY(_Meadow); SAMPLER(sampler_Meadow);
   TEXTURE2D_ARRAY(_DebrisTiles); SAMPLER(sampler_DebrisTiles);
   CBUFFER_START(UnityPerMaterial)
   float _Mode;
   CBUFFER_END
   struct In { float3 p:POSITION; half4 col:COLOR; float2 uv:TEXCOORD0; float3 n:NORMAL; };
   struct Out { float4 p:SV_POSITION; float3 ws:TEXCOORD1; half4 col:COLOR; float2 uv:TEXCOORD0; half fog:TEXCOORD2; half3 n:TEXCOORD3; };
   Out vert(In v){
    Out o;o.ws=TransformObjectToWorld(v.p);o.p=TransformWorldToHClip(o.ws);
    o.col=v.col;o.uv=v.uv;o.n=TransformObjectToWorldNormal(v.n);o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 frag(Out i):SV_Target {
    if(_ReconSize>0)clip(IntelAt(i.ws.xz).g-.5);
    float2 v=i.uv*2-1;
    float2 cell=floor(v*12);
    float r=length((cell+.5)/12);
    float mask=frac(52.982*frac(dot(cell,float2(.06711,.005837))));
    half4 c=i.col;
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
    half3 ambient=max(SampleSH(half3(0,1,0)),half3(.25,.3,.4));
    half3 light=sun.color*sun.shadowAttenuation;
    if(_Mode<.5){
     float tile=floor(i.col.r*255/8);
     float2 uv=(floor(i.uv*5)+floor(i.col.gb*11)+.5)/16;
     if(tile>19){
      c.rgb=lerp(half3(.146,.464,.606),half3(.86,.982,1),i.col.b)*1.32;
     }else if(tile>17){
      half4 leaf=SAMPLE_TEXTURE2D_ARRAY_LOD(_Meadow,sampler_Meadow,uv,18,0);
      c.rgb=lerp(half3(.16,.33,.051),leaf.rgb*half3(1.04,1.32,.82),leaf.a);
      c.rgb*=.72+.66*i.col.b;
     }else{
      c.rgb=SAMPLE_TEXTURE2D_ARRAY_LOD(_DebrisTiles,sampler_DebrisTiles,uv,min(tile,14),0).rgb;
      if(tile==0||tile==4)c.rgb*=half3(.69,.95,.49);
     }
     c.rgb*=ambient+light*(.19+.81*saturate(dot(i.n,sun.direction)));
    }else if(_Mode<1.5){
     float2 uv=(floor(i.uv*16)+.5)/16;
     half4 smoke=SAMPLE_TEXTURE2D_ARRAY_LOD(_Meadow,sampler_Meadow,uv,19,0);
     c.a*=smoke.a*(1-smoothstep(.75,1.1,r));
     c.rgb*=(.71+.53*smoke.r)*(ambient+light*(.36+.34*i.uv.y));
    }else if(_Mode<2.5){
     // Stepped star, hot core and separate broken sparks.
     float d=r+.13*mask-.115*step(min(abs(v.x),abs(v.y)),.125);
     clip(.895-d);c.a*=1-smoothstep(.73,.92,d);
     c.rgb=lerp(half3(3.3,2.8,1.25),c.rgb*1.65,smoothstep(.33,.63,d));
    }else if(_Mode<3.5){
     float z=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p));
     float bed=unity_OrthoParams.w?LinearDepthToEyeDepth(z):LinearEyeDepth(z,_ZBufferParams);
     float d=length((floor(v*40)+.5)/40);
     float foam=1-smoothstep(.008,.026,abs(d-.913));
     foam+=.52*step(.53,mask)*(1-smoothstep(.012,.045,abs(d-.805)));
     c.a*=saturate(foam)*smoothstep(.075,.19,bed+TransformWorldToView(i.ws).z)*smoothstep(.13,.62,mask);
    }else{
     half4 bubble=SAMPLE_TEXTURE2D_ARRAY_LOD(_Meadow,sampler_Meadow,(floor(i.uv*16)+.5)/16,20,0);
     c.a*=bubble.a;c.rgb*=.55+bubble.rgb;
    }
    clip(c.a-.012);
    return half4(MixFog(c.rgb,i.fog),c.a);
   }
   ENDHLSL
  }
 }
}
