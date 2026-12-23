Shader "SkyRun/FrostBlock" {
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass {

HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct V {float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float3 world:TEXCOORD2;};
CBUFFER_START(UnityPerMaterial)
float4 _Arrow;
float _Kind;
CBUFFER_END
V vert(float3 p:POSITION,float3 n:NORMAL){
    V o; o.clip=TransformObjectToHClip(p); o.p=p; o.n=n; o.world=TransformObjectToWorld(p);return o;
}
float hash(float2 p){
    float3 v=frac(p.xyx*float3(.1031,.103,.0973));
    v+=dot(v,v.yzx+33.33);return frac((v.x+v.y)*v.z);
}
float facet(float2 p){
    p.x+=.47*p.y;
    float2 i=floor(p), f=frac(p);
    float t=step(1,f.x+f.y);
    float2 q=abs(f-t);
    return hash(i+t)*(1-q.x-q.y)+hash(i+float2(1-t,t))*q.x+hash(i+float2(t,1-t))*q.y;
}
half4 frag(V i):SV_Target {
    float3 n=abs(i.n);
    bool cap=n.y>.5, side=n.x>.5;
    float2 uv=cap?i.p.xz:(side?i.p.zy:i.p.xy);
    float3 scale=float3(length(TransformObjectToWorldDir(float3(1,0,0),false)),
        length(TransformObjectToWorldDir(float3(0,1,0),false)),length(TransformObjectToWorldDir(float3(0,0,1),false)));
    float2 size=cap?scale.xz:(side?scale.zy:scale.xy);
    float2 p=uv*size;
    float2 border=size*(.5-abs(uv));
    float edge=min(border.x,border.y);
    float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
    float rim=pow(1-saturate(dot(i.n,eye)),3);
    float a=facet(p*.58+3.1), b=facet(p*2.2+12);
    float veins=1-smoothstep(.002,.018+fwidth(a),abs(a+.12*b-.57));
    float3 ice=lerp(float3(.018,.115,.245),float3(.32,.79,.97),saturate(.82*a+.24*b+.17*i.n.y-.09*i.n.x));
    ice+=.17*rim+.24*veins*saturate(b-.21);
    float snow=cap && i.n.y>0 ? .31 : 0;
    ice=lerp(ice,float3(.85,.97,1),saturate(snow+.83*(1-smoothstep(.02,.12+.24*b,edge))));
    // Keep the route direction fixed in world space on either side of a run wall.
    float2 q=p;
    if(!cap && _Kind==1 && side) q=p.yx;
    float spacing=_Kind==3?8:6;
    if(!cap && size.y>10) {
        if(_Kind==2) q.y-=size.y*(q.y<0?-.25:.25);
        else if(_Kind==1 && side) q.x-=spacing*round(q.x/spacing);
        else q.y-=spacing*round(q.y/spacing);
    }
    if(size.x>11 && !(_Kind==1 && side)) q.x-=7*round(q.x/7);
    if(_Kind==1 && side) q.y-=6*round(q.y/6);
    float s=min(_Kind==2?.87:1.0,min(size.x,size.y)/4.5);
    q/=max(s,.01);
    float x=abs(q.x);
    float head=max(max(x-1.55,q.y+.86*x-1.8),.42-q.y);
    float shaft=max(x-.51,abs(q.y+.55)-1.05);
    float d=min(head,shaft);
    float aa=clamp(fwidth(d),.012,.15);
    float3 dark=float3(.004,.025,.075);
    if(i.n.y>-.5 && min(size.x,size.y)>1.2 && edge>.12){
        ice=lerp(ice,dark,1-smoothstep(.13-aa,.13+aa,d));
        ice=lerp(ice,_Arrow.rgb,1-smoothstep(-aa,aa,d));
    } else if(min(size.x,size.y)<=1.2) {
        float stripe=abs(size.y<size.x?uv.y:uv.x);
        ice=lerp(ice,_Arrow.rgb,1-smoothstep(.17,.24,stripe));
    }
    float haze=smoothstep(20,230,distance(_WorldSpaceCameraPos,i.world));
    return half4(lerp(ice,float3(.59,.78,.94),.76*haze),1);
}
ENDHLSL
}
}
}

