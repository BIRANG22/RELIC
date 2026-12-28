using TMPro;
using UnityEngine.Localization.Components;
using UnityEngine;
using UnityEngine.UI;

public class BattleWarningUI : MonoBehaviour
{
    public static BattleWarningUI Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private RectTransform moveTarget;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private GameObject lineObject;

    [Header("Timing")]
    private const float DefaultShowDuration = 1.2f;
    [SerializeField] private float showDuration = DefaultShowDuration;
    [SerializeField] private float fadeInTime = 0.08f;
    [SerializeField] private float fadeOutTime = 0.25f;

    [Header("Motion")]
    [SerializeField] private bool useMoveEffect = true;
    [SerializeField] private Vector2 startOffset = new Vector2(0f, -20f);
    [SerializeField] private Vector2 endOffset = Vector2.zero;

    [Header("Scale")]
    [SerializeField] private bool useScalePop = true;
    [SerializeField] private Vector3 startScale = new Vector3(0.92f, 0.92f, 1f);
    [SerializeField] private Vector3 endScale = Vector3.one;

    [Header("Color")]
    [SerializeField] private Color normalBackgroundColor = new Color(0f, 0f, 0f, 0.75f);
    [SerializeField] private Color warningTextColor = Color.white;

    [Header("Sort Order")]
    [SerializeField] private bool forceTopSorting = true;
    [SerializeField] private int topSortingOrder = 30000;
    [SerializeField] private bool setAsLastSiblingOnShow = true;

    [Header("Object Toggle")]
    [Tooltip("BattleWarningUI 루트는 항상 켜둔 상태로 유지하고, 배경 이미지와 텍스트만 켜고 끕니다.")]
    [SerializeField] private bool keepRootObjectActive = true;

    private Canvas sortingCanvas;
    private GraphicRaycaster sortingRaycaster;
    private Vector2 baseAnchoredPosition;
    private float timer;
    private bool isShowing;
    private bool hasBaseAnchoredPosition;

    private void Awake()
    {
        Instance = this;
        EnsureReferences();
        EnsureTopSorting();
        CaptureBasePositionIfNeeded();
        InitializeHiddenVisualState();
    }

    private void Start()
    {
        // 비활성 오브젝트에서 첫 Show()로 Awake가 실행된 경우에는
        // 이미 시작된 표시 요청을 다시 숨기지 않습니다.
        if (!isShowing && !keepRootObjectActive)
            gameObject.SetActive(false);
    }

    private void InitializeHiddenVisualState()
    {
        isShowing = false;
        timer = 0f;

        SetAlpha(0f);

        if (moveTarget != null)
        {
            moveTarget.anchoredPosition = baseAnchoredPosition + endOffset;

            if (useScalePop)
                moveTarget.localScale = endScale;
        }

        SetWarningChildrenActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable()
    {
        Instance = this;
        EnsureReferences();
        EnsureTopSorting();
        CaptureBasePositionIfNeeded();
    }

    public static void ShowMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (SettingWarningUI.ShowMessage(message, DefaultShowDuration))
            return;

        ShowFallback(message);
    }

    // 경고가 아닌 안내 문구를 경고음 없이 표시합니다.
    public static void ShowNotice(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (SettingWarningUI.ShowNotice(message, DefaultShowDuration))
            return;

        ShowFallback(message);
    }

    private static void ShowFallback(string message)
    {
        BattleWarningUI warningUI = Instance;

        if (warningUI == null)
            warningUI = FindFirstObjectByType<BattleWarningUI>(FindObjectsInactive.Include);

        if (warningUI != null)
        {
            warningUI.EnsureReferences();
            warningUI.Show(message);
        }
        else
        {
            Debug.LogWarning($"[BattleWarningUI] {message}");
        }
    }

    public void Show(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        EnsureReferences();
        CaptureBasePositionIfNeeded();
        BringToFront();
        SetWarningChildrenActive(true);

        if (moveTarget != null)
            moveTarget.anchoredPosition = baseAnchoredPosition + endOffset;

        if (messageText != null)
        {
            messageText.text = message;
            messageText.color = warningTextColor;
        }

        if (backgroundImage != null)
            backgroundImage.color = normalBackgroundColor;

        timer = 0f;
        isShowing = true;

        SetAlpha(0f);

        if (moveTarget != null)
        {
            if (useMoveEffect)
                moveTarget.anchoredPosition = baseAnchoredPosition + startOffset;

            if (useScalePop)
                moveTarget.localScale = startScale;
        }
    }

    public void HideImmediate()
    {
        EnsureReferences();

        isShowing = false;
        timer = 0f;

        SetAlpha(0f);

        if (moveTarget != null)
        {
            moveTarget.anchoredPosition = baseAnchoredPosition + endOffset;

            if (useScalePop)
                moveTarget.localScale = endScale;
        }

        SetWarningChildrenActive(false);

        if (!keepRootObjectActive)
            gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!isShowing)
            return;

