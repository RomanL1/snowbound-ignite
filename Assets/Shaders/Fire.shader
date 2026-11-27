// Snowbound procedural fire (D6.9, D7.1): alpha-blended, texture-free fire for the IGNITE board trail, hand trails,
// embers and the glowing hand aura. The ribbon and particle modes carve a soft noisy silhouette out of the mesh;
// the shell mode adds a flickering rim to the aura spheres. Vertex colours carry the TrailRenderer gradient, so
// the same material serves the cyan boost trail and the orange IGNITE trail. Alpha (not additive) keeps the fire
// hue readable over bright midday snow.
Shader "Snowbound/Fire"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _CoreColor ("Hot Core", Color) = (1, 0.8, 0.35, 1)
        _Mode ("Mode (0 particle, 1 ribbon, 2 shell)", Float) = 0
        _Intensity ("Intensity", Float) = 2
        _CoreBoost ("Hot Core Boost", Range(0, 4)) = 1
        _NoiseScale ("Noise Scale", Float) = 6
        _ScrollSpeed ("Scroll Speed", Float) = 3
        _FlickerSpeed ("Flicker Speed", Float) = 17
        _Sway ("Sway", Range(0, 0.5)) = 0.08
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.25
        _FresnelPower ("Shell Fresnel Power", Range(0.5, 8)) = 2
        _ShellCore ("Shell Core", Range(0, 1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half _Mode;
                half _Intensity;
                half _CoreBoost;
                float _NoiseScale;
                float _ScrollSpeed;
                half _FlickerSpeed;
                half _Sway;
                half _EdgeSoftness;
                half _FresnelPower;
                half _ShellCore;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;
                float2 flow = float2(uv.x * _NoiseScale, uv.y * _NoiseScale - t * _ScrollSpeed);
                float n = ValueNoise(flow) * 0.65 + ValueNoise(flow * 2.3 + 13.1) * 0.35;
                float n2 = ValueNoise(flow * 4.1 + 7.7);

                // Flames sway as they rise, so the silhouette never reads as a clean ribbon.
                float2 duv = uv;
                duv.x += (n - 0.5) * _Sway * 2.0;

                half shape = 0;
                if (_Mode < 0.5)
                {
                    // Billboard particle: soft noisy disc.
                    float d = length(duv - 0.5) * 2.0;
                    shape = 1.0 - smoothstep(0.45, 1.0, d + (0.5 - n) * 0.35);
                }
                else if (_Mode < 1.5)
                {
                    // Trail ribbon: thin the edges with moving noise, keep a hot centre.
                    float across = abs(duv.x - 0.5) * 2.0;
                    float edge = 0.55 + 0.35 * n;
                    shape = 1.0 - smoothstep(edge - _EdgeSoftness, edge + _EdgeSoftness, across);
                    shape *= 0.65 + 0.35 * ValueNoise(float2(uv.y * _NoiseScale * 0.5 - t * _ScrollSpeed, uv.x * 3.0));
                }
                else
                {
                    // Glowing hand aura: hot core plus a fresnel rim on a small sphere.
                    float3 nrm = normalize(i.normalWS);
                    float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    half fres = pow(1.0 - saturate(dot(nrm, view)), _FresnelPower);
                    shape = saturate(_ShellCore + fres + (n - 0.5) * 0.3);
                }

                half flicker = 0.82 + 0.18 * ValueNoise(float2(t * _FlickerSpeed, 1.7));
                // Ribbon and particles get their gradient from vertex colours; the aura spheres have no vertex
                // colours, so their per-renderer tint comes from _Color alone.
                half3 tint = _Color.rgb;
                half alpha = _Color.a;
                if (_Mode < 1.5)
                {
                    tint = i.color.rgb * _Color.rgb;
                    alpha = i.color.a * _Color.a;
                }
                alpha = saturate(alpha * shape);
                half heat = saturate(0.55 + 0.45 * n);
                half3 col = tint * (0.35 + 1.15 * shape * heat);
                col += _CoreColor.rgb * _CoreBoost * pow(saturate(shape), 3.0) * (0.6 + 0.4 * n2);
                col *= _Intensity * flicker;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
