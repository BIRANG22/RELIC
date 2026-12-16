using UnityEngine;

/// <summary>
/// 이 오브젝트가 켜질 때마다 눈 깜빡임("감았다 뜨기")을 한 번 재생합니다.
/// 예: Skill_panel/Skill_content에 붙이면 스킬 패널이 열릴 때 깜빡입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class EyeBlinkOnEnable : MonoBehaviour
{
    [Tooltip("재생할 눈 깜빡임 효과입니다. 비어 있으면 Main Camera의 EyeBlinkEffect를 찾습니다.")]
    public EyeBlinkEffect target;

    [Tooltip("켜진 뒤 눈을 감기 시작할 때까지의 지연 시간(초, 실제 시간)입니다.")]
    [Min(0f)] public float delay = 0f;

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        EyeBlinkEffect effect = target != null ? target : EyeBlinkEffect.FindDefault();
        if (effect != null)
            effect.PlayBlink(delay);
    }
}
