Shader "Aquaba/UnderwaterGodRay"
{
    Properties
    {
        _RayColor ("Volumetric Beam Color", Color) = (0.45, 0.88, 0.96, 0.24)
        _Intensity ("Beam Intensity", Range(0, 2.0)) = 0.75
        _ShimmerSpeed ("Shimmer Speed", Range(0, 3.0)) = 0.65
        _StreakScale ("Streak Frequency", Range(1.0, 14.0)) = 5.5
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
        Blend SrcAlpha One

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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _RayColor;
                float _Intensity;
                float _ShimmerSpeed;
                float _StreakScale;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.worldPos = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Smooth horizontal bell & vertical fade (brightest near water ceiling uv.y=1, dissolving toward seabed uv.y=0)
                float horizEnvelope = sin(saturate(input.uv.x) * 3.14159265);
                horizEnvelope = horizEnvelope * horizEnvelope;
                float vertEnvelope = smoothstep(0.0, 0.42, input.uv.y) * smoothstep(1.0, 0.85, input.uv.y);

                // View-angle & camera-proximity fade so shafts never show harsh intersecting card edges
                float3 toCam = _WorldSpaceCameraPos.xyz - input.worldPos;
                float camDist = length(toCam);
                float3 viewDir = toCam / max(0.001, camDist);
                float viewFade = pow(abs(dot(normalize(input.normalWS), viewDir)), 1.35);
                float nearFade = smoothstep(0.45, 2.2, camDist);

                // Animated caustic sunbeam streaks descending through water
                float t = _Time.y * _ShimmerSpeed;
                float s1 = sin(input.uv.x * _StreakScale * 3.1 + t * 0.9 + input.worldPos.z * 0.35);
                float s2 = cos(input.uv.x * _StreakScale * 5.3 - t * 1.15 + input.worldPos.x * 0.5);
                float streak = saturate(0.58 + 0.42 * (s1 * 0.55 + s2 * 0.45));

                float alpha = horizEnvelope * vertEnvelope * viewFade * nearFade * streak * _RayColor.a * _Intensity;
                half3 col = _RayColor.rgb * alpha;

                // Fade volumetric beam smoothly into underwater fog
                float fogIntensity = ComputeFogIntensity(input.fogFactor);
                col *= fogIntensity;
                return half4(col, saturate(alpha * fogIntensity));
            }
            ENDHLSL
        }
    }
}
