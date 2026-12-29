using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class CanvasMaterialSceneTransition : Singleton<CanvasMaterialSceneTransition>
{
    private const int TransitionSortingOrderFloor = 32000;
    private const int TransitionSortingOrderCeiling = 32760;
    [Header("Root")]
    [SerializeField] private GameObject transitionRoot;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Canvas Sorting")]
    [SerializeField] private bool ensureRootCanvas = true;
    [SerializeField] private int canvasSortingOrder = 5000;
    [SerializeField] private bool ensureRootCanvasScaler = true;
    [SerializeField] private Vector2 canvasReferenceResolution = new Vector2(1920f, 1080f);
    [SerializeField, Range(0f, 1f)] private float canvasMatchWidthOrHeight = 0f;

    [Header("Transition Graphics")]
    [SerializeField] private Graphic leftGraphic;
    [SerializeField] private Graphic rightGraphic;

    [Header("Materials")]
    [SerializeField] private Material leftMaterial;
    [SerializeField] private Material rightMaterial;

    [Header("Material Progress")]
    [SerializeField] private bool useMaterialProgress = true;
    [SerializeField] private string progressPropertyName = "_Progress";
    [SerializeField] private float openedValue = 0f;
    [SerializeField] private float closedValue = 1f;

    [Header("Position Transition")]
    [SerializeField] private bool usePositionTransition = true;
    [SerializeField] private RectTransform leftRectTransform;
    [SerializeField] private RectTransform rightRectTransform;
    [SerializeField] private Vector3 leftOpenedLocalPosition = new Vector3(-1500f, 0f, 0f);
    [SerializeField] private Vector3 leftClosedLocalPosition = new Vector3(-500f, 0f, 0f);
    [SerializeField] private Vector3 rightOpenedLocalPosition = new Vector3(1500f, 0f, 0f);
    [SerializeField] private Vector3 rightClosedLocalPosition = new Vector3(500f, 0f, 0f);

    [Header("Sound")]
    [SerializeField] private bool playTransitionSound = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string transitionSfx = AudioIds.Sfx.SceneTransition;
    [SerializeField] private float transitionSfxVolumeMultiplier = 1f;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string openSfx = AudioIds.Sfx.LobbyPanelTransitionOpen;
    [SerializeField, Min(0f)] private float openSfxVolumeMultiplier = 1f;

    [Header("Timing")]
    [SerializeField] private float closeDuration = 0.35f;
    [SerializeField] private float openDuration = 0.35f;
    [SerializeField] private float closedHoldDuration = 0.05f;

    [Header("Curve")]
    [SerializeField] private AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve openCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // ===== ?? ?? ???? (?? ? ???) =====
    [Header("Center Cover Material (?? ? ???)")]
    [Tooltip("?? ??/??? ???? ???? ??, ?? ?? ??? ??? ????(UI/Transition Center)? ?? progress ??? ???? ???? ??, ? ?? ????? ????.")]
    [SerializeField] private bool useCenterCoverMaterial = true;
    [Tooltip("?? ??? ? ???????. ?? ??? Resources/UI/M_transition_center? ???.")]
    [SerializeField] private Material centerCoverMaterial;
    [Tooltip("????? ?? ? ?? ?????.")]
    [SerializeField] private string centerProgressPropertyName = "_progress";
    [Tooltip("?? ??? progress ????. (M_transition ?? 0.5)")]
    [SerializeField] private float centerOpenedProgress = 0.5f;
    [Tooltip("??? ?? ??? progress ????. (M_transition ?? -2)")]
    [SerializeField] private float centerClosedProgress = -2f;
    [Tooltip("?? ?? ?? ??? ???? ?? ?? ?? ?????. 0.02 = 2% ??.")]
    [SerializeField, Range(0f, 0.2f)] private float centerCoverOverscan = 0.02f;

    // ===== ??? ??? =====
    [Header("Frame Stability")]
    [Tooltip("?? ??? ?? ??? ??, ? ??? ??? ? ?(?) ??? ???? ???? ?? ??? ?? ?? ?????. ? ???? ??? ??? ??? ?????? ?? ????.")]
    [SerializeField, Min(0.001f)] private float openStableFrameThreshold = 0.1f;
    [Tooltip("??? ???? ???? ? ? ??? ??? ???????.")]
    [SerializeField, Min(0)] private int openStableFrameCount = 2;
    [Tooltip("??? ??? ???? ?? ??(?)???. ??? ?? ????.")]
    [SerializeField, Min(0f)] private float openMaxStabilizeWait = 1f;
    [Tooltip("???? ?? ? ? ???? ??? ?? ??(?)???. ???? ??? ?????? ???? ????. 0?? ???? ????.")]
    [SerializeField, Min(0f)] private float maxAnimationDeltaTime = 1f / 30f;

    private const string CenterCoverResourcePath = "UI/M_transition_center";
    private Image centerCoverImage;
    // ?? ??? ?? ?? ?? ??? ?? ??? ?? ??? ????.
    private bool hasCenterCoverFit;
    private Vector2 lastFitRootSize;
    private Vector3 lastFitRootScale;
    private Vector3 lastFitParentScale;
    private Vector3 lastFitCenter;
    private float lastFitOverscan;
    private Material runtimeCenterMaterial;

    private Material runtimeLeftMaterial;
    private Material runtimeRightMaterial;
    private bool isInitialized;
    private bool isPlaying;
    private bool isOpening;
    private float openRemainingTime;

    public bool IsPlaying => isPlaying;
    // SceneTransitionManager/Resolution Viewport/SceneTransition? ?? ?? ?????.
    public bool IsTransitionRootActive => transitionRoot != null && transitionRoot.activeInHierarchy;
    public bool IsOpening => isOpening;
    public float OpenRemainingTime => openRemainingTime;

    protected override void Awake()
    {
        base.Awake();

        if (IsDuplicateInstance)
        {
            return;
        }

        InitializeIfNeeded();
        SetOpenedImmediate();
        HideRoot();
    }

    public async Task PlayCloseAsync()
    {
        InitializeIfNeeded();

        if (isPlaying)
        {
            return;
        }

        isPlaying = true;
        try
        {
            ShowRoot();
            PlayTransitionSfx();
            await AnimateTransitionAsync(true, closeDuration, closeCurve);
            SetClosedImmediate();
        }
        catch
        {
            ClearTransition();
            throw;
        }
    }

    public Task PlayOpenAsync() => PlayOpenAsync(null);

    internal async Task PlayOpenAsync(System.Action onReveal)
    {
        InitializeIfNeeded();

        isOpening = true;
        openRemainingTime = Mathf.Max(0f, openDuration);
        try
        {
            ShowRoot();
            await WaitForStableFramesAsync();
            onReveal?.Invoke();
            PlayOpenSfx();
            await AnimateTransitionAsync(false, openDuration, openCurve);
            SetOpenedImmediate();
        }
        finally
        {
            ClearTransition();
        }
    }

    internal void ClearTransition()
    {
        openRemainingTime = 0f;
        isOpening = false;
        isPlaying = false;
        HideRoot();
    }

    public async Task HoldClosedAsync()
    {
        if (closedHoldDuration <= 0f)
        {
            return;
        }

        float elapsedTime = 0f;

        while (elapsedTime < closedHoldDuration)
        {
            elapsedTime += GetAnimationDeltaTime();
            await Task.Yield();
        }
    }

    public void SetOpenedImmediate()
    {
        InitializeIfNeeded();
        SetProgress(openedValue);
        SetPositionOpened();
    }

    public void SetClosedImmediate()
    {
        InitializeIfNeeded();
        SetProgress(closedValue);
        SetPositionClosed();
    }

    private void InitializeIfNeeded()
    {
        if (isInitialized)
        {
            return;
        }

        if (transitionRoot == null)
        {
            transitionRoot = gameObject;
        }

        EnsureRootCanvas();

        if (canvasGroup == null)
        {
            canvasGroup = transitionRoot.GetComponent<CanvasGroup>();
        }

        if (canvasGroup == null)
        {
            canvasGroup = transitionRoot.AddComponent<CanvasGroup>();
        }

        if (leftRectTransform == null && leftGraphic != null)
        {
            leftRectTransform = leftGraphic.rectTransform;
        }

        if (rightRectTransform == null && rightGraphic != null)
        {
            rightRectTransform = rightGraphic.rectTransform;
        }

        InitializeRuntimeMaterials();
        InitializeCenterCover();
        isInitialized = true;
    }

    private void EnsureRootCanvas()
    {
        if (!ensureRootCanvas)
        {
            return;
        }

        Canvas canvas = GetComponent<Canvas>();

        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        canvas.overrideSorting = true;
        canvas.sortingOrder = Mathf.Clamp(canvasSortingOrder, TransitionSortingOrderFloor, TransitionSortingOrderCeiling);

        EnsureRootCanvasScaler();

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private void EnsureRootCanvasScaler()
    {
        if (!ensureRootCanvasScaler)
        {
            return;
        }

        CanvasScaler scaler = GetComponent<CanvasScaler>();

        if (scaler == null)
        {
            scaler = gameObject.AddComponent<CanvasScaler>();
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = GetSafeCanvasReferenceResolution();
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = Mathf.Clamp01(canvasMatchWidthOrHeight);
    }

    private Vector2 GetSafeCanvasReferenceResolution()
    {
        return new Vector2(
            Mathf.Max(1f, canvasReferenceResolution.x),
            Mathf.Max(1f, canvasReferenceResolution.y));
    }

    private void InitializeRuntimeMaterials()
    {
        if (leftGraphic != null)
        {
            Material sourceMaterial = leftMaterial != null ? leftMaterial : leftGraphic.material;

            if (sourceMaterial != null)
            {
                runtimeLeftMaterial = new Material(sourceMaterial);
                leftGraphic.material = runtimeLeftMaterial;
            }
        }

        if (rightGraphic != null)
        {
            Material sourceMaterial = rightMaterial != null ? rightMaterial : rightGraphic.material;

            if (sourceMaterial != null)
            {
                runtimeRightMaterial = new Material(sourceMaterial);
                rightGraphic.material = runtimeRightMaterial;
            }
        }
    }

    // ?? ??? ?? ???? ??? ?? ?? ???? ????? ????. ?? ??/??? ???? ????.
    private void InitializeCenterCover()
    {
        if (!useCenterCoverMaterial)
            return;

        Material source = centerCoverMaterial != null ? centerCoverMaterial : Resources.Load<Material>(CenterCoverResourcePath);
        if (source == null)
        {
            Debug.LogWarning("[CanvasMaterialSceneTransition] ?? ?? ????? ?? ?? ?? ????? ???. (" + CenterCoverResourcePath + ")", this);
            useCenterCoverMaterial = false;
            return;
        }

        Transform parent = transitionRoot != null ? transitionRoot.transform : transform;
        GameObject coverObject = new GameObject("CenterCoverTransition", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        coverObject.layer = parent.gameObject.layer;
        RectTransform rect = coverObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.SetAsLastSibling();

        centerCoverImage = coverObject.GetComponent<Image>();
        centerCoverImage.color = Color.white;
        centerCoverImage.raycastTarget = true;
        runtimeCenterMaterial = new Material(source) { name = source.name + " (Runtime)" };
        centerCoverImage.material = runtimeCenterMaterial;

        if (leftGraphic != null) leftGraphic.enabled = false;
        if (rightGraphic != null) rightGraphic.enabled = false;
        FitCenterCoverToScreen();
    }

    // ??(SceneTransitionManager, 100×100)? ???? ??? ???, ? ?? ?? ??? ????.
    private void FitCenterCoverToScreen()
    {
        if (centerCoverImage == null)
            return;

        RectTransform rect = centerCoverImage.rectTransform;
        Transform parent = rect.parent;
        Canvas rootCanvas = FindRootCanvas(parent != null ? parent : rect);
        RectTransform rootRect = rootCanvas != null ? rootCanvas.transform as RectTransform : null;
        if (rootRect == null || parent == null)
            return;

        Vector3 rootScale = rootRect.lossyScale;
        Vector3 parentScale = parent.lossyScale;
        float scaleX = Mathf.Approximately(parentScale.x, 0f) ? 1f : rootScale.x / parentScale.x;
        float scaleY = Mathf.Approximately(parentScale.y, 0f) ? 1f : rootScale.y / parentScale.y;
        float overscan = 1f + Mathf.Max(0f, centerCoverOverscan);
        Vector2 rootSize = rootRect.rect.size;
        Vector3 center = rootRect.TransformPoint(rootRect.rect.center);

        // ??(??? ???) ??·???·??? ???? ?? ???? ?? ??? ??? ????.
        if (hasCenterCoverFit && rootSize == lastFitRootSize && rootScale == lastFitRootScale &&
            parentScale == lastFitParentScale && center == lastFitCenter && Mathf.Approximately(overscan, lastFitOverscan))
            return;

        hasCenterCoverFit = true;
        lastFitRootSize = rootSize;
        lastFitRootScale = rootScale;
        lastFitParentScale = parentScale;
        lastFitCenter = center;
        lastFitOverscan = overscan;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(rootSize.x * scaleX, rootSize.y * scaleY) * overscan;
        rect.position = center;
    }

    private static Canvas FindRootCanvas(Transform from)
    {
        Canvas top = null;
        for (Transform current = from; current != null; current = current.parent)
        {
            Canvas canvas = current.GetComponent<Canvas>();
            if (canvas != null)
                top = canvas;
        }
        return top;
    }

    // ?? ???(openedValue ? closedValue)? 0~1? ?? ?? ?? progress(?? ? ??)? ??????.
    private void SetCenterCoverProgress(float value)
    {
        if (!useCenterCoverMaterial || runtimeCenterMaterial == null)
            return;

        float t = Mathf.Approximately(openedValue, closedValue) ? 0f : (value - openedValue) / (closedValue - openedValue);
        float progress = Mathf.LerpUnclamped(centerOpenedProgress, centerClosedProgress, t);
        if (!string.IsNullOrWhiteSpace(centerProgressPropertyName) && runtimeCenterMaterial.HasProperty(centerProgressPropertyName))
            runtimeCenterMaterial.SetFloat(centerProgressPropertyName, progress);
    }

    // ? ???? ??? ??? ???, ??? ?????? ??? ???? ?? ???.
    private float GetAnimationDeltaTime()
    {
        float delta = Time.unscaledDeltaTime;
        return maxAnimationDeltaTime > 0f ? Mathf.Min(delta, maxAnimationDeltaTime) : delta;
    }

    // ?? ??? ??? ??? ???? ??? ??? ?? ??? ?????.
    private async Task WaitForStableFramesAsync()
    {
        if (openStableFrameCount <= 0 || openMaxStabilizeWait <= 0f)
            return;

        float waited = 0f;
        int stableFrames = 0;
        while (stableFrames < openStableFrameCount && waited < openMaxStabilizeWait)
        {
            await Task.Yield();
            float delta = Time.unscaledDeltaTime;
            waited += delta;
            stableFrames = delta <= openStableFrameThreshold ? stableFrames + 1 : 0;
        }
    }

    private void PlayTransitionSfx()
    {
        if (!playTransitionSound)
        {
            return;
        }

        if (AudioManager.Instance == null)
        {
            return;
        }

        AudioManager.Instance.PlaySfx(transitionSfx, transitionSfxVolumeMultiplier);
    }

    private void PlayOpenSfx()
    {
        if (!playTransitionSound || string.IsNullOrWhiteSpace(openSfx) || AudioManager.Instance == null)
        {
            return;
        }

        AudioManager.Instance.PlaySfx(openSfx, openSfxVolumeMultiplier);
    }

    private async Task AnimateTransitionAsync(bool closing, float duration, AnimationCurve curve)
    {
        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsedTime = 0f;

        while (elapsedTime < safeDuration)
        {
            elapsedTime += GetAnimationDeltaTime();

            if (!closing)
                openRemainingTime = Mathf.Max(0f, safeDuration - elapsedTime);

            FitCenterCoverToScreen();
            float normalizedTime = Mathf.Clamp01(elapsedTime / safeDuration);
            float curveValue = curve != null ? curve.Evaluate(normalizedTime) : normalizedTime;

            if (closing)
            {
                SetProgress(Mathf.Lerp(openedValue, closedValue, curveValue));
                SetPositions(
                    Vector3.Lerp(leftOpenedLocalPosition, leftClosedLocalPosition, curveValue),
                    Vector3.Lerp(rightOpenedLocalPosition, rightClosedLocalPosition, curveValue)
                );
            }
            else
            {
                SetProgress(Mathf.Lerp(closedValue, openedValue, curveValue));
                SetPositions(
                    Vector3.Lerp(leftClosedLocalPosition, leftOpenedLocalPosition, curveValue),
                    Vector3.Lerp(rightClosedLocalPosition, rightOpenedLocalPosition, curveValue)
                );
            }

            await Task.Yield();
        }
    }

    private void SetProgress(float value)
    {
        SetCenterCoverProgress(value);

        if (!useMaterialProgress)
        {
            return;
        }

        SetMaterialProgress(runtimeLeftMaterial, value);
        SetMaterialProgress(runtimeRightMaterial, value);
    }

    private void SetMaterialProgress(Material material, float value)
    {
        if (material == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(progressPropertyName) && material.HasProperty(progressPropertyName))
        {
            material.SetFloat(progressPropertyName, value);
        }
    }

    private void SetPositionOpened()
    {
        SetPositions(leftOpenedLocalPosition, rightOpenedLocalPosition);
    }

    private void SetPositionClosed()
    {
        SetPositions(leftClosedLocalPosition, rightClosedLocalPosition);
    }

    private void SetPositions(Vector3 leftPosition, Vector3 rightPosition)
    {
        if (!usePositionTransition)
        {
            return;
        }

        if (leftRectTransform != null)
        {
            leftRectTransform.localPosition = leftPosition;
        }

        if (rightRectTransform != null)
        {
            rightRectTransform.localPosition = rightPosition;
        }
    }

    private void ShowRoot()
    {
        if (transitionRoot != null)
        {
            transitionRoot.SetActive(true);
            transitionRoot.transform.SetAsLastSibling();
        }

        FitCenterCoverToScreen();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = false;
        }

        Canvas.ForceUpdateCanvases();
    }

    private void HideRoot()
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (transitionRoot != null)
        {
            transitionRoot.SetActive(false);
        }
    }
}
