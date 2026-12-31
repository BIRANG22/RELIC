using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Animates the Ready shader and the single parent Ready/Panel.
/// LobbyEquipPanelUI controls the Ready state and calls OpenPanel/ClosePanel.
/// </summary>
public sealed class ReadyTransitionProgressUI : MonoBehaviour
{
    [Serializable]
    private sealed class ProgressAnimationSettings
    {
        [Tooltip("Expected start value. Used when Use Current Value As Start is disabled.")]
        public float from;
        public float to;
        [Min(0f)] public float duration = 0.6f;
        [Min(0f)] public float startDelay;
        public bool useCurrentValueAsStart = true;
        public AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    }

    [Serializable]
    private sealed class PanelAnimationSettings
    {
        [Tooltip("Expected start Anchored X. Used when Use Current Position As Start is disabled.")]
        public float fromX;
        public float toX;
        [Min(0f)] public float duration = 0.35f;
        [Min(0f)] public float startDelay;
        public bool useCurrentPositionAsStart = true;
        public AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    }

    [Serializable]
    private sealed class TransitionSfxSettings
    {
        [Tooltip("트랜지션 SFX 재생 여부")]
        public bool enabled = true;
        [SoundId(SoundCategory.Sfx)] public string sfxId;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("트랜지션 시퀀스 시작 기준 SFX 지연 시간(초)")]
        [Min(0f)] public float delay;
    }

    [Header("Transition SFX - Open")]
    [SerializeField] private TransitionSfxSettings openSfx = new TransitionSfxSettings();

    [Header("Transition SFX - Close")]
    [SerializeField] private TransitionSfxSettings closeSfx = new TransitionSfxSettings();

    [Header("References")]
    [SerializeField] private Graphic transitionGraphic;
    [SerializeField] private RectTransform panel;
    [SerializeField] private Button playButton;
    [SerializeField] private Button backButton;

    [Header("Ready Panel BackButton Fade")]
    [Tooltip("CanvasGroup on Ready/Panel/BackButton. Automatically found when empty.")]
    [SerializeField] private CanvasGroup readyBackButtonCanvasGroup;

    [Header("Back Button - Transition Lock Colors")]
    [Tooltip("Optional. BackButton graphics are found under Ready/Panel/BackButton when left empty.")]
    [SerializeField] private Graphic backButtonLeftGraphic;
    [SerializeField] private Graphic backButtonRightGraphic;
    [SerializeField] private Graphic backButtonTextGraphic;
    [SerializeField] private Color backButtonLockedColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    [SerializeField, Min(0f)] private float backButtonColorFadeDuration = 0.25f;
    private Graphic[] backButtonColorTargets;
    private Color[] backButtonNormalColors;
    private Color[] backButtonFadeFromColors;
    private float backButtonColorFadeElapsed;
    private bool backButtonColorLocked;
    private bool backButtonColorFading;

    [Header("Transition Background")]
    [Tooltip("Optional. PositionPanel/BackgroundPanel is found automatically when left empty.")]
    [SerializeField] private GameObject backgroundPanel;

    [Header("Lobby Icon Visibility")]
    [Tooltip("Lobby icons fade out when Ready opens and fade back in as soon as closing starts.")]
    [SerializeField] private GameObject lobbyIconRoot;
    [SerializeField] private CanvasGroup readyBagGroup;
    [Tooltip("Fade duration for Lobby_Icon when the Ready panel opens or closes.")]
    [SerializeField, Min(0f)] private float lobbyIconFadeDuration = 0.2f;
    [Tooltip("켜면 Ready 패널이 열릴 때 Lobby_Icon을 페이드아웃 후 숨깁니다. 끄면 숨기지 않고 Ready 패널이 위로 덮습니다.")]
    [SerializeField] private bool hideLobbyIconDuringReady = true;
    private CanvasGroup lobbyIconCanvasGroup;

    [Header("Ready UI Particle")]
    [Tooltip("Assign Ready/Panel/Back/UIParticle. Activated when opening and deactivated when closing.")]
    [SerializeField] private GameObject readyUiParticle;
    [SerializeField] private bool hideParticleOnAwake = true;

    [Header("Standalone Button Binding")]
    [Tooltip("Keep OFF when BattlePlayButton and LobbyEquipPanelUI handle the buttons.")]
    [SerializeField] private bool bindButtonsDirectly = false;

    [Header("Initial State")]
    [SerializeField] private float initialProgress = 0f;
    [Tooltip("켜면 시작할 때 인스턴스 머티리얼의 _direction을 아래 값으로 고정합니다. 공용 에셋(M_transition)에 남은 값에 영향을 받지 않습니다.")]
    [SerializeField] private bool overrideDirection = true;
    [Tooltip("레디 트랜지션의 _direction 값입니다.")]
    [SerializeField] private float initialDirection = 0f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Play Button - Transition")]
    [SerializeField]
    private ProgressAnimationSettings playTransition = new ProgressAnimationSettings
    {
        from = 0f,
        to = -2f,
        duration = 0.6f,
        startDelay = 0f
    };

    [Header("Play Button - Panel Movement")]
    [SerializeField]
    private PanelAnimationSettings playPanel = new PanelAnimationSettings
    {
        fromX = 1350f,
        toX = 0f,
        duration = 0.35f,
        startDelay = 0.18f
    };

    [Header("Back Button - Panel Movement")]
    [SerializeField]
    private PanelAnimationSettings backPanel = new PanelAnimationSettings
    {
        fromX = 0f,
        toX = 1350f,
        duration = 0.35f,
        startDelay = 0f
    };

    [Header("Back Button - Transition")]
    [Tooltip("Start Delay is measured from the Back sequence start. 0.35 means after the default slide.")]
    [SerializeField]
    private ProgressAnimationSettings backTransition = new ProgressAnimationSettings
    {
        from = -2f,
        to = 0f,
        duration = 0.6f,
        startDelay = 0.35f
    };

    private static readonly int ProgressId = Shader.PropertyToID("_progress");
    private static readonly int DirectionId = Shader.PropertyToID("_direction");
    private Material instanceMaterial;
    private Material originalMaterial;
    private Coroutine panelSequence;
    private float currentProgress;

    public bool IsAnimating => panelSequence != null;
    internal float ActionButtonProgress { get; private set; }

    private void Awake()
    {
        if (transitionGraphic == null)
        {
            Debug.LogError("[ReadyTransitionProgressUI] Assign Ready/Transition Graphic.", this);
            enabled = false;
            return;
        }

        originalMaterial = transitionGraphic.material;
        if (originalMaterial == null || !originalMaterial.HasProperty(ProgressId))
        {
            Debug.LogError("[ReadyTransitionProgressUI] Material does not expose _progress.", this);
            enabled = false;
            return;
        }

        instanceMaterial = new Material(originalMaterial);
        instanceMaterial.name = originalMaterial.name + " (Ready Transition Instance)";
        transitionGraphic.material = instanceMaterial;
        if (overrideDirection && instanceMaterial.HasProperty(DirectionId))
            instanceMaterial.SetFloat(DirectionId, initialDirection);
        SetProgress(initialProgress);
        ResolveReadyBackButtonCanvasGroup();
        ResolveBackButtonColorTargets();
        SetReadyBackButtonAlpha(0f, false);
        SetFooterAlpha(1f, false);
        if (hideParticleOnAwake) SetReadyParticleActive(false);
    }

    private void OnEnable()
    {
        if (!bindButtonsDirectly) return;
        if (playButton != null) playButton.onClick.AddListener(Play);
        if (backButton != null) backButton.onClick.AddListener(Back);
    }

    private void Update()
    {
        if (panelSequence == null) UpdateBackButtonLockColor();
    }

    private void OnDisable()
    {
        if (playButton != null) playButton.onClick.RemoveListener(Play);
        if (backButton != null) backButton.onClick.RemoveListener(Back);
        StopPanelSequence();
        SetReadyIconSelected(false);
        SetBackButtonColorLock(false, true);
    }

    private void OnDestroy()
    {
        if (transitionGraphic != null && instanceMaterial != null && transitionGraphic.material == instanceMaterial)
            transitionGraphic.material = originalMaterial;
        if (instanceMaterial != null) Destroy(instanceMaterial);
    }

    // Standalone preview methods; do not bind these alongside LobbyEquipPanelUI Open/Close.
    public void Play() => OpenPanel(panel);
    public void Back() => ClosePanel(panel, null);

    public void OpenPanel(RectTransform panelRect, Action onComplete = null)
    {
        if (!isActiveAndEnabled) return;
        CachePanel(panelRect);
        StopPanelSequence();
        ResolveReadyBackButtonCanvasGroup();
        ResolveBackButtonColorTargets();
        SetBackButtonColorLock(true);
        SetReadyBackButtonAlpha(readyBackButtonCanvasGroup != null ? readyBackButtonCanvasGroup.alpha : 0f, false);
        SetReadyParticleActive(true);
        ResolveLobbyIconRoot();
        SetReadyIconSelected(true);
        panelSequence = StartCoroutine(RunSequence(playTransition, playPanel, onComplete));
    }

    public void ClosePanel(RectTransform panelRect, Action onComplete)
    {
        if (!isActiveAndEnabled)
        {
            onComplete?.Invoke();
            return;
        }

        CachePanel(panelRect);
        StopPanelSequence();
        ResolveReadyBackButtonCanvasGroup();
        ResolveBackButtonColorTargets();
        SetBackButtonColorLock(true);
        SetReadyBackButtonAlpha(readyBackButtonCanvasGroup != null ? readyBackButtonCanvasGroup.alpha : 1f, false);
        SetReadyParticleActive(false);
        ResolveLobbyIconRoot();
        SetReadyIconSelected(false);
        panelSequence = StartCoroutine(RunSequence(backTransition, backPanel, onComplete));
    }

    public bool IsPanelAwayFromClosedPosition(RectTransform panelRect)
    {
        CachePanel(panelRect);
        return panel != null && Mathf.Abs(panel.anchoredPosition.x - backPanel.toX) > 0.5f;
    }

    public bool IsPanelAtOpenPosition(RectTransform panelRect)
    {
        CachePanel(panelRect);
        return panel != null && Mathf.Abs(panel.anchoredPosition.x - playPanel.toX) <= 0.5f;
    }

    public void StopPanelSequence()
    {
        if (panelSequence == null) return;
        StopCoroutine(panelSequence);
        panelSequence = null;
    }

    private void HideBackgroundPanel()
    {
        if (backgroundPanel == null)
        {
            Transform positionPanel = transform.parent;
            if (positionPanel != null)
            {
                Transform found = positionPanel.Find("BackgroundPanel");
                if (found != null)
                    backgroundPanel = found.gameObject;
            }
        }

        LobbyBackgroundChainMotion.Hide(backgroundPanel);
    }

    private void SetReadyIconSelected(bool selected)
    {
        if (playButton != null)
            playButton.GetComponentInParent<LobbyPositionPanelShortcutUI>(true)?.SetReadySelected(selected);
    }

    private void ResolveLobbyIconRoot()
    {
        if (lobbyIconRoot != null)
            return;

        // Lobby_Icon is a sibling of PositionPanel under the outer Canvas.
        Transform current = transform;
        while (current != null)
        {
            Transform found = current.Find("Lobby_Icon");
            if (found != null)
            {
                lobbyIconRoot = found.gameObject;
                return;
            }
            current = current.parent;
        }
    }

    private void EnsureLobbyIconCanvasGroup()
    {
        ResolveLobbyIconRoot();
        if (lobbyIconRoot == null) return;
        if (lobbyIconCanvasGroup == null)
        {
            lobbyIconCanvasGroup = lobbyIconRoot.GetComponent<CanvasGroup>();
            if (lobbyIconCanvasGroup == null)
                lobbyIconCanvasGroup = lobbyIconRoot.AddComponent<CanvasGroup>();
        }
    }

    private static void SetFooterGroup(CanvasGroup group, float alpha, bool interactive)
    {
        if (group == null) return;
        group.alpha = alpha;
        group.interactable = interactive;
        group.blocksRaycasts = interactive;
    }

    private void SetFooterAlpha(float lobbyAlpha, bool transitioning = true)
    {
        if (!hideLobbyIconDuringReady || lobbyIconRoot == null) return;
        EnsureLobbyIconCanvasGroup();
        lobbyAlpha = Mathf.Clamp01(lobbyAlpha);
        bool readyInput = !transitioning && lobbyAlpha == 0f;
        SetFooterGroup(lobbyIconCanvasGroup, lobbyAlpha, !transitioning && lobbyAlpha == 1f);
        SetFooterGroup(readyBagGroup, 1f - lobbyAlpha, readyInput);
    }

    private void FinishLobbyIconFade(bool opening)
    {
        if (lobbyIconRoot == null || !hideLobbyIconDuringReady) return;
        SetFooterAlpha(opening ? 0f : 1f, false);
        if (opening)
            lobbyIconRoot.SetActive(false);
        else if (!lobbyIconRoot.activeSelf)
            lobbyIconRoot.SetActive(true);
    }

    private void SetReadyParticleActive(bool active)
    {
        if (readyUiParticle != null && readyUiParticle.activeSelf != active)
            readyUiParticle.SetActive(active);
    }

    private void ResolveReadyBackButtonCanvasGroup()
    {
        if (readyBackButtonCanvasGroup != null) return;
        Transform panelRoot = panel != null ? panel : transform.Find("Panel");
        Transform target = panelRoot != null
            ? panelRoot.Find("BackButton") ?? panelRoot.Find("Ready_Panel/BackButton")
            : null;
        if (target != null)
            readyBackButtonCanvasGroup = target.GetComponent<CanvasGroup>();
    }

    private void ResolveBackButtonColorTargets()
    {
        Transform root = readyBackButtonCanvasGroup != null ? readyBackButtonCanvasGroup.transform : null;
        if (root == null && backButton != null) root = backButton.transform;
        if (root == null) return;

        if (backButtonLeftGraphic == null)
        {
            Transform child = root.Find("Button_l");
            if (child != null) backButtonLeftGraphic = child.GetComponent<Graphic>();
        }
        if (backButtonRightGraphic == null)
        {
            Transform child = root.Find("Button_r");
            if (child != null) backButtonRightGraphic = child.GetComponent<Graphic>();
        }
        if (backButtonTextGraphic == null)
        {
            Transform child = root.Find("BackText");
            if (child == null) child = root.Find("Text");
            if (child != null) backButtonTextGraphic = child.GetComponent<Graphic>();
            if (backButtonTextGraphic == null)
                backButtonTextGraphic = root.GetComponentInChildren<TMPro.TMP_Text>(true);
        }

        Graphic[] targets = { backButtonLeftGraphic, backButtonRightGraphic, backButtonTextGraphic };
        if (backButtonColorTargets != null) return;
        backButtonColorTargets = targets;
        backButtonNormalColors = new Color[targets.Length];
        backButtonFadeFromColors = new Color[targets.Length];
        for (int i = 0; i < targets.Length; i++)
            if (targets[i] != null) backButtonNormalColors[i] = targets[i].color;
    }

    private void SetBackButtonColorLock(bool locked, bool immediate = false)
    {
        ResolveBackButtonColorTargets();
        if (backButtonColorTargets == null) return;
        if (!immediate && backButtonColorLocked == locked && !backButtonColorFading) return;
        backButtonColorLocked = locked;
        backButtonColorFadeElapsed = 0f;
        backButtonColorFading = true;
        for (int i = 0; i < backButtonColorTargets.Length; i++)
            if (backButtonColorTargets[i] != null) backButtonFadeFromColors[i] = backButtonColorTargets[i].color;
        if (immediate || backButtonColorFadeDuration <= 0f)
            UpdateBackButtonLockColor(true);
    }

    private void UpdateBackButtonLockColor(bool immediate = false)
    {
        if (!backButtonColorFading || backButtonColorTargets == null) return;
        backButtonColorFadeElapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        float t = immediate || backButtonColorFadeDuration <= 0f
            ? 1f : Mathf.Clamp01(backButtonColorFadeElapsed / backButtonColorFadeDuration);
        t = t * t * (3f - 2f * t);
        for (int i = 0; i < backButtonColorTargets.Length; i++)
        {
            Graphic graphic = backButtonColorTargets[i];
            if (graphic != null)
                graphic.color = Color.Lerp(backButtonFadeFromColors[i], backButtonColorLocked ? backButtonLockedColor : backButtonNormalColors[i], t);
        }
        if (t >= 1f) backButtonColorFading = false;
    }

    private void SetReadyBackButtonAlpha(float alpha, bool interactable)
    {
        if (readyBackButtonCanvasGroup == null) return;
        readyBackButtonCanvasGroup.alpha = Mathf.Clamp01(alpha);
        readyBackButtonCanvasGroup.interactable = interactable;
        readyBackButtonCanvasGroup.blocksRaycasts = interactable;
    }

    private void CachePanel(RectTransform panelRect)
    {
        if (panelRect != null) panel = panelRect;
    }

    private static void PlayTransitionSfx(TransitionSfxSettings settings)
    {
        if (settings == null || !settings.enabled || string.IsNullOrWhiteSpace(settings.sfxId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager != null)
            audioManager.PlaySfx(settings.sfxId, Mathf.Clamp01(settings.volume));
    }

    private IEnumerator RunSequence(ProgressAnimationSettings progress, PanelAnimationSettings movement, Action onComplete)
    {
        if (panel == null)
            Debug.LogWarning("[ReadyTransitionProgressUI] Assign Ready/Panel RectTransform.", this);

        // Both animations use delays relative to the same button click. This supports
        // overlap and strict sequencing without relying on Button.OnClick order.
        bool opening = ReferenceEquals(movement, playPanel);
        TransitionSfxSettings sfx = opening ? openSfx : closeSfx;
        bool sfxPending = sfx != null && sfx.enabled && !string.IsNullOrWhiteSpace(sfx.sfxId);
        float sfxDelay = sfxPending ? Mathf.Max(0f, sfx.delay) : 0f;
        if (sfxPending && sfxDelay <= 0f)
        {
            PlayTransitionSfx(sfx);
            sfxPending = false;
        }
        float iconFadeStart = opening ? progress.startDelay : 0f;
        float totalDuration = Mathf.Max(Mathf.Max(progress.startDelay + progress.duration,
                                        movement.startDelay + movement.duration),
                                        iconFadeStart + lobbyIconFadeDuration);
        // 지연 SFX도 시퀀스에서 재생하여 중간 취소 시 사운드 예약이 남지 않도록 합니다.
        if (sfxPending)
            totalDuration = Mathf.Max(totalDuration, sfxDelay);
        float progressFrom = progress.useCurrentValueAsStart ? currentProgress : progress.from;
        float panelFrom = panel != null
            ? (movement.useCurrentPositionAsStart ? panel.anchoredPosition.x : movement.fromX)
            : movement.fromX;
        float actionFrom = Mathf.InverseLerp(backPanel.toX, playPanel.toX, panelFrom);
        float actionTo = opening ? 1f : 0f;
        ActionButtonProgress = actionFrom;
        float elapsed = 0f;
        bool backgroundHidden = false;
        EnsureLobbyIconCanvasGroup();
        float iconAlphaFrom = lobbyIconCanvasGroup != null ? lobbyIconCanvasGroup.alpha : (opening ? 1f : 0f);
        SetFooterAlpha(iconAlphaFrom);
        if (hideLobbyIconDuringReady && lobbyIconRoot != null && !lobbyIconRoot.activeSelf)
            lobbyIconRoot.SetActive(true);
        float backButtonFrom = readyBackButtonCanvasGroup != null ? readyBackButtonCanvasGroup.alpha : (opening ? 0f : 1f);
        float backButtonTo = opening ? 1f : 0f;
        SetReadyBackButtonAlpha(backButtonFrom, false);

        if (!progress.useCurrentValueAsStart) SetProgress(progress.from);
        if (panel != null && !movement.useCurrentPositionAsStart) SetAnchoredX(panel, movement.fromX);

        while (elapsed < totalDuration)
        {
            UpdateBackButtonLockColor();
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (sfxPending && elapsed >= sfxDelay)
            {
                PlayTransitionSfx(sfx);
                sfxPending = false;
            }

            if (elapsed >= progress.startDelay)
            {
                float t = progress.duration <= 0f ? 1f : Mathf.Clamp01((elapsed - progress.startDelay) / progress.duration);
                float eased = progress.easing != null ? progress.easing.Evaluate(t) : t;
                SetProgress(Mathf.LerpUnclamped(progressFrom, progress.to, eased));

                // Hide the background when the shader transition actually begins.
                if (!backgroundHidden)
                {
                    HideBackgroundPanel();
                    backgroundHidden = true;
                }
            }

            if (panel != null && elapsed >= movement.startDelay)
            {
                float t = movement.duration <= 0f ? 1f : Mathf.Clamp01((elapsed - movement.startDelay) / movement.duration);
                float eased = movement.easing != null ? movement.easing.Evaluate(t) : t;
                // Use linear movement time so the two button fades get equal time.
                ActionButtonProgress = Mathf.Lerp(actionFrom, actionTo, t);
                SetAnchoredX(panel, Mathf.LerpUnclamped(panelFrom, movement.toX, eased));
                SetReadyBackButtonAlpha(Mathf.LerpUnclamped(backButtonFrom, backButtonTo, eased), false);
            }

            if (hideLobbyIconDuringReady && lobbyIconRoot != null && elapsed >= iconFadeStart)
            {
                float fadeT = lobbyIconFadeDuration <= 0f ? 1f :
                    Mathf.Clamp01((elapsed - iconFadeStart) / lobbyIconFadeDuration);
                fadeT = fadeT * fadeT * (3f - 2f * fadeT);
                SetFooterAlpha(Mathf.Lerp(iconAlphaFrom, opening ? 0f : 1f, fadeT));
            }

            yield return null;
        }

        SetProgress(progress.to);
        if (!backgroundHidden) HideBackgroundPanel();
        if (panel != null) SetAnchoredX(panel, movement.toX);
        SetReadyBackButtonAlpha(backButtonTo, opening);
        SetBackButtonColorLock(false);
        // Restore original colors after the button becomes available again.
        if (!opening) UpdateBackButtonLockColor(true);
        ActionButtonProgress = actionTo;
        FinishLobbyIconFade(opening);
        panelSequence = null;
        onComplete?.Invoke();
    }

    private static void SetAnchoredX(RectTransform rect, float x)
    {
        Vector2 pos = rect.anchoredPosition;
        pos.x = x;
        rect.anchoredPosition = pos;
    }

    private void SetProgress(float value)
    {
        currentProgress = value;
        if (instanceMaterial == null) return;
        instanceMaterial.SetFloat(ProgressId, value);
        transitionGraphic.SetMaterialDirty();
    }
}
