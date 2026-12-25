using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 기억(스킬) 슬롯이 사용 가능한 상태일 때만 불꽃 스프라이트 애니메이션을 보여줍니다.
/// 사용 가능 여부는 BattleCharacterPanelUI가 SetReady로 전달합니다.
/// </summary>
[RequireComponent(typeof(Image), typeof(Animator))]
public class SkillReadyFlame : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("불꽃이 나타나는 시간(초)")]
    private float fadeInDuration = 0.2f;
    [SerializeField, Min(0f), Tooltip("불꽃이 사라지는 시간(초)")]
    private float fadeOutDuration = 0.15f;

    private Image image;
    private Animator animator;
    private bool ready;
    private float alpha;

    public bool IsReady => ready;

    private void Awake()
    {
        EnsureReferences();
        Apply();
    }

    private void OnDisable()
    {
        // 패널이 꺼지면 페이드를 이어가지 않고 목표 상태로 맞춥니다.
        alpha = ready ? 1f : 0f;
        EnsureReferences();
        Apply();
    }

    public void SetReady(bool value)
    {
        if (ready == value)
            return;

        ready = value;
        EnsureReferences();

        if (!isActiveAndEnabled)
            alpha = ready ? 1f : 0f;

        Apply();
    }

    private void Update()
    {
        float target = ready ? 1f : 0f;
        if (Mathf.Approximately(alpha, target))
            return;

        float duration = ready ? fadeInDuration : fadeOutDuration;
        alpha = duration <= 0f
            ? target
            : Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime / duration);
        Apply();
    }

    private void EnsureReferences()
    {
        if (image == null) image = GetComponent<Image>();
        if (animator == null) animator = GetComponent<Animator>();
    }

    private void Apply()
    {
        bool visible = ready || alpha > 0f;
        image.enabled = visible;
        animator.enabled = visible;

        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}
