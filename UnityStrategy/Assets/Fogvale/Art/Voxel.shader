Shader "Fogvale/Voxel"
{
    Properties
    {
        [NoScaleOffset] _Tiles("Surface tiles", 2DArray) = "" {}
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _SunCull("Light culling", Float) = 2
        [HideInInspector] _ZWrite("Write", Float) = 1
        [HideInInspector] _AlphaToMask("Coverage", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Land"
            Cull [_Cull]
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            TEXTURE2D_ARRAY(_Tiles);
            SAMPLER(sampler_Tiles);
            float _InspectLight;
            #include "FieldSoil.hlsl"
            struct Input { float3 pos:POSITION; float3 normal:NORMAL; float3 uv:TEXCOORD0; };
            struct Output {
                float4 pos:SV_POSITION; float3 uv:TEXCOORD0; float3 ws:TEXCOORD1;
                half3 n:TEXCOORD2; half fog:TEXCOORD3;
            };
            Output Vert(Input i)
            {
                Output o;
                VertexPositionInputs p=GetVertexPositionInputs(i.pos);
                o.pos=p.positionCS; o.ws=p.positionWS; o.n=TransformObjectToWorldNormal(i.normal);
                o.uv=i.uv; o.fog=ComputeFogFactor(p.positionCS.z);
                return o;
            }
            #include "FieldSight.hlsl"
            float HeightNear(float2 xz){
                return round(SAMPLE_TEXTURE2D_LOD(_GroundY,sampler_GroundY,xz*_MapScale.x+_MapScale.y,0).r*65535)+_MapScale.w;
            }
            half3 Relief(half3 c,float3 ws,half3 n){
                // Broad aspect adds shape to the lit terraces, whose individual
                // upward-facing voxel normals are otherwise all identical.
                float2 q=floor(ws.xz-n.xz*.04+.5);
                float east=HeightNear(q+float2(5,0)),west=HeightNear(q-float2(5,0));
                float north=HeightNear(q+float2(0,5)),south=HeightNear(q-float2(0,5));
                float h=HeightNear(q);
                float crown=clamp((h-(east+west+north+south)*.25)*.045,-.17,.15);
                float aspect=clamp(dot(float2(west-east,south-north),float2(.018,-.021)),-.18,.18);
                float light=1+crown+aspect+.09*clamp((ws.y-_FieldEye.y)/22,-1,1);
                float up=saturate(n.y);
                half gray=dot(c,half3(.24,.65,.11));
                half3 cold=lerp(gray.xxx,c,.69)*half3(.455,.541,.71);
                float face=lerp(.76,.94,smoothstep(19,112,_FieldEye.w));
                return cold*light*lerp(face,1,up)+half3(.015,.025,.044)*(.79+.21*up);
            }
            half4 Frag(Output i):SV_Target
            {
                if(_ReconSize>0)clip(IntelAt(i.ws.xz-i.n.xz*.04).r-.5);
                LODFadeCrossFade(i.pos);
                half3 tex=SoilColor(i.ws,i.n,i.uv);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
                if(_InspectLight>.5) return half4(sun.shadowAttenuation.xxx,1);
                half3 ambient=max(SampleSH(i.n),half3(.155,.19,.245))*(.8+.2*i.n.y) + half3(.089,.07,.032)*(1-saturate(i.n.y));
                half3 diffuse=sun.color*saturate(dot(i.n,sun.direction))*sun.shadowAttenuation;
                half3 surface=tex*(ambient+diffuse);
                half memory=Remembered(i.ws.xz);
                half3 color=MixFog(surface,i.fog);
                // Perspective of the theatre lens. Existing fog owns sight and memory.
                half farBand=smoothstep(35,132,_FieldEye.w);
                half valley=saturate((_FieldEye.y-i.ws.y)*.028);
                color=lerp(color,half3(.31,.394,.413),farBand*(.086+.075*valley)*(1-memory));
                if(memory>.001){
                    // On steep remembered slopes use the broad terrain aspect in Relief.
                    // A full separate sun shadow on every riser made tall ridges shimmer.
                    half distant=smoothstep(13,78,_FieldEye.w);
                    half3 cartographic=lerp(lerp(surface,color,.18),tex*half3(.91,.94,.995),.28+.48*distant);
                    color=lerp(color,Relief(cartographic,i.ws,i.n),memory);
                }
                return half4(color,1);
            }
            ENDHLSL
        }
        // The RTS projection mirrors X. The light never uses that projection.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull [_SunCull] ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Cast
            #pragma fragment Shadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            #include "FieldSight.hlsl"
            struct CastData{float4 p:SV_POSITION;float2 cell:TEXCOORD0;};
            CastData Cast(Attributes i){
                CastData o;
                o.p=GetShadowPositionHClip(i);
                o.cell=TransformObjectToWorld(i.positionOS.xyz).xz-TransformObjectToWorldNormal(i.normalOS).xz*.04;
                return o;
            }
            half4 Shadow(CastData i):SV_Target{
                if(_ReconSize>0)clip(IntelAt(i.cell).r-.5);
                LODFadeCrossFade(i.p);
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #include "FieldSight.hlsl"
            struct DepthData{float4 p:SV_POSITION;float2 cell:TEXCOORD0;};
            DepthData DepthVert(float3 p:POSITION,float3 n:NORMAL){
                DepthData o;
                o.p=TransformObjectToHClip(p);
                o.cell=TransformObjectToWorld(p).xz-TransformObjectToWorldNormal(n).xz*.04;
                return o;
            }
            float DepthFrag(DepthData i):SV_Target{
                if(_ReconSize>0)clip(IntelAt(i.cell).r-.5);
                LODFadeCrossFade(i.p);
                return i.p.z;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
