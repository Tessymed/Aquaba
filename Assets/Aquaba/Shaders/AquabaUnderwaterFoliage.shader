Shader "Aquaba/UnderwaterFoliage"
{
    Properties
    {
        _BaseMap ("Base Texture (RGBA)", 2D) = "white" {}
        _BaseColor ("Tint Color", Color) = (0.85, 1.0, 0.80, 1)
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.85)) = 0.28
        _Translucency ("Backlit Translucency", Range(0, 1)) = 0.65
        _AmbientFloor ("Minimum Underwater Light", Range(0, 1)) = 0.48
        _SwayAmplitude ("Current Sway Amplitude", Range(0, 0.25)) = 0.055
        _SwaySpeed ("Current Sway Speed", Range(0, 4)) = 1.25
        _SwayFrequency ("Current Sway Spatial Freq", Range(0.1, 3)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Cutoff;
                float _Translucency;
                float _AmbientFloor;
                float _SwayAmplitude;
                float _SwaySpeed;
                float _SwayFrequency;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);

                // Gentle underwater current sway pinned near root (lower vertex Y)
                float tipWeight = saturate(input.uv.y);
                float wavePhase = worldPos.x * _SwayFrequency + worldPos.z * (_SwayFrequency * 0.7) + _Time.y * _SwaySpeed;
                worldPos.x += sin(wavePhase) * _SwayAmplitude * tipWeight * tipWeight;
                worldPos.z += cos(wavePhase * 0.85) * (_SwayAmplitude * 0.65) * tipWeight * tipWeight;

                output.worldPos = worldPos;
                output.positionHCS = TransformWorldToHClip(worldPos);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionHCS.z);
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                // Distance mipmaps dilute thin blade alpha; boost gently with camera distance so distant seagrass stays full
                float camDist = length(_WorldSpaceCameraPos.xyz - input.worldPos);
                float mipBoost = saturate(camDist * 0.04) * 0.25;
                clip(tex.a + mipBoost - _Cutoff);

                half3 n = normalize(input.normalWS) * (isFrontFace ? 1.0h : -1.0h);
                Light mainLight = GetMainLight();
                half3 lightDir = normalize(mainLight.direction);

                // Wrapped diffuse + translucent glow through thin aquatic leaves (eliminates dark backsides)
                half ndotl = dot(n, lightDir);
                half wrapped = saturate(ndotl * 0.5h + 0.5h);
                half backTransmit = saturate(abs(ndotl)) * (half)_Translucency;

                half3 shAmbient = SampleSH(n);
                half3 directSun = mainLight.color * (wrapped * 0.72h + backTransmit * 0.45h);
                half3 totalLight = max(shAmbient + directSun, half3((half)_AmbientFloor, (half)_AmbientFloor * 1.15h, (half)_AmbientFloor * 0.95h));

                // Subtle upward leaf sheen gradient
                half tipLift = lerp(0.88h, 1.28h, saturate(input.uv.y));
                half3 albedo = tex.rgb * _BaseColor.rgb * tipLift;

                half3 color = albedo * totalLight;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
