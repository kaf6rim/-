// Triangle-grid height blending adapted from M. S. Mikkelsen, MIT.
// Copyright (c) 2022 mmikk. See StreamingAssets/Units/HEX-LICENSE.txt.
TEXTURE2D_ARRAY(_SoilMaps); SAMPLER(sampler_SoilMaps);
TEXTURE2D(_Climate); SAMPLER(sampler_Climate);
TEXTURE2D(_Street); SAMPLER(sampler_Street);
TEXTURE2D(_Biome); SAMPLER(sampler_Biome);
TEXTURE2D(_GroundY); SAMPLER(sampler_GroundY);
float4 _MapScale;
float _FieldDetail;float4 _FieldEye;
float2 CornerUV(float2 st,float2 cell){
    float3 v=frac(float3(cell.xyx+_MapScale.z)*float3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    float2 h=frac((v.xx+v.yz)*v.zy);
    return st+floor(h*32)/32;
}
half Field(float2 p,float layer){
    float2 q=float2(3.4641*p.x-2*p.y,p.y*4);
    float2 id=floor(q),uv=frac(q);
    float w=1-uv.x-uv.y,s=step(w,0.0);
    float3 b=float3(abs(w),abs(s-uv.y),abs(s-uv.x));
    float2 dx=ddx(p),dy=ddy(p);
    half3 heights;
    heights.x=SAMPLE_TEXTURE2D_ARRAY_GRAD(_SoilMaps,sampler_SoilMaps,CornerUV(p,id+s),layer,dx,dy).r;
    heights.y=SAMPLE_TEXTURE2D_ARRAY_GRAD(_SoilMaps,sampler_SoilMaps,CornerUV(p,id+float2(s,1-s)),layer,dx,dy).r;
    heights.z=SAMPLE_TEXTURE2D_ARRAY_GRAD(_SoilMaps,sampler_SoilMaps,CornerUV(p,id+float2(1-s,s)),layer,dx,dy).r;
    float3 weights=b*b*b;weights=weights*weights*b*(.4+.6*heights);
    return dot(weights,heights)/max(.00001,dot(weights,float3(1,1,1)));
}
half3 SoilColor(float3 p,half3 n,float3 uv){
    half3 original=SAMPLE_TEXTURE2D_ARRAY(_Tiles,sampler_Tiles,uv.xy,uv.z).rgb;
    if(uv.z>=11.5)return original;
    float tile=round(uv.z);
    float2 xy=p.xz-n.xz*.04;
    float2 st=xy*_MapScale.x+_MapScale.y;
    half4 land=SAMPLE_TEXTURE2D(_Climate,sampler_Climate,st);
    half4 mask=SAMPLE_TEXTURE2D(_Biome,sampler_Biome,st);
    float2 axis=abs(n.y)>.6?xy:float2(dot(p.xz,abs(n.zx)),p.y);
    float coarse=(Field(xy/129,3)-.5)*.83;
    float area=Field(xy/63,0)-.5;
    half layer=tile==8?2:tile==7?4:(tile==0||tile==4)?0:1;
    float micro=_FieldDetail<.5?(original.r-.25)*.55:Field(axis/13,layer)-.5;
    float damp=land.r-.5;
    float dry=saturate(.48+area*.67+coarse*.55-damp*.79-land.g*.46);
    float fade=saturate(((_FieldEye.w>0?_FieldEye.w:distance(_WorldSpaceCameraPos,p))-36)/92);
    // Tile rotations stay constant inside each metre. Use original gradients
    // for mip selection at the discontinuities of the rotated UVs.
    float2 ij=floor(axis+.5);
    float2 local=axis+.5;
    float2 h=CornerUV(float2(0,0),ij);
    float2 flipped=lerp(local,1-local,step(.5,h));
    float2 texcoord=h.x>.67?flipped.yx:flipped;
    if(tile==10||tile==11)texcoord=uv.xy;
    // Retain a one-screen-pixel transition across texel boundaries, then defer to mips.
    float2 footprint=max(fwidth(axis)*16,.001);
    float2 cell=texcoord*16;
    float2 block=floor(cell+.5);
    float2 crisp=(block+clamp((cell-block)/footprint,-.5,.5))/16;
    texcoord=lerp(crisp,texcoord,smoothstep(.43,1,max(footprint.x,footprint.y)));
    half3 tex=SAMPLE_TEXTURE2D_ARRAY_GRAD(_Tiles,sampler_Tiles,texcoord,tile,ddx(axis),ddy(axis)).rgb;
    float l=dot(tex,half3(.2126,.7152,.0722));
    float3 grass=lerp(float3(.076,.219,.061),float3(.356,.38,.105),dry);
    grass*=lerp(1,.8,land.g);
    float3 ground=lerp(float3(.14,.094,.059),float3(.246,.164,.092),dry);
    float3 rock=lerp(float3(.182,.193,.216),float3(.33,.272,.212),saturate(.4+coarse+area*.5));
    float3 sand=float3(.53,.395,.237);
    half3 col=tex;
    float detail=lerp(1.0,.63,fade);
    if(tile==0||tile==4){
        col=grass*(1+clamp((l-.28)*2.91,-.42,.38)*detail);
        if(tile==4)col*=half3(.85,.91,1.03);
    }else if(tile==1||tile==2||tile==3){
        col=lerp(tex,ground,.48);
        if(tile==3)col*=.72;
    }else if(tile==6)col=lerp(tex,sand,.63);
    else if(tile==8||tile==7){
        float strata=Field(float2(p.x+p.z,p.y*3)/57,2)-.5;
        col=rock*(.86+clamp((l-.21)*1.56,-.31,.32)*detail+strata*.44);
        if(tile==7)col=lerp(col,tex,.45);
    }else if(tile>=10){
        col=lerp(ground,tex,.71);
        if(tile==10){
            float moss=smoothstep(.73,1.05,tex.g/max(tex.r,.003));
            col=lerp(col,grass*(.52+l*1.8),moss*.82);
        }
    }
    if(n.y>.6){
        float groundHeight=round(SAMPLE_TEXTURE2D_LOD(_GroundY,sampler_GroundY,st,0).r*65535)+_MapScale.w;
        float nativeSkin=1-step(.002,abs(p.y-groundHeight));
        float edge=nativeSkin*saturate(.46+micro*1.3+area*.35);
        float3 border=lerp(ground,grass,mask.r);
        border=lerp(border,rock,mask.g);
        border=lerp(border,sand,mask.a);
        col=lerp(col,border,edge*.39);
        float litter=smoothstep(.32,.61,micro+.47*area+dry*.32+.18*(l-.25));
        if(tile==0||tile==4)col=lerp(col,ground*1.12,litter*.4*nativeSkin);
        col*=1-mask.b*.19;
        float foot=SAMPLE_TEXTURE2D_ARRAY_GRAD(_Tiles,sampler_Tiles,texcoord,7,ddx(axis),ddy(axis)).r;
        float path=nativeSkin*smoothstep(.12,.82,land.a+micro*.37+(foot-.3)*.24);
        col=lerp(col,lerp(float3(.205,.135,.077),float3(.48,.342,.19),saturate(.36+micro*.56+area*.28+l*.3+(foot-.25)*1.28)),path);
        if(tile==1&&land.a>.5&&land.a<.75)col*=lerp(1,.69,path);
        // The simulation's route and crater maps are read-only. Never pave new terrain edits.
        float4 street=SAMPLE_TEXTURE2D(_Street,sampler_Street,st);
        float2 tilePos=xy+floor(xy.yx)*.025;
        float joint=1-smoothstep(.015,.049,min(abs(frac(tilePos.x*.73)-.5),abs(frac(tilePos.y*.73)-.5)));
        float intact=smoothstep(-.22,.18,micro+.12+coarse*.41+area*.48-(1-land.b)*.43);
        float paved=nativeSkin*smoothstep(.19,.68,street.r+micro*.23)*(.57+.43*intact);
        float3 ashRoad=float3(.166,.161,.148)*(.8+foot*.95+micro*.31-.29*joint);
        float curb=smoothstep(.28,.38,street.r)*(1-smoothstep(.38,.48,street.r));
        col=lerp(col,col*float3(.86,.755,.71),street.g*saturate(.68+area*2)*nativeSkin);
        float2 pixelStreet=floor(xy*9)/9;
        float paint=step(.55,frac((street.a<.5?pixelStreet.y:pixelStreet.x)*1.17))*step(.28,street.a)*intact;
        float spine=smoothstep(.949,.99,street.b)*step(.45,frac((pixelStreet.x+pixelStreet.y)*.331))*(1-step(.09,street.a));
        float damage=smoothstep(.12,.39,micro+coarse+area*.39)*street.g;
        float3 verge=lerp(float3(.123,.104,.085),float3(.196,.156,.125),l);
        col=lerp(col,verge,damage*.77*nativeSkin);
        col=lerp(col,ashRoad*.61+curb*.199+paint*.139+spine*intact*float3(.22,.155,.061),paved);
        col*=lerp(.48,1,land.b);
        // Terrain occlusion is capped at 115/255. The darker range is ash.
        half charred=1-smoothstep(.04,.54,land.b);
        col=lerp(col,half3(.044,.033,.026)*(.56+1.7*l),charred*.92);
    }
    col*=clamp(1+coarse*.53+area*.27+micro*.22,.56,1.4);
    return col;
}
