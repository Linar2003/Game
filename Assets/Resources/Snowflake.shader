Shader "SkyRun/Snowflake" {
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
Pass {
Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

struct V{float4 clip:SV_POSITION;float2 uv:TEXCOORD0;};
V vert(float3 p:POSITION,float2 uv:TEXCOORD0){V o;o.clip=TransformObjectToHClip(p);o.uv=uv;return o;}
half4 frag(V i):SV_Target{
    float alpha=1-smoothstep(.12,.49,length(i.uv-.5));
    return half4(.96,.99,1,alpha*.84);
}
ENDHLSL
}
}
}
