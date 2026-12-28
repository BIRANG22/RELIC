using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Object = UnityEngine.Object;

public class BattleRewardPanelUI : MonoBehaviour
{
    private const int MaxBagItemCount = 8;

    [Header("Reward List")]
    [SerializeField] private Transform rewardRoot;
    [SerializeField] private BattleRewardSlotUI rewardSlotPrefab;
    [Tooltip("보상 슬롯을 하나씩 생성할 때의 간격(초)입니다.")]
    [Min(0f)][SerializeField] private float rewardSpawnInterval = 0.15f;
    [Header("Reward Slot Spawn SFX")]
    [Tooltip("보상 슬롯이 하나씩 생성될 때마다 SFX를 재생합니다.")]
    [SerializeField] private bool playRewardSlotSpawnSfx = true;
    [Tooltip("사운드 데이터베이스에 등록된 슬롯 등장 SFX ID입니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string rewardSlotSpawnSfxId;
    [Range(0f, 1f)][SerializeField] private float rewardSlotSpawnSfxVolume = 1f;

    [Header("Reward Reveal Animation")]
    [Tooltip("각 보상 슬롯이 완전히 나타날 때까지 걸리는 시간(초)입니다.")]
    [Min(0f)][SerializeField] private float rewardRevealDuration = 0.35f;
    [Tooltip("보상 슬롯 내용이 아래에서 시작하는 거리(UI 단위)입니다.")]
    [Min(0f)][SerializeField] private float rewardStartOffsetY = 40f;
    [Tooltip("아래에서 위로 등장할 때 사용할 이동 곡선입니다.")]
    [SerializeField] private AnimationCurve rewardRevealCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Header("Reward Dismiss Animation")]
    [Tooltip("획득한 보상 슬롯이 위로 이동하며 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float rewardDismissDuration = 0.25f;
    [Tooltip("획득한 보상 슬롯이 사라질 때 위로 이동하는 거리(UI 단위)입니다.")]
    [SerializeField, Min(0f)] private float rewardDismissOffsetY = 40f;
    [Tooltip("보상 슬롯 퇴장 시 사용할 이동 곡선입니다.")]
    [SerializeField] private AnimationCurve rewardDismissCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Header("Reward Slot Reflow Animation")]
    [Tooltip("보상 슬롯이 사라진 후 남은 슬롯들이 빈자리로 이동하는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float rewardReflowDuration = 0.25f;
    [Tooltip("남은 보상 슬롯의 위치 이동 곡선입니다.")]
    [SerializeField] private AnimationCurve rewardReflowCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private Sprite remnantIcon;
    [SerializeField] private Color remnantIconColor = Color.white;
    [Tooltip("유물 보상에 공통으로 표시할 아이콘입니다.")]
    [SerializeField] private Sprite relicRewardIcon;
    [Tooltip("기억 보상에 공통으로 표시할 아이콘입니다.")]
    [SerializeField] private Sprite memoryRewardIcon;

    [Header("Reward Transfer Effect")]
    [Tooltip("재료 아이템과 레드 더스티움 획득 시 재생할 화면 공간 이동 효과입니다.")]
    [SerializeField] private ScreenSpaceTransferOrbEffect screenSpaceTransferEffectPrefab;
    [Tooltip("레드 더스티움 획득 이동 연출 색상입니다.")]
    [SerializeField] private Color remnantTransferEffectColor = new Color32(0x9F, 0x2B, 0x2B, 0xFF);
    [Tooltip("아이템 획득 이동 연출 색상입니다.")]
    [SerializeField] private Color itemTransferEffectColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("보상 이동 효과가 도착할 MenuRoot/BagButton입니다.")]
    [SerializeField] private RectTransform rewardTransferTarget;
    [SerializeField] private BattleBagPanelUI rewardBag;
    [Tooltip("레드 더스티움 보상 이동 효과가 도착할 별도 타겟입니다. 미설정 시 기존 Reward Transfer Target을 사용합니다.")]
    [SerializeField] private RectTransform remnantTransferTarget;

    [Header("Gain Button")]
    [Tooltip("자동 획득 시 보상 사이의 간격(초)입니다.")]
    [Min(0f)][SerializeField] private float gainInterval = 0.2f;
    [Tooltip("한 번 누르면 남은 보상을 순서대로 모두 수령하는 버튼입니다.")]
    [SerializeField] private Button gainButton;
    [Tooltip("GainButton 하위의 Text (TMP)입니다.")]
    [SerializeField] private TMP_Text gainButtonText;

    [Header("Legacy Confirm Button")]
    [SerializeField] private Button confirmButton;

    [Header("Reward Equip Panel")]

    [Header("After Reward")]
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private GameObject mapPanel;

    private readonly List<BattleRewardData> currentRewards = new();
    private readonly List<BattleRewardData> claimedRewards = new();
    private readonly List<BattleRewardSlotUI> activeSlots = new();
    private Action onRewardFlowCompleted;
    private bool pendingEquipmentReward;
    private Coroutine rewardSpawnCoroutine;
    private bool tutorialRewardIntroPending;
    private Coroutine autoGainCoroutine;
    private bool autoGaining;
    private bool gainButtonUsed;
    private bool continueWithGainButton = true;
    private System.Action resultArrivalCallback;
    private bool useTutorialArrivalLabel;
    private bool awaitingContinue;
    private bool continueTransitionStarted;
    private bool pointerPressedOnNextButton;
    private bool validNextButtonClick;
    private int validNextButtonClickFrame = -1;
    private int dismissingSlotCount;
    // Only the reward flow may control the shared NextButton visibility.
    private bool rewardFlowActive;
    private readonly List<ScreenSpaceTransferOrbEffect> pendingTransfers = new();
    private bool finishAfterTransfers;

    // The event and battle reward screens share a single NextButton.
    // Keep the Button's Inspector transition (ColorTint / SpriteSwap / Animation)
    // untouched: changing it to None removes the white pointer-hover background.
    // Only disable interaction AFTER a confirmed click and while changing rooms.
    public static void LockNextButtonVisual(Button button)
    {
        if (button == null) return;

        // Clear the hover/click transforms without changing the configured hover
        // animation. The component will suppress future pointer events while the
        // owning Button is non-interactable.
        var animations = button.GetComponentsInChildren<ButtonAnimationCoroutine>(true);
        foreach (var animation in animations)
            if (animation != null) animation.ForceClearState(false);

        button.interactable = false;

        // Revert the graphic to its default color for the transition. Do not
        // modify button.transition; it must continue to supply hover visuals
        // when this shared button is next shown.
        if (button.targetGraphic != null && button.transition == Selectable.Transition.ColorTint)
            button.targetGraphic.CrossFadeColor(button.colors.normalColor * button.colors.colorMultiplier,
                0f, true, true);
    }

    public static void UnlockNextButtonVisual(Button button)
    {
        // There is no global visual lock to restore. The owning panels already
        // set interactable = true when making their NextButton available.
        // Keeping the Inspector-defined transition intact preserves white hover.
    }

    internal void CollectGamepadRewards(List<GameObject> targets)
    {
        if (!IsGamepadRewardFlowActive || autoGaining || pendingEquipmentReward || tutorialRewardIntroPending)
            return;
        foreach (var slot in activeSlots)
        {
            if (slot == null || slot.Reward == null || claimedRewards.Contains(slot.Reward)) continue;
            var button = slot.GetComponentInChildren<Button>();
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
                targets.Add(button.gameObject);
        }
    }

    public Button SharedNextButton => gainButton;
    internal bool IsGamepadRewardFlowActive => rewardFlowActive && isActiveAndEnabled;
    internal Button GamepadNextButton => IsGamepadRewardFlowActive &&
        gainButton != null && GamepadNavigationScope.IsUsable(gainButton.gameObject) ? gainButton : null;

    public void HideNextButtonAfterCover()
    {
        rewardFlowActive = false;
        if (gainButton == null) return;
        gainButton.interactable = false;
        gainButton.gameObject.SetActive(false);
    }


    // A release outside the button never counts as a click. The flag is armed
    // only by a real pointer down/up pair, not by hover/exit or UI Submit.
    public bool ConsumeNextButtonPointerClick()
    {
        bool valid = validNextButtonClick && validNextButtonClickFrame == Time.frameCount;
        validNextButtonClick = false;
        return valid;
    }

    private void BindNextButtonPointerEvents()
    {
        if (gainButton == null) return;
        EventTrigger trigger = gainButton.GetComponent<EventTrigger>();
        if (trigger == null) trigger = gainButton.gameObject.AddComponent<EventTrigger>();
        AddPointerListener(trigger, EventTriggerType.PointerDown, data =>
        {
            var pointer = data as PointerEventData;
            pointerPressedOnNextButton = pointer != null && pointer.button == PointerEventData.InputButton.Left;
            validNextButtonClick = false;
        });
        AddPointerListener(trigger, EventTriggerType.PointerUp, data =>
        {
            var pointer = data as PointerEventData;
            validNextButtonClick = pointerPressedOnNextButton && pointer != null &&
                pointer.button == PointerEventData.InputButton.Left &&
                pointer.pointerCurrentRaycast.gameObject != null &&
                (pointer.pointerCurrentRaycast.gameObject == gainButton.gameObject ||
                 pointer.pointerCurrentRaycast.gameObject.transform.IsChildOf(gainButton.transform));
            validNextButtonClickFrame = Time.frameCount;
            pointerPressedOnNextButton = false;
        });
        AddPointerListener(trigger, EventTriggerType.PointerExit, data =>
        {
            pointerPressedOnNextButton = false;
            validNextButtonClick = false;
        });
    }

    private static void AddPointerListener(EventTrigger trigger, EventTriggerType type,
        UnityEngine.Events.UnityAction<BaseEventData> callback)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(callback);
        trigger.triggers.Add(entry);
    }

    // Show the shared NextButton only after the exploration report has closed.
    // This button belongs to the reward panel, not BattleResultChecker.nextButtonRoot.
    public bool ShowArrivalAfterResult(System.Action onArrival)
    {
        if (gainButton == null || onArrival == null) return false;
        UnlockNextButtonVisual(gainButton);
        resultArrivalCallback = onArrival;
        rewardFlowActive = true;
        gameObject.SetActive(true);
        if (rewardRoot != null) rewardRoot.gameObject.SetActive(false);
        if (gainButtonText != null)
            gainButtonText.text = GameLocalization.Get("common.arrive", "도착");
        gainButton.gameObject.SetActive(true);
        gainButton.interactable = true;
        return true;
    }

    public void SetTutorialArrivalLabel(bool enabled)
    {
        useTutorialArrivalLabel = enabled;
        if (awaitingContinue)
            UpdateGainButton();
    }

    public void SetContinueWithGainButton(bool enabled)
    {
        continueWithGainButton = enabled;
    }

    private void Awake()
    {
        // Upgrade previously serialized default colors while preserving custom Inspector colors.
        if (IsSameRgb(remnantTransferEffectColor, new Color32(0x6B, 0x00, 0x00, 0xFF)))
            remnantTransferEffectColor = new Color32(0x9F, 0x2B, 0x2B, 0xFF);
        if (IsSameRgb(itemTransferEffectColor, new Color32(0xFF, 0xBC, 0x5D, 0xFF)) ||
            IsSameRgb(itemTransferEffectColor, new Color32(0xFB, 0xFD, 0x80, 0xFF)))
            itemTransferEffectColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
        if (gainButton == null)
        {
            Transform found = transform.Find("GainButton");
            if (found != null) gainButton = found.GetComponent<Button>();
        }
        if (gainButton != null)
        {
            gainButton.gameObject.SetActive(false);
            if (gainButtonText == null)
                gainButtonText = gainButton.GetComponentInChildren<TMP_Text>(true);
            BindNextButtonPointerEvents();
            gainButton.onClick.AddListener(OnClickGainButton);
        }

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        gameObject.SetActive(false);
    }

    private static bool IsSameRgb(Color a, Color b)
    {
        const float epsilon = 0.002f;
        return Mathf.Abs(a.r - b.r) < epsilon
            && Mathf.Abs(a.g - b.g) < epsilon
            && Mathf.Abs(a.b - b.b) < epsilon;
    }

    private void OnEnable()
    {
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady += OnLocaleTableReady;
    }

    private void OnDisable()
    {
        tutorialRewardIntroPending = false;
        pendingTransfers.Clear();
        finishAfterTransfers = false;
        rewardFlowActive = false;
        StopRewardSpawn();
        StopAutoGain();
        pointerPressedOnNextButton = false;
        validNextButtonClick = false;
        LocalizationRuntimeRefreshCoordinator.LocaleTableReady -= OnLocaleTableReady;
        if (gainButton != null)
        {
            gainButton.interactable = false;
            gainButton.gameObject.SetActive(false);
        }
    }

    private void OnLocaleTableReady(UnityEngine.Localization.Locale _)
    {
        if (!rewardFlowActive || !isActiveAndEnabled)
            return;

        for (int i = 0; i < currentRewards.Count; i++)
        {
            BattleRewardData reward = currentRewards[i];
            if (ShouldPopulateRewardPresentation(reward))
                PopulateRewardPresentation(reward);
        }

        for (int i = 0; i < activeSlots.Count; i++)
            activeSlots[i]?.RefreshLocalization();

        // Locale refresh must never reveal a previously hidden NextButton.
        if (gainButton != null && gainButton.gameObject.activeSelf)
            RefreshGainButtonTextOnly();
    }

    private void RefreshGainButtonTextOnly()
    {
        if (gainButtonText == null) return;
        if (resultArrivalCallback != null || (awaitingContinue && useTutorialArrivalLabel))
            gainButtonText.text = GameLocalization.Get("common.arrive", "도착");
        else if (awaitingContinue)
            gainButtonText.text = GameLocalization.Get("common.proceed", "진행");
        else
            gainButtonText.text = GameLocalization.FormatWithFallback(
                "battle.reward.acquire_count_format", "획득 {0}",
                Mathf.Max(0, currentRewards.Count - claimedRewards.Count));
    }

    // Prevent collecting rewards until the first tutorial victory presentation finishes.
    public void SetTutorialRewardIntroPending(bool pending)
    {
        tutorialRewardIntroPending = pending;
        UpdateGainButton();
    }

    // Wait for the final slot's reveal animation, not just its instantiation.
    public IEnumerator WaitForAllRewardSlotsRevealed()
    {
        while (isActiveAndEnabled)
        {
            if (rewardSpawnCoroutine != null)
            {
                yield return null;
                continue;
            }

            bool allRevealed = true;
            foreach (BattleRewardSlotUI slot in activeSlots)
            {
                if (slot == null) continue;
                CanvasGroup group = slot.GetComponent<CanvasGroup>();
                if (group == null || !group.interactable)
                {
                    allRevealed = false;
                    break;
                }
            }
            if (allRevealed) yield break;
            yield return null;
        }
    }

    public void Open(List<BattleRewardData> rewards, Action completedCallback = null)
    {
        Open(rewards, completedCallback, null);
    }

    public void Open(List<BattleRewardData> rewards, Action completedCallback, ResumeData resumeData)
    {
        UnlockNextButtonVisual(gainButton);
        pendingTransfers.Clear();
        finishAfterTransfers = false;
        rewardFlowActive = true;
        resultArrivalCallback = null;
        StopAutoGain();
        StopRewardSpawn();
        gainButtonUsed = false;
        awaitingContinue = false;
        continueTransitionStarted = false;
        pointerPressedOnNextButton = false;
        validNextButtonClick = false;
        if (gainButton != null) gainButton.gameObject.SetActive(true);
        currentRewards.Clear();
        claimedRewards.Clear();
        activeSlots.Clear();
        dismissingSlotCount = 0;
        onRewardFlowCompleted = completedCallback;
        pendingEquipmentReward = false;
        if (rewards != null)
        {
            for (int i = 0; i < rewards.Count; i++)
            {
                BattleRewardData reward = rewards[i];
                if (reward == null)
                    continue;

                if (ShouldPopulateRewardPresentation(reward))
                    PopulateRewardPresentation(reward);
                currentRewards.Add(reward);
            }
        }


        gameObject.SetActive(true);

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        EnsureVerticalRewardLayout();
        Refresh();
        UpdateGainButton();

        if (currentRewards.Count <= 0)
        {
            FinishRewardFlow();
            return;
        }

    }

    public bool OpenSavedRewards(ResumeData resumeData, Action completedCallback = null)
    {
        if (resumeData == null)
            return false;

        // BattleReward checkpoint는 항상 수령 전 snapshot이다.
        Open(ToRuntimeRewards(resumeData, out bool memoryOffersUpdated), completedCallback, null);
        return memoryOffersUpdated;
    }

    public void PrepareForResumePresentation()
    {
        pendingEquipmentReward = false;
    }

    private void Refresh()
    {
        StopRewardSpawn();

        if (rewardRoot == null || rewardSlotPrefab == null)
        {
            UpdateGainButton();
            return;
        }

        for (int i = rewardRoot.childCount - 1; i >= 0; i--)
            Destroy(rewardRoot.GetChild(i).gameObject);

        activeSlots.Clear();
        rewardSpawnCoroutine = StartCoroutine(SpawnRewardSlotsSequentially());
        UpdateGainButton();
    }

    private IEnumerator SpawnRewardSlotsSequentially()
    {
        // The first reward appears immediately. Subsequent rewards use the inspector interval.
        bool firstSlot = true;
        for (int i = 0; i < currentRewards.Count; i++)
        {
            BattleRewardData reward = currentRewards[i];
            if (reward == null || claimedRewards.Contains(reward))
                continue;

            if (!firstSlot && rewardSpawnInterval > 0f)
                yield return new WaitForSecondsRealtime(rewardSpawnInterval);

            if (rewardRoot == null || rewardSlotPrefab == null)
                break;

            if (claimedRewards.Contains(reward))
                continue;

            BattleRewardSlotUI slot = Instantiate(rewardSlotPrefab, rewardRoot);
            slot.Setup(reward, remnantIcon, remnantIconColor, relicRewardIcon, memoryRewardIcon, OnClickRewardSlot, null, null);
            activeSlots.Add(slot);
            PlayRewardSlotSpawnSfx();
            // Animate the direct visual children, not the layout-controlled slot root.
            StartCoroutine(RevealRewardSlot(slot));
            UpdateGainButton();
            firstSlot = false;
        }

        rewardSpawnCoroutine = null;
    }

    private void PlayRewardSlotSpawnSfx()
    {
        if (!playRewardSlotSpawnSfx)
            return;

        if (string.IsNullOrWhiteSpace(rewardSlotSpawnSfxId))
        {
            return;
        }

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
        {
            return;
        }

        if (!audioManager.TryGetSfxData(rewardSlotSpawnSfxId, out SoundData data))
        {
            return;
        }

        audioManager.PlaySfx(rewardSlotSpawnSfxId, Mathf.Clamp01(rewardSlotSpawnSfxVolume));

    }

    private IEnumerator RevealRewardSlot(BattleRewardSlotUI slot)
    {
        if (slot == null)
            yield break;

        CanvasGroup group = slot.GetComponent<CanvasGroup>();
        if (group == null)
            group = slot.gameObject.AddComponent<CanvasGroup>();

        // Use the slot root only for alpha. VerticalLayoutGroup owns its position.
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var visuals = new List<RectTransform>();
        var originalPositions = new List<Vector2>();
        Transform root = slot.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            if (root.GetChild(i) is RectTransform childRect)
            {
                visuals.Add(childRect);
                originalPositions.Add(childRect.anchoredPosition);
            }
        }

        float duration = Mathf.Max(0f, rewardRevealDuration);
        float elapsed = 0f;
        while (slot != null && elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = rewardRevealCurve != null ? rewardRevealCurve.Evaluate(t) : t;
            group.alpha = t;
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i] != null)
                    visuals[i].anchoredPosition = originalPositions[i] + Vector2.down * (rewardStartOffsetY * (1f - eased));
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (slot == null)
            yield break;

        for (int i = 0; i < visuals.Count; i++)
        {
            if (visuals[i] != null)
                visuals[i].anchoredPosition = originalPositions[i];
        }
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        UpdateGainButton();
    }

