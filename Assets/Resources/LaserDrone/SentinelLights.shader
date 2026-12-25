Shader "SkyRun/SentinelLights"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : COLOR;
            };
            Varyings vert(float3 center : POSITION, float2 corner : TEXCOORD0, float4 color : COLOR)
            {
                Varyings o;
                float3 p = TransformWorldToView(TransformObjectToWorld(center));
                float scale = length(TransformObjectToWorldDir(float3(1,0,0),false));
                p.xy += corner * color.a * scale;
                p.z += .035 * scale;
                o.clip = mul(UNITY_MATRIX_P, float4(p,1));
                o.uv = corner;
                o.light = color.rgb * (1 - smoothstep(30,100,-p.z));
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = abs(i.uv);
                float r = saturate(1-length(uv));
                float streak = saturate(1-uv.x) * saturate(1-uv.y*18);
                float pulse = .94 + .06*sin(_Time.y*10);
                return half4(i.light * (r*r*r*1.4 + streak*streak*.75) * pulse,0);
            }
            ENDHLSL
        }
    }
}
