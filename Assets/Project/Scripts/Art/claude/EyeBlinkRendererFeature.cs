using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 눈 깜빡임(눈꺼풀) 전체 화면 효과입니다. (URP 17, Render Graph)
/// Universal Renderer(3D)와 2D Renderer 모두의 Renderer Features에 추가해서 사용할 수 있습니다.
/// EyeBlinkEffect 컴포넌트가 붙어 있고 Closure가 0보다 큰 카메라에서만 실행되므로,
/// 다른 카메라(레이어 렌더 카메라, Scene 뷰 등)에는 영향을 주지 않습니다.
/// </summary>
public sealed class EyeBlinkRendererFeature : ScriptableRendererFeature
{
    [Tooltip("눈 깜빡임 셰이더(Hidden/EyeBlink)입니다. 비어 있으면 이름으로 찾습니다.")]
    [SerializeField] private Shader shader;

    [Tooltip("효과를 그리는 시점입니다. 기본값은 후처리 이후(화면 최종 직전)입니다.")]
    [SerializeField] private RenderPassEvent passEvent = RenderPassEvent.AfterRenderingPostProcessing;

    private Material material;
    private EyeBlinkPass pass;

    public override void Create()
    {
        if (shader == null)
            shader = Shader.Find("Hidden/EyeBlink");

        pass = new EyeBlinkPass { renderPassEvent = passEvent };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType == CameraType.Preview ||
            renderingData.cameraData.cameraType == CameraType.Reflection)
        {
            return;
        }

        EyeBlinkEffect effect = EyeBlinkEffect.Find(renderingData.cameraData.camera);
        if (effect == null || !effect.IsVisible)
            return;

        if (material == null)
        {
            if (shader == null)
                return;
            material = CoreUtils.CreateEngineMaterial(shader);
        }

        pass.renderPassEvent = passEvent;
        pass.Setup(material, effect);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
    }

    private sealed class EyeBlinkPass : ScriptableRenderPass
    {
        private static readonly int ClosureId = Shader.PropertyToID("_Closure");
        private static readonly int CurvatureId = Shader.PropertyToID("_Curvature");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int LidColorId = Shader.PropertyToID("_LidColor");

        private readonly MaterialPropertyBlock propertyBlock = new();
        private Material material;

        public EyeBlinkPass()
        {
            // 화면 색을 읽고 다시 써야 하므로 중간 텍스처가 필요합니다.
            requiresIntermediateTexture = true;
        }

        public void Setup(Material blinkMaterial, EyeBlinkEffect effect)
        {
            material = blinkMaterial;
            propertyBlock.Clear();
            propertyBlock.SetFloat(ClosureId, effect.closure);
            propertyBlock.SetFloat(CurvatureId, effect.curvature);
            propertyBlock.SetFloat(SoftnessId, effect.softness);
            propertyBlock.SetColor(LidColorId, effect.lidColor);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
                return;

            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            if (resourceData.isActiveTargetBackBuffer)
                return;

            TextureHandle source = resourceData.activeColorTexture;
            if (!source.IsValid())
                return;

            TextureDesc desc = renderGraph.GetTextureDesc(source);
            desc.name = "_EyeBlinkColor";
            desc.clearBuffer = false;
            TextureHandle destination = renderGraph.CreateTexture(desc);

            RenderGraphUtils.BlitMaterialParameters parameters =
                new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
            parameters.propertyBlock = propertyBlock;
            renderGraph.AddBlitPass(parameters, "Eye Blink");

            // 이후 단계(화면 출력)가 효과가 적용된 텍스처를 쓰도록 바꿉니다.
            resourceData.cameraColor = destination;
        }
    }
}
