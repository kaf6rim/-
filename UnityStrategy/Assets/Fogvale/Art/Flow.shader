Shader "Fogvale/Flow"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float _ReflectScene,_FieldDetail;
            float DepthAt(float2 uv){
                float z=SampleSceneDepth(uv);
                return unity_OrthoParams.w?LinearDepthToEyeDepth(z):LinearEyeDepth(z,_ZBufferParams);
            }
            float EyeZ(float3 p){return -TransformWorldToView(p).z;}
            // Trace only above the water plane, where the opaque buffer contains the bank.
            half3 Bank(float3 origin,float3 ray,half3 sky,float range){
                if(_ReflectScene<.5||ray.y<.03||range>145)return sky;
                int samples=_FieldDetail>1.5?26:16;
                float last=.06;
                [loop] for(int k=1;k<=samples;k++){
                    float t=.14*k+55.0*k*k/(samples*samples);
                    float4 q=TransformWorldToHClip(origin+ray*t);
                    float2 st=ComputeScreenPos(q).xy/q.w;
                    float edge=min(min(st.x,st.y),min(1-st.x,1-st.y));
                    if(edge<=0||q.w<=0)break;
                    float depth=DepthAt(st),eyeDepth=EyeZ(origin+ray*t);
                    if(eyeDepth>=depth){
                        if(eyeDepth-depth>1.05+(t-last)*1.24)break;
                        [unroll] for(int j=0;j<3;j++){
                            float mid=(last+t)*.5;
                            float4 m=TransformWorldToHClip(origin+ray*mid);
                            float2 uv=ComputeScreenPos(m).xy/m.w;
                            float z=DepthAt(uv);
                            if(EyeZ(origin+ray*mid)>z){t=mid;st=uv;}else last=mid;
                        }
                        half3 scene=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,UnityStereoTransformScreenSpaceTex(st),0).rgb;
                        return lerp(sky,scene,saturate(edge*20)*(1-smoothstep(75,145,range)));
                    }
                    last=t;
                }
                return sky;
            }
            struct Input { float3 pos:POSITION; float3 fluid:TEXCOORD0; };
            struct Output { float4 clip:SV_POSITION; float3 ws:TEXCOORD0; float3 fluid:TEXCOORD1; half fog:TEXCOORD2; };
            Output Vert(Input i){
                Output o; o.ws=TransformObjectToWorld(i.pos); o.clip=TransformWorldToHClip(o.ws);
                o.fluid=i.fluid; o.fog=ComputeFogFactor(o.clip.z); return o;
            }
            #include "FieldSight.hlsl"
            half4 Frag(Output i):SV_Target
            {
                if(_ReconSize>0)clip(IntelAt(i.ws.xz).r-.5);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,true);
                float3 eye=GetCameraPositionWS()-i.ws;
                float3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                float2 uv=GetNormalizedScreenSpaceUV(i.clip);
                float depth=DepthAt(uv);
                // Follow the visible bed at banks. Cap at the simulated column for overhangs.
                float bed=clamp((depth-EyeZ(i.ws))*max(.32,v.y),.1,i.fluid.x+.5);
                float h=lerp(bed,i.fluid.x,.54);
                half deep=1-exp2(-h*.595);
                float2 p=i.ws.xz-i.fluid.yz*_Time.y*.35;
                float fade=1-smoothstep(.13,1.1,length(fwidth(p)));
                float t=_Time.y;
                float2 longWave=sin(float2(dot(p,float2(.69,.48)),dot(p,float2(.15,-1.4)))+t*float2(.73,.8));
                float2 ripple=sin(float2(p.x*2.3-p.y*1.9,p.y*5.3+p.x*1.1)+longWave*2.8+float2(t*1.6,-1.3*t));
                float2 n=longWave*.014+ripple*(.009*fade);
                half3 normal=normalize(half3(n.x,1,n.y));
                half3 r=reflect(-v,normal);
                half fresnel=.107+.773*pow(1-saturate(dot(normal,v)),2.55);
                half dusk=saturate((.55-sun.direction.y)*3.7);
                half3 sky=lerp(half3(.512,.684,.776),half3(.126,.299,.547),smoothstep(.02,.81,r.y));
                sky=lerp(sky,half3(.89,.426,.213),dusk*(.62+.23*dot(r,sun.direction)));
                sky+=sun.color*.09*pow(saturate(dot(r,sun.direction)),17);
                sky=Bank(i.ws+float3(0,.045,0),r,sky,unity_OrthoParams.w?unity_OrthoParams.y*.5:length(eye));
                half3 water=lerp(half3(.073,.363,.271),half3(.008,.092,.163),deep);
                // Broken gravel and silt at the actual submerged bed, pixel-locked to land.
                float2 pebble=floor(i.ws.xz*8);
                float grain=frac(dot(frac(pebble*float2(.1211,.2339)),float2(17.13,5.57)));
                float shallows=1-smoothstep(.11,1.32,h);
                float grit=smoothstep(.43,.86,grain)*fade;
                water=lerp(water,lerp(half3(.17,.265,.199),half3(.345,.307,.202),grit),.53*shallows);
                water*=.54+.46*sun.shadowAttenuation;
                half3 color=lerp(water,sky,fresnel);
                half shine=pow(saturate(dot(r,sun.direction)),98);
                half glint=smoothstep(1.28,1.94,ripple.x+ripple.y)*fade*smoothstep(.2,.92,longWave.x-longWave.y);
                color+=sun.color*sun.shadowAttenuation*(.64*shine+.086*glint);
                color+=half3(.16,.24,.18)*(1-smoothstep(.12,.56,h))*(.58+.3*ripple.x*fade);
                half fringe=(1-smoothstep(.12,.37,bed))*smoothstep(.21,1.24,ripple.x+.77*longWave.y+grit*.5);
                color+=half3(.14,.164,.119)*fringe*fade;
                half3 remembered=lerp(half3(.066,.212,.225),half3(.018,.089,.148),deep)*(.66+.34*sun.shadowAttenuation);
                return half4(lerp(MixFog(color,i.fog),remembered,Remembered(i.ws.xz)),saturate(.38+.53*deep+fresnel*.64));
            }
            ENDHLSL
        }
    }
}