    private void StopRewardSpawn()
    {
        if (rewardSpawnCoroutine == null)
            return;

        StopCoroutine(rewardSpawnCoroutine);
        rewardSpawnCoroutine = null;
    }

    private void OnClickGainButton()
    {
        if (tutorialRewardIntroPending) return;

        if (resultArrivalCallback != null)
        {
            System.Action callback = resultArrivalCallback;
            resultArrivalCallback = null;
            rewardFlowActive = false;
            LockNextButtonVisual(gainButton);
            if (gainButton != null) gainButton.interactable = false;
            callback.Invoke();
            return;
        }

        // Event rooms share this button; do not consume their click when this panel is closed.
        if (!isActiveAndEnabled)
            return;

        // Require actual press and release on the button (not pointer exit).
        if (!ConsumeNextButtonPointerClick())
            return;

        if (awaitingContinue)
        {
            if (continueTransitionStarted) return;
            continueTransitionStarted = true;
            continueWithGainButton = false;
            FinishRewardFlow();
            return;
        }

        if (autoGaining || pendingEquipmentReward || currentRewards.Count == claimedRewards.Count)
            return;

        autoGaining = true;
        gainButtonUsed = true;
        if (gainButton != null) gainButton.gameObject.SetActive(false);
        UpdateGainButton();
        autoGainCoroutine = StartCoroutine(AutoGainRewards());
    }

