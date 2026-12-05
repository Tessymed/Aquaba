Shader "Aquaba/WaterSurfaceRipples"
{
    Properties
    {
        _ShallowColor ("Shallow Water Tint", Color) = (0.14, 0.48, 0.56, 0.55)
        _DeepColor ("Deep Water Tint", Color) = (0.04, 0.22, 0.28, 0.72)
        _RippleColor ("Ripple Caustic Color", Color) = (0.75, 0.96, 1.0, 0.85)
        _WaveAmplitude ("Wave Height", Range(0, 0.35)) = 0.08
        _WaveFrequency ("Wave Frequency", Range(0.05, 3.0)) = 0.42
        _WaveSpeed ("Wave Speed", Range(0, 4.0)) = 0.85
        _RippleScale ("Ripple Density", Range(0.2, 6.0)) = 0.85
        _RippleIntensity ("Ripple Brightness", Range(0, 2.0)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float fogFactor : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _RippleColor;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                float _RippleScale;
                float _RippleIntensity;
            CBUFFER_END

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Smooth cellular Voronoi distance-to-center / ridge pattern (zero square artifacts)
            float VoronoiRipple(float2 x, float timeOffset)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float md1 = 8.0;
                float md2 = 8.0;

                [unroll]
                for (int j = -1; j <= 1; j++)
                {
                    [unroll]
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = Hash22(n + g);
                        o = 0.5 + 0.42 * sin(timeOffset + 6.2831 * o);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1)
                        {
                            md2 = md1;
                            md1 = d;
                        }
                        else if (d < md2)
                        {
                            md2 = d;
                        }
                    }
                }

                // Bright caustic web along organic cell boundaries
                float edge = sqrt(md2) - sqrt(md1);
                return 1.0 - smoothstep(0.02, 0.24, edge);
            }

            float WaveHeight(float2 xz, float t)
            {
                float w1 = sin(xz.x * _WaveFrequency * 1.15 + xz.y * 0.48 + t * 1.05);
                float w2 = cos(xz.y * _WaveFrequency * 0.92 - xz.x * 0.72 + t * 0.85);
                float w3 = sin((xz.x + xz.y) * _WaveFrequency * 1.75 - t * 1.30) * 0.45;
                return (w1 + w2 + w3) * (_WaveAmplitude * 0.42);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                worldPos.y += WaveHeight(worldPos.xz, t);

                output.worldPos = worldPos;
                output.positionHCS = TransformWorldToHClip(worldPos);
                output.fogFactor = ComputeFogFactor(output.positionHCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y * _WaveSpeed;
                float2 p = input.worldPos.xz * _RippleScale;

                // Domain warp eliminates any directional regularity
                float2 warp = float2(
                    sin(p.y * 0.65 + t * 0.7),
                    cos(p.x * 0.58 - t * 0.6)
                ) * 0.35;

                float r1 = VoronoiRipple(p * 0.55 + warp + float2(t * 0.08, -t * 0.05), t * 0.95);
                float r2 = VoronoiRipple(p * 0.82 - warp * 0.8 + float2(-t * 0.06, t * 0.07), t * 1.25);

                float caustic = saturate(r1 * 0.65 + r2 * 0.55 + (r1 * r2) * 0.65);

                // View-dependent overhead Snell's window + Fresnel shimmer
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.worldPos));
                float upDot = abs(viewDir.y);
                float snellWindow = smoothstep(0.18, 0.88, upDot);

                half4 water = lerp(_DeepColor, _ShallowColor, snellWindow);
                water.rgb += _RippleColor.rgb * (caustic * _RippleIntensity * (0.35 + 0.65 * snellWindow));
                water.a = saturate(lerp(_DeepColor.a, _ShallowColor.a * 0.85, snellWindow) + caustic * 0.20);
                water.rgb = MixFog(water.rgb, input.fogFactor);
                return water;
            }
            ENDHLSL
        }
    }
}
