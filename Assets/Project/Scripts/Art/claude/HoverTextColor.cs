using TMPro;
using UnityEngine;

// 호버 표시 오브젝트(예: 버튼의 line)가 켜져 있는 동안 글자색을 호버 색으로 바꿉니다.
// 마우스, 컨트롤러, 확인창 강조를 HoverClickObjectToggle이 이미 구분하므로 그 결과만 따라갑니다.
[DisallowMultipleComponent]
public class HoverTextColor : MonoBehaviour
{
    [Tooltip("색을 바꿀 글자입니다.")]
    [SerializeField] private TMP_Text targetText;
    [Tooltip("호버할 때 켜지는 오브젝트입니다. 켜져 있으면 호버 색을 씁니다.")]
    [SerializeField] private GameObject hoverObject;
    [Tooltip("평소 글자색입니다.")]
    [SerializeField] private Color normalColor = new Color32(0x8E, 0x8E, 0x8E, 0xFF);
    [Tooltip("호버 글자색입니다.")]
    [SerializeField] private Color hoverColor = Color.white;
    [Tooltip("색이 바뀌는 시간(초)입니다. 0이면 바로 바뀝니다.")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.1f;

    private float blend;

    private void OnEnable()
    {
        blend = 0f;
        Apply();
    }

    private void OnDisable()
    {
        blend = 0f;
        Apply();
    }

    private void LateUpdate()
    {
        float goal = hoverObject != null && hoverObject.activeInHierarchy ? 1f : 0f;
        if (blend == goal) return;

        blend = fadeDuration <= 0f
            ? goal
            : Mathf.MoveTowards(blend, goal, Time.unscaledDeltaTime / fadeDuration);
        Apply();
    }

    private void Apply()
    {
        if (targetText != null) targetText.color = Color.Lerp(normalColor, hoverColor, blend);
    }
}
