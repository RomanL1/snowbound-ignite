// Snowbound stylized lit (D7.1): soft two-tone ramp from the main light, cool tinted shade, SH ambient, rim light,
// optional vertex colours (generated terrain and trees), world-space snow grain and sparkle, and a per-material fog
// scale so distant scenery can read through the haze.
Shader "Snowbound/Stylized"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _VertexColorWeight ("Vertex Color Weight", Range(0, 1)) = 0
        _ShadeColor ("Shade Tint", Color) = (0.55, 0.65, 0.9, 1)
        _RampCenter ("Ramp Center", Range(-1, 1)) = 0.05
        _RampSoftness ("Ramp Softness", Range(0.01, 1)) = 0.25
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.8
        _RimColor ("Rim Color", Color) = (0.8, 0.9, 1, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 4
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.15
        _GrainScale ("Grain Scale", Float) = 0.08
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0
        _Sparkle ("Sparkle", Range(0, 2)) = 0
        _SparkleDensity ("Sparkle Density", Float) = 6
        _Emission ("Emission", Color) = (0, 0, 0, 1)
        _CheckerCount ("Checker Count (UV, 0 = off)", Vector) = (0, 0, 0, 0)
        _CheckerColor ("Checker Color", Color) = (0.05, 0.05, 0.07, 1)
        _FogScale ("Fog Scale", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _VertexColorWeight;
            half4 _ShadeColor;
            half _RampCenter, _RampSoftness, _AmbientStrength;
            half4 _RimColor;
            half _RimPower, _RimStrength;
            float _GrainScale;
            half _GrainStrength, _Sparkle;
            float _SparkleDensity;
            half4 _Emission;
            float4 _CheckerCount;
            half4 _CheckerColor;
            half _FogScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float2 uv : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(float3(i, 0)), b = Hash(float3(i + float2(1, 0), 0));
                float c = Hash(float3(i + float2(0, 1), 0)), d = Hash(float3(i + float2(1, 1), 0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                half3 albedo = _BaseColor.rgb * lerp(half3(1, 1, 1), i.color.rgb, _VertexColorWeight);
                if (_CheckerCount.x > 0)
                {
                    float2 c = floor(i.uv * _CheckerCount.xy);
                    if (fmod(c.x + c.y, 2.0) >= 1.0) albedo = _CheckerColor.rgb;
                }
                if (_GrainStrength > 0)
                {
                    float2 uv = i.positionWS.xz * _GrainScale;
                    float g = ValueNoise(uv) * 0.65 + ValueNoise(uv * 3.7) * 0.35;
                    albedo *= 1.0 - _GrainStrength * g;
                }

                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, light.direction);
                half lit = smoothstep(_RampCenter - _RampSoftness, _RampCenter + _RampSoftness, ndl) * light.shadowAttenuation;
                half3 shade = lerp(_ShadeColor.rgb, half3(1, 1, 1), lit);
                half3 direct = light.color * lit;
                half3 ambient = SampleSH(n) * _AmbientStrength;
                half3 col = albedo * (direct + ambient) * shade;

                half rim = pow(1.0 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim * (0.35 + 0.65 * lit);

                if (_Sparkle > 0)
                {
                    float3 cell = floor(i.positionWS * _SparkleDensity);
                    float h = Hash(cell);
                    float3 glint = normalize(float3(Hash(cell + 1.7), Hash(cell + 3.1), Hash(cell + 5.3)) * 2 - 1);
                    half s = pow(saturate(dot(reflect(-v, glint), light.direction)), 64) * step(0.93, h);
                    col += light.color * s * _Sparkle * lit;
                }

                col += _Emission.rgb;
                col = MixFog(col, i.fogFactor * _FogScale);
                return half4(col, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
