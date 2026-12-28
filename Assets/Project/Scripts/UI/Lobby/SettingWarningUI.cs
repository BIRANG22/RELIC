using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SettingWarningUI : MonoBehaviour
{
    private const int MinimumTopSortingOrder = 11000;

    public static SettingWarningUI Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private RectTransform moveTarget;
    [SerializeField] private Image backgroundImage;

    [Header("Timing")]
    [SerializeField] private float showDuration = 0.67f;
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
    [SerializeField] private int topSortingOrder = MinimumTopSortingOrder;
    [SerializeField] private bool setAsLastSiblingOnShow = true;

    [Header("Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string lobbyWarningSound = "ui.warning.text";

    private Canvas sortingCanvas;
    private Vector2 baseAnchoredPosition;
    private float timer;
    private float currentShowDuration;
    private bool isShowing;
    private Scene messageScene;
    private AudioSource warningSoundSource;

    private void Awake()
    {
        Instance = this;
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;

        EnsureRuntimeOwnedMessageText();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (moveTarget == null)
            moveTarget = transform as RectTransform;

        if (moveTarget != null)
            baseAnchoredPosition = moveTarget.anchoredPosition;

        EnsureTopSorting();
        InitializeHiddenVisualState();
    }

    private void Start()
    {
        // 비활성 오브젝트에서 첫 Show()로 Awake가 실행된 경우에는
        // 이미 시작된 표시 요청을 다시 숨기지 않습니다.
        if (!isShowing)
            gameObject.SetActive(false);
    }

    private void InitializeHiddenVisualState()
    {
        isShowing = false;
        timer = 0f;

        SetAlpha(0f);

        if (moveTarget != null)
        {
            if (useMoveEffect)
                moveTarget.anchoredPosition = baseAnchoredPosition + endOffset;

            if (useScalePop)
                moveTarget.localScale = endScale;
        }
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        if (Instance == this)
            Instance = null;
    }

    private void HandleActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        if (isShowing && messageScene == previousScene)
            HideImmediate();
    }

    public static bool ShowMessage(string message) => ShowMessage(message, null);

    internal static bool ShowMessage(string message, float? holdDuration) =>
        TryShow(message, holdDuration, true);

    // 경고가 아닌 안내 문구를 경고음 없이 표시합니다.
    internal static bool ShowNotice(string message, float? holdDuration = null) =>
        TryShow(message, holdDuration, false);

    private static bool TryShow(string message, float? holdDuration, bool playSound)
    {
        SettingWarningUI warningUI = ResolveInstance();

        if (warningUI == null)
            return false;

        warningUI.Show(message, holdDuration, playSound);
        return true;
    }

    public static bool ShowKey(string key, params object[] arguments)
    {
        return ShowMessage(GameLocalization.Format(key, arguments));
    }

    internal static void HideMessageIfShowing(string message)
    {
        var warning = Instance;
        if (warning != null && warning.isShowing && warning.messageText != null &&
            string.Equals(warning.messageText.text, message, System.StringComparison.Ordinal))
            warning.HideImmediate();
    }

    public static string GetSkillMemoryUnlockLevelMessage(int requiredLevel)
    {
        return GameLocalization.Format(LocalizationKeys.Warning.SkillMemoryUnlockLevel, Mathf.Max(0, requiredLevel));
    }

    public static string GetRuneSlotUnlockLevelMessage(int requiredLevel)
    {
        return GameLocalization.Format(LocalizationKeys.Warning.RuneSlotUnlockLevel, Mathf.Max(0, requiredLevel));
    }

    public static string GetInsufficientBlueDustiumMessage()
    {
        return GameLocalization.Get(LocalizationKeys.Warning.InsufficientBlueDustium);
    }

    private static SettingWarningUI ResolveInstance()
    {
        if (Instance != null)
            return Instance;

        return FindFirstObjectByType<SettingWarningUI>(FindObjectsInactive.Include);
    }


    private void Update()
    {
        if (!isShowing)
            return;

        timer += Time.unscaledDeltaTime;

        SetAlpha(CalculateAlpha(timer));
        UpdateMotion(timer);
        UpdateScale(timer);

        float totalDuration = fadeInTime + currentShowDuration + fadeOutTime;

        if (timer >= totalDuration)
            HideImmediate();
    }

    public void Show(string message) => Show(message, null, true);

    private void Show(string message, float? holdDuration, bool playSound)
    {
        if (string.IsNullOrEmpty(message))
            return;

        messageScene = SceneManager.GetActiveScene();

        gameObject.SetActive(true);
        BringToFront();

        if (messageText != null)
        {
            LocaleTMPFontGuard.PrepareLocalized(messageText, LocalizationSettings.SelectedLocale);
            messageText.text = message;
            messageText.color = warningTextColor;
        }

        if (backgroundImage != null)
            backgroundImage.color = normalBackgroundColor;

        timer = 0f;
        currentShowDuration = holdDuration ?? showDuration;
        isShowing = true;

        RestartWarningSound(playSound);

        SetAlpha(0f);

        if (moveTarget != null)
        {
            if (useMoveEffect)
                moveTarget.anchoredPosition = baseAnchoredPosition + startOffset;

            if (useScalePop)
                moveTarget.localScale = startScale;
        }
    }

    // 이전 경고음을 끊고, 경고일 때만 처음부터 다시 재생합니다.
    private void RestartWarningSound(bool playSound)
    {
        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
            return;

        audioManager.StopRoutedSfxSource(warningSoundSource);
        warningSoundSource = null;

        if (!playSound || string.IsNullOrWhiteSpace(lobbyWarningSound))
            return;

        Transform audioTransform = audioManager.transform;
        warningSoundSource = audioManager.PlaySfxSource(
            lobbyWarningSound,
            audioTransform.position,
            audioTransform.rotation,
            1f);
    }

    private void EnsureRuntimeOwnedMessageText()
    {
        if (messageText == null)
            return;

        LocalizedTMPText.ProtectDynamicOwnership(messageText);
        if (!messageText.TryGetComponent<LocalizationAutoBindingIgnore>(out _))
            messageText.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        DynamicLocalizedTMPText dynamicLocalizer = messageText.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicLocalizer != null)
            dynamicLocalizer.enabled = false;


    }

    public void HideImmediate()
    {
        isShowing = false;
        timer = 0f;

        SetAlpha(0f);

        if (moveTarget != null)
        {
            if (useMoveEffect)
                moveTarget.anchoredPosition = baseAnchoredPosition + endOffset;

            if (useScalePop)
                moveTarget.localScale = endScale;
        }

        gameObject.SetActive(false);
    }

    private float CalculateAlpha(float time)
    {
        if (time <= fadeInTime)
        {
            if (fadeInTime <= 0f)
                return 1f;

            return Mathf.Clamp01(time / fadeInTime);
        }

        if (time <= fadeInTime + currentShowDuration)
            return 1f;

        float fadeOutElapsed = time - fadeInTime - currentShowDuration;

        if (fadeOutTime <= 0f)
            return 0f;

        return 1f - Mathf.Clamp01(fadeOutElapsed / fadeOutTime);
    }

    private void UpdateMotion(float time)
    {
        if (!useMoveEffect)
            return;

        if (moveTarget == null)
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
        if (!useScalePop)
            return;

        if (moveTarget == null)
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
        sortingCanvas.sortingOrder = Mathf.Max(topSortingOrder, MinimumTopSortingOrder);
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
