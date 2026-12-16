// 눈 깜빡임(눈꺼풀) 전체 화면 효과 셰이더입니다.
// EyeBlinkRendererFeature가 EyeBlinkEffect 컴포넌트가 붙은 카메라에만 적용합니다.
// URP Universal Renderer(3D)와 2D Renderer 모두에서 사용합니다.
Shader "Hidden/EyeBlink"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "EyeBlink"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Closure;    // 0 = 완전히 열림, 1 = 완전히 감김
            float _Curvature;  // 눈꺼풀이 둥근 정도
            float _Softness;   // 경계 부드러움
            float4 _LidColor;  // 눈꺼풀 색 (알파 = 덮는 세기)

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float x = uv.x * 2.0 - 1.0;
                float y = uv.y * 2.0 - 1.0;
                float closure = saturate(_Closure);
                float soft = max(_Softness, 0.0001);
                float curvature = max(_Curvature, 0.0);

                // 가운데가 가장 넓고 가장자리로 갈수록 좁아지는 눈 모양의 열린 영역입니다.
                // 0이면 화면 전체가 열리고, 1이면 가운데까지 완전히 덮입니다.
                float aperture = (1.0 - closure) * (1.0 + curvature + 2.0 * soft)
                               - curvature * x * x
                               - closure * 2.0 * soft;

                float lid = smoothstep(aperture - soft, aperture + soft, abs(y));
                return lerp(scene, half4(_LidColor.rgb, scene.a), lid * saturate(_LidColor.a));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
