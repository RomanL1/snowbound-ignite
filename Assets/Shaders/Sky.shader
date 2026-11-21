// Snowbound stylized sky (D7.1, D7.4): three-colour vertical gradient, sun disc with a soft halo, and thin drifting
// cloud bands. All colours come from the mountain theme the builder writes into the skybox material.
Shader "Snowbound/Sky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.2, 0.45, 0.9, 1)
        _HorizonColor ("Horizon", Color) = (0.8, 0.9, 1, 1)
        _BottomColor ("Below Horizon", Color) = (0.75, 0.82, 0.92, 1)
        _HorizonSharpness ("Horizon Sharpness", Range(0.5, 8)) = 2.5
        _SunDir ("Sun Direction (to sun)", Vector) = (0.3, 0.8, -0.5, 0)
        _SunColor ("Sun Color", Color) = (1, 0.97, 0.9, 1)
        _SunSize ("Sun Size", Range(0.001, 0.1)) = 0.025
        _SunHalo ("Sun Halo", Range(0, 2)) = 0.5
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.35
        _CloudScale ("Cloud Scale", Float) = 2.5
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _HorizonColor, _BottomColor;
                half _HorizonSharpness;
                float4 _SunDir;
                half4 _SunColor;
                half _SunSize, _SunHalo;
                half4 _CloudColor;
                half _CloudAmount;
                float _CloudScale;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half up = saturate(d.y);
                half3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, 1.0 / _HorizonSharpness));
                col = lerp(col, _BottomColor.rgb, saturate(-d.y * 6.0));

                // Clouds: stretched noise on a flat ceiling, thinning toward the zenith and fading at the horizon.
                if (_CloudAmount > 0 && d.y > 0)
                {
                    float2 uv = d.xz / (d.y + 0.15) * _CloudScale;
                    float c = Noise(uv * float2(0.6, 1.8)) * 0.6 + Noise(uv * 2.3 + 7.1) * 0.4;
                    c = smoothstep(1.0 - _CloudAmount, 1.0 - _CloudAmount + 0.3, c) * smoothstep(0.0, 0.12, d.y);
                    col = lerp(col, _CloudColor.rgb, c * 0.75);
                }

                float3 sun = normalize(_SunDir.xyz);
                float cosA = dot(d, sun);
                half disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, cosA);
                half halo = pow(saturate(cosA), 64.0) * _SunHalo + pow(saturate(cosA), 6.0) * _SunHalo * 0.25;
                col += _SunColor.rgb * (disc * 2.0 + halo);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