    private IEnumerator AutoGainRewards()
    {
        while (claimedRewards.Count < currentRewards.Count)
        {
            // Wait for a slot to finish its entrance animation or for an equip panel.
            if (pendingEquipmentReward)
            {
                yield return null;
                continue;
            }

            BattleRewardSlotUI nextSlot = null;
            for (int i = 0; i < activeSlots.Count; i++)
            {
                BattleRewardSlotUI candidate = activeSlots[i];
                if (candidate == null || candidate.Reward == null || claimedRewards.Contains(candidate.Reward))
                    continue;
                nextSlot = candidate;
                break;
            }

            if (nextSlot == null)
            {
                if (rewardSpawnCoroutine == null)
                    break; // No more slots are being created; avoid waiting forever.
                yield return null;
                continue;
            }

            CanvasGroup group = nextSlot.GetComponent<CanvasGroup>();
            if (group != null && !group.interactable)
            {
                yield return null;
                continue;
            }

            BattleRewardData reward = nextSlot.Reward;
            if (!CanClaimReward(reward))
                break; // Bag full or another requirement failed: leave this reward unclaimed.

            OnClickRewardSlot(nextSlot, true);

            // Equipment selection remains interactive. Resume when its completion callback fires.
            while (pendingEquipmentReward)
                yield return null;

            if (!claimedRewards.Contains(reward))
                break; // The acquisition was blocked; do not retry indefinitely.

            // 이전 슬롯의 퇴장을 기다리지 않고 설정된 획득 간격으로 다음 보상을 처리합니다.

            if (claimedRewards.Count < currentRewards.Count && gainInterval > 0f)
                yield return new WaitForSecondsRealtime(gainInterval);
        }

        autoGainCoroutine = null;
        autoGaining = false;
        UpdateGainButton();
    }

