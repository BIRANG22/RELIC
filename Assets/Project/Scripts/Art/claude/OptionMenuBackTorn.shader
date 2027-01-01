// 설정창 가운데 배경용 UI 셰이더입니다. UI_plan_map과 같은 찢어진 띠 모양 안에 이미지를 보여 줍니다.
Shader "Dustium/UI/Option Menu Back Torn"
{
    Properties
    {
        [PerRendererData] _MainTex ("Art", 2D) = "white" {}
        _ArtScaleY ("Art Scale Y", Float) = 1.025

        [Header(Torn Edge)]
        _noisetexture ("Noise", 2D) = "gray" {}
        _noisetiling ("Noise Tiling", Vector) = (0.19, 0.44, 0, 0)
        _noiseoffset ("Noise Offset", Vector) = (0.24, 0, 0, 0)
        _noiseflow ("Noise Flow", Vector) = (0, 0.002, 0, 0)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        Lighting Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            sampler2D _noisetexture;
            float4 _noisetiling, _noiseoffset, _noiseflow;
            float _ArtScaleY;
            float4 _ClipRect;
            int _UIVertexColorAlwaysGammaSpace;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
                    v.color.rgb = UIGammaToLinear(v.color.rgb);
                o.color = v.color;
                o.uv = v.uv;
                o.local = v.vertex.xy;
                return o;
            }

            // 위아래 끝은 0, 가운데는 1인 띠입니다.
            float band(float y, float lower, float upper)
            {
                return saturate(y / lower) * saturate((1.0 - y) / (1.0 - upper));
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 noiseUV = i.uv * _noisetiling.xy + _noiseoffset.xy + _noiseflow.xy * _Time.y;
                float noise = tex2D(_noisetexture, noiseUV).r;
                float shape = band(i.uv.y, 0.20589, 0.707057) * (band(i.uv.y, 0.255299, 0.801175) + noise) - 1.0;
                // 가장자리를 한 픽셀만 부드럽게 처리합니다.
                float alpha = saturate(shape / max(fwidth(shape), 1e-5) + 0.5);

                float2 artUV = float2(i.uv.x, (i.uv.y - 0.5) * _ArtScaleY + 0.5);
                float4 color = tex2D(_MainTex, artUV) * i.color;
                color.a *= alpha;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.local, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
