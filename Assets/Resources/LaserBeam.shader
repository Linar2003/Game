Shader "SkyRun/LaserBeam"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            Varyings vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(position);
                o.uv = uv;
                o.depth = o.clip.w;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float d = abs(i.uv.y * 2 - 1);
                float aa = min(fwidth(d), .42);
                float core = 1-smoothstep(.05, .15+aa, d);
                float shell = 1-smoothstep(.23, .30+aa, d);
                float halo = pow(saturate(1-d), 2.0);
                float plasma = .5 + .5*cos(i.uv.x*115 - _Time.y*13);
                float streak = pow(plasma, 9.0);
                float3 color = float3(1.32, .004, .019) + core*float3(1.25, .72, .62)
                    + streak * shell * float3(.45, .090, .045);
                float opacity = max(shell, halo*(.80+.20*plasma));
                float haze = smoothstep(26, 165, i.depth);
                return half4(lerp(color, float3(.59,.78,.94), .82*haze), opacity*(1-.73*haze));
            }
            ENDHLSL
        }
    }
}
