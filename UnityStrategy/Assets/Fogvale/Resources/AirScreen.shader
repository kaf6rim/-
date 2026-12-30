Shader "Fogvale/AirScreen"
{
    Properties { _FieldColor ("Field Color", Vector) = (.13,.82,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Cull Front ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _FieldColor;
            struct V { float4 pos:SV_POSITION; float3 v:TEXCOORD0; };
            V Vert(float3 p:POSITION){
                V o;o.pos=TransformObjectToHClip(p);o.v=p;return o;
            }
            half4 Frag(V i):SV_Target{
                float3 v=normalize(i.v);
                float a=saturate(1-abs(dot(TransformObjectToWorldNormal(v),UNITY_MATRIX_V[2].xyz)));
                float t=frac(atan2(v.z,v.x)*3.81972);
                float rim=smoothstep(.74,1,a);
                float grid=(1-smoothstep(.008,.029,min(t,1-t)))*(1-smoothstep(.6,.98,v.y));
                float base=1-smoothstep(.009,.024,v.y);
                return half4(_FieldColor.rgb,.024+.42*rim+.055*grid+.55*base);
            }
            ENDHLSL
        }
    }
}
