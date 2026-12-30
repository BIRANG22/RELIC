// Title background aura: blue haze from the left edge, red haze from the right edge.
// Laid out in screen space, so it stays anchored to the edges at any aspect ratio.
Shader "Dustium/TitleAura"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise (Repeat)", 2D) = "gray" {}

        [Header(Left Blue)]
        _LeftColor ("Color", Color) = (0.05, 0.22, 0.55, 1)
        _LeftIntensity ("Intensity", Range(0, 3)) = 1
        _LeftWidth ("Width (screen ratio)", Range(0.05, 1)) = 0.6

        [Header(Right Red)]
        _RightColor ("Color", Color) = (0.62, 0.03, 0.06, 1)
        _RightIntensity ("Intensity", Range(0, 3)) = 1
        _RightWidth ("Width (screen ratio)", Range(0.05, 1)) = 0.5

        [Header(Motion)]
        _NoiseScale ("Noise Scale", Range(0.05, 3)) = 0.45
        _StreamAngle ("Stream Angle", Range(-90, 90)) = 28
        _StreamStretch ("Stream Stretch", Range(1, 5)) = 2
        _FlowSpeed ("Flow Speed", Range(0, 0.2)) = 0.02
        _WarpStrength ("Warp Strength", Range(0, 0.6)) = 0.16
        _PulseSpeed ("Pulse Speed", Range(0, 3)) = 0.6
        _PulseAmount ("Pulse Amount", Range(0, 0.5)) = 0.12

        [Header(Shape)]
        _Threshold ("Threshold", Range(0, 1)) = 0.3
        _Softness ("Softness", Range(0.05, 1)) = 0.5
        _BaseGlow ("Base Glow", Range(0, 1)) = 0.15
        _MaxAlpha ("Max Opacity", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_NoiseTex);
        SAMPLER(sampler_NoiseTex);

        CBUFFER_START(UnityPerMaterial)
            half4 _LeftColor;
            half4 _RightColor;
            float _LeftIntensity;
            float _LeftWidth;
            float _RightIntensity;
            float _RightWidth;
            float _NoiseScale;
            float _StreamAngle;
            float _StreamStretch;
            float _FlowSpeed;
            float _WarpStrength;
            float _PulseSpeed;
            float _PulseAmount;
            float _Threshold;
            float _Softness;
            float _BaseGlow;
            float _MaxAlpha;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 screenPos  : TEXCOORD0;
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            o.screenPos = ComputeScreenPos(o.positionCS);
            return o;
        }

        float Noise(float2 uv)
        {
            return SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv).r;
        }

        half4 Frag(Varyings i) : SV_Target
        {
            float2 uv = i.screenPos.xy / i.screenPos.w;
            float t = _Time.y;
            float flow = t * _FlowSpeed;

            // Aspect-corrected so the clouds do not stretch on 16:10 or ultrawide.
            float2 q = float2((uv.x - 0.5) * _ScreenParams.x / _ScreenParams.y, uv.y - 0.5);

            // Tilt and stretch the lookup so the haze reads as diagonal streams.
            float sn, cs;
            sincos(radians(_StreamAngle), sn, cs);
            float2 p = float2((q.x * cs + q.y * sn) / _StreamStretch, q.y * cs - q.x * sn) * _NoiseScale;

            // A slow layer bends the lookup of the visible layers.
            float2 warp;
            warp.x = Noise(p * 0.7 + float2(flow * 0.6, flow * 0.9));
            warp.y = Noise(p * 0.7 + float2(0.37 - flow * 0.8, 0.61 + flow * 0.5));
            warp = (warp - 0.5) * _WarpStrength;

            // Each side drifts inward from its own edge.
            float n1L = Noise(p + warp + float2(-flow, flow * 0.5));
            float n1R = Noise(p + warp + float2(flow, flow * 0.5) + 0.43);
            float n2 = Noise(p * 1.9 + warp * 1.6 + float2(flow * 0.4, -flow * 1.3));
            float cloudL = n1L * 0.6 + n2 * 0.4;
            float cloudR = n1R * 0.6 + n2 * 0.4;

            float pulseL = 1.0 + sin(t * _PulseSpeed) * _PulseAmount;
            float pulseR = 1.0 + sin(t * _PulseSpeed * 0.83 + 2.1) * _PulseAmount;

            // The noise also moves the fade line, which gives the edge its flicker.
            float maskL = saturate(1.0 - uv.x / _LeftWidth + (cloudL - 0.5) * 0.35);
            float maskR = saturate(1.0 - (1.0 - uv.x) / _RightWidth + (cloudR - 0.5) * 0.35);
            maskL = maskL * maskL * (3.0 - 2.0 * maskL);
            maskR = maskR * maskR * (3.0 - 2.0 * maskR);

            float aL = lerp(_BaseGlow, 1.0, smoothstep(_Threshold, _Threshold + _Softness, cloudL)) * maskL * _LeftIntensity * pulseL;
            float aR = lerp(_BaseGlow, 1.0, smoothstep(_Threshold, _Threshold + _Softness, cloudR)) * maskR * _RightIntensity * pulseR;
            aL = min(aL, _MaxAlpha);
            aR = min(aR, _MaxAlpha);

            half3 rgb = _LeftColor.rgb * aL + _RightColor.rgb * aR;
            half alpha = saturate(max(aL, aR));
            return half4(rgb, alpha);
        }
        ENDHLSL

        Pass
        {
            Name "TitleAura2D"
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Name "TitleAuraForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
