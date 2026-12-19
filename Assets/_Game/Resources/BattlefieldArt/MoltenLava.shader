Shader "TankGame/Molten Lava"
{
    Properties
    {
        _SurfaceY ("Surface height", Float) = -13.2
        _FlowTime ("Flow time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SurfaceY;
                float _FlowTime;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 local : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.local = input.positionOS.xy;
                return output;
            }

            float2 Hash2(float2 samplePos)
            {
                float3 p = frac(float3(samplePos.xyx) * float3(.1031, .1030, .0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.xx + p.yz) * p.zy);
            }

            float Noise(float2 samplePos)
            {
                float2 cell = floor(samplePos);
                float2 f = frac(samplePos);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(cell).x, Hash2(cell + float2(1, 0)).x, f.x),
                            lerp(Hash2(cell + float2(0, 1)).x, Hash2(cell + 1).x, f.x), f.y);
            }

            float CellEdge(float2 samplePos)
            {
                float2 cell = floor(samplePos);
                float2 local = frac(samplePos);
                float nearest = 10;
                float next = 10;
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y);
                        float2 delta = offset + .18 + .64 * Hash2(cell + offset) - local;
                        float distance = dot(delta, delta);
                        next = min(next, max(nearest, distance));
                        nearest = min(nearest, distance);
                    }
                }
                return next - nearest;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _FlowTime;
                float x = input.local.x;
                float wave = .08 * sin(x * .9 - t * 1.6) + .04 * sin(x * 2.1 + t * .9);
                float depth = _SurfaceY + wave - input.local.y;
                clip(depth);
                float2 p = float2(x * .78 - t * .21, depth * 1.3 + t * .065);
                float2 broadWarp = float2(Noise(p * .66), Noise(p * .72 + 31)) - .5;
                float2 fineWarp = float2(Noise(p * 2.4 + 17), Noise(p * 2.1 - 8)) - .5;
                float edge = CellEdge(p + broadWarp * .96 + fineWarp * .19);
                float grain = Noise(p * 8) * .63 + Noise(p * 21) * .37;
                float heat = Noise(p * .48 + float2(0, t * .14));
                float crack = 1 - smoothstep(.009, lerp(.036, .088, heat) + fwidth(edge), edge);
                float glow = 1 - smoothstep(.025, .22, edge);
                float3 crust = lerp(float3(.025, .014, .014), float3(.19, .078, .045), grain);
                crust *= .7 + heat * .65;
                float3 molten = lerp(float3(.61, .054, .008), float3(1, .44, .06), saturate(heat * 1.22));
                float3 result = crust + molten * glow * .21;
                result = lerp(result, molten, crack * (.74 + heat * .26));
                float rim = exp(-depth * 10) * (.34 + .46 * Noise(float2(x * 2 - t, depth * 8)));
                result = lerp(result, float3(1, .35, .055), rim);
                return half4(saturate(result), 1);
            }
            ENDHLSL
        }
    }
}
