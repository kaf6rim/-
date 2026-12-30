Shader "Fogvale/ProjectPreview"
{
    Properties { _Color ("Tint", Color)=(0.1,0.8,0.5,0.4) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Out {float4 clip:SV_POSITION; float2 uv:TEXCOORD0;};
            Out vert(float3 p:POSITION,float2 uv:TEXCOORD0){
                Out o; o.clip=TransformObjectToHClip(p); o.uv=uv; return o;
            }
            half4 frag(Out i):SV_Target{
                float2 edge=min(i.uv,1-i.uv)/max(fwidth(i.uv),.0001);
                float edgeAlpha=1-smoothstep(.25,1,min(edge.x,edge.y));
                return half4(_Color.rgb,_Color.a+.38*edgeAlpha);
            }
            ENDHLSL
        }
    }
}
