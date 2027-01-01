// 오프닝 자막용 TMP 셰이더입니다. 글자의 알파가 0에서 1로 갈 때 가루가 모이듯 나타납니다.
Shader "Dustium/UI/Opening Subtitle Dissolve"
{
    Properties
    {
        _FaceColor ("Face Color", Color) = (1,1,1,1)
        _FaceDilate ("Face Dilate", Range(-1,1)) = 0
        _WeightNormal ("Weight Normal", float) = 0
        _WeightBold ("Weight Bold", float) = .5
        // TMP가 여백을 계산할 때 읽는 값입니다. 외곽선은 그리지 않습니다.
        [HideInInspector] _OutlineWidth ("Outline Thickness", Range(0,1)) = 0
        [HideInInspector] _OutlineSoftness ("Outline Softness", Range(0,1)) = 0
        _ScaleRatioA ("Scale RatioA", float) = 1
        _ScaleRatioB ("Scale RatioB", float) = 1
        _ScaleRatioC ("Scale RatioC", float) = 1
        _MainTex ("Font Atlas", 2D) = "white" {}
        _TextureWidth ("Texture Width", float) = 512
        _TextureHeight ("Texture Height", float) = 512
        _GradientScale ("Gradient Scale", float) = 5
        _ScaleX ("Scale X", float) = 1
        _ScaleY ("Scale Y", float) = 1
        _Sharpness ("Sharpness", Range(-1,1)) = 0

        [Header(Dissolve)]
        _DissolveScaleX ("Grain Scale X", float) = 0.07
        _DissolveScaleY ("Grain Scale Y", float) = 0.16
        _DissolveSoftness ("Softness", Range(0.01,0.5)) = 0.12

        _ClipRect ("Clip Rect", vector) = (-32767, -32767, 32767, 32767)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _CullMode ("Cull Mode", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        ZWrite Off
        Lighting Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            fixed4 _FaceColor;
            float _FaceDilate, _WeightNormal, _WeightBold, _ScaleRatioA;
            float _GradientScale, _ScaleX, _ScaleY, _Sharpness;
            float _DissolveScaleX, _DissolveScaleY, _DissolveSoftness;
            int _UIVertexColorAlwaysGammaSpace;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 param : TEXCOORD1;   // 선명도, 기준값
                float2 grain : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                float bold = step(v.texcoord.w, 0);
                float2 pixelSize = o.vertex.w;
                pixelSize /= float2(_ScaleX, _ScaleY) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float scale = rsqrt(dot(pixelSize, pixelSize));
                scale *= abs(v.texcoord.w) * _GradientScale * (_Sharpness + 1);
                float weight = (lerp(_WeightNormal, _WeightBold, bold) / 4.0 + _FaceDilate) * _ScaleRatioA * 0.5;
                o.param = float2(scale, (0.5 - weight) * scale - 0.5);

                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                o.color = v.color;
                o.uv = v.texcoord.xy;
                o.grain = v.vertex.xy * float2(_DissolveScaleX, _DissolveScaleY);
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x),
                            lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float face = saturate(tex2D(_MainTex, i.uv).a * i.param.x - i.param.y);
                float grain = noise(i.grain) * 0.65 + noise(i.grain * 3.7 + 17.0) * 0.35;
                // 알파 0이면 모두 사라지고 1이면 모두 보이도록 범위를 넓혀 비교합니다.
                float edge = i.color.a * (1.0 + _DissolveSoftness);
                float dust = smoothstep(0.0, _DissolveSoftness, edge - grain);
                float alpha = face * dust * _FaceColor.a;
                return fixed4(i.color.rgb * _FaceColor.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
