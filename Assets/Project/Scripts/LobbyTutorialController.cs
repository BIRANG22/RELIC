using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

[DisallowMultipleComponent]
public sealed class LobbyTutorialController : MonoBehaviour
{

    // Each name matches a Phase in the ElricDialogue sheet.
    internal enum DialogueMode
    {
        None,
        Intro,
        CoreDebrief,
        Daily,
        CraftingLocked,
        CraftingUnlocked,
        ResonanceLocked,
        ResonanceNotEnough,
        ResonanceUnlocked,
        ErosionLocked
    }

    [Header("Dialogue")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private Image npcImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button nextButton;
    [SerializeField] private RectTransform nextButtonIndicator;
    [SerializeField] private string speakerNameKey = LocalizationKeys.Tutorial.SpeakerElric;

    [Header("Tutorial Input Blocker")]
    [Tooltip("튜토리얼 대화 중 뒤쪽 로비 UI/월드 오브젝트 클릭을 막는 전체 화면 레이캐스트 블로커입니다. 비어 있으면 런타임에 자동 생성합니다.")]
    [SerializeField] private GameObject tutorialInputBlocker;
    [Tooltip("DialoguePanel에 별도 Canvas가 없을 때 자동 생성 블로커가 사용할 Sorting Order입니다.")]
    [SerializeField] private int tutorialInputBlockerFallbackSortingOrder = 9049;

    [Header("Text Typewriter")]
    [Tooltip("1초에 표시할 글자 수입니다.")]
    [Min(1f)]
    [SerializeField] private float charactersPerSecond = 30f;

    [Header("문장 넘김 사운드")]
    [Tooltip("다음 문장으로 넘어갈 때 재생할 SFX입니다. AudioManager의 사운드 DB에서 선택합니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string lineAdvanceSoundId = AudioIds.Sfx.TutorialTextAdvance;

    [Tooltip("문장 넘김 사운드의 볼륨입니다.")]
    [SerializeField, Range(0f, 1f)]
    private float lineAdvanceSoundVolume = 0.5f;

    [Header("Next Button Indicator")]
    [Tooltip("NextButton의 자식 Image가 위아래로 움직이는 거리입니다.")]
    [Min(0f)]
    [SerializeField] private float indicatorMoveDistance = 6f;

    [Tooltip("NextButton의 자식 Image가 위아래로 움직이는 속도입니다.")]
    [Min(0f)]
    [SerializeField] private float indicatorMoveSpeed = 2.5f;

    [Header("Tutorial Display")]
    [SerializeField] private GameObject tutorialDisplay;
    [SerializeField] private GameObject fragmentGroup;
    [SerializeField] private Image[] fragmentImages = new Image[3];

    [Header("Fragment Transfer Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string fragmentTransferStartSoundId = "";
    [SerializeField, Range(0f, 1f)] private float fragmentTransferStartSoundVolume = 0.5f;

    [Header("Fragment Transfer Animation")]
    [Tooltip("튜토리얼에서 획득한 파편 3개가 이동할 Canvas UI 오브젝트입니다. RectTransform을 직접 지정합니다.")]
    [SerializeField] private RectTransform fragmentTransferUiTarget;
    [Tooltip("유물/연성제 획득과 동일한 공용 이동 이펙트입니다. 비워두면 LobbyRelicShopPresenter에 연결된 프리팹을 자동으로 사용합니다.")]
    [SerializeField] private ScreenSpaceTransferOrbEffect fragmentTransferEffectPrefab;
    [Tooltip("각 룬 이동 효과가 순서대로 출발하는 간격입니다. 앞 효과가 이동 중이어도 다음 효과가 출발합니다.")]
    [SerializeField, Min(0f)] private float fragmentTransferLaunchInterval = 0.12f;

    [Header("Starter Common Runes")]
    [Tooltip("첫 로비 튜토리얼에서 지급할 공용 룬 ID 3개입니다.")]
    [SerializeField] private string[] starterRuneIds = new string[3];

    [SerializeField] private GameObject demoEndingPanel;
    [SerializeField] private Button demoEndingConfirmButton;
    private static LobbyTutorialController activeDemoEnding;
    internal static Button DemoEndingButton => IsDemoEndingOpen ? activeDemoEnding.demoEndingConfirmButton : null;
    private static int demoEndingClosedFrame = -1;
    internal static bool BlocksLobbyInput => IsDemoEndingOpen || LobbyUnlockCinematic.IsPlaying || demoEndingClosedFrame == Time.frameCount;
    internal static bool IsDemoEndingOpen => activeDemoEnding != null && activeDemoEnding.demoEndingPanel != null && activeDemoEnding.demoEndingPanel.activeInHierarchy;

    private readonly List<ElricDialogueData> currentLines = new();
    private readonly System.Random dailyRandom = new();
    private int lastDailyIndex = -1;
    private DialogueMode dialogueMode;
    private int dialogueIndex;
    private Action featureLineFinished;
    private object modalOwnerBeforeFeatureLine;
    private bool starterRunesGrantedThisDialogue;
    private Coroutine typewriterCoroutine;
    private bool isTyping;
    private int currentDialogueCharacterCount;
    private Vector2 nextButtonIndicatorBasePosition;
    private bool hasNextButtonIndicatorBasePosition;
    private bool cameraPauseActive;
    private Coroutine fragmentTransferCoroutine;

    private sealed class FragmentTransferSnapshot
    {
        public Image SourceImage;
        public Color Color;
        public Vector2 ScreenPosition;
    }

    private sealed class FragmentTransferTrailGhost
    {
        public RectTransform Rect;
        public RawImage Image;
        public Vector3 StartScale;
        public Color StartColor;
        public float Age;
    }

    private Coroutine deferredSpeakerNameRoutine;

    public bool IsDialogueOpen => dialogueMode != DialogueMode.None;

    private void Awake()
    {
        AutoBindHierarchy();
        BindNextButton();
        BindDialoguePanelClick();
        SetDialogueVisible(false);
        SetTutorialDisplay(false);
        CacheNextButtonIndicatorPosition();
        SetNextButtonReady(false);
    }

    private void BindDialoguePanelClick()
    {
        if (dialoguePanel == null)
            return;

        // DialoguePanel의 Canvas 정렬 설정은 프리팹 인스펙터 값을 그대로 사용합니다.
        // 입력 블로커의 정렬 순서는 이 Canvas의 현재 Sorting Order를 기준으로 계산합니다.
        Canvas dialogueCanvas = dialoguePanel.GetComponent<Canvas>();
        if (dialogueCanvas != null && dialoguePanel.GetComponent<GraphicRaycaster>() == null)
            dialoguePanel.AddComponent<GraphicRaycaster>();

        // 패널의 빈 영역도 클릭 대상으로 만들기 위해 완전 투명 Image를 사용합니다.
        // 기존 자식 UI의 표시에는 영향을 주지 않으며 Raycast만 받습니다.
        Image clickSurface = dialoguePanel.GetComponent<Image>();
        if (clickSurface == null)
        {
            clickSurface = dialoguePanel.AddComponent<Image>();
            clickSurface.color = new Color(0f, 0f, 0f, 0f);
        }

        clickSurface.raycastTarget = true;

        LobbyTutorialDialogueClickRelay relay = dialoguePanel.GetComponent<LobbyTutorialDialogueClickRelay>();
        if (relay == null)
            relay = dialoguePanel.AddComponent<LobbyTutorialDialogueClickRelay>();

        relay.Setup(this);
    }

    internal void HandleDialoguePanelClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        AdvanceDialogue();
    }

    private IEnumerator Start()
    {
        // DataManager와 로비 런타임 데이터가 준비된 다음 최초 진입 여부를 확인합니다.
        while (DataManager.Instance == null || DataManager.Instance.LobbyRuntimeStore == null)
            yield return null;

        LobbyRuntimeData lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        if (lobby.TutorialProgress == LobbyTutorialProgress.WaitingForSetup)
        {
            // Saves created before the Ready dialogue was merged into the intro.
            lobby.TutorialProgress = LobbyTutorialProgress.FirstExpeditionAssigned;
            SaveTutorialProgressImmediately();
        }
        // The first lobby entrance after the tutorial must settle the earned
        // Dustium/materials and finish the conversion presentation first.
        // The normal Elric introduction then runs with the settled lobby state.
        if ((lobby.TutorialProgress == LobbyTutorialProgress.NotStarted || lobby.PendingCoreDebrief ||
             lobby.PendingCraftingNotice || lobby.PendingDemoEnding) &&
            PendingResearchSettlementService.HasPending(lobby))
        {
            ResearchResultPanelUI.TryOpenPendingResultOnLoadedScene();
            while (PendingResearchSettlementService.HasPending(lobby))
            {
                yield return null;
                lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
            }
            yield return null;
        }

        // 처음 해금된 제작은 작업대 연출을 모두 보여 준 뒤 대사를 시작합니다.
        if ((lobby.PendingCoreDebrief || lobby.PendingCraftingNotice) &&
            LobbyUnlockCinematic.TryPlay(LobbyFeature.Crafting))
        {
            while (LobbyUnlockCinematic.IsPlaying)
                yield return null;
            lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        }

        if (lobby.PendingCoreDebrief)
        {
            BeginDialogue(DialogueMode.CoreDebrief);
        }
        else if (lobby.PendingCraftingNotice)
        {
            // The materials came home from a defeat. Only announce the workbench.
            BeginDialogue(DialogueMode.CraftingUnlocked);
        }
        else if (lobby.PendingDemoEnding)
            ShowDemoEnding();
        else if (lobby.TutorialProgress == LobbyTutorialProgress.NotStarted)
        {
            // 최초 튜토리얼은 씬 전환이 화면을 가리고 있는 동안 미리 준비합니다.
            // 일반 로비 화면이 먼저 노출된 뒤 패널이 켜지는 깜빡임을 방지합니다.
            BeginDialogue(DialogueMode.Intro);
        }
    }

    private void ShowDemoEnding()
    {
        if (demoEndingPanel == null || demoEndingConfirmButton == null)
        {
            Debug.LogError("[LobbyTutorialController] Missing demo ending references.", this);
            return;
        }

        LobbyPositionModalInputBlocker.Block(this);
        AcquireCameraPause();
        activeDemoEnding = this;
        demoEndingPanel.transform.SetAsLastSibling();
        demoEndingConfirmButton.onClick.RemoveListener(ConfirmDemoEnding);
        demoEndingConfirmButton.onClick.AddListener(ConfirmDemoEnding);
        demoEndingConfirmButton.interactable = true;
        demoEndingConfirmButton.gameObject.SetActive(true);
        demoEndingPanel.SetActive(true);
    }

    public void ConfirmDemoEnding()
    {
        if (!IsDemoEndingOpen || activeDemoEnding != this) return;
        var lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        demoEndingClosedFrame = Time.frameCount;
        lobby.PendingDemoEnding = false;
        activeDemoEnding = null;
        demoEndingPanel.SetActive(false);
        LobbyPositionModalInputBlocker.Unblock(this);
        ReleaseCameraPause();
        SaveTutorialProgressImmediately();
    }

    private void Update()
    {
        if (IsDemoEndingOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                ConfirmDemoEnding();
            return;
        }
        UpdateNextButtonIndicatorMotion();

        // 튜토리얼 대화가 진행 중일 때는 Space 키도 마우스 클릭과 동일하게 처리합니다.
        if (dialogueMode != DialogueMode.None && Input.GetKeyDown(KeyCode.Space))
            AdvanceDialogue();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        if (deferredSpeakerNameRoutine != null)
        {
            StopCoroutine(deferredSpeakerNameRoutine);
            deferredSpeakerNameRoutine = null;
        }

        StopTypewriter();
        SetTutorialInputBlockerVisible(false);
        LobbyPositionModalInputBlocker.Unblock(this);
        ReleaseCameraPause();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnLocaleChanged(Locale _)
    {
        if (dialogueMode != DialogueMode.None)
            RefreshDialogueStep();
    }

    private void OnDestroy()
    {
        if (nextButton != null)
            nextButton.onClick.RemoveListener(AdvanceDialogue);

        SetTutorialInputBlockerVisible(false);
        LobbyPositionModalInputBlocker.Unblock(this);
        ReleaseCameraPause();

    }

    public void TryInteractWithElric()
    {
        if (IsDialogueOpen || BlocksLobbyInput || LobbyPositionModalInputBlocker.IsBlockedByAnother(this) ||
            DataManager.Instance == null || DataManager.Instance.LobbyRuntimeStore == null)
            return;

        var lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        if (PendingResearchSettlementService.HasPending(lobby) || lobby.PendingDemoEnding)
            return;
        if (lobby.TutorialProgress == LobbyTutorialProgress.NotStarted)
            BeginDialogue(DialogueMode.Intro);
        else
            BeginDialogue(DialogueMode.Daily);
    }

    /// <summary>
    /// 로비 기능의 잠금 안내나 해금 대사를 재생합니다.
    /// 대사를 재생할 수 없는 상태이면 false를 반환하므로 호출한 쪽에서 기본 경고를 표시합니다.
    /// </summary>
    internal static bool TryShowFeatureLine(DialogueMode mode, Action onFinished = null)
    {
        LobbyTutorialController controller = FindFirstObjectByType<LobbyTutorialController>();
        return controller != null && controller.BeginFeatureLine(mode, onFinished);
    }

    private bool BeginFeatureLine(DialogueMode mode, Action onFinished)
    {
        LobbyRuntimeData lobby = DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
        if (lobby == null)
            return false;

        // 다른 대사나 정산, 엔딩이 진행 중이면 입력만 무시합니다.
        if (IsDialogueOpen || BlocksLobbyInput || lobby.PendingDemoEnding ||
            PendingResearchSettlementService.HasPending(lobby))
            return true;

        // 열려 있는 패널 위에서 대사가 나온 경우, 끝난 뒤 그 패널의 입력 차단을 되돌립니다.
        object modalOwner = LobbyPositionModalInputBlocker.Owner;
        BeginDialogue(mode);
        if (!IsDialogueOpen)
            return false;

        modalOwnerBeforeFeatureLine = modalOwner;
        featureLineFinished = onFinished;
        return true;
    }

    private void FinishFeatureLine()
    {
        object modalOwner = modalOwnerBeforeFeatureLine;
        Action onFinished = featureLineFinished;
        modalOwnerBeforeFeatureLine = null;
        featureLineFinished = null;

        if (modalOwner != null && !(modalOwner is UnityEngine.Object unityOwner && unityOwner == null))
            LobbyPositionModalInputBlocker.Block(modalOwner);
        onFinished?.Invoke();
    }

    private void BeginDialogue(DialogueMode mode)
    {
        currentLines.Clear();
        string phase = mode.ToString();
        foreach (var row in DataManager.Instance.ElricDialogue)
            if (string.Equals(row.Phase, phase, StringComparison.OrdinalIgnoreCase))
                currentLines.Add(row);

        if (currentLines.Count == 0)
        {
            Debug.LogWarning($"[ElricDialogue] No rows for {phase}.", this);
            return;
        }

        dialogueMode = mode;
        dialogueIndex = 0;
        if (mode == DialogueMode.Daily)
        {
            // Draw from the remaining lines without consuming the battle RNG.
            int count = currentLines.Count;
            bool skipLast = count > 1 && lastDailyIndex >= 0 && lastDailyIndex < count;
            dialogueIndex = dailyRandom.Next(skipLast ? count - 1 : count);
            if (skipLast && dialogueIndex >= lastDailyIndex) dialogueIndex++;
            lastDailyIndex = dialogueIndex;
        }
        starterRunesGrantedThisDialogue = false;
        SetDialogueVisible(true);
        RefreshDialogueStep();
    }

    private void AdvanceDialogue()
    {
        if (dialogueMode == DialogueMode.None)
            return;

        // 인트로와 동일하게 타이핑 중 클릭하면 현재 문장을 즉시 전부 표시합니다.
        // 문장이 모두 표시된 상태에서 다시 클릭해야 다음 대사로 넘어갑니다.
        if (isTyping)
        {
            CompleteTypewriterImmediately();
            return;
        }

        dialogueIndex++;

        if (dialogueMode == DialogueMode.Daily || dialogueIndex >= currentLines.Count)
        {
            FinishDialogue();
            return;
        }

        PlayLineAdvanceSound();
        RefreshDialogueStep();
    }

    /// <summary>
    /// 다음 문장으로 넘어갈 때 AudioManager에 등록된 SFX를 재생합니다.
    /// </summary>
    private void PlayLineAdvanceSound()
    {
        if (string.IsNullOrWhiteSpace(lineAdvanceSoundId))
            return;

        if (AudioManager.Instance == null)
        {
            Debug.LogWarning(
                $"[{nameof(LobbyTutorialController)}] AudioManager.Instance를 찾지 못했습니다. 문장 넘김 사운드를 재생할 수 없습니다.",
                this);
            return;
        }

        AudioManager.Instance.PlaySfx(lineAdvanceSoundId, Mathf.Clamp01(lineAdvanceSoundVolume));
    }

    private void RefreshDialogueStep()
    {
        ApplySpeakerName();
        ScheduleDeferredSpeakerNameRefresh();

        var line = currentLines[dialogueIndex];
        if (dialogueMode == DialogueMode.Intro)
            ApplyIntroDisplay(line.GrantFragments);
        else
            SetTutorialDisplay(false);

        var locale = LocalizationSettings.SelectedLocale;
        bool korean = locale == null || locale.Identifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
        string text = korean ? line.TextKO : GameLocalization.Get(line.DialogueId, line.TextKO);
        if (dialogueMode == DialogueMode.ResonanceNotEnough)
            text = text.Replace("{0}", LobbyFeatureLocks.ResonanceUnlockCost.ToString());
        StartTypewriter(text);
    }

    private void ApplySpeakerName()
    {
        if (nameText != null)
            nameText.text = GameLocalization.Get(speakerNameKey);
    }

    private void ScheduleDeferredSpeakerNameRefresh()
    {
        if (!isActiveAndEnabled)
            return;

        if (deferredSpeakerNameRoutine != null)
            StopCoroutine(deferredSpeakerNameRoutine);

        deferredSpeakerNameRoutine = StartCoroutine(ApplySpeakerNameNextFrame());
    }

    private IEnumerator ApplySpeakerNameNextFrame()
    {
        // DialoguePanel 최초 활성화 직후 로컬라이즈 컴포넌트가 기본 텍스트를 다시 적용할 수 있으므로
        // 한 프레임 뒤 현재 언어의 NPC 이름을 최종 적용합니다.
        yield return null;
        deferredSpeakerNameRoutine = null;
        ApplySpeakerName();
    }

    private void StartTypewriter(string line)
    {
        StopTypewriter();
        SetNextButtonReady(false);

        if (dialogueText == null)
        {
            SetNextButtonReady(true);
            return;
        }

        dialogueText.text = line ?? string.Empty;
        dialogueText.maxVisibleCharacters = 0;
        LocaleTMPFontGuard.Prepare(dialogueText);
        dialogueText.ForceMeshUpdate();
        currentDialogueCharacterCount = dialogueText.textInfo.characterCount;

        typewriterCoroutine = StartCoroutine(TypeDialogueLine());

        // 타이핑 중에도 클릭을 받아 현재 문장을 즉시 완성할 수 있게 합니다.
        if (nextButton != null)
            nextButton.interactable = true;
    }

    private IEnumerator TypeDialogueLine()
    {
        isTyping = true;

        if (currentDialogueCharacterCount <= 0)
        {
            CompleteTypewriter();
            yield break;
        }

        float secondsPerCharacter = 1f / Mathf.Max(1f, charactersPerSecond);
        float accumulatedTime = 0f;
        int visibleCharacters = 0;

        while (visibleCharacters < currentDialogueCharacterCount)
        {
            accumulatedTime += Time.unscaledDeltaTime;

            while (accumulatedTime >= secondsPerCharacter &&
                   visibleCharacters < currentDialogueCharacterCount)
            {
                accumulatedTime -= secondsPerCharacter;
                visibleCharacters++;
                dialogueText.maxVisibleCharacters = visibleCharacters;
            }

            yield return null;
        }

        CompleteTypewriter();
    }

    private void CompleteTypewriter()
    {
        if (dialogueText != null)
            dialogueText.maxVisibleCharacters = currentDialogueCharacterCount;

        isTyping = false;
        typewriterCoroutine = null;
        SetNextButtonReady(true);
    }

    private void CompleteTypewriterImmediately()
    {
        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
        }

        if (dialogueText != null)
            dialogueText.maxVisibleCharacters = currentDialogueCharacterCount;

        isTyping = false;
        SetNextButtonReady(true);
    }

    private void StopTypewriter()
    {
        if (typewriterCoroutine != null)
        {
            StopCoroutine(typewriterCoroutine);
            typewriterCoroutine = null;
        }

        isTyping = false;
    }

    private void ApplyIntroDisplay(bool grantFragments)
    {
        SetTutorialDisplay(grantFragments || starterRunesGrantedThisDialogue);
        if (!grantFragments || starterRunesGrantedThisDialogue) return;

        ApplyStarterRuneIcons();
        GrantStarterRunes();
        starterRunesGrantedThisDialogue = true;
    }

    private void FinishDialogue()
    {
        StopTypewriter();
        SetNextButtonReady(false);

        DialogueMode finishedMode = dialogueMode;
        List<FragmentTransferSnapshot> fragmentTransferSnapshots = finishedMode == DialogueMode.Intro && starterRunesGrantedThisDialogue
            ? CaptureFragmentTransferSnapshots()
            : null;

        dialogueMode = DialogueMode.None;
        dialogueIndex = 0;

        // 마지막 문장까지 원본 Fragment를 유지한 뒤, 패널이 닫힌 다음 순차 이동 연출을 시작합니다.
        SetDialogueVisible(false);

        if (fragmentTransferSnapshots != null)
            StartFragmentTransfer(fragmentTransferSnapshots);
        else
            SetTutorialDisplay(false);

        if (finishedMode == DialogueMode.Daily || DataManager.Instance == null || DataManager.Instance.LobbyRuntimeStore == null)
            return;

        if (finishedMode != DialogueMode.Intro && finishedMode != DialogueMode.CoreDebrief &&
            finishedMode != DialogueMode.CraftingUnlocked)
        {
            FinishFeatureLine();
            return;
        }

        LobbyRuntimeData lobby = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();

        if (finishedMode == DialogueMode.Intro)
        {
            lobby.TutorialProgress = LobbyTutorialProgress.FirstExpeditionAssigned;
            SaveTutorialProgressImmediately();
        }

        if ((finishedMode == DialogueMode.CoreDebrief || finishedMode == DialogueMode.CraftingUnlocked) &&
            lobby.CompleteCoreDebrief())
        {
            SaveTutorialProgressImmediately();
            if (lobby.PendingDemoEnding)
                ShowDemoEnding();
        }
    }

    private List<FragmentTransferSnapshot> CaptureFragmentTransferSnapshots()
    {
        var snapshots = new List<FragmentTransferSnapshot>();
        if (fragmentImages == null)
            return snapshots;

        for (int i = 0; i < fragmentImages.Length; i++)
        {
            Image source = fragmentImages[i];
            if (source == null || source.sprite == null)
                continue;

            RectTransform sourceRect = source.rectTransform;
            Camera sourceCamera = ResolveUiCamera(sourceRect);
            snapshots.Add(new FragmentTransferSnapshot
            {
                SourceImage = source,
                Color = ResolveStarterRuneRarityColor(i, source.color),
                ScreenPosition = GetRectScreenCenter(sourceRect, sourceCamera)
            });
        }

        return snapshots;
    }

    private Color ResolveStarterRuneRarityColor(int index, Color fallbackColor)
    {
        if (starterRuneIds == null || index < 0 || index >= starterRuneIds.Length)
            return fallbackColor;

        string runeId = starterRuneIds[index];
        if (string.IsNullOrWhiteSpace(runeId) || DataManager.Instance?.RuneDatabase == null)
            return fallbackColor;

        if (!DataManager.Instance.RuneDatabase.TryGet(runeId.Trim(), out RuneData runeData) ||
            runeData == null || string.IsNullOrWhiteSpace(runeData.Rarity))
        {
            return fallbackColor;
        }

        Color rarityColor;
        if (!RecordPanelUI.TryGetCachedRarityDisplayColor(runeData.Rarity, out rarityColor))
        {
            RecordPanelUI[] panels = FindObjectsByType<RecordPanelUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            rarityColor = panels.Length > 0
                ? panels[0].GetRarityDisplayColor(runeData.Rarity)
                : fallbackColor;
        }

        rarityColor.a = fallbackColor.a;
        return rarityColor;
    }

    private void StartFragmentTransfer(List<FragmentTransferSnapshot> snapshots)
    {
        if (snapshots == null || snapshots.Count == 0)
        {
            SetTutorialDisplay(false);
            return;
        }

        if (fragmentTransferCoroutine != null)
            StopCoroutine(fragmentTransferCoroutine);

        fragmentTransferCoroutine = StartCoroutine(PlayFragmentTransferRoutine(snapshots));
    }

    private IEnumerator PlayFragmentTransferRoutine(List<FragmentTransferSnapshot> snapshots)
    {
        ResolveFragmentTransferEffectPrefab();

        if (fragmentTransferUiTarget == null || fragmentTransferEffectPrefab == null)
        {
            if (fragmentTransferUiTarget == null)
                Debug.LogWarning("[LobbyTutorialController] 파편 이동 목표 UI(RectTransform)가 지정되지 않았습니다.", this);

            if (fragmentTransferEffectPrefab == null)
                Debug.LogWarning("[LobbyTutorialController] 파편 이동 이펙트 프리팹이 지정되지 않았습니다.", this);

            SetTutorialDisplay(false);
            fragmentTransferCoroutine = null;
            yield break;
        }

        // 공용 이펙트는 Screen Space 좌표를 사용하므로 Canvas의 실제 화면 중심을 목표로 삼습니다.
        // Overlay/Camera/World Space Canvas 모두 동일한 좌표 변환을 사용합니다.
        Vector2 targetScreenPosition = GetRectScreenCenter(
            fragmentTransferUiTarget, ResolveUiCamera(fragmentTransferUiTarget));

        for (int i = 0; i < snapshots.Count; i++)
        {
            FragmentTransferSnapshot snapshot = snapshots[i];
            if (snapshot == null || snapshot.SourceImage == null)
                continue;

            snapshot.SourceImage.gameObject.SetActive(false);
            PlayFragmentTransferStartSound();

            ScreenSpaceTransferOrbEffect effect = Instantiate(fragmentTransferEffectPrefab);
            effect.PlayDetached(snapshot.ScreenPosition, targetScreenPosition, snapshot.Color);

            if (i < snapshots.Count - 1 && fragmentTransferLaunchInterval > 0f)
                yield return new WaitForSecondsRealtime(fragmentTransferLaunchInterval);
        }

        SetTutorialDisplay(false);
        fragmentTransferCoroutine = null;
    }

    private void PlayFragmentTransferStartSound()
    {
        if (string.IsNullOrWhiteSpace(fragmentTransferStartSoundId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
            return;

        audioManager.PlaySfx(
            fragmentTransferStartSoundId,
            Mathf.Clamp01(fragmentTransferStartSoundVolume));
    }

    private void ResolveFragmentTransferEffectPrefab()
    {
        if (fragmentTransferEffectPrefab != null)
            return;

        LobbyRelicShopPresenter relicShop = FindFirstObjectByType<LobbyRelicShopPresenter>(FindObjectsInactive.Include);
        if (relicShop != null)
            fragmentTransferEffectPrefab = relicShop.ScreenSpaceTransferEffectPrefab;
    }

    private Canvas ResolveFragmentTransferCanvas()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            return canvas;

        if (fragmentTransferUiTarget != null)
            return fragmentTransferUiTarget.GetComponentInParent<Canvas>();

        return null;
    }

    private static RectTransform ResolveTransferEffectParent(Canvas transferCanvas)
    {
        if (transferCanvas == null)
            return null;

        RectTransform contentRoot =
            ResolutionCanvasViewportFitter.ResolveContentRoot(transferCanvas.transform);
        return contentRoot != null ? contentRoot : transferCanvas.transform as RectTransform;
    }

    private static Camera ResolveUiCamera(RectTransform targetRect)
    {
        if (targetRect == null)
            return null;

        Canvas targetCanvas = targetRect.GetComponentInParent<Canvas>();
        if (targetCanvas == null || targetCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return targetCanvas.worldCamera != null ? targetCanvas.worldCamera : Camera.main;
    }

    private static Vector2 GetRectScreenCenter(RectTransform targetRect, Camera fallbackCamera)
    {
        if (targetRect == null)
            return Vector2.zero;

        Canvas targetCanvas = targetRect.GetComponentInParent<Canvas>();
        Camera uiCamera = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (targetCanvas.worldCamera != null ? targetCanvas.worldCamera : fallbackCamera)
            : null;

        Vector3[] corners = new Vector3[4];
        targetRect.GetWorldCorners(corners);
        Vector3 worldCenter = (corners[0] + corners[2]) * 0.5f;
        return RectTransformUtility.WorldToScreenPoint(uiCamera, worldCenter);
    }

    private static Vector2 ScreenToUiLocalPosition(
        Canvas canvas,
        RectTransform coordinateRoot,
        Vector2 screenPosition)
    {
        if (canvas == null)
            return Vector2.zero;

        RectTransform targetRect = coordinateRoot != null
            ? coordinateRoot
            : canvas.transform as RectTransform;
        if (targetRect == null)
            return Vector2.zero;

        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            targetRect, screenPosition, uiCamera, out Vector2 localPoint)
            ? localPoint
            : Vector2.zero;
    }

    private static float EaseInCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    private static float EaseInQuint(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t * t * t;
    }

    private static GameObject FindSceneObject(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform candidate = all[i];
            if (candidate == null || candidate.name != objectName)
                continue;

            GameObject gameObject = candidate.gameObject;
            if (!gameObject.scene.IsValid())
                continue;

            return gameObject;
        }

        return null;
    }

    private void SaveTutorialProgressImmediately()
    {
        if (SaveSystem.Instance == null)
        {
            Debug.LogWarning(
                "[LobbyTutorialController] SaveSystem.Instance를 찾지 못해 튜토리얼 진행 상태를 즉시 저장하지 못했습니다.",
                this);
            return;
        }

        if (!SaveSystem.Instance.SaveCurrentProgress())
        {
            Debug.LogWarning(
                "[LobbyTutorialController] 튜토리얼 진행 상태 즉시 저장에 실패했습니다.",
                this);
        }
    }

    private void GrantStarterRunes()
    {
        if (DataManager.Instance == null || starterRuneIds == null)
            return;

        for (int i = 0; i < starterRuneIds.Length; i++)
        {
            string runeId = starterRuneIds[i];
            if (string.IsNullOrWhiteSpace(runeId))
                continue;

            RecordDiscoveryService.RegisterRune(DataManager.Instance, runeId.Trim());
        }
    }

    private void ApplyStarterRuneIcons()
    {
        if (fragmentImages == null || starterRuneIds == null)
            return;

        RuneIconDatabase iconDatabase = DataManager.Instance != null
            ? DataManager.Instance.RuneIconDatabase
            : null;

        int count = Mathf.Min(fragmentImages.Length, starterRuneIds.Length);
        for (int i = 0; i < count; i++)
        {
            Image image = fragmentImages[i];
            if (image == null)
                continue;

            string runeId = starterRuneIds[i];
            if (iconDatabase != null &&
                !string.IsNullOrWhiteSpace(runeId) &&
                iconDatabase.TryGetIcon(runeId.Trim(), out Sprite icon))
            {
                image.sprite = icon;
                image.enabled = true;
            }
        }
    }

    private void BindNextButton()
    {
        if (nextButton == null)
            return;

        nextButton.onClick.RemoveListener(AdvanceDialogue);
        nextButton.onClick.AddListener(AdvanceDialogue);
    }

    private void SetDialogueVisible(bool visible)
    {
        // DialoguePanel보다 바로 아래 Sorting Order의 투명 레이캐스트 블로커를 먼저 켜서
        // 튜토리얼 중 뒤쪽 로비 버튼과 월드 오브젝트가 클릭되지 않도록 합니다.
        SetTutorialInputBlockerVisible(visible);

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(visible);

            // Ready_Panel / Info_Panel이 열린 직후 첫 출발 대사가 시작될 때
            // 대화 패널이 준비 UI 뒤에 가려지지 않도록 같은 부모의 최상단으로 올립니다.
            if (visible)
                dialoguePanel.transform.SetAsLastSibling();
        }

        SetNpcImageVisible(visible);

        if (visible)
        {
            LobbyPositionModalInputBlocker.Block(this);
            AcquireCameraPause();
        }
        else
        {
            LobbyPositionModalInputBlocker.Unblock(this);
            ReleaseCameraPause();
        }
    }

    private void SetTutorialInputBlockerVisible(bool visible)
    {
        if (visible)
            EnsureTutorialInputBlocker();

        if (tutorialInputBlocker == null)
            return;

        tutorialInputBlocker.SetActive(visible);

        if (!visible)
            return;

        tutorialInputBlocker.transform.SetAsLastSibling();

        // 블로커를 앞으로 올린 뒤 DialoguePanel을 한 번 더 마지막 형제로 보내
        // Next 버튼을 포함한 대화 UI가 블로커 위에서 입력을 받도록 보장합니다.
        if (dialoguePanel != null)
            dialoguePanel.transform.SetAsLastSibling();
    }

    private void EnsureTutorialInputBlocker()
    {
        if (tutorialInputBlocker != null)
        {
            ConfigureTutorialInputBlocker(tutorialInputBlocker);
            return;
        }

        Transform parent = dialoguePanel != null && dialoguePanel.transform.parent != null
            ? dialoguePanel.transform.parent
            : transform;

        tutorialInputBlocker = new GameObject(
            "TutorialInputBlocker",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(GraphicRaycaster),
            typeof(Image));

        RectTransform rect = tutorialInputBlocker.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;

        ConfigureTutorialInputBlocker(tutorialInputBlocker);
    }

    private void ConfigureTutorialInputBlocker(GameObject blocker)
    {
        if (blocker == null)
            return;

        Image blockerImage = blocker.GetComponent<Image>();
        if (blockerImage == null)
            blockerImage = blocker.AddComponent<Image>();

        // 완전히 투명하지만 Raycast Target은 유지합니다.
        blockerImage.color = new Color(0f, 0f, 0f, 0f);
        blockerImage.raycastTarget = true;

        Canvas blockerCanvas = blocker.GetComponent<Canvas>();
        if (blockerCanvas == null)
            blockerCanvas = blocker.AddComponent<Canvas>();

        blockerCanvas.overrideSorting = true;

        int blockerSortingOrder = tutorialInputBlockerFallbackSortingOrder;
        if (dialoguePanel != null)
        {
            Canvas dialogueCanvas = dialoguePanel.GetComponent<Canvas>();
            if (dialogueCanvas != null)
                blockerSortingOrder = dialogueCanvas.sortingOrder - 1;
        }

        blockerCanvas.sortingOrder = blockerSortingOrder;

        if (blocker.GetComponent<GraphicRaycaster>() == null)
            blocker.AddComponent<GraphicRaycaster>();
    }

    private void AcquireCameraPause()
    {
        if (cameraPauseActive)
            return;

        CameraMouseParallaxController.BeginUiPanelPause();
        cameraPauseActive = true;
    }

    private void ReleaseCameraPause()
    {
        if (!cameraPauseActive)
            return;

        CameraMouseParallaxController.EndUiPanelPause();
        cameraPauseActive = false;
    }


    private void SetNextButtonReady(bool ready)
    {
        if (nextButton != null)
            nextButton.interactable = ready;

        if (nextButtonIndicator != null)
        {
            if (ready)
            {
                CacheNextButtonIndicatorPosition();
                nextButtonIndicator.anchoredPosition = nextButtonIndicatorBasePosition;
            }

            nextButtonIndicator.gameObject.SetActive(ready);
        }
    }

    private void CacheNextButtonIndicatorPosition()
    {
        if (nextButtonIndicator == null || hasNextButtonIndicatorBasePosition)
            return;

        nextButtonIndicatorBasePosition = nextButtonIndicator.anchoredPosition;
        hasNextButtonIndicatorBasePosition = true;
    }

    private void UpdateNextButtonIndicatorMotion()
    {
        if (nextButtonIndicator == null ||
            !nextButtonIndicator.gameObject.activeInHierarchy ||
            !hasNextButtonIndicatorBasePosition)
        {
            return;
        }

        float offsetY = Mathf.Sin(Time.unscaledTime * indicatorMoveSpeed * Mathf.PI * 2f) *
                        indicatorMoveDistance;
        nextButtonIndicator.anchoredPosition =
            nextButtonIndicatorBasePosition + new Vector2(0f, offsetY);
    }


    /// <summary>
    /// 대화 NPC 이미지를 표시하거나 숨깁니다.
    /// 이후 페이드, 스케일 등의 초상화 연출은 이 메서드를 확장해서 적용할 수 있습니다.
    /// </summary>
    private void SetNpcImageVisible(bool visible)
    {
        if (npcImage != null)
            npcImage.gameObject.SetActive(visible);
    }

    private void SetTutorialDisplay(bool showFragments)
    {
        if (tutorialDisplay != null)
            tutorialDisplay.SetActive(showFragments);

        if (fragmentGroup != null)
            fragmentGroup.SetActive(showFragments);
    }

    private void AutoBindHierarchy()
    {
        if (dialoguePanel == null)
            dialoguePanel = FindChildGameObject(transform, "DialoguePanel");

        if (tutorialDisplay == null)
            tutorialDisplay = FindChildGameObject(transform, "TutorialDisplay");

        if (dialoguePanel != null)
        {
            Transform dialogueRoot = dialoguePanel.transform;

            if (npcImage == null)
                npcImage = FindChildComponent<Image>(dialogueRoot, "NpcImage");

            if (nameText == null)
                nameText = FindChildComponent<TMP_Text>(dialogueRoot, "NameText");

            if (dialogueText == null)
                dialogueText = FindChildComponent<TMP_Text>(dialogueRoot, "DialogueText");

            if (nextButton == null)
                nextButton = FindChildComponent<Button>(dialogueRoot, "NextButton");

            if (nextButtonIndicator == null && nextButton != null)
            {
                GameObject indicatorObject = FindChildGameObject(nextButton.transform, "Image");
                if (indicatorObject != null)
                    nextButtonIndicator = indicatorObject.GetComponent<RectTransform>();
            }
        }

        if (tutorialDisplay != null)
        {
            Transform displayRoot = tutorialDisplay.transform;

            if (fragmentGroup == null)
                fragmentGroup = FindChildGameObject(displayRoot, "FragmentGroup");
        }

        AutoBindFragmentImages();
        ResolveFragmentTransferEffectPrefab();
    }

    private void AutoBindFragmentImages()
    {
        if (fragmentGroup == null)
            return;

        if (fragmentImages == null || fragmentImages.Length != 3)
            fragmentImages = new Image[3];

        for (int i = 0; i < fragmentImages.Length; i++)
        {
            if (fragmentImages[i] != null)
                continue;

            string objectName = "Fragment0" + (i + 1);
            fragmentImages[i] = FindChildComponent<Image>(fragmentGroup.transform, objectName);
        }
    }

    private static GameObject FindChildGameObject(Transform root, string objectName)
    {
        if (root == null)
            return null;

        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != null && child.name == objectName)
                return child.gameObject;
        }

        return null;
    }

    private static T FindChildComponent<T>(Transform root, string objectName) where T : Component
    {
        GameObject target = FindChildGameObject(root, objectName);
        return target != null ? target.GetComponent<T>() : null;
    }
}

/// <summary>
/// DialoguePanel의 빈 영역/텍스트 영역 클릭을 LobbyTutorialController의 다음 대사 입력으로 전달합니다.
/// NextButton처럼 자체 클릭 핸들러가 있는 자식은 기존 Button 처리를 그대로 사용합니다.
/// </summary>
public sealed class LobbyTutorialDialogueClickRelay : MonoBehaviour, IPointerClickHandler
{
    private LobbyTutorialController owner;

    public void Setup(LobbyTutorialController controller)
    {
        owner = controller;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        owner?.HandleDialoguePanelClick(eventData);
    }
}

