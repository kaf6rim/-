Shader "Fogvale/Equipment"
{
    Properties
    {
        _BaseMap("Livery",2D)="white"{}
        _BaseColor("Tint",Color)=(1,1,1,1)
        _Metallic("Finish class",Float)=0
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _ZWrite("Write",Float)=1
        [HideInInspector] _AlphaToMask("Coverage",Float)=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Name "Equipment"
            Cull [_Cull]
            Tags {"LightMode"="UniversalForward"}
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Finish); SAMPLER(sampler_Finish);
            TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
            struct Input { float3 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 panel:TEXCOORD1; };
            struct Varyings {
                float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 ws:TEXCOORD1;
                half3 n:TEXCOORD2; half fog:TEXCOORD3; float4 panel:TEXCOORD4;
                float3 local:TEXCOORD5; half3 axis:TEXCOORD6;
            };
            Varyings Vert(Input i){
                Varyings o;
                VertexPositionInputs p=GetVertexPositionInputs(i.pos);
                o.pos=p.positionCS;o.ws=p.positionWS;o.n=TransformObjectToWorldNormal(i.normal);
                o.uv=i.uv;o.fog=ComputeFogFactor(o.pos.z);o.panel=i.panel;
                o.local=i.pos;o.axis=i.normal;
                return o;
            }
            half4 Frag(Varyings i):SV_Target{
                // _Metallic encodes the finish class. _BaseMap_ST.z holds track travel.
                int kind=(int)round(_Metallic);
                float2 plane=float2(i.panel.w,abs(i.axis.y)>.6?i.local.z:i.panel.z);
                float2 grid=floor(plane*11)/11;
                float2 dx=ddx(plane),dy=ddy(plane);
                half3 camo=SAMPLE_TEXTURE2D_GRAD(_Pattern,sampler_Pattern,grid/4+.31,dx/4,dy/4).rgb;
                half textureWear=SAMPLE_TEXTURE2D_GRAD(_Finish,sampler_Finish,grid/1.4,dx/1.4,dy/1.4).r;
                half4 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half3 col=albedo.rgb*_BaseColor.rgb;
                half l=dot(col,half3(.2126,.7152,.0722));
                half sheen=.044;
                float2 rim=min(i.panel.xy,1-i.panel.xy)/max(fwidth(i.panel.xy),.00001);
                float close=1-smoothstep(21,57,unity_OrthoParams.w>0?unity_OrthoParams.y*.5:distance(i.ws,_WorldSpaceCameraPos));
                half wear=(1-smoothstep(.15,1.38,min(rim.x,rim.y)))*close;
                half mud=(1-smoothstep(.18,1.24,i.panel.z))*(.13+.34*textureWear);
                if(kind==1){
                    clip(albedo.a-.45);
                    col=lerp(col,l,.12)*1.14;sheen=.005;mud*=.4;
                }else if(kind==2){
                    if(col.g>col.r*1.07 && col.g>col.b*1.01){
                        col=lerp(camo,half3(.151,.165,.085),.31)*(.61+1.4*l);
                    }else if(l<.021){sheen=.012;col+=.012;}
                    else col=lerp(col,l,.32);
                }else if(kind==3){
                    mud=0;col=lerp(col,half3(.178,.213,.236),.27);sheen=.081;
                }else if(kind==5){
                    half3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                    col=lerp(half3(.014,.038,.047),half3(.17,.294,.355),saturate(.34+reflect(-v,i.n).y*.54));
                    sheen=.38;mud=0;
                }else if(kind==6){
                    col=lerp(col,half3(.018,.021,.022),.68);sheen=.01;
                }else if(kind==7){
                    col*=.68;sheen=.13;
                }else if(kind==8){
                    float offset=i.panel.z>.59?1:-1;
                    float link=i.local.z*3.8-_BaseMap_ST.z*offset*3.8;
                    half rib=(1-smoothstep(.23,.46,abs(frac(link)-.5)))*(1-smoothstep(0,.7,fwidth(link)));
                    col=lerp(half3(.02,.024,.021),half3(.123,.127,.107),rib*.73)*(.83+.42*textureWear);
                    sheen=.075;
                }else if(kind==9){
                    col=lerp(col,half3(.372,.258,.117),.45)*(.57+2.1*camo.g);
                }else if(kind==10){
                    col=lerp(col,half3(.256,.237,.135),.29)*1.02;
                }else if(kind==0){
                    col*=half3(.92,.99,.87);
                }
                // Accumulated clay on low panels and broken paint at exposed lips.
                half grit=smoothstep(.34,.74,textureWear);
                if(kind==0||kind==2||kind==9||kind==10||kind==4){
                    half stain=saturate(mud*1.7+grit*.092);
                    col*=.83+.32*textureWear;
                    col=lerp(col,half3(.275,.264,.196),wear*grit*.48);
                    sheen=lerp(.082,.015,max(grit,stain));
                    mud=stain;
                }
                col=lerp(col,half3(.183,.119,.063),mud);
                col*=lerp(.72,1,smoothstep(.05,.78,i.panel.z));
                col+=wear*(.011+.075*grit);
                half3 n=normalize(i.n);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.ws),true,false);
                half3 ambient=max(SampleSH(n),half3(.181,.216,.258))*(.87+.13*n.y)+half3(.051,.041,.026)*(1-saturate(n.y));
                half3 view=GetWorldSpaceNormalizeViewDir(i.ws);
                half spec=pow(saturate(dot(n,normalize(view+sun.direction))),lerp(64,12,textureWear))*sheen;
                half rimLight=pow(1-saturate(dot(n,view)),3)*sheen;
                col+=half3(.43,.65,.84)*rimLight;
                half3 direct=(col+spec)*sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction));
                return half4(MixFog(col*ambient+direct,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
