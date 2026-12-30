Shader "Fogvale/OrdersInk" {
 Properties { _Depth("Test",Float)=8 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent"}
  Pass {
   Cull Off ZTest [_Depth] ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A { float3 p:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
   struct B { float4 p:SV_POSITION; half4 c:COLOR; float2 uv:TEXCOORD0; };
   B vert(A i){B o;o.p=TransformObjectToHClip(i.p);o.c=i.color;o.uv=i.uv;return o;}
   half4 frag(B i):SV_Target{if(i.uv.y>1.5){
     float r=length(i.uv-float2(0,3));clip(.995-r);
     return lerp(half4(.022,.035,.033,.99),i.c,smoothstep(.67,.735,r)*(1-smoothstep(.83,.905,r)));
    }
    if(i.uv.y>.4){
     float x=frac(i.uv.x);clip(.72-x);
     return lerp(half4(.022,.035,.033,.97),i.c,smoothstep(.025,.094,x)*(1-smoothstep(.63,.7,x))*(1-smoothstep(.19,.34,abs(i.uv.y-1))));
    }
    return i.c;}
   ENDHLSL
  }
 }
}
