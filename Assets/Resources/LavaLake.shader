Shader "SkyRun/LavaLake" {
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct V {float4 clip:SV_POSITION; float3 world:TEXCOORD0;};
V vert(float3 p:POSITION){
    V o;o.clip=TransformObjectToHClip(p);o.world=TransformObjectToWorld(p);return o;
}
float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float noise(float2 p){
    float2 i=floor(p),u=frac(p);u=u*u*(3-2*u);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),
        lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
}
half4 frag(V i):SV_Target {
    float t=_Time.y*.12;
    float2 p=i.world.xz*.29;
    float a=noise(p*.53+t);
    float b=noise(p*1.8-t*.8);
    float grain=noise(p*8+a);
    p+=float2(a,b)*.52+.09*grain;
    float2 base=floor(p);
    float first=5,second=5;
    [unroll] for(int x=-1;x<=1;x++){
        [unroll] for(int y=-1;y<=1;y++){
            float2 k=float2(x,y);
            float2 id=base+k;
            float2 v=k+.18+.64*float2(hash(id),hash(id+17))-frac(p);
            float d=dot(v,v);
            second=min(second,max(first,d));first=min(first,d);
        }
    }
    float gap=sqrt(second)-sqrt(first);
    float heat=saturate(1-gap*2.6+.65*(a+b-1)+.24*(grain-.5));
    float3 crust=lerp(float3(.036,.008,.018),float3(.34,.017,.004),grain*grain);
    float3 c=lerp(crust,float3(1,.064,.002),smoothstep(.13,.74,heat));
    c=lerp(c,float3(1.55,.39,.006),smoothstep(.68,1,heat));
    c+=float3(.75,.5,.09)*(1-smoothstep(.01,.09,gap))*smoothstep(.4,.92,heat);
    return half4(lerp(c,float3(.74,.86,.97),smoothstep(48,205,distance(_WorldSpaceCameraPos,i.world))),1);
}
ENDHLSL
}
}
}
