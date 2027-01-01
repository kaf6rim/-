Shader "Fogvale/Brush" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "../Art/FieldSight.hlsl"
  TEXTURE2D_ARRAY(_Meadow); SAMPLER(sampler_Meadow);
  float4 _BrushPos[64],_BrushDir[64]; int _BrushCount;
  float _Breeze,_FieldDetail;float4 _FieldEye;
  struct I {float3 p:POSITION; float2 uv:TEXCOORD0;float2 stem:TEXCOORD1;};
  struct O {float4 p:SV_POSITION;float3 ws:TEXCOORD0;float2 uv:TEXCOORD1;float layer:TEXCOORD2;half fog:TEXCOORD3;float dist:TEXCOORD4;};
  O vert(I i){
    O o;float3 p=TransformObjectToWorld(i.p);
    float h=i.stem.x;
    float dist=_FieldEye.w>0?max(_FieldEye.w,distance(p,_FieldEye.xyz)):distance(p,_WorldSpaceCameraPos);
    // StrategyCamera supplies focus and orthographic half-height. Retain the
    // cultivated rows and river banks a little longer than individual grasses.
    float radius=i.stem.y>20.5?78+22*_FieldDetail:49+23*_FieldDetail;
    float fade=1-smoothstep(.7*radius,radius,dist);
    if(h>.01&&fade>0&&i.stem.y<26.5){
     float2 bend=0;
     [loop] for(int j=0;j<_BrushCount;j++){
      float3 d=p-_BrushPos[j].xyz;
      float w=saturate(1-dot(d.xz,d.xz)*_BrushPos[j].w)*saturate(1-abs(d.y-h)*.65);
      bend+=_BrushDir[j].xy*w;
     }
     float t=_Time.y*1.87+dot(p.xz,float2(.55,.49));
     float wind=(.067*sin(t)+.031*cos(1.78*t+p.z*1.11))*_Breeze;
     p.xz+=(clamp(bend,-1,1)*.8+wind*float2(1,.63))*h;
     p.y-=saturate(length(bend))*.65*h;
    }
    p.y-=h*(1-fade);
    o.p=TransformWorldToHClip(p);o.ws=p;o.layer=i.stem.y;o.dist=dist;
    o.fog=ComputeFogFactor(o.p.z);o.uv=i.uv;return o;
  }
  half4 sampleLeaf(O i){
    float2 uv=lerp((floor(i.uv*32)+.5)/32,i.uv,smoothstep(6,16,i.dist));
    half4 c=SAMPLE_TEXTURE2D_ARRAY_GRAD(_Meadow,sampler_Meadow,uv,i.layer,ddx(i.uv),ddy(i.uv));
    clip(c.a-.34);return c;
  }
  ENDHLSL
  Pass {
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   half4 frag(O i):SV_Target {
    half4 c=sampleLeaf(i);
    if(_ReconSize>0)clip(IntelAt(i.ws.xz).g-.5);
    half l=dot(c.rgb,half3(.27,.62,.11));
    half3 base=i.layer>7.5?half3(.138,.342,.082):half3(.266,.401,.078);
    if(i.layer>4.5&&i.layer<7.5)base=half3(.585,.421,.163);
    half3 leaf=base*(.33+1.65*l);
    if(i.layer>20.5)leaf=c.rgb/max(.5,c.a);
    if(i.layer>11.5&&i.layer<17.5&&(c.r>c.g*.91||c.b>c.g*.91))leaf=lerp(c.rgb,l,.14)*1.17;
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
    half back=saturate(dot(normalize(i.ws-_WorldSpaceCameraPos),sun.direction));
    half3 ambient=max(SampleSH(half3(0,1,0)),half3(.24,.31,.36));
    half3 light=ambient+sun.color*sun.shadowAttenuation*(.64+.29*back*back);
    leaf*=lerp(half3(.32,.44,.37),half3(1.27,1.16,.87),smoothstep(0,.87,i.uv.y));
    return half4(MixFog(leaf*light,i.fog),1);
   }
   ENDHLSL
  }
  Pass {
   Tags {"LightMode"="ShadowCaster"}
   ColorMask 0
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex vert
   #pragma fragment frag
   half4 frag(O i):SV_Target {
    if(_ReconSize>0)clip(IntelAt(i.ws.xz).g-.5);
    clip(27+12*_FieldDetail-i.dist);sampleLeaf(i);return 0;
   }
   ENDHLSL
  }
 }
}
