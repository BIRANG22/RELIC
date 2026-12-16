using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 맨 위 UI 캔버스에서 눈꺼풀을 그려, Screen Space - Overlay UI까지 함께 덮습니다.
/// 모양과 감긴 정도는 연결된 EyeBlinkEffect(비어 있으면 Main Camera의 효과) 값을 그대로 따릅니다.
/// 정렬 순서가 가장 높은 Overlay 캔버스 아래의 전체 화면 RawImage에 붙여 사용합니다.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(RawImage))]
public sealed class EyeBlinkUIOverlay : MonoBehaviour, IMaterialModifier
{
    private static readonly int ClosureId = Shader.PropertyToID("_Closure");
    private static readonly int CurvatureId = Shader.PropertyToID("_Curvature");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    private static readonly int LidColorId = Shader.PropertyToID("_LidColor");

    [Tooltip("따라갈 눈 깜빡임 효과입니다. 비어 있으면 Main Camera의 EyeBlinkEffect를 찾습니다.")]
    public EyeBlinkEffect source;

    [Tooltip("UI 눈꺼풀 셰이더(UI/EyeBlinkOverlay)입니다. 비어 있으면 이름으로 찾습니다.")]
    [SerializeField] private Shader shader;

    private RawImage image;
    private Material material;

    private void OnEnable()
    {
        image = GetComponent<RawImage>();
        image.raycastTarget = false;
        image.color = Color.white;
        EnsureMaterial();
        Refresh();
    }

    private void OnDisable()
    {
        if (image != null)
            image.SetMaterialDirty();

        if (material != null)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
            material = null;
        }
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (image == null)
            return;

        EyeBlinkEffect effect = source != null ? source : EyeBlinkEffect.FindDefault();
        bool visible = effect != null && effect.IsVisible && EnsureMaterial();

        if (image.enabled != visible)
            image.enabled = visible;

        if (!visible)
            return;

        material.SetFloat(ClosureId, effect.closure);
        material.SetFloat(CurvatureId, effect.curvature);
        material.SetFloat(SoftnessId, effect.softness);
        material.SetColor(LidColorId, effect.lidColor);
    }

    private bool EnsureMaterial()
    {
        if (material != null)
            return true;

        if (shader == null)
            shader = Shader.Find("UI/EyeBlinkOverlay");
        if (shader == null)
            return false;

        material = new Material(shader) { name = "EyeBlinkOverlay (Instance)", hideFlags = HideFlags.HideAndDontSave };
        if (image != null)
            image.SetMaterialDirty();
        return true;
    }

    // 직렬화되는 RawImage.material은 건드리지 않고, 그릴 때만 눈꺼풀 머티리얼로 바꿉니다.
    public Material GetModifiedMaterial(Material baseMaterial)
    {
        return material != null ? material : baseMaterial;
    }
}