    private void StopAutoGain()
    {
        if (autoGainCoroutine != null)
        {
            StopCoroutine(autoGainCoroutine);
            autoGainCoroutine = null;
        }
        autoGaining = false;
    }

    private void UpdateGainButton()
    {
        if (gainButton == null)
            return;
        if (!rewardFlowActive)
        {
            gainButton.interactable = false;
            gainButton.gameObject.SetActive(false);
            return;
        }

        int remaining = Mathf.Max(0, currentRewards.Count - claimedRewards.Count);
        if (awaitingContinue)
        {
            gainButton.gameObject.SetActive(true);
            if (gainButtonText != null)
                gainButtonText.text = useTutorialArrivalLabel
                    ? GameLocalization.Get("common.arrive", "도착")
                    : GameLocalization.Get("common.proceed", "진행");
            gainButton.interactable = true;
            return;
        }
        // Automatic collection uses a one-shot button; never reveal it again during collection.
        if (gainButtonUsed || autoGaining || remaining <= 0)
        {
            gainButton.gameObject.SetActive(false);
            gainButton.interactable = false;
            return;
        }

        gainButton.gameObject.SetActive(true);
        if (gainButtonText != null)
            gainButtonText.text = GameLocalization.FormatWithFallback(
                "battle.reward.acquire_count_format",
                "획득 {0}",
                remaining);

        bool hasReadySlot = false;
        if (!pendingEquipmentReward)
        {
            for (int i = 0; i < activeSlots.Count; i++)
            {
                BattleRewardSlotUI slot = activeSlots[i];
                if (slot == null || slot.Reward == null || claimedRewards.Contains(slot.Reward))
                    continue;
                CanvasGroup group = slot.GetComponent<CanvasGroup>();
                hasReadySlot = group != null && group.interactable;
                break;
            }
        }
        gainButton.interactable = !tutorialRewardIntroPending && !gainButtonUsed && !autoGaining && remaining > 0 && hasReadySlot;
    }

