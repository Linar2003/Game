Shader "SkyRun/AlpineSky" {
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background"}
Pass {
Cull Off ZWrite Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct V {float4 clip:SV_POSITION;float3 dir:TEXCOORD0;};
V vert(float3 p:POSITION){V o;o.clip=TransformObjectToHClip(p);o.dir=p;return o;}
float ridge(float x){
    return abs(frac(x)-.5)*2;
}
float mountain(float x){
    return .18*ridge(x*2)+.067*ridge(x*5.1)+.025*ridge(x*13)+.012*ridge(x*37);
}
half4 frag(V i):SV_Target{
    float3 d=normalize(i.dir);
    float x=atan2(d.x,d.z);
    float3 mist=float3(.74,.86,.97);
    float3 c=lerp(mist,float3(.045,.19,.49),smoothstep(-.07,.85,d.y));
    float sun=length(d-normalize(float3(.48,.39,1)));
    c+=float3(1,.79,.54)*(.28*exp(-5*sun)+1-smoothstep(.047,.051,sun));
    for(int k=0;k<2;k++){
        float u=x+.372*k;
        float h=mountain(u)-.07-.14*k;
        if(d.y<h){
            float face=u+.39*(h-d.y)+.016*ridge(d.y*14+u*4);
            float slope=mountain(face+.012)-mountain(face);
            float3 rock=lerp(float3(.12,.25,.43),float3(.36,.54,.74),smoothstep(-.006,.006,slope));
            float cap=smoothstep(.05,.065,d.y+.14*k+.055*ridge(u*22+d.y*4));
            float3 snow=lerp(float3(.55,.74,.94),float3(1,.97,.93),smoothstep(-.006,.006,slope));
            c=lerp(lerp(rock,snow,cap),mist,.44-.21*k);
        }
    }
    return half4(lerp(c,mist,smoothstep(.04,.48,-d.y)),1);
}
ENDHLSL
}
}
}

