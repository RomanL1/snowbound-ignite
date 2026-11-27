// Snowbound procedural HUD fire (D6.9, D7.1): alpha-blended flame shader for the I-G-N-I-T-E letter tongues, the
// flame bridge and the SUPERCHARGED boost border. The existing code-drawn sprites act as masks: the shader
// erodes, sways and scrolls them upward and adds a white-hot core, so no imported fire textures are needed.
Shader "Snowbound/UIFire"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _CoreColor ("Hot Core", Color) = (1, 0.95, 0.8, 1)
        _Intensity ("Intensity", Float) = 1.6
        _CoreBoost ("Hot Core Boost", Range(0, 4)) = 1
        _NoiseScale ("Noise Scale", Float) = 5
        _ScrollSpeed ("Scroll Speed", Float) = 1.5
        _Sway ("Sway", Range(0, 0.5)) = 0.12
        _Erode ("Erode", Range(0, 1)) = 0.2
        _TipFade ("Tip Fade", Range(0, 2)) = 0.75
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        ColorMask RGB
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "UIFire"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half _Intensity;
                half _CoreBoost;
                float _NoiseScale;
                float _ScrollSpeed;
                half _Sway;
                half _Erode;
                half _TipFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD1;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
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
                float n = ValueNoise(flow) * 0.65 + ValueNoise(flow * 2.4 + 9.2) * 0.35;

                // The mask sways near its tip and samples slightly upward, which makes the tongue lick.
                float2 duv = uv;
                duv.x += (n - 0.5) * _Sway * (1.0 - saturate(uv.y));
                half m0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, duv).a;
                half m1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, duv + float2((n - 0.5) * 0.06, -0.035)).a;
                half mask = max(m0, m1 * 0.9);

                // Erode the silhouette with noise so the edge breaks into tongues instead of a solid sprite.
                float lick = ValueNoise(float2(uv.x * _NoiseScale * 1.6, uv.y * 2.2 - t * 2.1));
                mask *= 0.72 + 0.5 * lick;
                mask = smoothstep(_Erode, _Erode + 0.28, mask * (0.55 + 0.75 * n));

                // Bottom of the sprite is the hottest; the tip fades through orange into a dark edge.
                half heat = saturate(1.0 - uv.y * _TipFade) * (0.6 + 0.5 * n);
                half3 tint = i.color.rgb * _Color.rgb;
                half3 col = tint * (0.4 + 1.35 * heat) * _Intensity;
                col += _CoreColor.rgb * _CoreBoost * pow(mask, 2.0) * (0.5 + 0.5 * heat);
                half alpha = saturate(mask * i.color.a * _Color.a);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
