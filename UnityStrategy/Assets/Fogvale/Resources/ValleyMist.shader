Shader "Fogvale/ValleyMist"
{
    Properties { [NoScaleOffset] _Vapor ("Weather", 3D) = "" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+400" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Always ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "../Art/FieldSight.hlsl"
            TEXTURE3D(_Vapor);
            SAMPLER(sampler_Vapor);
            TEXTURE2D(_GroundY);
            float4 _FieldEye, _MapScale;
            float4 Vert(float3 pos:POSITION):SV_POSITION { return float4(pos.xy,0,1); }
            half Vapor(float3 p,float lod){
                return SAMPLE_TEXTURE3D_LOD(_Vapor,sampler_Vapor,p,lod).r;
            }
            float Ground(float2 xz){
                return SAMPLE_TEXTURE2D_LOD(_GroundY,sampler_LinearClamp,IntelUV(xz),2).r*65535+_MapScale.w;
            }
            // Cutout leaves and the ground behind them alternate pixel by pixel.
            // Trace through the canopy to one smooth fog front. Keep the search
            // local to avoid projecting distant cliffs over a visible valley.
            float2 Front(float3 ws,float3 view){
                float2 slope=view.xz/max(view.y,.35);
                float h=Ground(ws.xz);
                float2 q=ws.xz+slope*clamp(h-ws.y,-13,1);
                float corrected=Ground(q);
                return ws.xz+slope*clamp(lerp(h,corrected,.77)-ws.y,-13,1);
            }
            // Sample along the camera ray through an elevated bank of clouds.
            // The sky and the bank use the same ray, even at the map boundary.
            half3 Cloud(float3 p,float3 view,float lod){
                float3 stepRay=view*float3(.042,.12,.042)/max(view.y,.35);
                float3 sun=float3(.042,.081,-.031);
                half3 c=half3(.052,.106,.184);
                half curl=Vapor(p*2.31+.23,lod);
                p.y+=(curl-.5)*.14;
                [unroll] for(int layer=0;layer<5;layer++){
                    float3 q=p+stepRay*(layer-2);
                    half density=Vapor(q,lod);
                    half light=saturate(.52+1.62*(density-Vapor(q+sun,lod))+.05*(layer-2));
                    half opacity=smoothstep(.225+.082*abs(layer-1),.76,density+.15*(curl-.5));
                    half3 albedo=lerp(half3(.094,.17,.264),half3(.628,.775,.853),light);
                    c=lerp(c,albedo,opacity*.87);
                }
                return c;
            }
            half4 Frag(float4 pos:SV_POSITION):SV_Target{
                float2 uv=GetNormalizedScreenSpaceUV(pos.xy);
                float depth=SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky=depth<.000001;
                #else
                    bool sky=depth>.999999;
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 ws=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 view=GetWorldSpaceNormalizeViewDir(ws);
                float3 bank=ws+view*((_FieldEye.y+16-ws.y)/max(view.y,.35));
                float3 p=bank*float3(.006,.011,.006)+float3(.0019,.00034,-.0009)*_Time.y;
                float lod=max(0,log2(max(1,_FieldEye.w*1.4/_ScreenParams.y)));
                half cover=1;
                if(!sky&&_ReconMode<1.5){
                    float2 baseXZ=Front(ws,view);
                    float2 dist=_ReconSize*.5-abs(baseXZ+.5);
                    float border=min(dist.x,dist.y);
                    float2 warp=float2(Vapor(p*2.7,lod),Vapor(p*3.8+.31,lod))-.5;
                    float2 at=baseXZ+warp*7;
                    half known=IntelSoft(at,2.45).r*.22+IntelSoft(at,3.58).r*.45+IntelSoft(at,4.48).r*.33;
                    half shore=smoothstep(.59,.982,known+(.19*warp.x-.038)*saturate((1-known)*6));
                    cover=1-shore*smoothstep(2+warp.x*3,17+warp.y*19+warp.x*8,border);
                    // An already observed contact close to a cloud bank must stay legible.
                    // Both depth and projected footprint must belong to live sight. No
                    // influence on memory, unknown cells, or the survey/unknown modes.
                    if(_ReconMode<.5&&cover>.02&&IntelAt(ws.xz).g>.5&&IntelAt(baseXZ).g>.5){
                        half edge=min(IntelSoft(ws.xz,2.65).g,IntelSoft(baseXZ,2.65).g);
                        half opening=smoothstep(.51,.986,edge+warp.x*.085);
                        cover*=1-.74*opening;
                    }
                    if(cover<.001)return 0;
                }
                return half4(Cloud(p,view,lod),cover);
            }
            ENDHLSL
        }
    }
}
