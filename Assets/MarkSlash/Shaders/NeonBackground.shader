// The play field: a deep gradient, a fine grid laid in world space, and a slow wave of light
// that runs out from the hero. One opaque full-screen pass, no textures.
Shader "MarkSlash/Neon Background"
{
    Properties
    {
        _Top ("Top", Color) = (0.051, 0.031, 0.165, 1)
        _Bottom ("Bottom", Color) = (0.020, 0.016, 0.075, 1)
        _Line ("Grid Line", Color) = (0.36, 0.22, 0.85, 1)
        _Accent ("Wave", Color) = (0.22, 0.95, 1.0, 1)
        _Cell ("Cell Size", Float) = 1.0
        _LineStrength ("Line Strength", Range(0, 1)) = 0.16
        _WaveStrength ("Wave Strength", Range(0, 1)) = 0.22
        _WavePeriod ("Wave Period", Float) = 5.0
        _Vignette ("Vignette", Range(0, 1)) = 0.55
        _Pulse ("Pulse", Range(0, 1)) = 0
        _PulseColor ("Pulse Color", Color) = (1, 0.2, 0.3, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Plane" }

        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Bottom;
                half4 _Line;
                half4 _Accent;
                float _Cell;
                half _LineStrength;
                half _WaveStrength;
                float _WavePeriod;
                half _Vignette;
                half _Pulse;
                half4 _PulseColor;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS);
                o.uv = input.uv;
                o.world = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half GridLine(float2 p, float width)
            {
                float2 g = abs(frac(p - 0.5) - 0.5) / max(fwidth(p), 1e-4);
                return 1.0 - saturate(min(g.x, g.y) - width);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 c = lerp(_Bottom.rgb, _Top.rgb, saturate(input.uv.y));
                float2 p = input.world / _Cell;
                float r = length(input.world);

                half fine = GridLine(p, 0.25);
                half major = GridLine(p / 4.0, 0.6);
                // Lines fade toward the edges of the arena so the middle stays the brightest.
                half falloff = saturate(1.15 - r / 13.0);
                c += _Line.rgb * (fine * 0.55 + major) * _LineStrength * falloff;

                // A ring of light runs out from the hero, lighting the grid as it passes.
                float t = frac(_Time.y / _WavePeriod);
                float wave = exp(-abs(r - t * 16.0) * 1.6) * (1.0 - t);
                c += _Accent.rgb * wave * (fine * 0.8 + major) * _WaveStrength;

                float2 v = input.uv * 2.0 - 1.0;
                half vignette = saturate(1.0 - dot(v * float2(0.9, 0.6), v * float2(0.9, 0.6)) * _Vignette);
                c *= vignette;
                c += _PulseColor.rgb * _Pulse * saturate(dot(v, v) * 0.6 - 0.15) * 0.35;
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
