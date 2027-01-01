Shader "Fogvale/HomeCanopy"
{
    Properties
    {
        _TeamTint ("Livery", Vector) = (.15,.7,.9,1)
        _BusPower ("Strength, clock, friendly", Vector) = (1,0,1,0)
        [HideInInspector] _Depth ("Depth", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest [_Depth]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../Art/FieldSight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _TeamTint, _BusPower;
            CBUFFER_END
            struct V { float4 position:SV_POSITION; float3 v:TEXCOORD0; float3 ws:TEXCOORD1; };
            V Vert(float3 p:POSITION){
                V o;
                o.ws=TransformObjectToWorld(p);
                o.position=TransformWorldToHClip(o.ws);
                o.v=p;
                return o;
            }
            float Honeycomb(float2 p){
                // The nearest centre belongs to one of two staggered lattices.
                const float2 pitch=float2(1,1.7320508);
                float2 a=(frac(p/pitch+.5)-.5)*pitch;
                float2 b=(frac(p/pitch)-.5)*pitch;
                float2 d=abs(dot(a,a)<dot(b,b)?a:b);
                return .5-max(dot(d,float2(.5,.8660254)),d.x);
            }
            half4 Frag(V i):SV_Target{
                // Own known boundary is a tactical overlay. Do not sample hidden relief.
                if(_BusPower.z<.5)clip(IntelAt(i.ws.xz).g-.5);
                else clip(i.v.y+.001);
                float3 p=i.v;
                // Gradient of (x*x + z*z)^2 + y*y = 1, corrected for height scale.
                float r2=dot(p.xz,p.xz);
                float3 n=float3(2*r2*p.x,max(p.y,0),2*r2*p.z);
                float facing=dot(TransformObjectToWorldNormal(n),UNITY_MATRIX_V[2].xyz);
                float edge=1-abs(facing);
                float rim=pow(saturate(edge),5);
                float stroke=1-smoothstep(.01,.115+fwidth(facing),abs(facing));
                float2 cells=p.xz*10;
                float pixel=max(.006,max(length(ddx(cells)),length(ddy(cells))));
                float hex=1-smoothstep(.003,.01+pixel,Honeycomb(cells));
                hex*=(1-smoothstep(.06,.24,pixel))*smoothstep(.03,.46,p.y);
                float wave=abs(frac(.7*p.y+_BusPower.y*.195)-.5);
                float sweep=1-smoothstep(0,.087,wave);
                float foot=1-smoothstep(.005,.019+fwidth(p.y),abs(p.y));
                float shade=smoothstep(-.29,-.025,p.y);
                float a=.072+.30*rim+.44*stroke+.64*foot;
                a+=hex*(.06+.15*sweep+.095*edge)+.015*sweep;
                a*=shade*_BusPower.x*lerp(.52,1,smoothstep(-.16,0,facing));
                half3 rgb=lerp(_TeamTint.rgb,half3(1,1,1),.05+.28*max(stroke,foot));
                // A narrow darker shoulder keeps the team rim readable against pale cloud.
                rgb*=1-.42*rim*(1-stroke);
                return half4(rgb,saturate(a));
            }
            ENDHLSL
        }
    }
}
