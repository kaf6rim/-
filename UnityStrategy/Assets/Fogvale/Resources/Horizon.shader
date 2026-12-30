Shader "Fogvale/Horizon" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   struct O{float4 p:SV_POSITION; float3 d:TEXCOORD0;};
   O vert(float3 p:POSITION){O o;o.p=TransformObjectToHClip(p);o.d=p;return o;}
   float hash(float2 p){float3 a=frac(p.xyx*float3(.1031,.1151,.1099));a+=dot(a,a.yxz+33.33);return frac((a.x+a.y)*a.z);}
   float cloud(float2 uv){
    float2 p=floor(uv),a=smoothstep(0,1,frac(uv));
    return lerp(lerp(hash(p),hash(p+float2(1,0)),a.x),lerp(hash(p+float2(0,1)),hash(p+1),a.x),a.y);
   }
   half4 frag(O i):SV_Target{
    float3 v=normalize(i.d);
    Light sun=GetMainLight();
    float d=saturate(dot(sun.direction,v));
    float dusk=saturate((.55-sun.direction.y)*3.7);
    float3 band=lerp(float3(.65,.805,.92),float3(1,.508,.247),dusk);
    float3 sky=lerp(band,float3(.115,.386,.794)*(1-.51*dusk),smoothstep(-.02,.62,v.y));
    sky+=sun.color*(.28*pow(d,16)+.7*pow(d,120)+4*smoothstep(.99913,.99944,d));
    float2 uv=v.xz/max(.025,v.y)*1.81+_Time.y*.006;
    uv=floor(uv*27)/27;
    float w=cloud(uv)*.68+.25*cloud(uv*2.7)+.07*cloud(uv*7);
    float3 cumulus=lerp(band*.82,float3(1.43,1.37,1.25)*(.57+.42*sun.color),smoothstep(.57,.71,w));
    sky=lerp(sky,cumulus,smoothstep(.54,.61,w)*smoothstep(.032,.16,v.y));
    // Distant silhouettes in the sky pass only. No extra map geometry.
    float2 az=floor(normalize(v.xz+.00001)*320)/320;
    float ridge=.012+.16*cloud(az*7.5)+.033*cloud(az*31);
    float spur=-.051+.1*cloud(az*11+8)+.052*cloud(az*29+2);
    half3 haze=lerp(float3(.318,.46,.593),float3(.441,.297,.225),dusk);
    sky=lerp(sky,lerp(haze,band,.52),smoothstep(-.002,.002,ridge-v.y));
    sky=lerp(sky,haze,smoothstep(-.002,.002,spur-v.y));
    sky=lerp(sky,lerp(haze,band,.3),smoothstep(.035,.26,-v.y));
    return half4(sky,1);
   }
   ENDHLSL
  }
 }
}
