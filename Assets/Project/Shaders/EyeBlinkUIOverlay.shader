// UI 캔버스에서 그리는 눈꺼풀 셰이더입니다. (EyeBlinkUIOverlay가 사용)
// Hidden/EyeBlink와 같은 모양 계산을 쓰며, 눈꺼풀 부분만 알파로 그려 아래 UI를 덮습니다.
Shader "UI/EyeBlinkOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Closure ("Closure", Range(0, 1)) = 0
        _Curvature ("Curvature", Range(0, 1.5)) = 0.35
        _Softness ("Softness", Range(0.001, 0.5)) = 0.05
        _LidColor ("Lid Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "EyeBlinkOverlay"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _Closure;
            float _Curvature;
            float _Softness;
            float4 _LidColor;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float x = i.uv.x * 2.0 - 1.0;
                float y = i.uv.y * 2.0 - 1.0;
                float closure = saturate(_Closure);
                float soft = max(_Softness, 0.0001);
                float curvature = max(_Curvature, 0.0);

                float aperture = (1.0 - closure) * (1.0 + curvature + 2.0 * soft)
                               - curvature * x * x
                               - closure * 2.0 * soft;

                float lid = smoothstep(aperture - soft, aperture + soft, abs(y));
                return fixed4(_LidColor.rgb, lid * saturate(_LidColor.a));
            }
            ENDCG
        }
    }

    Fallback Off
}
