Shader "Aquaba/SeabedCaustics"
{
    Properties
    {
        _BaseMap ("Albedo Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.25
        _CausticColor ("Caustic Light Color", Color) = (0.65, 0.95, 1.0, 1.0)
        _CausticScale ("Caustic Density", Range(0.2, 6.0)) = 0.85
        _CausticSpeed ("Caustic Speed", Range(0, 4.0)) = 0.85
        _CausticIntensity ("Caustic Strength", Range(0, 2.5)) = 0.95
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Back
        ZWrite On

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float fogFactor : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                float _Smoothness;
                half4 _CausticColor;
                float _CausticScale;
                float _CausticSpeed;
                float _CausticIntensity;
            CBUFFER_END

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Matches Aquaba/WaterSurfaceRipples Voronoi caustic pattern projected onto seabed
            float VoronoiCaustic(float2 x, float timeOffset)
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

                float edge = sqrt(md2) - sqrt(md1);
                return 1.0 - smoothstep(0.02, 0.23, edge);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionHCS = posInputs.positionCS;
                output.worldPos = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.tangentWS = normInputs.tangentWS;
                output.bitangentWS = normInputs.bitangentWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 albedoTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = albedoTex.rgb * _BaseColor.rgb;

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3x3 tbn = half3x3(normalize(input.tangentWS), normalize(input.bitangentWS), normalize(input.normalWS));
                half3 normalWS = normalize(mul(normalTS, tbn));

                Light mainLight = GetMainLight();
                half3 lightDir = normalize(mainLight.direction);
                half ndotl = saturate(dot(normalWS, lightDir) * 0.75h + 0.25h);
                half3 sh = SampleSH(normalWS);
                half3 litColor = albedo * (sh + mainLight.color * ndotl);

                // Project matching water-ceiling Voronoi caustics down along sun ray angle onto the seabed
                float t = _Time.y * _CausticSpeed;
                float2 sunTilt = lightDir.xz / max(0.35, abs(lightDir.y));
                float2 projXZ = input.worldPos.xz + input.worldPos.y * sunTilt * 0.45;
                float2 p = projXZ * _CausticScale;

                float2 warp = float2(
                    sin(p.y * 0.65 + t * 0.7),
                    cos(p.x * 0.58 - t * 0.6)
                ) * 0.35;

                float r1 = VoronoiCaustic(p * 0.55 + warp + float2(t * 0.08, -t * 0.05), t * 0.95);
                float r2 = VoronoiCaustic(p * 0.82 - warp * 0.8 + float2(-t * 0.06, t * 0.07), t * 1.25);
                float caustic = saturate(r1 * 0.60 + r2 * 0.52 + (r1 * r2) * 0.65);

                half upMask = smoothstep(0.05h, 0.75h, saturate(normalWS.y));
                litColor += _CausticColor.rgb * mainLight.color * (caustic * _CausticIntensity * upMask * (0.35h + 0.65h * ndotl));

                litColor = MixFog(litColor, input.fogFactor);
                return half4(litColor, 1.0h);
            }
            ENDHLSL
        }
    }
}