    private void OnClickRewardSlot(BattleRewardSlotUI slot)
    {
        OnClickRewardSlot(slot, false);
    }

    private void OnClickRewardSlot(BattleRewardSlotUI slot, bool fromAutoGain)
    {
        if (tutorialRewardIntroPending) return;
        if (autoGaining && !fromAutoGain)
            return;
        if (TutorialBattleSequence.IsContinuationActive &&
            TutorialBattleSequence.CurrentContinuationOrder != 33) return;
        if (slot == null || slot.Reward == null)
            return;

        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        BattleRewardData reward = slot.Reward;
        if (!CanClaimReward(reward))
            return;

        if (pendingEquipmentReward)
            return;
        if (TutorialBattleSequence.IsContinuationActive)
            TutorialBattleSequence.NotifyTargetSelected("reward");

        if (reward.Type == BattleRewardType.Relic || reward.Type == BattleRewardType.Skill)
        {
            if (!OpenEquipmentRewardPanel(slot, reward))
                Debug.LogWarning($"[BattleRewardPanelUI] Equip_panel을 찾을 수 없어 보상 처리를 보류합니다. Type:{reward.Type} / Id:{reward.RewardId}");

            return;
        }

        ApplyReward(reward);

        if (TryStartRewardTransfer(slot, reward))
            return;

        CompleteRewardSlot(slot, reward);
    }

    private bool TryStartRewardTransfer(BattleRewardSlotUI slot, BattleRewardData reward)
    {
        bool isItem = reward != null && reward.Type == BattleRewardType.Item;
        if (isItem && rewardBag != null && rewardBag.isActiveAndEnabled)
        {
            BattleHudTabGroup tabs = rewardBag.GetComponentInParent<BattleHudTabGroup>();
            if (tabs != null && tabs.CurrentIndex != 1)
                tabs.Show(1);
        }
        RectTransform transferTarget = isItem
            ? rewardBag?.FindRewardSlot(reward.RewardId)
            : remnantTransferTarget != null ? remnantTransferTarget : rewardTransferTarget;

        if (!ShouldPlayTransferEffect(reward) ||
            slot == null ||
            slot.IconRectTransform == null ||
            transferTarget == null ||
            screenSpaceTransferEffectPrefab == null)
        {
            return false;
        }

        Camera sourceCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(
            slot.IconRectTransform,
            Camera.main);
        Camera targetCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(
            transferTarget,
            Camera.main);
        Vector2 startScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(
            slot.IconRectTransform,
            sourceCamera);
        Vector2 endScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(
            transferTarget,
            targetCamera);
        Color transferEffectColor = reward.Type == BattleRewardType.Remnant
            ? remnantTransferEffectColor
            : itemTransferEffectColor;

        // 슬롯을 즉시 비활성화하면 퇴장 페이드아웃이 보이지 않습니다.
        // 클릭 차단 및 실제 제거는 CompleteRewardSlot/ DismissRewardSlot에서 처리합니다.

        // 획득 연출은 보상 처리와 완전히 분리합니다.
        // 연출이 재생되는 동안에도 다른 보상을 즉시 선택하거나 다음 행동을 진행할 수 있습니다.
        ScreenSpaceTransferOrbEffect effect = Instantiate(screenSpaceTransferEffectPrefab);
        if (!continueWithGainButton && effect.isActiveAndEnabled)
        {
            pendingTransfers.Add(effect);
            effect.ReachedDestination += () => pendingTransfers.Remove(effect);
        }
        if (isItem)
            effect.PlayToSlot(startScreenPosition, transferTarget, targetCamera, transferEffectColor);
        else
            effect.PlayDetachedForcedColor(startScreenPosition, endScreenPosition, transferEffectColor);

        CompleteRewardSlot(slot, reward);
        return true;
    }

    private static bool ShouldPlayTransferEffect(BattleRewardData reward)
    {
        return reward != null &&
               (reward.Type == BattleRewardType.Item ||
                reward.Type == BattleRewardType.Remnant);
    }

    private bool OpenEquipmentRewardPanel(BattleRewardSlotUI slot, BattleRewardData reward)
    {
        if (slot != null && reward != null && reward.Type == BattleRewardType.Skill)
        {
            BattleRewardSkillPanelUI skillPanel = BattleRewardSkillPanelUI.FindPanel();
            if (skillPanel != null)
            {
                pendingEquipmentReward = true;
                UpdateGainButton();
                if (skillPanel.Open(reward, () => OnEquipmentRewardResolved(slot, reward)))
                {
                    return true;
                }
                pendingEquipmentReward = false;
                UpdateGainButton();
            }
        }
        if (slot == null || reward == null)
            return false;

        pendingEquipmentReward = true;
        UpdateGainButton();
        if (reward.Type == BattleRewardType.Relic)
        {
            BattleRewardRelicPanelUI relicPanel = Object.FindFirstObjectByType<BattleRewardRelicPanelUI>(FindObjectsInactive.Include);
            if (relicPanel != null)
            {
                relicPanel.Open(reward, () => OnEquipmentRewardResolved(slot, reward));
                return true;
            }
        }

        pendingEquipmentReward = false;
        UpdateGainButton();
        return false;
    }

    private void OnEquipmentRewardResolved(BattleRewardSlotUI slot, BattleRewardData reward)
    {
        pendingEquipmentReward = false;
        CompleteRewardSlot(slot, reward);
    }

