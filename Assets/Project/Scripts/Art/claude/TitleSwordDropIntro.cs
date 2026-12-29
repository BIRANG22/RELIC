using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

// 타이틀 화면이 나타나면 검(dustium_mark)이 오른쪽 위에서 날아와 제자리에 내리꽂히는 연출입니다.
// 꽂히는 순간 글자 로고(dustium_logo, dustium_front)가 짧게 흔들립니다.
// 로고(자식 이미지)를 누르면 검이 다시 꽂힙니다. 패드는 오른쪽 스틱 포인터로 누릅니다.
// 최종 위치는 씬에 배치된 위치를 그대로 사용합니다.
[DisallowMultipleComponent]
public sealed class TitleSwordDropIntro : MonoBehaviour, IPointerClickHandler
{
    [Header("대상")]
    [Tooltip("내리꽂힐 검 이미지입니다.")]
    [SerializeField] private RectTransform sword;
    [Tooltip("검이 꽂힐 때 흔들릴 이미지들입니다.")]
    [SerializeField] private RectTransform[] shakeTargets = new RectTransform[0];

    [Header("낙하")]
    [Tooltip("최종 위치 기준 시작 위치입니다. 화면 밖이 되도록 충분히 크게 둡니다.")]
    [SerializeField] private Vector2 startOffset = new Vector2(540f, 720f);
    [Tooltip("타이틀이 나타난 뒤 검이 떨어지기 시작할 때까지의 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float startDelay = 0.8f;
    [Tooltip("떨어지는 시간(초)입니다. 짧을수록 빠릅니다.")]
    [SerializeField, Min(0.01f)] private float dropDuration = 0.2f;
    [Tooltip("가속 정도입니다. 클수록 끝에서 더 빨라집니다.")]
    [SerializeField, Range(1f, 5f)] private float acceleration = 2f;

    [Header("글자 흔들림")]
    [Tooltip("흔들리는 거리입니다. 0이면 흔들리지 않습니다.")]
    [SerializeField, Min(0f)] private float shakeDistance = 8f;
    [SerializeField, Min(0.01f)] private float shakeDuration = 0.25f;
    [Tooltip("흔들리는 동안 왕복하는 횟수입니다.")]
    [SerializeField, Min(0f)] private float shakeCount = 3f;

    // 씬 로드 직후의 긴 프레임 때문에 연출이 건너뛰어지지 않도록 한 프레임의 최대 시간을 제한합니다.
    private const float MaxFrameTime = 1f / 30f;
    // 화면 전환이 끝나지 않더라도 검이 계속 숨어 있지 않도록 하는 안전 시간입니다.
    private const float MaxTransitionWait = 10f;

    private Vector2 swordRest;
    private Vector2[] shakeRests;
    private bool isPlaying;

    private void Awake()
    {
        if (sword != null)
            swordRest = sword.anchoredPosition;

        if (shakeTargets == null)
            shakeTargets = new RectTransform[0];
        shakeRests = new Vector2[shakeTargets.Length];
        for (int i = 0; i < shakeTargets.Length; i++)
            if (shakeTargets[i] != null)
                shakeRests[i] = shakeTargets[i].anchoredPosition;
    }

    private void OnEnable()
    {
        if (sword == null)
            return;

        Play(true);
    }

    // 자식 로고 이미지가 받은 클릭이 여기로 올라옵니다. 꽂히는 중에는 무시합니다.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (sword == null || isPlaying || eventData.button != PointerEventData.InputButton.Left)
            return;

        Play(false);
    }

    private void Play(bool isIntro)
    {
        isPlaying = true;
        sword.anchoredPosition = swordRest + startOffset;
        StartCoroutine(PlayRoutine(isIntro));
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        isPlaying = false;
        RestoreAll();
    }

    private IEnumerator PlayRoutine(bool isIntro)
    {
        if (isIntro)
        {
            // 다른 씬에서 돌아올 때는 전환 화면이 걷힌 뒤에 시작합니다.
            float waited = 0f;
            while (waited < MaxTransitionWait && IsCoveredByTransition())
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            for (float t = 0f; t < startDelay; t += FrameTime())
                yield return null;
        }

        Vector2 from = swordRest + startOffset;
        for (float t = 0f; t < dropDuration; t += FrameTime())
        {
            float eased = Mathf.Pow(t / dropDuration, acceleration);
            sword.anchoredPosition = Vector2.LerpUnclamped(from, swordRest, eased);
            yield return null;
        }

        // 제자리에 닿는 순간 그대로 멈춥니다.
        sword.anchoredPosition = swordRest;

        Vector2 direction = -startOffset.normalized;
        for (float t = 0f; t < shakeDuration; t += FrameTime())
        {
            float progress = Mathf.Clamp01(t / shakeDuration);
            float fade = (1f - progress) * (1f - progress);
            float wave = Mathf.Cos(progress * shakeCount * 2f * Mathf.PI);
            ApplyShake(direction * (shakeDistance * fade * wave));
            yield return null;
        }

        RestoreAll();
        isPlaying = false;
    }

    private static bool IsCoveredByTransition()
    {
        CanvasMaterialSceneTransition transition = CanvasMaterialSceneTransition.Instance;
        return transition != null && transition.IsTransitionRootActive;
    }

    private static float FrameTime() => Mathf.Min(Time.unscaledDeltaTime, MaxFrameTime);

    private void ApplyShake(Vector2 offset)
    {
        for (int i = 0; i < shakeTargets.Length; i++)
            if (shakeTargets[i] != null)
                shakeTargets[i].anchoredPosition = shakeRests[i] + offset;
    }

    private void RestoreAll()
    {
        if (sword != null)
            sword.anchoredPosition = swordRest;
        ApplyShake(Vector2.zero);
    }
}
