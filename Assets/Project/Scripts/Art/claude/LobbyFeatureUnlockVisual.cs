using UnityEngine;

/// <summary>
/// 로비 기능의 해금 상태에 따라 월드 오브젝트의 모습을 바꿉니다.
/// 치트로 임시 해금했을 때도 같은 기준(LobbyFeatureLocks)을 따릅니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyFeatureUnlockVisual : MonoBehaviour
{
    [Tooltip("해금 여부를 따를 로비 기능입니다.")]
    [SerializeField] private LobbyFeature feature;

    [Header("그림 교체")]
    [Tooltip("해금 전후로 그림을 바꿀 SpriteRenderer입니다.")]
    [SerializeField] private SpriteRenderer target;
    [Tooltip("해금 전 그림입니다. 비워 두면 그림을 바꾸지 않습니다.")]
    [SerializeField] private Sprite lockedSprite;
    [Tooltip("해금 후 그림입니다. 비워 두면 그림을 바꾸지 않습니다.")]
    [SerializeField] private Sprite unlockedSprite;

    [Header("해금 후에만 보이는 것")]
    [SerializeField] private SpriteRenderer[] unlockedOnly = new SpriteRenderer[0];
    [Tooltip("로비에 있는 동안 해금되었을 때 서서히 나타나는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float appearDuration = 0.8f;

    private float[] baseAlphas;
    private bool applied;
    private bool unlocked;
    private float appearElapsed;

    private void Awake()
    {
        baseAlphas = new float[unlockedOnly.Length];
        for (int i = 0; i < unlockedOnly.Length; i++)
            baseAlphas[i] = unlockedOnly[i] != null ? unlockedOnly[i].color.a : 1f;
    }

    private void OnEnable()
    {
        applied = false;
        Refresh();
    }

    private void Update()
    {
        Refresh();

        if (!unlocked || appearElapsed >= appearDuration)
            return;

        appearElapsed += Time.unscaledDeltaTime;
        SetAlpha(Mathf.SmoothStep(0f, 1f, appearElapsed / appearDuration));
    }

    /// <summary>서서히 나타나는 과정 없이 현재 해금 상태를 바로 반영합니다.</summary>
    public void ApplyImmediately()
    {
        applied = false;
        Refresh();
    }

    private void Refresh()
    {
        // 해금 연출을 보여 주기 전까지는 잠긴 모습을 유지합니다.
        bool nowUnlocked = LobbyFeatureLocks.IsUnlocked(feature) && !LobbyUnlockCinematic.IsRevealPending(feature);
        if (applied && nowUnlocked == unlocked)
            return;

        // 로비에 들어올 때는 바로 보이고, 보고 있는 동안 해금되면 서서히 나타납니다.
        bool fadeIn = applied && nowUnlocked && appearDuration > 0f;
        applied = true;
        unlocked = nowUnlocked;
        appearElapsed = fadeIn ? 0f : appearDuration;

        Sprite sprite = unlocked ? unlockedSprite : lockedSprite;
        if (target != null && sprite != null)
            target.sprite = sprite;

        for (int i = 0; i < unlockedOnly.Length; i++)
            if (unlockedOnly[i] != null)
                unlockedOnly[i].enabled = unlocked;

        SetAlpha(fadeIn ? 0f : 1f);
    }

    private void SetAlpha(float ratio)
    {
        for (int i = 0; i < unlockedOnly.Length; i++)
        {
            if (unlockedOnly[i] == null)
                continue;

            Color color = unlockedOnly[i].color;
            color.a = baseAlphas[i] * ratio;
            unlockedOnly[i].color = color;
        }
    }
}