    private void CompleteRewardSlot(BattleRewardSlotUI slot, BattleRewardData reward)
    {
        if (reward != null && !claimedRewards.Contains(reward))
            claimedRewards.Add(reward);

        if (slot != null)
        {
            activeSlots.Remove(slot);
            CanvasGroup group = slot.GetComponent<CanvasGroup>();
            if (group == null)
                group = slot.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            dismissingSlotCount++;
            StartCoroutine(DismissRewardSlot(slot));
        }

        UpdateGainButton();

        // 마지막 슬롯의 페이드아웃이 완료되기 전에는 패널을 닫지 않습니다.
        if (claimedRewards.Count >= currentRewards.Count && dismissingSlotCount == 0)
        {
            FinishRewardFlow();
            return;
        }

        if (dismissingSlotCount == 0 && rewardRoot is RectTransform rectTransform)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
    }

    private IEnumerator DismissRewardSlot(BattleRewardSlotUI slot)
    {
        if (slot == null)
        {
            CompleteSlotDismiss();
            yield break;
        }

        CanvasGroup group = slot.GetComponent<CanvasGroup>();
        float initialAlpha = group != null ? group.alpha : 1f;
        List<RectTransform> visuals = new();
        List<Vector2> startPositions = new();
        for (int i = 0; i < slot.transform.childCount; i++)
        {
            if (slot.transform.GetChild(i) is RectTransform child)
            {
                visuals.Add(child);
                startPositions.Add(child.anchoredPosition);
            }
        }

        float duration = Mathf.Max(0f, rewardDismissDuration);
        float elapsed = 0f;
        while (slot != null && elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = rewardDismissCurve != null && rewardDismissCurve.length > 0
                ? rewardDismissCurve.Evaluate(t) : t;
            if (group != null)
                group.alpha = initialAlpha * (1f - t);
            for (int i = 0; i < visuals.Count; i++)
                if (visuals[i] != null)
                    visuals[i].anchoredPosition = startPositions[i] + Vector2.up * (rewardDismissOffsetY * eased);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (slot != null)
        {
            // Layout Group은 슬롯이 제거되는 즉시 남은 슬롯을 재배치합니다.
            // 이전 화면 좌표를 보존하고 새 위치와의 차이를 시각 자식에 적용해
            // 빈자리로 순간이동하는 대신 자연스럽게 이동하도록 합니다.
            List<BattleRewardSlotUI> remainingSlots = new();
            List<Vector3> previousWorldPositions = new();
            for (int i = 0; i < activeSlots.Count; i++)
            {
                BattleRewardSlotUI remaining = activeSlots[i];
                if (remaining == null || !remaining.gameObject.activeInHierarchy)
                    continue;

                remainingSlots.Add(remaining);
                previousWorldPositions.Add(remaining.transform.position);
            }

            slot.gameObject.SetActive(false);
            if (rewardRoot is RectTransform rootRect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);

            List<RectTransform> movingVisuals = new();
            List<Vector2> originalPositions = new();
            List<Vector2> initialOffsets = new();
            for (int i = 0; i < remainingSlots.Count; i++)
            {
                BattleRewardSlotUI remaining = remainingSlots[i];
                if (remaining == null)
                    continue;

                Vector3 worldOffset = previousWorldPositions[i] - remaining.transform.position;
                for (int childIndex = 0; childIndex < remaining.transform.childCount; childIndex++)
                {
                    if (remaining.transform.GetChild(childIndex) is not RectTransform visual)
                        continue;

                    Vector3 localOffset = visual.parent.InverseTransformVector(worldOffset);
                    movingVisuals.Add(visual);
                    originalPositions.Add(visual.anchoredPosition);
                    initialOffsets.Add(new Vector2(localOffset.x, localOffset.y));
                    visual.anchoredPosition += new Vector2(localOffset.x, localOffset.y);
                }
            }

            float reflowElapsed = 0f;
            float reflowDuration = Mathf.Max(0f, rewardReflowDuration);
            while (reflowElapsed < reflowDuration)
            {
                float t = Mathf.Clamp01(reflowElapsed / Mathf.Max(0.0001f, reflowDuration));
                float eased = rewardReflowCurve != null && rewardReflowCurve.length > 0
                    ? rewardReflowCurve.Evaluate(t) : t;
                for (int i = 0; i < movingVisuals.Count; i++)
                    if (movingVisuals[i] != null)
                        movingVisuals[i].anchoredPosition = originalPositions[i] + initialOffsets[i] * (1f - eased);

                reflowElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            for (int i = 0; i < movingVisuals.Count; i++)
                if (movingVisuals[i] != null)
                    movingVisuals[i].anchoredPosition = originalPositions[i];

            Destroy(slot.gameObject);
        }

        CompleteSlotDismiss();
    }

    private void CompleteSlotDismiss()
    {
        dismissingSlotCount = Mathf.Max(0, dismissingSlotCount - 1);
        if (dismissingSlotCount == 0)
        {
            if (claimedRewards.Count >= currentRewards.Count)
                FinishRewardFlow();
            else if (rewardRoot is RectTransform rectTransform)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rectTransform);
        }
    }

    private List<BattleRewardData> ToRuntimeRewards(ResumeData resume, out bool memoryOffersUpdated)
    {
        memoryOffersUpdated = false;
        var rewards = new List<BattleRewardData>();
        List<BattleRewardSaveData> saved = resume.PendingRewards;
        if (saved == null)
            return rewards;

        // Older battle checkpoints omitted SourceKey. Use the quest record to
        // distinguish the old core from a regular Item_013 drop.
        BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        bool hasLegacyQuestCore = resume.Phase == ResumePhase.BattleReward &&
            string.Equals(map?.CurrentStage, "Stage1", StringComparison.OrdinalIgnoreCase) &&
            battle?.QuestRewardItemIds?.Exists(id => TrialUnlockProgress.ResolveQuestRewardItemId(id) != id) == true &&
            !saved.Exists(reward => reward != null && reward.Type == BattleRewardType.Item &&
                string.Equals(reward.RewardId, TrialUnlockProgress.AwakeningCoreItemId, StringComparison.OrdinalIgnoreCase));

        for (int i = 0; i < saved.Count; i++)
        {
            BattleRewardSaveData reward = saved[i];
            if (reward != null)
            {
                bool isQuestReward = reward.Type == BattleRewardType.Item &&
                    (reward.SourceKey?.StartsWith("QuestFirstClear|", StringComparison.Ordinal) == true ||
                     (hasLegacyQuestCore && string.IsNullOrEmpty(reward.SourceKey)));
                var runtimeReward = new BattleRewardData
                {
                    Type = reward.Type,
                    RewardId = isQuestReward
                        ? TrialUnlockProgress.ResolveQuestRewardItemId(reward.RewardId)
                        : reward.RewardId,
                    SourceKey = reward.SourceKey,
                    Amount = reward.Amount
                };
                if (resume.Phase == ResumePhase.BattleReward && runtimeReward.Type == BattleRewardType.Skill)
                {
                    if (string.IsNullOrWhiteSpace(runtimeReward.SourceKey))
                        runtimeReward.SourceKey = BattleRewardResolver.GetLegacyBattleMemorySourceKey(
                            resume.MapId, runtimeReward.RewardId);

                    BattleRewardSkillPanelUI.PrepareBattleSkillReward(runtimeReward);
                    if (!string.Equals(reward.SourceKey, runtimeReward.SourceKey, StringComparison.Ordinal))
                    {
                        reward.SourceKey = runtimeReward.SourceKey;
                        memoryOffersUpdated = true;
                    }
                }

                PopulateRewardPresentation(runtimeReward);
                rewards.Add(runtimeReward);
            }
        }
        return rewards;
    }

    private static void PopulateRewardPresentation(BattleRewardData reward)
    {
        if (reward == null || DataManager.Instance == null || string.IsNullOrWhiteSpace(reward.RewardId))
            return;

        string id = reward.RewardId.Trim();
        reward.RewardId = id;
        switch (reward.Type)
        {
            case BattleRewardType.Item:
                ItemData item = DataManager.Instance.ItemDatabase?.Get(id);
                if (item != null)
                {
                    reward.Name = GameDataLocalization.ItemName(item);
                    reward.Description = GameDataLocalization.ItemDescription(item);
                }
                if (DataManager.Instance.ItemIconDatabase != null &&
                    DataManager.Instance.ItemIconDatabase.TryGetIcon(id, out Sprite itemIcon) &&
                    itemIcon != null)
                {
                    reward.Icon = itemIcon;
                }
                break;

            case BattleRewardType.Relic:
                if (DataManager.Instance.RelicDatabase != null && DataManager.Instance.RelicDatabase.TryGet(id, out RelicData relic))
                {
                    reward.Name = GameDataLocalization.RelicName(relic);
                    reward.Description = GameDataLocalization.RelicEffectDescription(relic);
                }
                if (DataManager.Instance.RelicIconDatabase != null &&
                    DataManager.Instance.RelicIconDatabase.TryGetIcon(id, out Sprite relicIcon) &&
                    relicIcon != null)
                {
                    reward.Icon = relicIcon;
                }
                break;

            case BattleRewardType.Skill:
                if (DataManager.Instance.SkillDatabase != null && DataManager.Instance.SkillDatabase.TryGet(id, out SkillMasterData skill))
                {
                    reward.Name = GameDataLocalization.SkillName(skill);
                    reward.Description = GameDataLocalization.SkillDetails(skill);

                    if (skill.Icon != null)
                        reward.Icon = skill.Icon;
                }
                if (DataManager.Instance.SkillIconDatabase != null &&
                    DataManager.Instance.SkillIconDatabase.TryGetIcon(id, out Sprite skillIcon) &&
                    skillIcon != null)
                {
                    reward.Icon = skillIcon;
                }
                break;
        }
    }

    private static bool ShouldPopulateRewardPresentation(BattleRewardData reward)
    {
        if (reward == null || string.IsNullOrWhiteSpace(reward.RewardId))
            return false;

        return reward.Type == BattleRewardType.Item ||
               reward.Type == BattleRewardType.Relic ||
               reward.Type == BattleRewardType.Skill;
    }

    private void ApplyReward(BattleRewardData reward)
    {
        if (reward == null || DataManager.Instance == null)
            return;

        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();

        runtime.BagItemIds ??= new List<string>();
        runtime.OwnedRelicIds ??= new List<string>();
        runtime.SkillInventoryIds ??= new List<string>();

        switch (reward.Type)
        {
            case BattleRewardType.Remnant:
                runtime.Remnant += reward.Amount;
                DataManager.Instance.BattleRuntimeStore.Set(runtime);
                BattleGoldHudUI.RefreshAll();
                break;

            case BattleRewardType.Item:
                if (!string.IsNullOrWhiteSpace(reward.RewardId))
                {
                    string itemId = reward.RewardId.Trim();

                    if (IsRequiredRecoveryItem(itemId) ||
                        BagItemStackUtility.CanAddItem(runtime.BagItemIds, itemId, MaxBagItemCount))
                    {
                        int amount = Mathf.Max(1, reward.Amount);

                        for (int i = 0; i < amount; i++)
                            runtime.BagItemIds.Add(itemId);

                        RecordDiscoveryService.RegisterItem(DataManager.Instance, itemId);
                        BattleBagPanelUI.RefreshAll();
                    }
                }
                break;

            case BattleRewardType.Relic:
            case BattleRewardType.Skill:
                // 기억/유물은 Equip_panel에서 직접 처리하며 인벤토리에 저장하지 않습니다.
                break;
        }

        DataManager.Instance.BattleRuntimeStore.Set(runtime);
    }

    private void PlayRewardAcquireSfx(BattleRewardData reward)
    {
        if (reward == null || AudioManager.Instance == null)
            return;

        switch (reward.Type)
        {
            case BattleRewardType.Remnant:
                AudioManager.Instance.PlaySfx(AudioIds.Sfx.BattleRewardRemnantAcquire);
                break;

            case BattleRewardType.Item:
            case BattleRewardType.Relic:
            case BattleRewardType.Skill:
                AudioManager.Instance.PlaySfx(AudioIds.Sfx.BattleRewardRelicSkillAcquire);
                break;
        }
    }

    private bool CanClaimReward(BattleRewardData reward)
    {
        if (reward == null)
            return false;

        if (reward.Type != BattleRewardType.Item)
            return true;

        if (DataManager.Instance == null || DataManager.Instance.BattleRuntimeStore == null)
            return false;

        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();
        runtime.BagItemIds ??= new List<string>();

        if (IsRequiredRecoveryItem(reward.RewardId) ||
            BagItemStackUtility.CanAddItem(runtime.BagItemIds, reward.RewardId, MaxBagItemCount))
            return true;

        ShowWarning(string.Format(
            GameLocalization.Get("battle.bag_full_unique_item_limit"), MaxBagItemCount));
        // The blocked reward remains claimable after the player discards an item.
        BattleBagPanelUI.OpenBattleBagForFullReward();
        return false;
    }

    private static bool IsRequiredRecoveryItem(string itemId)
    {
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        if (TrialUnlockProgress.IsResearchRecordBoss(map))
            return itemId == TrialUnlockProgress.ResearchRecordItemId;
        return MapRuntimeProgressUtility.IsPendingExpeditionRecovery(map) &&
               string.Equals(itemId, map.ExpeditionRoute.RecoveryItemId, StringComparison.OrdinalIgnoreCase);
    }

    private void ShowWarning(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        BattleWarningUI.ShowMessage(message);
    }

    private bool HasSkill(BattleRuntimeData runtime, string skillId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(skillId))
            return false;

        string targetId = skillId.Trim();

        if (runtime.SkillInventoryIds != null)
        {
            for (int i = 0; i < runtime.SkillInventoryIds.Count; i++)
            {
                if (IsSameSkillOrPairedVariant(runtime.SkillInventoryIds[i], targetId))
                    return true;
            }
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance?.CharacterRuntimeStore?.GetAll();

        if (characters == null)
            return false;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
        {
            CharacterRuntimeData character = pair.Value;

            if (character?.EquippedSkillIds == null)
                continue;

            for (int i = 0; i < character.EquippedSkillIds.Length; i++)
            {
                if (IsSameSkillOrPairedVariant(character.EquippedSkillIds[i], targetId))
                    return true;
            }
        }

        return false;
    }

    private bool IsSameSkillOrPairedVariant(string ownedSkillId, string targetSkillId)
    {
        if (string.IsNullOrWhiteSpace(ownedSkillId) || string.IsNullOrWhiteSpace(targetSkillId))
            return false;

        string normalizedOwnedSkillId = ownedSkillId.Trim();
        string normalizedTargetSkillId = targetSkillId.Trim();

        if (string.Equals(normalizedOwnedSkillId, normalizedTargetSkillId, System.StringComparison.Ordinal))
            return true;

        return SkillRarityUtility.TryGetPairedVariantId(normalizedOwnedSkillId, out string pairedSkillId) &&
               string.Equals(pairedSkillId, normalizedTargetSkillId, System.StringComparison.Ordinal);
    }

    private bool HasRelic(BattleRuntimeData runtime, string relicId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(relicId))
            return false;

        string targetId = relicId.Trim();

        if (runtime.OwnedRelicIds != null)
        {
            for (int i = 0; i < runtime.OwnedRelicIds.Count; i++)
            {
                if (string.Equals(runtime.OwnedRelicIds[i]?.Trim(), targetId, System.StringComparison.Ordinal))
                    return true;
            }
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance?.CharacterRuntimeStore?.GetAll();

        if (characters == null)
            return false;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
        {
            CharacterRuntimeData character = pair.Value;

            if (character?.EquippedRelicIds == null)
                continue;

            for (int i = 0; i < character.EquippedRelicIds.Length; i++)
            {
                if (string.Equals(character.EquippedRelicIds[i]?.Trim(), targetId, System.StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    private void NormalizeOwnedRelics(BattleRuntimeData runtime)
    {
        if (runtime == null || runtime.OwnedRelicIds == null)
            return;

        HashSet<string> uniqueIds = new();

        for (int i = runtime.OwnedRelicIds.Count - 1; i >= 0; i--)
        {
            string relicId = runtime.OwnedRelicIds[i];

            if (string.IsNullOrWhiteSpace(relicId))
            {
                runtime.OwnedRelicIds.RemoveAt(i);
                continue;
            }

            relicId = relicId.Trim();

            if (!uniqueIds.Add(relicId))
            {
                runtime.OwnedRelicIds.RemoveAt(i);
                continue;
            }

            runtime.OwnedRelicIds[i] = relicId;
        }
    }

    private void LateUpdate()
    {
        if (!finishAfterTransfers)
            return;

        // 도착 전에 제거되거나 비활성화된 연출은 기다리지 않습니다.
        pendingTransfers.RemoveAll(effect => effect == null || !effect.isActiveAndEnabled);
        if (pendingTransfers.Count == 0)
        {
            finishAfterTransfers = false;
            FinishRewardFlow();
        }
    }

    private void FinishRewardFlow()
    {
        if (!rewardFlowActive)
            return;

        if (pendingTransfers.Count > 0)
        {
            finishAfterTransfers = true;
            return;
        }

        if (continueWithGainButton && !awaitingContinue)
        {
            StopAutoGain();
            awaitingContinue = true;
            UpdateGainButton();
            return;
        }

        StopAutoGain();
        rewardFlowActive = false;
        LockNextButtonVisual(gainButton);
        // Keep the visible "진행" button on screen until the destination transition
        // handles panel teardown. Lock further clicks without hiding its visuals.
        if (gainButton != null)
        {
            gainButton.interactable = false;
            if (!continueTransitionStarted)
                gainButton.gameObject.SetActive(false);
        }
        if (!continueTransitionStarted)
            gameObject.SetActive(false);

        Action completedCallback = onRewardFlowCompleted;
        onRewardFlowCompleted = null;
        completedCallback?.Invoke();
    }

    private void EnsureVerticalRewardLayout()
    {
        if (rewardRoot == null)
            return;

        VerticalLayoutGroup verticalLayout = rewardRoot.GetComponent<VerticalLayoutGroup>();

        if (verticalLayout == null)
            verticalLayout = rewardRoot.gameObject.AddComponent<VerticalLayoutGroup>();

        // Respect the VerticalLayoutGroup values configured on Contant in the Inspector.
        // No automatic ContentSizeFitter: the designer owns Contant sizing/anchors.
    }
}