        timer += Time.unscaledDeltaTime;

        SetAlpha(CalculateAlpha(timer));
        UpdateMotion(timer);
        UpdateScale(timer);

        float totalDuration = fadeInTime + showDuration + fadeOutTime;

        if (timer >= totalDuration)
            HideImmediate();
    }

    private void EnsureReferences()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (moveTarget == null)
            moveTarget = transform as RectTransform;

        if (messageText == null)
            messageText = GetComponentInChildren<TMP_Text>(true);

        ProtectWarningMessageText();

        if (backgroundImage == null)
            backgroundImage = GetComponentInChildren<Image>(true);

        if (lineObject == null)
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child != null && child != transform && child.name == "Line")
                {
                    lineObject = child.gameObject;
                    break;
                }
            }
        }
    }

    // Warning messages are already localized by their callers. A prefab-level
    // static localization writer must never overwrite them with "Untranslated".
    private void ProtectWarningMessageText()
    {
        if (messageText == null)
            return;

        GameObject textObject = messageText.gameObject;
        if (textObject.GetComponent<LocalizationAutoBindingIgnore>() == null)
            textObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = textObject.GetComponent<LocalizedTMPText>();
        if (staticWriter != null && staticWriter.enabled)
            staticWriter.enabled = false;

        DynamicLocalizedTMPText dynamicWriter = textObject.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null && dynamicWriter.enabled)
            dynamicWriter.enabled = false;

        LocalizeStringEvent legacyWriter = textObject.GetComponent<LocalizeStringEvent>();
        if (legacyWriter != null && legacyWriter.enabled)
            legacyWriter.enabled = false;
    }

    private void SetWarningChildrenActive(bool active)
    {
        if (backgroundImage != null && backgroundImage.gameObject != gameObject)
            backgroundImage.gameObject.SetActive(active);

        if (messageText != null && messageText.gameObject != gameObject)
            messageText.gameObject.SetActive(active);

        if (lineObject != null && lineObject != gameObject)
            lineObject.SetActive(active);
    }

    private void CaptureBasePositionIfNeeded()
    {
        if (hasBaseAnchoredPosition || moveTarget == null)
            return;

        baseAnchoredPosition = moveTarget.anchoredPosition - endOffset;
        hasBaseAnchoredPosition = true;
    }

    private float CalculateAlpha(float time)
    {
        if (time <= fadeInTime)
        {
            if (fadeInTime <= 0f)
                return 1f;

            return Mathf.Clamp01(time / fadeInTime);
        }

        if (time <= fadeInTime + showDuration)
            return 1f;

        float fadeOutElapsed = time - fadeInTime - showDuration;

        if (fadeOutTime <= 0f)
            return 0f;

        return 1f - Mathf.Clamp01(fadeOutElapsed / fadeOutTime);
    }

    private void UpdateMotion(float time)
    {
        if (!useMoveEffect || moveTarget == null)
            return;

        float t = fadeInTime <= 0f ? 1f : Mathf.Clamp01(time / fadeInTime);
        t = EaseOutBack(t);

        moveTarget.anchoredPosition = Vector2.LerpUnclamped(
            baseAnchoredPosition + startOffset,
            baseAnchoredPosition + endOffset,
            t
        );
    }

    private void UpdateScale(float time)
    {
        if (!useScalePop || moveTarget == null)
            return;

        float t = fadeInTime <= 0f ? 1f : Mathf.Clamp01(time / fadeInTime);
        t = EaseOutBack(t);

        moveTarget.localScale = Vector3.LerpUnclamped(
            startScale,
            endScale,
            t
        );
    }

    private float EaseOutBack(float t)
    {
        float c1 = 1.70158f;
        float c3 = c1 + 1f;

        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }

    private void BringToFront()
    {
        EnsureTopSorting();

        if (setAsLastSiblingOnShow)
            transform.SetAsLastSibling();
    }

    private void EnsureTopSorting()
    {
        if (!forceTopSorting)
            return;

        if (sortingCanvas == null)
            sortingCanvas = GetComponent<Canvas>();

        if (sortingCanvas == null)
            sortingCanvas = gameObject.AddComponent<Canvas>();

        sortingCanvas.overrideSorting = true;
        sortingCanvas.sortingOrder = topSortingOrder;

        if (sortingRaycaster == null)
            sortingRaycaster = GetComponent<GraphicRaycaster>();

        if (sortingRaycaster == null)
            sortingRaycaster = gameObject.AddComponent<GraphicRaycaster>();

        sortingRaycaster.enabled = false;
    }

    private void SetAlpha(float alpha)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = alpha;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;
    }
}
