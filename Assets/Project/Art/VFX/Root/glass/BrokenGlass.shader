// 깨진 유리 조각 느낌의 UI 셰이더입니다. (UI Image용)
// 이미지를 보로노이(불규칙 다각형) 조각으로 나누고, 조각마다 이미지가 살짝 어긋나 보이게 하며
// 조각 경계에 금(크랙)과 모서리 하이라이트, 조각 위를 지나가는 반짝임을 더합니다.
// 원본 이미지의 알파는 그대로 사용합니다. UI 마스크/스텐실/RectMask2D를 지원합니다.
Shader "UI/Broken Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Opacity ("투명도 (0 = 완전 투명, 1 = 불투명)", Range(0, 1)) = 1

        [Header(Shards)]
        _CellCount ("조각 수 (세로 기준, 0 = 조각 없음)", Range(0, 30)) = 6
        _Aspect ("가로/세로 비율 (조각 모양 보정)", Float) = 1
        _Seed ("랜덤 시드", Float) = 1
        _ShardOffset ("조각 어긋남", Range(0, 0.1)) = 0.012
        _ShardBrightness ("조각 밝기 차이", Range(0, 1)) = 0.22
        _ShardTint ("조각 틴트", Color) = (0.85, 0.95, 1, 1)
        _TintStrength ("틴트 세기", Range(0, 1)) = 0.3
        _MissingShards ("빠진 조각 비율", Range(0, 1)) = 0

        [Header(Cracks)]
        _CrackWidth ("금 두께", Range(0, 0.05)) = 0.003
        _CrackColor ("금 색 (알파 = 세기)", Color) = (0.04, 0.06, 0.09, 0.9)
        _EdgeHighlightWidth ("모서리 하이라이트 두께", Range(0, 0.1)) = 0.018
        _EdgeHighlightColor ("모서리 하이라이트 색 (알파 = 세기)", Color) = (0.9, 0.97, 1, 0.6)

        [Header(Glint)]
        _GlintColor ("반짝임 색", Color) = (1, 1, 1, 1)
        _GlintIntensity ("반짝임 세기", Range(0, 3)) = 0.7
        _GlintWidth ("반짝임 폭", Range(0.01, 1)) = 0.12
        [Enum(Angle, 0, Time, 1)] _GlintMode ("반짝임 방식 (Angle = 이미지 각도, Time = 시간 반복)", Float) = 0
        _GlintAngle ("반짝임 방향 각도", Range(0, 360)) = 35
        _GlintPosition ("반짝임 위치 (이미지가 가만히 있을 때)", Range(0, 1)) = 0.3
        _GlintRotationScale ("회전 민감도 (Angle 방식, 정수면 한 바퀴에 자연스럽게 이어짐)", Float) = 1
        _GlintTiltScale ("기울기 민감도 (Angle 방식)", Float) = 0.5
        _GlintSpeed ("반짝임 속도 (Time 방식, 0 = 멈춤)", Float) = 0.35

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
            Name "BrokenGlass"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _CellCount;
            float _Aspect;
            float _Seed;
            float _ShardOffset;
            float _ShardBrightness;
            fixed4 _ShardTint;
            float _TintStrength;
            float _MissingShards;

            float _CrackWidth;
            fixed4 _CrackColor;
            float _EdgeHighlightWidth;
            fixed4 _EdgeHighlightColor;

            fixed4 _GlintColor;
            float _GlintIntensity;
            float _GlintWidth;
            float _GlintSpeed;
            float _GlintAngle;
            float _GlintMode;
            float _GlintPosition;
            float _GlintRotationScale;
            float _GlintTiltScale;
            float _Opacity;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float2 Hash2(float2 p)
            {
                p += _Seed * 17.31;
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float3 Hash3(float2 p)
            {
                p += _Seed * 17.31;
                float3 q = float3(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)), dot(p, float2(419.2, 371.9)));
                return frac(sin(q) * 43758.5453);
            }

            // 보로노이: 가장 가까운 조각의 ID와, 조각 경계까지의 거리(조각 단위)를 구합니다.
            void Voronoi(float2 p, out float2 cellId, out float edgeDistance)
            {
                float2 n = floor(p);
                float2 f = frac(p);

                float2 nearestCell = 0;
                float2 nearestOffset = 0;
                float nearestDistance = 8.0;

                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 o = Hash2(n + g);
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < nearestDistance)
                    {
                        nearestDistance = d;
                        nearestOffset = r;
                        nearestCell = n + g;
                    }
                }

                edgeDistance = 8.0;
                for (int j2 = -2; j2 <= 2; j2++)
                for (int i2 = -2; i2 <= 2; i2++)
                {
                    float2 g = float2(i2, j2);
                    float2 o = Hash2(n + g);
                    float2 r = g + o - f;
                    float2 diff = r - nearestOffset;
                    if (dot(diff, diff) > 0.00001)
                        edgeDistance = min(edgeDistance, dot(0.5 * (nearestOffset + r), normalize(diff)));
                }

                cellId = nearestCell;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                // 조각 수가 0이면 조각·금·어긋남 없이 원본 이미지 한 장으로 그립니다. (반짝임은 그대로)
                bool hasShards = _CellCount >= 0.5;
                float cells = max(_CellCount, 0.5);
                float2 p = uv * float2(cells * max(_Aspect, 0.01), cells);

                float2 cellId = 0;
                float edge = 8.0;
                float3 rnd = float3(0.5, 0.5, 0.5);
                if (hasShards)
                {
                    Voronoi(p, cellId, edge);
                    rnd = Hash3(cellId);
                }

                // 조각마다 이미지가 살짝 다른 방향으로 밀려 보이게 합니다. (깨진 거울처럼 어긋남)
                float2 shardUv = uv + (rnd.xy * 2.0 - 1.0) * _ShardOffset;
                fixed4 shardColor = tex2D(_MainTex, shardUv) + _TextureSampleAdd;
                fixed baseAlpha = (tex2D(_MainTex, uv) + _TextureSampleAdd).a;

                fixed4 color = shardColor * IN.color;
                color.a = baseAlpha * IN.color.a;

                // 조각마다 밝기와 틴트가 조금씩 다릅니다.
                color.rgb *= 1.0 + (rnd.z * 2.0 - 1.0) * _ShardBrightness;
                color.rgb = lerp(color.rgb, color.rgb * _ShardTint.rgb, _TintStrength * (0.5 + 0.5 * rnd.y));

                // 경계 거리(조각 단위)를 UV 단위로 바꿔 금과 하이라이트 두께를 이미지 크기와 무관하게 맞춥니다.
                float edgeUv = hasShards ? edge / cells : 8.0;
                float aa = max(fwidth(edgeUv), 0.0001);
                float crack = 1.0 - smoothstep(_CrackWidth, _CrackWidth + aa, edgeUv);
                float highlight = (1.0 - smoothstep(_CrackWidth, _CrackWidth + _EdgeHighlightWidth + aa, edgeUv)) * (1.0 - crack);
                highlight *= highlight;

                color.rgb += _EdgeHighlightColor.rgb * highlight * _EdgeHighlightColor.a * (0.35 + 0.65 * rnd.x);
                color.rgb = lerp(color.rgb, _CrackColor.rgb, crack * _CrackColor.a);

                // 빛줄기가 조각 위를 훑고 지나가며 조각마다 위상이 다르게 반짝입니다.
                float angle = radians(_GlintAngle);
                float2 dir = float2(cos(angle), sin(angle));
                float coord = dot(uv, dir) + rnd.y * 0.35 + _GlintPosition;

                // Angle 방식: 화면에 그려진 이미지의 방향(회전)과 찌그러짐(기울기)을 UV 변화량으로 읽어 빛줄기 위치를 정합니다.
                // 이미지가 가만히 있으면 빛줄기도 멈춰 있고, 돌리거나 기울이면 이미지 위를 지나갑니다.
                float2 uvAxisX = float2(ddx(uv.x), ddy(uv.x));
                float2 uvAxisY = float2(ddx(uv.y), ddy(uv.y));
                float rotationTurns = atan2(uvAxisX.y, uvAxisX.x) / 6.2831853;
                float tilt = log2(max(length(uvAxisX), 1e-6) / max(length(uvAxisY), 1e-6));
                float angleShift = rotationTurns * _GlintRotationScale + tilt * _GlintTiltScale;
                float timeShift = _Time.y * _GlintSpeed;
                float shift = _GlintMode > 0.5 ? timeShift : angleShift;
                float band = abs(frac(coord - shift) - 0.5);
                float glint = saturate(1.0 - band / max(_GlintWidth * 0.5, 0.0001));
                glint *= glint;
                color.rgb += _GlintColor.rgb * glint * _GlintIntensity * (0.3 + 0.7 * rnd.x) * (1.0 - crack);

                // 빠진 조각: 이 비율만큼의 조각을 비웁니다.
                if (hasShards)
                    color.a *= step(_MissingShards, rnd.z);

                color.a *= saturate(_Opacity);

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

    Fallback "UI/Default"
}
