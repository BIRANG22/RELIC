// 씬 이동 트랜지션용 UI 셰이더입니다. (CanvasMaterialSceneTransition이 사용)
// 맵 트랜지션 셰이더 그래프(Art/Materials/Shader/transition.shadergraph, M_transition)와 같은 계산식을 쓰되,
// 한쪽 끝이 아니라 양쪽 끝에서 가운데로 덮이도록 위치 계산만 바꿨습니다.
//   위치 = |2·uv.x - 1|  (direction 1이면 1 - 위치: 가운데에서 양쪽으로)
//   노이즈 = SimpleNoise(uv, 4)·0.8 + SimpleNoise(uv, 25)·0.2   (Deterministic 해시, 셰이더 그래프와 동일)
//           기본은 이 값을 미리 구운 텍스처(TransitionCenterNoise.asset)에서 읽어 가볍게 처리합니다.
//   경계 = 위치 + (노이즈^noise_strength2 - 0.5)·noise_strength
//   알파 = step(progress, 경계)  → progress 0.5: 열림, -2: 완전히 덮임
Shader "UI/Transition Center"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _progress ("progress (0.5 열림, -2 덮임)", Float) = 0.5
        [Toggle] _direction ("direction (끔: 양쪽 → 가운데, 켬: 가운데 → 양쪽)", Float) = 0
        _noise_strength ("noise strength", Float) = 3.81
        _noise_strength2 ("noise strength2", Float) = 3.05
        _Color ("Color", Color) = (0, 0, 0, 1)
        [Toggle(_USE_NOISE_TEX)] _UseNoiseTex ("미리 구운 노이즈 텍스처 사용 (가벼움)", Float) = 1
        [NoScaleOffset] _NoiseTex ("Noise Texture (TransitionCenterNoise)", 2D) = "gray" {}

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "TransitionCenter"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Hashes.hlsl"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma shader_feature_local _USE_NOISE_TEX

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 _ClipRect;
            float _progress;
            float _direction;
            float _noise_strength;
            float _noise_strength2;
            fixed4 _Color;
            sampler2D _NoiseTex;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color;
                return o;
            }

            // 셰이더 그래프 Simple Noise(Hash Type: Deterministic)와 같은 구현입니다.
            float ValueNoise(float2 uv)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);
                f = f * f * (3.0 - 2.0 * f);

                float r0; Hash_Tchou_2_1_float(i + float2(0.0, 0.0), r0);
                float r1; Hash_Tchou_2_1_float(i + float2(1.0, 0.0), r1);
                float r2; Hash_Tchou_2_1_float(i + float2(0.0, 1.0), r2);
                float r3; Hash_Tchou_2_1_float(i + float2(1.0, 1.0), r3);

                float bottomOfGrid = lerp(r0, r1, f.x);
                float topOfGrid = lerp(r2, r3, f.x);
                return lerp(bottomOfGrid, topOfGrid, f.y);
            }

            float SimpleNoise(float2 uv, float scale)
            {
                float t = 0.0;
                float freq = pow(2.0, 0.0);
                float amp = pow(0.5, 3.0);
                t += ValueNoise(uv * scale / freq) * amp;
                freq = pow(2.0, 1.0);
                amp = pow(0.5, 2.0);
                t += ValueNoise(uv * scale / freq) * amp;
                freq = pow(2.0, 2.0);
                amp = pow(0.5, 1.0);
                t += ValueNoise(uv * scale / freq) * amp;
                return t;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;

                // 양쪽 끝 = 1, 가운데 = 0 → progress가 내려가면 양쪽 끝부터 가운데로 덮입니다.
                float edge = abs(uv.x * 2.0 - 1.0);
                float position = lerp(edge, 1.0 - edge, step(0.5, _direction));

                #ifdef _USE_NOISE_TEX
                // 미리 구운 노이즈(SimpleNoise(uv,4)·0.8 + SimpleNoise(uv,25)·0.2)를 한 번만 읽습니다.
                float noise = tex2D(_NoiseTex, uv).r;
                #else
                float noise = SimpleNoise(uv, 4.0) * 0.8 + SimpleNoise(uv, 25.0) * 0.2;
                #endif
                float shaped = pow(max(noise, 0.0), _noise_strength2);
                float boundary = position + (shaped - 0.5) * _noise_strength;
                float cover = step(_progress, boundary);

                fixed4 color = _Color * IN.color;
                color.a *= cover;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }

    Fallback Off
}
