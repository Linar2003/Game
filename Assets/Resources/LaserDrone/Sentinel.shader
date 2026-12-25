Shader "SkyRun/Sentinel"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 rotor : TEXCOORD0;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 world : TEXCOORD1;
                float4 paint : COLOR;
            };
            Varyings vert(Vertex v)
            {
                Varyings o;
                if (abs(v.rotor.x) > .5)
                {
                    float a = sign(v.rotor.x) * _Time.y * 18.0;
                    float2x2 spin = float2x2(cos(a), -sin(a), sin(a), cos(a));
                    v.position.xz = mul(spin, v.position.xz - v.rotor) + v.rotor;
                    v.normal.xz = mul(spin, v.normal.xz);
                }
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.paint = v.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float3 l = normalize(float3(.43,.86,-.56));
                float rim = pow(1-saturate(dot(n,v)), 3);
                float sky = saturate(n.y * .5 + .5);
                float3 fill = lerp(float3(.38,.29,.31), float3(.62,.77,.97), sky);
                float3 paint = i.paint.rgb * (fill + .68 * saturate(dot(n,l)));
                float spec = pow(saturate(dot(n, normalize(v+l))), 42);
                paint += float3(.60,.79,1) * (.15*rim + .34*spec);
                float pulse = .9 + .1*sin(_Time.y * 6.5 + i.world.z * .4);
                paint = lerp(paint, i.paint.rgb * 3.6 * pulse, i.paint.a);
                float haze = smoothstep(24,180,distance(_WorldSpaceCameraPos,i.world));
                return half4(lerp(paint, float3(.59,.78,.94), .89*haze),1);
            }
            ENDHLSL
        }
    }
}
