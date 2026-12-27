using UnityEngine;
using UnityEngine.UI;

// 전투 시작/종료 문구의 MaskImage에 붙여, 가운데에서 공간이 갈라지며 열리는 느낌을 만듭니다.
// 세로로 열리고 닫히는 높이는 BattleMapIntroText가 제어하고, 여기서는 두 가지만 맡습니다.
// 1) 켜질 때 가로 폭을 0에서 최대까지 벌립니다.
// 2) 찢어진 가장자리 밖으로 글자가 나오지 않게 RectMask2D 여백을 높이에 맞춥니다.
[DisallowMultipleComponent]
[RequireComponent(typeof(RectMask2D))]
public class BattleIntroSpaceOpen : MonoBehaviour
{
    [Tooltip("다 벌어졌을 때의 가로 폭입니다.")]
    [SerializeField, Min(0f)] private float openWidth = 2000f;
    [Tooltip("가로로 벌어지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float openDuration = 0.2f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Text Clip (높이 비율)")]
    [Tooltip("아래쪽 찢어진 가장자리가 차지하는 비율입니다.")]
    [SerializeField, Range(0f, 0.5f)] private float bottomEdge = 0.26f;
    [Tooltip("위쪽 찢어진 가장자리가 차지하는 비율입니다.")]
    [SerializeField, Range(0f, 0.5f)] private float topEdge = 0.29f;

    private RectTransform rect;
    private RectMask2D mask;
    private float elapsed;

    private void Awake()
    {
        rect = (RectTransform)transform;
        mask = GetComponent<RectMask2D>();
    }

    private void OnEnable()
    {
        elapsed = 0f;
        Apply();
    }

    // BattleMapIntroText의 코루틴이 이번 프레임 높이를 정한 뒤에 맞춥니다.
    private void LateUpdate()
    {
        elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        Apply();
    }

    private void Apply()
    {
        float t = openDuration <= 0f ? 1f : Mathf.Clamp01(elapsed / openDuration);
        float inverse = 1f - t;
        float width = openWidth * (1f - inverse * inverse * inverse);
        if (!Mathf.Approximately(rect.rect.width, width))
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);

        float height = rect.rect.height;
        Vector4 padding = new Vector4(0f, height * bottomEdge, 0f, height * topEdge);
        if (mask.padding != padding)
            mask.padding = padding;
    }
}
