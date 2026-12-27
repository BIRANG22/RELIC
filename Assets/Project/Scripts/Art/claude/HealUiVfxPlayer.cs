using UnityEngine;

/// <summary>
/// 휴식방 Heal 오브젝트가 켜질 때 힐 파티클을 렌더 텍스처로 찍어 UI에 보여 줍니다.
/// Screen Space - Overlay 캔버스에서는 일반 파티클이 그려지지 않고,
/// 이펙트의 셰이더가 UI용이 아니라 UIParticle도 쓸 수 없어서 이 방식을 사용합니다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class HealUiVfxPlayer : MonoBehaviour
{
    private const string ProxyObjectName = "HealVfxProxy";
    private const string RendererRootName = "__HealUiVfxRenderer";

    [Tooltip("재생할 파티클 루트입니다. Heal의 자식 이펙트를 연결하세요.")]
    [SerializeField] private GameObject vfxRoot;

    [Header("화면 표시 (캔버스 기준)")]
    [SerializeField] private Vector2 displaySize = new Vector2(800f, 800f);
    [Tooltip("RestRoomController가 실행 중 Heal의 Y를 0으로 고정하므로, 높이는 여기서 정합니다.")]
    [SerializeField] private Vector2 displayPosition = new Vector2(0f, 360f);

    [Header("렌더 텍스처")]
    [SerializeField, Min(64)] private int textureSize = 1024;
    [Tooltip("값이 작을수록 이펙트가 크게 보입니다.")]
    [SerializeField, Min(0.01f)] private float cameraSize = 6f;

    private LobbyUiVfxRenderTextureProxy proxy;

    private void OnEnable()
    {
        if (vfxRoot == null)
        {
            Debug.LogWarning("[HealUiVfxPlayer] vfxRoot가 연결되지 않았습니다.", this);
            return;
        }

        if (proxy == null)
            proxy = gameObject.AddComponent<LobbyUiVfxRenderTextureProxy>();

        proxy.Configure(
            vfxRoot,
            ProxyObjectName,
            RendererRootName,
            textureSize,
            textureSize,
            cameraSize,
            displaySize,
            displayPosition,
            Vector3.zero,
            null);
        proxy.Show();
    }

    private void OnDisable()
    {
        if (proxy != null)
            proxy.Hide();
    }
}
