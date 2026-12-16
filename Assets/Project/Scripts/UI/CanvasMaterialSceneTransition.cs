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

    [Header("Timing")]
    [SerializeField] private float closeDuration = 0.35f;
    [SerializeField] private float openDuration = 0.35f;
    [SerializeField] private float closedHoldDuration = 0.05f;

    [Header("Curve")]
    [SerializeField] private AnimationCurve closeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private AnimationCurve openCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // ===== 중앙 덮기 머티리얼 (양쪽 → 가운데) =====
    [Header("Center Cover Material (양쪽 → 가운데)")]
    [Tooltip("켜면 왼쪽/오른쪽 이미지를 움직이는 대신, 화면 전체 이미지 하나에 머티리얼(UI/Transition Center)을 씌워 progress 값으로 양쪽에서 가운데로 덮고, 열 때는 가운데부터 걷힙니다.")]
    [SerializeField] private bool useCenterCoverMaterial = true;
    [Tooltip("중앙 덮기에 쓸 머티리얼입니다. 비어 있으면 Resources/UI/M_transition_center를 씁니다.")]
    [SerializeField] private Material centerCoverMaterial;
    [Tooltip("머티리얼의 진행 값 속성 이름입니다.")]
    [SerializeField] private string centerProgressPropertyName = "_progress";
    [Tooltip("열린 상태의 progress 값입니다. (M_transition 기준 0.5)")]
    [SerializeField] private float centerOpenedProgress = 0.5f;
    [Tooltip("완전히 덮인 상태의 progress 값입니다. (M_transition 기준 -2)")]
    [SerializeField] private float centerClosedProgress = -2f;
    [Tooltip("화면 끝이 비지 않도록 화면보다 조금 크게 덮는 비율입니다. 0.02 = 2% 크게.")]
    [SerializeField, Range(0f, 0.2f)] private float centerCoverOverscan = 0.02f;

    // ===== 프레임 안정화 =====
    [Header("Frame Stability")]
    [Tooltip("씬을 불러온 직후 걷히기 전에, 한 프레임 시간이 이 값(초) 이하인 프레임이 연속으로 나올 때까지 덮은 채로 기다립니다. 첫 프레임이 무거워 걷히는 연출이 건너뛰어지는 것을 막습니다.")]
    [SerializeField, Min(0.001f)] private float openStableFrameThreshold = 0.1f;
    [Tooltip("안정된 프레임이 연속으로 몇 번 나와야 걷히기 시작할지입니다.")]
    [SerializeField, Min(0)] private int openStableFrameCount = 2;
    [Tooltip("안정될 때까지 기다리는 최대 시간(초)입니다. 넘으면 그냥 걷힙니다.")]
    [SerializeField, Min(0f)] private float openMaxStabilizeWait = 1f;
    [Tooltip("트랜지션 진행 중 한 프레임에 더하는 최대 시간(초)입니다. 프레임이 끊겨도 애니메이션이 건너뛰지 않습니다. 0이면 제한하지 않습니다.")]
    [SerializeField, Min(0f)] private float maxAnimationDeltaTime = 1f / 30f;

    private const string CenterCoverResourcePath = "UI/M_transition_center";
    private Image centerCoverImage;
    // 화면 크기가 바뀔 때만 덮개 크기를 다시 맞추기 위한 마지막 값입니다.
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
    // SceneTransitionManager/Resolution Viewport/SceneTransition의 실제 활성 상태입니다.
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

    public async Task PlayOpenAsync()
    {
        InitializeIfNeeded();

        isOpening = true;
        openRemainingTime = Mathf.Max(0f, openDuration);
        try
        {
            ShowRoot();
            await WaitForStableFramesAsync();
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

    // 화면 전체를 덮는 이미지를 만들고 중앙 덮기 머티리얼 인스턴스를 씌웁니다. 기존 왼쪽/오른쪽 이미지는 숨깁니다.
    private void InitializeCenterCover()
    {
        if (!useCenterCoverMaterial)
            return;

        Material source = centerCoverMaterial != null ? centerCoverMaterial : Resources.Load<Material>(CenterCoverResourcePath);
        if (source == null)
        {
            Debug.LogWarning("[CanvasMaterialSceneTransition] 중앙 덮기 머티리얼을 찾지 못해 기존 트랜지션을 씁니다. (" + CenterCoverResourcePath + ")", this);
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

    // 부모(SceneTransitionManager, 100×100)와 상관없이 최상위 캔버스, 즉 화면 전체 크기에 맞춥니다.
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

        // 화면(최상위 캔버스) 크기·스케일·위치가 그대로면 다시 설정하지 않아 캔버스 갱신을 줄입니다.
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

    // 기존 진행값(openedValue → closedValue)을 0~1로 바꿔 중앙 덮기 progress(열림 → 덮임)에 대응시킵니다.
    private void SetCenterCoverProgress(float value)
    {
        if (!useCenterCoverMaterial || runtimeCenterMaterial == null)
            return;

        float t = Mathf.Approximately(openedValue, closedValue) ? 0f : (value - openedValue) / (closedValue - openedValue);
        float progress = Mathf.LerpUnclamped(centerOpenedProgress, centerClosedProgress, t);
        if (!string.IsNullOrWhiteSpace(centerProgressPropertyName) && runtimeCenterMaterial.HasProperty(centerProgressPropertyName))
            runtimeCenterMaterial.SetFloat(centerProgressPropertyName, progress);
    }

    // 한 프레임에 더하는 시간을 제한해, 무거운 프레임에서도 연출이 건너뛰지 않게 합니다.
    private float GetAnimationDeltaTime()
    {
        float delta = Time.unscaledDeltaTime;
        return maxAnimationDeltaTime > 0f ? Mathf.Min(delta, maxAnimationDeltaTime) : delta;
    }

    // 씬을 불러온 직후의 무거운 프레임이 지나갈 때까지 덮은 상태로 기다립니다.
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
