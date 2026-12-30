#ifndef FOGVALE_FIELD_SIGHT_INCLUDED
#define FOGVALE_FIELD_SIGHT_INCLUDED
TEXTURE2D(_ReconCells);
SAMPLER(sampler_ReconCells);
float _ReconSize, _ReconMode, _ReconBlend;

// R/G = discovered / live, B/A = previous pair. Exact samples gate drawing.
// Only visual transitions may consult interpolation or the previous mask.
float2 IntelUV(float2 xz) { return (xz+.5)/_ReconSize+.5; }
half2 IntelAt(float2 xz){
    if(_ReconMode>.5)return half2(_ReconMode<1.5?1:0,0);
    int2 p=(int2)floor(xz+.5+_ReconSize*.5);
    if(any(p<0)||any(p>=(int)_ReconSize))return 0;
    return LOAD_TEXTURE2D(_ReconCells,p).rg;
}
half2 IntelSoft(float2 xz,float level){
    if(_ReconMode>.5)return half2(_ReconMode<1.5?1:0,0);
    half4 s=SAMPLE_TEXTURE2D_LOD(_ReconCells,sampler_ReconCells,IntelUV(xz),level);
    return lerp(s.ba,s.rg,_ReconBlend);
}
half Remembered(float2 xz){
    if(_ReconSize<.5)return 0;
    return 1-smoothstep(.045,.965,IntelSoft(xz,2.15).g*.55+IntelSoft(xz,3.45).g*.45);
}
#endif
