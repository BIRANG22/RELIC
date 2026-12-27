using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 버튼에 마우스를 올리면 대상들을 지정한 각도만큼 돌리고, 떼면 원래 각도로 되돌립니다.
// 패드에서는 턴 종료 홀드(X 홀드) 진행도에 맞춰 0 → angle까지 돌아가고, 홀드를 떼면 되돌아옵니다.
// (EndButton의 Line / Back / Gear 회전 연출용)
[DisallowMultipleComponent]
public class ButtonHoverRotate : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Tooltip("회전시킬 대상입니다. 각자 원래 각도를 기준으로 돕니다.")]
    [SerializeField] private RectTransform[] targets = new RectTransform[0];

    [Tooltip("최대로 돌아가는 각도(도)입니다.")]
    [SerializeField] private float angle = 30f;

    [Tooltip("돌아가거나(호버) 되돌아오는 데 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float duration = 0.5f;

    [Tooltip("켜면 시계 방향, 끄면 반시계 방향으로 돕니다.")]
    [SerializeField] private bool clockwise = true;

    [Tooltip("패드 턴 종료 홀드 진행도에 맞춰 돌립니다.")]
    [SerializeField] private bool followGamepadEndTurnHold = true;

    [Tooltip("패드 홀드 게이지 이미지입니다. 연결하면 채워진 만큼 돌아갑니다. (비워 두면 사용 안 함)")]
    [SerializeField] private Image gamepadHoldFill;

    private Button button;
    private GamepadBattleNavigation battleNavigation;
    private float[] baseAngles;
    private float progress;
    private bool hovered;

    private void Awake()
    {
        button = GetComponent<Button>();
        CaptureBaseAngles();
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;

    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    private void OnDisable()
    {
        hovered = false;
        progress = 0f;
        Apply();
    }

    private void Update()
    {
        if (baseAngles == null || baseAngles.Length != targets.Length)
            CaptureBaseAngles();

        bool interactable = button == null || button.IsInteractable();

        float holdProgress = 0f;
        if (followGamepadEndTurnHold && GamepadNavigationRouter.UsingGamepad)
        {
            if (battleNavigation == null)
                battleNavigation = FindFirstObjectByType<GamepadBattleNavigation>();
            if (battleNavigation != null)
                holdProgress = battleNavigation.EndTurnHoldProgress;
        }

        if (gamepadHoldFill != null && GamepadNavigationRouter.UsingGamepad)
            holdProgress = Mathf.Max(holdProgress, gamepadHoldFill.fillAmount);

        if (holdProgress > 0f)
        {
            // 홀드 중에는 진행도를 그대로 따라갑니다. (홀드가 다 차면 최대 각도)
            progress = holdProgress;
        }
        else
        {
            float target = hovered && interactable ? 1f : 0f;
            progress = Mathf.MoveTowards(progress, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
        }

        Apply();
    }

    private void Apply()
    {
        if (targets == null || baseAngles == null)
            return;

        float eased = Mathf.SmoothStep(0f, 1f, progress);
        float offset = (clockwise ? -angle : angle) * eased;
        for (int i = 0; i < targets.Length && i < baseAngles.Length; i++)
        {
            RectTransform target = targets[i];
            if (target == null)
                continue;
            Vector3 euler = target.localEulerAngles;
            target.localEulerAngles = new Vector3(euler.x, euler.y, baseAngles[i] + offset);
        }
    }

    private void CaptureBaseAngles()
    {
        if (targets == null)
            targets = new RectTransform[0];
        baseAngles = new float[targets.Length];
        for (int i = 0; i < targets.Length; i++)
            baseAngles[i] = targets[i] != null ? targets[i].localEulerAngles.z : 0f;
    }
}
