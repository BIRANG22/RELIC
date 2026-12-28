using Relic.Gameplay.Monster;
using Relic.Gameplay.Battle;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BattleTimelineGroupUI : MonoBehaviour, IPointerClickHandler, IDropHandler
{
    [Header("Turn Mark")]
    [SerializeField] private TMP_Text turnText;
    [SerializeField] private Image firstIconRootImage;
    [SerializeField] private Image firstIconImage;
    [SerializeField] private Image laterIconRootImage;
    [SerializeField] private Image laterIconImage;

    [Header("Owner Icon Queue")]
    [SerializeField] private Image[] ownerIconRootImages;
    [SerializeField] private Image[] ownerIconImages;
    [SerializeField, Min(0f)] private float ownerIconOverlapX = 10f;
    [SerializeField] private Color queuedOwnerIconColor = new Color32(85, 85, 85, 255);

    [Header("Legacy Owner Icon References")]
    [SerializeField] private Image playerIconRootImage;
    [SerializeField] private Image playerIconImage;
    [SerializeField] private Image enemyIconRootImage;
    [SerializeField] private Image enemyIconImage;

    [Header("Order Slots")]
    [SerializeField] private Image[] useSkillIconImages;
    [SerializeField] private TMP_Text[] useSkillValueTexts;
    [SerializeField] private BattleUiCornerFeedback registrationFeedbackPrefab;

    [Header("Reserved Colors")]
    [SerializeField] private Color playerReservedColor = new Color32(0x0A, 0x46, 0x9E, 0xFF);
    [SerializeField] private Color enemyReservedColor = new Color32(0xDF, 0x4D, 0x56, 0xFF);
    [SerializeField] private Color deadReservationColor = new Color32(0x77, 0x77, 0x77, 0xFF);

    [Header("Empty Use Skill Slots")]
    [SerializeField] private Color emptyUseSkillColor = new Color32(0xFF, 0xFF, 0xFF, 0x05);

    [Header("Reservation Drag Highlight")]
    [SerializeField] private Sprite reservationDragHighlight1;
    [SerializeField] private Sprite reservationDragHighlight2;
    [SerializeField] private Sprite reservationDragHighlight3;
    [SerializeField] private Color reservationDragHighlightColor = new Color(1f, 1f, 1f, 0.35f);

    [Header("Selected Slot Overlay")]
    [SerializeField] private GameObject selectedSlotObject;
    [SerializeField, Min(0f)] private float selectFadeInDuration = 0.2f;
    [SerializeField, Min(0f)] private float selectFadeOutDuration = 0.12f;

    private CanvasGroup selectedSlotCanvasGroup;
    private Coroutine selectedSlotFadeRoutine;
    private bool selectedSlotFadeTarget;
    private bool selectedSlotVisualInitialized;

    [Header("Selected Turn Mark")]
    [SerializeField] private Transform turnMarkTransform;
    [SerializeField] private Image turnMarkImage;
    [SerializeField] private GameObject turnMarkFront;
    [SerializeField] private GameObject turnMarkLine;
    [Header("TurnMark Glow (Assign In Inspector)")]
    [SerializeField] private GameObject turnMarkGlowImage;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string markerClickSfxId = AudioIds.Sfx.BattleTimelineMarkerClick;

    [Header("Cancelled Order Animation")]
    [SerializeField, Min(0f)] private float cancelledOrderMoveDown = 70f;
    [SerializeField, Min(0.01f)] private float cancelledOrderFadeDuration = 0.2f;

    private readonly List<BattleTimelinePreviewEntry> currentEntries = new();
    internal int OrderContentRevision { get; private set; }
    [Header("Order Value Change (Execution Only)")]
    [SerializeField, Min(1f)] private float orderValuePulseScale = 1.1f;
    [SerializeField, Min(0.01f)] private float orderValuePulseDuration = 0.24f;

    private BattleTurnExecutor cachedTurnExecutor;
    private const float OwnerFadeDuration = 0.2f;
    private readonly CanvasGroup[] ownerFadeGroups = new CanvasGroup[4];
    private readonly Vector3[] ownerRestScales = new Vector3[4];
    private float ownerVisibility = 1f;
    private readonly bool[] ownerPulsing = new bool[4];
    private bool ownerIconsSuppressed;
    private GameObject ownerIconContainer;
    private bool ExecutionLocked => (cachedTurnExecutor != null && cachedTurnExecutor.IsExecuting) ||
        BattleConsecutiveActionPresentationContext.IsBattleExecutionActive ||
        (owner != null && owner.TryGetOwner(out var controller) && controller.OwnerIconsSuppressed);
    private readonly Dictionary<TMP_Text, string> displayedOrderValues = new();
    private readonly Dictionary<TMP_Text, Coroutine> orderValuePulseRoutines = new();
    private readonly Dictionary<TMP_Text, Vector3> orderValueBaseScales = new();
    private readonly List<bool> currentEntryOwnerDeadStates = new();
    private BattleTimelinePreviewEntry firstOwnerEntry;
    private BattleTimelinePreviewEntry laterOwnerEntry;
    private bool firstOwnerDeadState;
    private bool laterOwnerDeadState;
    private sealed class OwnerIconQueueItem
    {
        public BattleTimelinePreviewEntry Entry;
        public string OwnerKey;
        public readonly List<int> OrderIndices = new();
        public int LastOrderIndex => OrderIndices.Count > 0 ? OrderIndices[OrderIndices.Count - 1] : -1;
    }

    private readonly List<OwnerIconQueueItem> ownerIconEntries = new();
    private readonly HashSet<object> consumedOwnerCommands = new();
    private string hoveredOwnerIconKey = string.Empty;
    private int hoveredOwnerIconOrderIndex = -1;

    private BattleTimelineBarUI owner;
    private int slotIndex;
    private bool isActive;
    private bool emptyUseSkillSlotsVisible = false;
    private bool endOrdersCleared;
    private BattleTimelineTransformCache transformCache;
    private readonly Dictionary<RectTransform, Vector2> dragPreviewOriginalPositions = new();
    private RectTransform dragReservationHighlight;
    private CanvasGroup dragPreviewHiddenOrderGroup;
    private float dragPreviewHiddenOrderOriginalAlpha;
    private TimelineReservationDragContext dragPreviewContext;
    private int dragPreviewPlayerInsertion = -1;

    private bool hasCachedTurnMarkVisual;
    private Sprite[] useSkillRootNormalSprites;
    private Color[] useSkillRootNormalColors;
    private bool hasCachedTrailingVisualDefaults;

    private string enemyOwnerIconMonsterRuntimeId = "";
    private MonsterUnit hoveredEnemyOwnerIconMonster;
    private GameObject registeredEnemyOwnerIconImageObject;
    private GameObject registeredEnemyOwnerIconRootObject;

    private string playerOwnerIconCharacterId = "";
    private BattleCharacter hoveredPlayerOwnerIconCharacter;
    private GameObject registeredPlayerOwnerIconImageObject;
    private GameObject registeredPlayerOwnerIconRootObject;

    [Header("Owner Icon Click")]
    [Tooltip("타임라인 몬스터 아이콘을 클릭했을 때 몬스터 정보 선택을 실행할지 정합니다. 끄면 클릭해도 캐릭터 선택이 유지되고 BattleCharacterPanel이 내려가지 않습니다.")]
    [SerializeField] private bool enableEnemyOwnerIconClickInfo = false;

    [Header("Owner Icon Hover Scale")]
    [SerializeField] private float ownerIconHoverScaleMultiplier = 1.1f;
    [SerializeField] private float ownerIconHoverScaleDuration = 0.12f;

    private Transform ownerIconScaleTransform;
    private Vector3 ownerIconBaseScale = Vector3.one;
    private Coroutine ownerIconScaleRoutine;

    // A consumed marker must not reappear during timeline preview refreshes.
    private bool turnMarkAlreadyPassed;
    public bool IsTurnMarkAlreadyPassed => turnMarkAlreadyPassed;
    internal string SlotSelectionSfxId => markerClickSfxId;

    public void SetTurnMarkAlreadyPassed(bool passed)
    {
        turnMarkAlreadyPassed = passed;
    }

    public int SlotIndex => slotIndex;

    private void OnEnable()
    {
        Canvas.willRenderCanvases += UpdateOwnerPulse;
        BattleResultChecker.BattleFinished -= HandleBattleFinished;
        BattleResultChecker.BattleFinished += HandleBattleFinished;
        BattleTurnExecutor.BattleExecutionStarted += BeginOwnerFadeOut;
        BattleTurnExecutor.PlayerTurnReturned += BeginOwnerFadeIn;
        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        if (ExecutionLocked)
        {
            // A replacement slot enabled mid-execution must not flash for one frame.
            BeginOwnerFadeOut();
            ownerVisibility = 0f;
            ApplyOwnerVisibility();
        }
        else if (ownerIconsSuppressed)
            BeginOwnerFadeIn();
        if (IsBattleEnded())
            HandleBattleFinished();
    }

    private void HandleBattleFinished()
    {
        if (endOrdersCleared)
            return;

        endOrdersCleared = true;
        ClearImmediate();
        // The Order parents are structural containers. Only their skill variants are cleared.
        SetOrderContainersActive(true);
        isActive = false;
        ApplyTurnMarkSelectedVisual(false);
        RefreshSelectedSlotObject(true);
    }

    private void Awake()
    {
        EnsureTransformCache();
        AutoFindReferences();
        ownerIconContainer = transform.Find("Icon")?.gameObject;
        EnsureOwnerIconQueue();
        CacheTurnMarkNormalVisual();
        CacheTrailingVisualDefaults();
        ClearImmediate(); // Hide all pre-enabled skill templates before any timeline data arrives.
        SetOrderContainersActive(true);
        isActive = false;
        ApplyTurnMarkSelectedVisual(false);
        RefreshSelectedSlotObject(true);
    }

    private void Update()
    {
        if (IsBattleEnded())
        {
            HandleBattleFinished();
            return;
        }

        endOrdersCleared = false;

        UpdateDeadReservationVisuals();
        RefreshExecutingOrderValues();
    }

    public void Init(BattleTimelineBarUI owner, int slotIndex)
    {
        this.owner = owner;
        this.slotIndex = slotIndex;
        consumedOwnerCommands.Clear();
        turnMarkAlreadyPassed = false;

        EnsureTransformCache();
        transformCache.Clear();

        AutoFindReferences();
        EnsureOwnerIconQueue();
        SetOrderContainersActive(true);
        CacheTurnMarkNormalVisual();
        CacheTrailingVisualDefaults();
        ClearImmediate(); // Reset prefab templates at initialization; entries are populated later.
        endOrdersCleared = IsBattleEnded();
        // Order containers stay active even when the battle ends.
        SetOrderContainersActive(true);
        ApplyTurnMarkSelectedVisual(isActive);
        RefreshSelectedSlotObject();
        ApplyTurnText();
    }

    public void SetActiveTimelineSlot(bool active)
    {
        if (IsBattleEnded())
            active = false;

        if (isActive == active)
            return;

        isActive = active;
        RefreshSelectedSlotObject();
    }

    private void RefreshSelectedSlotObject(bool instant = false)
    {
        // All selection paths (number keys, marker clicks, order clicks) reach this
        // method through SetActiveTimelineSlot. Use the exact same state for Line.
        ApplyTurnMarkSelectedVisual(isActive);

        if (selectedSlotObject == null)
        {
            Transform child = transform.Find("Select");
            if (child != null)
                selectedSlotObject = child.gameObject;
        }

        if (selectedSlotObject == null)
            return;

        if (selectedSlotCanvasGroup == null || selectedSlotCanvasGroup.gameObject != selectedSlotObject)
        {
            selectedSlotCanvasGroup = selectedSlotObject.GetComponent<CanvasGroup>();
            if (selectedSlotCanvasGroup == null)
                selectedSlotCanvasGroup = selectedSlotObject.AddComponent<CanvasGroup>();

            selectedSlotCanvasGroup.interactable = false;
            selectedSlotCanvasGroup.blocksRaycasts = false;
            selectedSlotVisualInitialized = false;
        }

        if (instant || !selectedSlotVisualInitialized || !gameObject.activeInHierarchy)
        {
            if (selectedSlotFadeRoutine != null)
            {
                StopCoroutine(selectedSlotFadeRoutine);
                selectedSlotFadeRoutine = null;
            }

            selectedSlotVisualInitialized = true;
            selectedSlotCanvasGroup.alpha = isActive ? 1f : 0f;
            selectedSlotObject.SetActive(isActive);
            return;
        }

        if (selectedSlotFadeRoutine != null && selectedSlotFadeTarget == isActive)
            return;

        if (isActive)
        {
            if (selectedSlotObject.activeSelf && selectedSlotCanvasGroup.alpha >= 0.999f)
                return;
        }
        else if (!selectedSlotObject.activeSelf)
        {
            return;
        }

        if (selectedSlotFadeRoutine != null)
            StopCoroutine(selectedSlotFadeRoutine);

        selectedSlotFadeTarget = isActive;
        selectedSlotFadeRoutine = StartCoroutine(FadeSelectedSlot(isActive));
    }

    private IEnumerator FadeSelectedSlot(bool show)
    {
        selectedSlotObject.SetActive(true);
        float from = selectedSlotCanvasGroup.alpha;
        float target = show ? 1f : 0f;
        float duration = show ? selectFadeInDuration : selectFadeOutDuration;
        float elapsed = 0f;

        if (duration > 0f)
        {
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = t * t * (3f - 2f * t);
                selectedSlotCanvasGroup.alpha = Mathf.Lerp(from, target, t);
                yield return null;
            }
        }

        selectedSlotCanvasGroup.alpha = target;
        if (!show)
            selectedSlotObject.SetActive(false);
        selectedSlotFadeRoutine = null;
    }

    public void SetOwnerIconsVisible(bool visible)
    {
        if (!visible)
        {
            HideOwnerIconQueue();
            SetOwnerIconImage(playerIconRootImage, playerIconImage, null, false, playerReservedColor);
            SetOwnerIconImage(enemyIconRootImage, enemyIconImage, null, false, enemyReservedColor);
            ClearEnemyOwnerIconHudHoverTarget();
            ClearPlayerOwnerIconHudHoverTarget();
            return;
        }

        RefreshOwnerIconQueue();
    }

    private sealed class CancelledOrderRoot
    {
        public RectTransform Rect;
        public CanvasGroup Group;
        public Vector2 OriginalPosition;
        public float OriginalAlpha;
    }

    private Coroutine cancelledOrderRoutine;
    private readonly List<CancelledOrderRoot> cancelledOrderRoots = new();
    private bool applyingCancelledRefresh;
    private List<BattleTimelinePreviewEntry> pendingCancelledEntries;
    private int pendingCancelledSlotIndex;

    private void RestoreCancelledOrderRoots()
    {
        foreach (CancelledOrderRoot item in cancelledOrderRoots)
        {
            if (item.Rect != null) item.Rect.anchoredPosition = item.OriginalPosition;
            if (item.Group != null) item.Group.alpha = item.OriginalAlpha;
        }
        cancelledOrderRoots.Clear();
    }

    private bool BeginCancelledOrderAnimation(IReadOnlyList<BattleTimelinePreviewEntry> nextEntries, int targetSlotIndex)
    {
        if (slotIndex != targetSlotIndex || !isActiveAndEnabled || IsBattleEnded()) return false;
        for (int i = 0; i < currentEntries.Count; i++)
        {
            BattleTimelinePreviewEntry previous = currentEntries[i];
            if (previous == null || !previous.IsPlayer || previous.PlayerCommand == null) continue;
            bool stillReserved = false;
            if (nextEntries != null)
            {
                for (int j = 0; j < nextEntries.Count; j++)
                {
                    BattleTimelinePreviewEntry current = nextEntries[j];
                    if (current != null && current.IsPlayer &&
                        ReferenceEquals(current.PlayerCommand, previous.PlayerCommand))
                    {
                        stillReserved = true;
                        break;
                    }
                }
            }
            if (stillReserved) continue;
            // Animate the containing Order01~05, not the Use_skill1~3 child.
            int actualOrderIndex = previous.OrderIndex;
            if (actualOrderIndex < 0 || actualOrderIndex >= 5) continue;
            Transform skillRoot = FindSizeRoot(actualOrderIndex, Mathf.Clamp(previous.OccupiedOrders, 1, 3));
            if (skillRoot == null || !skillRoot.gameObject.activeInHierarchy) continue;
            Transform order = transform.Find("Order" + (actualOrderIndex + 1).ToString("00"));
            if (order == null || !order.gameObject.activeInHierarchy) continue;
            RectTransform rect = order as RectTransform;
            if (rect == null) continue;
            bool alreadyAdded = false;
            foreach (CancelledOrderRoot item in cancelledOrderRoots)
            {
                if (item.Rect == rect) { alreadyAdded = true; break; }
            }
            if (alreadyAdded) continue;
            CanvasGroup group = order.GetComponent<CanvasGroup>();
            if (group == null) group = order.gameObject.AddComponent<CanvasGroup>();
            if (group.alpha <= 0.001f) group.alpha = 1f;
            cancelledOrderRoots.Add(new CancelledOrderRoot
            {
                Rect = rect,
                Group = group,
                OriginalPosition = rect.anchoredPosition,
                OriginalAlpha = group.alpha
            });
        }
        return cancelledOrderRoots.Count > 0;
    }

    private IEnumerator AnimateOriginalCancelledOrders()
    {
        float duration = Mathf.Max(0.01f, cancelledOrderFadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            foreach (CancelledOrderRoot item in cancelledOrderRoots)
            {
                if (item.Rect != null)
                    item.Rect.anchoredPosition = item.OriginalPosition + Vector2.down * (cancelledOrderMoveDown * t);
                if (item.Group != null)
                    item.Group.alpha = item.OriginalAlpha * (1f - t);
            }
            yield return null;
        }
        RestoreCancelledOrderRoots();
        cancelledOrderRoutine = null;
        var latestEntries = pendingCancelledEntries;
        int latestSlot = pendingCancelledSlotIndex;
        pendingCancelledEntries = null;
        applyingCancelledRefresh = true;
        try { SetTimelineEntries(latestEntries, latestSlot); }
        finally { applyingCancelledRefresh = false; }
    }

    public void SetTimelineEntries(IReadOnlyList<BattleTimelinePreviewEntry> entries, int targetSlotIndex)
    {
        // The previous battle hides Order01~05 at battle completion. A new room
        // reuses these timeline groups without calling Init on every Refresh.
        // Restore the parent Order objects before populating reservation icons.
        // Do not reinitialize the group here: Init/Clear would erase cancellation visuals.
        if (!IsBattleEnded())
        {
            endOrdersCleared = false;
            // Individual order containers must remain enabled during reservation editing.
            SetOrderContainersActive(true);
        }
        // Preserve the original Order UI until its cancellation animation finishes.
        // Refreshes may arrive every frame; they must not abort an active fade.
        if (cancelledOrderRoutine != null)
        {
            pendingCancelledEntries = entries != null
                ? new List<BattleTimelinePreviewEntry>(entries)
                : new List<BattleTimelinePreviewEntry>();
            pendingCancelledSlotIndex = targetSlotIndex;
            return;
        }
        if (!applyingCancelledRefresh && BeginCancelledOrderAnimation(entries, targetSlotIndex))
        {
            pendingCancelledEntries = entries != null
                ? new List<BattleTimelinePreviewEntry>(entries)
                : new List<BattleTimelinePreviewEntry>();
            pendingCancelledSlotIndex = targetSlotIndex;
            cancelledOrderRoutine = StartCoroutine(AnimateOriginalCancelledOrders());
            return;
        }
        ClearImmediate();
        SetOrderContainersActive(true);
        slotIndex = targetSlotIndex;
        ApplyTurnText();

        if (IsBattleEnded())
            return;

        if (entries == null || entries.Count <= 0)
        {
            SetEmptyUseSkillSlotsVisible(emptyUseSkillSlotsVisible);
            return;
        }

        int visibleIndex = 0;
        int maxOrderCount = 5;

        for (int i = 0; i < entries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = entries[i];

            if (entry == null)
                continue;

            if (entry.OrderIndex >= maxOrderCount)
                break;

            // Preserve the real 0-based order index, including reserved continuation cells.
            while (currentEntries.Count <= entry.OrderIndex)
            {
                currentEntries.Add(null);
                currentEntryOwnerDeadStates.Add(false);
            }
            currentEntries[entry.OrderIndex] = entry;
            bool ownerDead = IsEntryOwnerDead(entry);
            currentEntryOwnerDeadStates[entry.OrderIndex] = ownerDead;
            visibleIndex = entry.OrderIndex;

            Color reservedColor = entry.IsMonster ? enemyReservedColor : playerReservedColor;

            if (useSkillIconImages != null && visibleIndex < useSkillIconImages.Length)
            {
                Image useSkillImage = useSkillIconImages[visibleIndex];

                useSkillImage = ResolveEntrySizeImage(visibleIndex, entry.OccupiedOrders, useSkillImage);
                SetSkillImage(useSkillImage, entry.SkillIcon, true, reservedColor);
                ApplySkillIconRotation(useSkillImage, entry.SkillIconRotationZ);
                ApplySkillReservationColor(useSkillImage, entry, ownerDead);
                SetSkillValueTextForEntry(visibleIndex, entry.OccupiedOrders, entry.SkillValueText);

                if (entry.IsMonster)
                    SetupEnemySkillHoverTarget(useSkillImage, entry);
                else
                    SetupPlayerSkillHoverTarget(useSkillImage, entry);
            }

        }

        for (int i = 0; i < 5; i++)
        {
            if (IsOccupiedContinuation(i))
                HideAllSizeRoots(i);
        }

        RefreshOwnerIconQueue();
        // Restore the empty size-1 template only where no command occupies the order.
        SetEmptyUseSkillSlotsVisible(emptyUseSkillSlotsVisible);
    }

    public void PlayPlayerReservationFeedback(PlayerReservedCommand command)
    {
        if (command == null || registrationFeedbackPrefab == null)
            return;

        for (int i = 0; i < currentEntries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            if (entry == null || !ReferenceEquals(entry.PlayerCommand, command))
                continue;

            int orderIndex = entry.OrderIndex;
            if (useSkillIconImages == null || orderIndex >= useSkillIconImages.Length)
                return;

            // Feedback must not call ResolveEntrySizeImage: that method resets size roots.
            Transform activeRoot = FindSizeRoot(orderIndex, Mathf.Clamp(entry.OccupiedOrders, 1, 3));
            Image icon = activeRoot != null ? FindUseSkillImage(activeRoot) : useSkillIconImages[orderIndex];
            if (icon != null && icon.gameObject.activeInHierarchy)
                BattleUiCornerFeedback.Spawn(registrationFeedbackPrefab, icon.rectTransform);
            return;
        }
    }

    private void SetOrderContainersActive(bool active)
    {
        for (int i = 1; i <= 5; i++)
        {
            Transform order = transform.Find("Order" + i.ToString("00"));
            if (order != null && order.gameObject.activeSelf != active)
                order.gameObject.SetActive(active);
        }
    }

    public void Clear()
    {
        // An explicit Clear is a full timeline reset, not a player command cancellation.
        // Never animate every previously registered Order as if it was cancelled.
        if (cancelledOrderRoutine != null)
        {
            StopCoroutine(cancelledOrderRoutine);
            cancelledOrderRoutine = null;
        }
        RestoreCancelledOrderRoots();
        pendingCancelledEntries = null;
        applyingCancelledRefresh = false;
        consumedOwnerCommands.Clear();
        ClearImmediate();
        // Clear resets skill templates, never the Order01~05 parent objects.
        SetOrderContainersActive(true);
        SetEmptyUseSkillSlotsVisible(emptyUseSkillSlotsVisible);
    }

    private void ClearImmediate()
    {
        unchecked { OrderContentRevision++; }
        ResetOrderValueAnimations();
        currentEntries.Clear();
        currentEntryOwnerDeadStates.Clear();
        firstOwnerEntry = null;
        laterOwnerEntry = null;
        firstOwnerDeadState = false;
        laterOwnerDeadState = false;

        HideOwnerIconQueue();
        SetOwnerIconImage(playerIconRootImage, playerIconImage, null, false, playerReservedColor);
        SetOwnerIconImage(enemyIconRootImage, enemyIconImage, null, false, enemyReservedColor);
        ClearEnemyOwnerIconHudHoverTarget();
        ClearPlayerOwnerIconHudHoverTarget();

        for (int i = 0; i < 5; i++)
        {
            HideAllSizeRoots(i);
            if (useSkillIconImages != null && i < useSkillIconImages.Length)
                ClearSkillHoverTarget(useSkillIconImages[i]);
        }

        ClearSkillValueTexts(useSkillValueTexts);
    }

    private void ClearSkillImage(Image image)
    {
        if (image == null)
            return;

        image.sprite = null;
        image.color = Color.white;
        image.enabled = false;
        image.gameObject.SetActive(false);
        image.raycastTarget = false;

        GameObject hoverObject = GetSkillHoverObject(image);

        if (hoverObject != null)
        {
            if (emptyUseSkillSlotsVisible)
                ShowEmptyUseSkillSlot(hoverObject);
            else
                HideEmptyUseSkillSlot(hoverObject);
        }

        ClearSkillHoverTarget(image);
    }

    private void SetupOwnerIconInteractionTarget(Image ownerIconImage, BattleTimelinePreviewEntry entry)
    {
        if (entry == null)
            return;

        if (entry.IsMonster)
            SetupEnemyOwnerIconHudHoverTarget(ownerIconImage, entry.MonsterRuntimeId);
        else if (entry.IsPlayer)
            SetupPlayerOwnerIconHudHoverTarget(ownerIconImage, entry.OwnerId);
    }

    private void SetupEnemyOwnerIconHudHoverTarget(Image ownerIconImage, string monsterRuntimeId)
    {
        if (ownerIconImage == null || string.IsNullOrWhiteSpace(monsterRuntimeId))
        {
            ClearEnemyOwnerIconHudHoverTarget(false);
            return;
        }

        if (registeredEnemyOwnerIconImageObject == ownerIconImage.gameObject &&
            enemyOwnerIconMonsterRuntimeId == monsterRuntimeId)
        {
            ownerIconImage.raycastTarget = true;
            return;
        }

        ClearEnemyOwnerIconHudHoverTarget(false);
        enemyOwnerIconMonsterRuntimeId = monsterRuntimeId;

        GameObject imageObject = ownerIconImage.gameObject;
        CacheOwnerIconBaseScale(ownerIconImage.transform);
        GameObject rootObject = firstIconRootImage != null
            ? firstIconRootImage.gameObject
            : imageObject;

        RegisterEnemyOwnerIconHoverEvents(imageObject, true, ownerIconImage.transform);

        if (rootObject != imageObject)
            RegisterEnemyOwnerIconHoverEvents(rootObject, false, ownerIconImage.transform);
    }

    private void ClearEnemyOwnerIconHudHoverTarget(bool clearRegisteredObjects = true)
    {
        HideEnemyOwnerIconHover();
        enemyOwnerIconMonsterRuntimeId = "";

        if (registeredEnemyOwnerIconImageObject != null)
        {
            Image image = registeredEnemyOwnerIconImageObject.GetComponent<Image>();

            if (image != null)
                image.raycastTarget = false;
        }

        if (registeredEnemyOwnerIconRootObject != null)
        {
            Image image = registeredEnemyOwnerIconRootObject.GetComponent<Image>();

            if (image != null)
                image.raycastTarget = false;
        }

        if (clearRegisteredObjects)
        {
            registeredEnemyOwnerIconImageObject = null;
            registeredEnemyOwnerIconRootObject = null;
        }
    }

    private void RegisterEnemyOwnerIconHoverEvents(GameObject targetObject, bool isImageObject, Transform scaleTarget)
    {
        if (targetObject == null)
            return;

        if (isImageObject)
            registeredEnemyOwnerIconImageObject = targetObject;
        else
            registeredEnemyOwnerIconRootObject = targetObject;

        Image image = targetObject.GetComponent<Image>();

        if (image == null)
        {
            image = targetObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
        }

        image.raycastTarget = true;

        EventTrigger trigger = targetObject.GetComponent<EventTrigger>();

        if (trigger == null)
            trigger = targetObject.AddComponent<EventTrigger>();

        RemoveEnemyOwnerIconHoverEvents(trigger);

        EventTrigger.Entry enterEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerEnter
        };

        enterEntry.callback.AddListener(_ =>
        {
            CacheOwnerIconBaseScale(scaleTarget);
            ShowEnemyOwnerIconHover();
        });
        trigger.triggers.Add(enterEntry);

        EventTrigger.Entry exitEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerExit
        };

        exitEntry.callback.AddListener(_ =>
        {
            CacheOwnerIconBaseScale(scaleTarget);
            HideEnemyOwnerIconHover();
        });
        trigger.triggers.Add(exitEntry);

        EventTrigger.Entry clickEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerClick
        };

        clickEntry.callback.AddListener(eventData =>
        {
            if (eventData is PointerEventData pointerData &&
                pointerData.button == PointerEventData.InputButton.Left)
            {
                SelectEnemyOwnerIcon();
            }
        });
        trigger.triggers.Add(clickEntry);
    }

    private void RemoveEnemyOwnerIconHoverEvents(EventTrigger trigger)
    {
        if (trigger == null || trigger.triggers == null)
            return;

        for (int i = trigger.triggers.Count - 1; i >= 0; i--)
        {
            EventTrigger.Entry entry = trigger.triggers[i];

            if (entry == null)
                continue;

            if (entry.eventID == EventTriggerType.PointerEnter ||
                entry.eventID == EventTriggerType.PointerExit ||
                entry.eventID == EventTriggerType.PointerClick)
            {
                trigger.triggers.RemoveAt(i);
            }
        }
    }

    private void SelectEnemyOwnerIcon()
    {
        // 몬스터 정보 화면을 쓰지 않는 동안에는 아이콘 클릭으로 몬스터 정보 선택(캐릭터 선택 해제, 패널 내림)을 하지 않습니다.
        if (!enableEnemyOwnerIconClickInfo)
            return;

        MonsterUnit monster = FindEnemyOwnerIconMonster();

        if (monster != null)
            monster.SelectForInfoFromTimeline();
    }

    private void ShowEnemyOwnerIconHover()
    {
        AnimateOwnerIconScale(true);
        ShowEnemyOwnerIconHUD();
    }

    private void HideEnemyOwnerIconHover()
    {
        AnimateOwnerIconScale(false);
        HideHoveredEnemyOwnerIconHUD();
    }

    private void ShowEnemyOwnerIconHUD()
    {
        hoveredEnemyOwnerIconMonster = FindEnemyOwnerIconMonster();

        if (hoveredEnemyOwnerIconMonster != null)
            hoveredEnemyOwnerIconMonster.ShowAndRefreshHUD();
    }

    private void HideHoveredEnemyOwnerIconHUD()
    {
        if (hoveredEnemyOwnerIconMonster == null)
            hoveredEnemyOwnerIconMonster = FindEnemyOwnerIconMonster();

        if (hoveredEnemyOwnerIconMonster != null)
            hoveredEnemyOwnerIconMonster.HideHUDIfNotSelected();

        hoveredEnemyOwnerIconMonster = null;
    }

    private MonsterUnit FindEnemyOwnerIconMonster() => FindTimelineMonster(enemyOwnerIconMonsterRuntimeId);

    private static MonsterUnit FindTimelineMonster(string runtimeId)
    {
        if (string.IsNullOrWhiteSpace(runtimeId))
            return null;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] == null || monsters[i].RuntimeData == null)
                continue;

            if (monsters[i].RuntimeData.RuntimeId == runtimeId)
                return monsters[i];
        }

        return null;
    }

    private void SetupPlayerOwnerIconHudHoverTarget(Image ownerIconImage, string characterId)
    {
        if (ownerIconImage == null || string.IsNullOrWhiteSpace(characterId))
        {
            ClearPlayerOwnerIconHudHoverTarget(false);
            return;
        }

        // 동일한 타임라인 아이콘이 같은 캐릭터를 계속 표시하는 동안에는
        // Hover 상태를 초기화하지 않습니다. 타임라인 갱신은 매 프레임 발생할 수 있으므로,
        // 여기서 Clear를 반복하면 CharacterHUDSlot이 Hover 직후 다시 숨겨집니다.
        if (registeredPlayerOwnerIconImageObject == ownerIconImage.gameObject &&
            playerOwnerIconCharacterId == characterId)
        {
            ownerIconImage.raycastTarget = true;
            return;
        }

        ClearPlayerOwnerIconHudHoverTarget(false);
        playerOwnerIconCharacterId = characterId;

        GameObject imageObject = ownerIconImage.gameObject;
        CacheOwnerIconBaseScale(ownerIconImage.transform);
        GameObject rootObject = ownerIconImage.transform.parent != null
            ? ownerIconImage.transform.parent.gameObject
            : imageObject;

        RegisterPlayerOwnerIconEvents(imageObject, true, ownerIconImage.transform);

        if (rootObject != imageObject)
            RegisterPlayerOwnerIconEvents(rootObject, false, ownerIconImage.transform);
    }

    private void ClearPlayerOwnerIconHudHoverTarget(bool clearRegisteredObjects = true)
    {
        HidePlayerOwnerIconHover();
        playerOwnerIconCharacterId = "";

        if (registeredPlayerOwnerIconImageObject != null)
        {
            Image image = registeredPlayerOwnerIconImageObject.GetComponent<Image>();
            if (image != null)
                image.raycastTarget = false;
        }

        if (registeredPlayerOwnerIconRootObject != null)
        {
            Image image = registeredPlayerOwnerIconRootObject.GetComponent<Image>();
            if (image != null)
                image.raycastTarget = false;
        }

        if (clearRegisteredObjects)
        {
            registeredPlayerOwnerIconImageObject = null;
            registeredPlayerOwnerIconRootObject = null;
        }
    }

    private void RegisterPlayerOwnerIconEvents(GameObject targetObject, bool isImageObject, Transform scaleTarget)
    {
        if (targetObject == null)
            return;

        if (isImageObject)
            registeredPlayerOwnerIconImageObject = targetObject;
        else
            registeredPlayerOwnerIconRootObject = targetObject;

        Image image = targetObject.GetComponent<Image>();
        if (image == null)
        {
            image = targetObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
        }

        image.raycastTarget = true;

        EventTrigger trigger = targetObject.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = targetObject.AddComponent<EventTrigger>();

        RemovePlayerOwnerIconEvents(trigger);

        EventTrigger.Entry enterEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerEnter
        };
        enterEntry.callback.AddListener(_ =>
        {
            CacheOwnerIconBaseScale(scaleTarget);
            ShowPlayerOwnerIconHover();
        });
        trigger.triggers.Add(enterEntry);

        EventTrigger.Entry exitEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerExit
        };
        exitEntry.callback.AddListener(_ =>
        {
            CacheOwnerIconBaseScale(scaleTarget);
            HidePlayerOwnerIconHover();
        });
        trigger.triggers.Add(exitEntry);

        EventTrigger.Entry clickEntry = new EventTrigger.Entry
        {
            eventID = EventTriggerType.PointerClick
        };
        clickEntry.callback.AddListener(_ => SelectPlayerOwnerIcon());
        trigger.triggers.Add(clickEntry);
    }

    private void RemovePlayerOwnerIconEvents(EventTrigger trigger)
    {
        if (trigger == null || trigger.triggers == null)
            return;

        for (int i = trigger.triggers.Count - 1; i >= 0; i--)
        {
            EventTrigger.Entry entry = trigger.triggers[i];
            if (entry == null)
                continue;

            if (entry.eventID == EventTriggerType.PointerEnter ||
                entry.eventID == EventTriggerType.PointerExit ||
                entry.eventID == EventTriggerType.PointerClick)
            {
                trigger.triggers.RemoveAt(i);
            }
        }
    }

    private void ShowPlayerOwnerIconHover()
    {
        AnimateOwnerIconScale(true);
        ShowPlayerOwnerIconHUD();
    }

    private void HidePlayerOwnerIconHover()
    {
        AnimateOwnerIconScale(false);
        HideHoveredPlayerOwnerIconHUD();
    }

    private void ShowPlayerOwnerIconHUD()
    {
        hoveredPlayerOwnerIconCharacter = FindPlayerOwnerIconCharacter();

        if (hoveredPlayerOwnerIconCharacter == null)
            return;

        hoveredPlayerOwnerIconCharacter.SetTimelineHoverHighlight(true);
        hoveredPlayerOwnerIconCharacter.ShowAndRefreshHUDFromTimeline();
    }

    private void HideHoveredPlayerOwnerIconHUD()
    {
        if (hoveredPlayerOwnerIconCharacter == null)
            hoveredPlayerOwnerIconCharacter = FindPlayerOwnerIconCharacter();

        if (hoveredPlayerOwnerIconCharacter != null)
        {
            hoveredPlayerOwnerIconCharacter.SetTimelineHoverHighlight(false);
            hoveredPlayerOwnerIconCharacter.HideHUDFromTimelineIfNotSelected();
        }

        hoveredPlayerOwnerIconCharacter = null;
    }

    private void CacheOwnerIconBaseScale(Transform iconTransform)
    {
        if (iconTransform == null)
            return;

        if (ownerIconScaleTransform == iconTransform)
            return;

        ResetOwnerIconScaleImmediate();
        ownerIconScaleTransform = iconTransform;
        ownerIconBaseScale = iconTransform.localScale;
    }

    private void AnimateOwnerIconScale(bool hovered)
    {
        if (ownerIconScaleTransform == null)
            return;

        Vector3 targetScale = hovered
            ? Vector3.Scale(ownerIconBaseScale, Vector3.one * ownerIconHoverScaleMultiplier)
            : ownerIconBaseScale;

        // 전투방 정리 과정에서는 TimelineSlot이 먼저 비활성화될 수 있습니다.
        // 비활성화된 MonoBehaviour에서는 코루틴을 시작할 수 없으므로
        // 이 경우 애니메이션 없이 즉시 목표 스케일로 복원합니다.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            ownerIconScaleRoutine = null;

            if (ownerIconScaleTransform != null)
                ownerIconScaleTransform.localScale = targetScale;

            return;
        }

        if (ownerIconScaleRoutine != null)
        {
            StopCoroutine(ownerIconScaleRoutine);
            ownerIconScaleRoutine = null;
        }

        ownerIconScaleRoutine = StartCoroutine(AnimateOwnerIconScale(ownerIconScaleTransform, targetScale));
    }

    private IEnumerator AnimateOwnerIconScale(Transform target, Vector3 targetScale)
    {
        if (target == null)
            yield break;

        Vector3 startScale = target.localScale;
        float duration = Mathf.Max(0f, ownerIconHoverScaleDuration);

        if (duration <= 0f)
        {
            target.localScale = targetScale;
            ownerIconScaleRoutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration && target != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            target.localScale = Vector3.LerpUnclamped(startScale, targetScale, t);
            yield return null;
        }

        if (target != null)
            target.localScale = targetScale;

        ownerIconScaleRoutine = null;
    }

    private void ResetOwnerIconScaleImmediate()
    {
        if (ownerIconScaleRoutine != null)
        {
            StopCoroutine(ownerIconScaleRoutine);
            ownerIconScaleRoutine = null;
        }

        if (ownerIconScaleTransform != null)
            ownerIconScaleTransform.localScale = ownerIconBaseScale;
    }

    private void SelectPlayerOwnerIcon()
    {
        BattleCharacter character = FindPlayerOwnerIconCharacter();
        if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
            return;

        BattleRoomLoader roomLoader = Object.FindFirstObjectByType<BattleRoomLoader>(FindObjectsInactive.Include);
        if (roomLoader != null)
            roomLoader.OnPlayerCharacterClicked(character.RuntimeData);
    }

    private BattleCharacter FindPlayerOwnerIconCharacter()
    {
        if (string.IsNullOrWhiteSpace(playerOwnerIconCharacterId))
            return null;

        BattleCharacter[] characters = Object.FindObjectsByType<BattleCharacter>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        for (int i = 0; i < characters.Length; i++)
        {
            if (characters[i] == null || characters[i].RuntimeData == null)
                continue;

            if (characters[i].RuntimeData.CharacterId == playerOwnerIconCharacterId)
                return characters[i];
        }

        return null;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= UpdateOwnerPulse;
        BattleTurnExecutor.BattleExecutionStarted -= BeginOwnerFadeOut;
        BattleTurnExecutor.PlayerTurnReturned -= BeginOwnerFadeIn;
        if (cancelledOrderRoutine != null)
        {
            StopCoroutine(cancelledOrderRoutine);
            cancelledOrderRoutine = null;
        }
        RestoreCancelledOrderRoots();
        pendingCancelledEntries = null;
        BattleResultChecker.BattleFinished -= HandleBattleFinished;
        isActive = false;
        // Keep Line visible; only the selected-slot glow is hidden.
        ApplyTurnMarkSelectedVisual(false);
        if (selectedSlotFadeRoutine != null)
        {
            StopCoroutine(selectedSlotFadeRoutine);
            selectedSlotFadeRoutine = null;
        }
        if (selectedSlotCanvasGroup != null)
        {
            selectedSlotCanvasGroup.alpha = isActive ? 1f : 0f;
            selectedSlotObject.SetActive(isActive);
        }
        if (hoveredEnemyOwnerIconMonster != null)
            HideEnemyOwnerIconHover();
        HideHoveredPlayerOwnerIconHUD();
        ResetOrderValueAnimations();
    }

    private void SetupEnemySkillHoverTarget(Image skillImage, BattleTimelinePreviewEntry entry)
    {
        GameObject hoverObject = GetSkillHoverObject(skillImage);

        if (hoverObject == null)
            return;

        BattleTimelineMonsterHoverTarget monsterHoverTarget =
            hoverObject.GetComponent<BattleTimelineMonsterHoverTarget>();

        if (monsterHoverTarget == null)
            monsterHoverTarget = hoverObject.AddComponent<BattleTimelineMonsterHoverTarget>();

        monsterHoverTarget.SetMonsterRuntimeId(entry?.MonsterRuntimeId, entry?.MonsterCommand);

        TimelineSkillIconHoverUI skillHoverUI =
            hoverObject.GetComponent<TimelineSkillIconHoverUI>();

        if (skillHoverUI == null)
            skillHoverUI = hoverObject.AddComponent<TimelineSkillIconHoverUI>();

        skillHoverUI.Setup(entry);
        EnsureHoverRaycastTarget(hoverObject);

        if (skillImage != null)
            skillImage.raycastTarget = true;
    }

    private void SetupPlayerSkillHoverTarget(Image skillImage, BattleTimelinePreviewEntry entry)
    {
        GameObject hoverObject = GetSkillHoverObject(skillImage);

        if (hoverObject == null)
            return;

        BattleTimelineCharacterHoverTarget characterHoverTarget =
            hoverObject.GetComponent<BattleTimelineCharacterHoverTarget>();

        if (characterHoverTarget == null)
            characterHoverTarget = hoverObject.AddComponent<BattleTimelineCharacterHoverTarget>();

        characterHoverTarget.SetCharacterId(entry != null ? entry.OwnerId : "");

        TimelineSkillIconHoverUI skillHoverUI =
            hoverObject.GetComponent<TimelineSkillIconHoverUI>();

        if (skillHoverUI == null)
            skillHoverUI = hoverObject.AddComponent<TimelineSkillIconHoverUI>();

        skillHoverUI.Setup(entry);
        TimelineReservationDragSource dragSource =
            hoverObject.GetComponent<TimelineReservationDragSource>();
        if (dragSource == null)
            dragSource = hoverObject.AddComponent<TimelineReservationDragSource>();
        dragSource.Setup(entry, skillImage);
        EnsureHoverRaycastTarget(hoverObject);

        if (skillImage != null)
            skillImage.raycastTarget = true;
    }

    private void ClearSkillHoverTarget(Image skillImage)
    {
        GameObject hoverObject = GetSkillHoverObject(skillImage);

        ClearSkillHoverComponents(skillImage != null ? skillImage.gameObject : null);

        if (hoverObject != null && (skillImage == null || hoverObject != skillImage.gameObject))
            ClearSkillHoverComponents(hoverObject);
    }

    private void ClearSkillHoverComponents(GameObject target)
    {
        if (target == null)
            return;

        BattleTimelineMonsterHoverTarget monsterHoverTarget =
            target.GetComponent<BattleTimelineMonsterHoverTarget>();

        if (monsterHoverTarget != null)
            monsterHoverTarget.SetMonsterRuntimeId(null);

        BattleTimelineCharacterHoverTarget characterHoverTarget =
            target.GetComponent<BattleTimelineCharacterHoverTarget>();

        if (characterHoverTarget != null)
            characterHoverTarget.SetCharacterId("");

        TimelineSkillIconHoverUI skillHoverUI =
            target.GetComponent<TimelineSkillIconHoverUI>();

        if (skillHoverUI != null)
            skillHoverUI.Clear();

        TimelineReservationDragSource dragSource =
            target.GetComponent<TimelineReservationDragSource>();
        if (dragSource != null)
            dragSource.Clear();
    }

    private GameObject GetSkillHoverObject(Image skillImage)
    {
        if (skillImage == null)
            return null;

        if (skillImage.gameObject.name == "Use_skill")
            return skillImage.gameObject;

        Transform parent = skillImage.transform.parent;

        if (parent != null)
            return parent.gameObject;

        return skillImage.gameObject;
    }

    private void EnsureHoverRaycastTarget(GameObject hoverObject)
    {
        if (hoverObject == null)
            return;

        Image image = hoverObject.GetComponent<Image>();

        if (image == null)
        {
            image = hoverObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
        }

        image.raycastTarget = true;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (BattleBossCinematicInputGate.IsBlocked) return;
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        if (IsBattleEnded())
            return;

        if (owner != null)
            owner.OnTimelineSlotClicked(slotIndex);
    }

    public void OnDrop(PointerEventData eventData)
    {
        TryHandleReservationDrop(eventData);
    }

    public bool TryHandleReservationDrop(PointerEventData eventData)
    {
        if (owner == null || TimelineReservationDragContext.Active == null ||
            TimelineReservationDragContext.Active.DropHandled)
            return false;

        RectTransform groupRect = transform as RectTransform;
        if (groupRect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                groupRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return false;
        }

        if (ReferenceEquals(dragPreviewContext, TimelineReservationDragContext.Active) &&
            dragPreviewPlayerInsertion >= 0)
        {
            bool previewHandled = owner.HandleReservationDrop(
                slotIndex,
                dragPreviewPlayerInsertion);
            if (previewHandled)
            {
                TimelineReservationDragContext.MarkDropHandled();
                TimelineReservationDragContext.End();
            }
            return previewHandled;
        }

        List<float> centers = new();
        List<BattleTimelinePreviewEntry> playerEntries = new();
        bool draggedHasSwift = TimelineReservationDragContext.Active.HasSwift;
        for (int orderIndex = 0; orderIndex < currentEntries.Count; orderIndex++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[orderIndex];
            if (entry == null || !entry.IsPlayer || entry.PlayerCommand == null)
                continue;
            if (BattleActionOrderUtility.HasSwift(entry.PlayerCommand) != draggedHasSwift)
                continue;

            Transform order = transform.Find("Order" + (orderIndex + 1).ToString("00"));
            RectTransform orderRect = order as RectTransform;
            if (orderRect == null)
                continue;

            centers.Add(orderRect.anchoredPosition.x);
            playerEntries.Add(entry);
        }

        int playerInsertion;
        if (playerEntries.Count == 0)
        {
            playerInsertion = draggedHasSwift ? 0 : GetPlayerCommandCount();
        }
        else
        {
            int visualInsertion = TimelineReservationLayoutUtility.FindNearestInsertion(
                localPoint.x,
                centers);
            playerInsertion = visualInsertion >= playerEntries.Count
                ? playerEntries[playerEntries.Count - 1].PlayerCommandIndex + 1
                : Mathf.Max(0, playerEntries[visualInsertion].PlayerCommandIndex);
        }

        bool handled = owner.HandleReservationDrop(slotIndex, playerInsertion);
        if (handled)
        {
            TimelineReservationDragContext.MarkDropHandled();
            TimelineReservationDragContext.End();
        }
        return handled;
    }

    public void ShowReservationDragPreview(
        TimelineReservationDragContext context,
        PointerEventData eventData)
    {
        ClearReservationDragPreview();
        if (context == null || eventData == null)
            return;

        RectTransform groupRect = transform as RectTransform;
        if (groupRect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                groupRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        List<BattleTimelinePreviewEntry> entries = new();
        List<int> occupiedOrders = new();
        List<int> eligibleEntryIndices = new();
        List<BattleTimelinePreviewEntry> eligiblePlayerEntries = new();
        List<float> eligibleCenters = new();
        int movingIndex = -1;
        for (int orderIndex = 0; orderIndex < currentEntries.Count; orderIndex++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[orderIndex];
            if (entry == null)
                continue;

            Transform order = transform.Find("Order" + (orderIndex + 1).ToString("00"));
            RectTransform orderRect = order as RectTransform;
            if (orderRect == null)
                continue;

            if (context.Command != null && ReferenceEquals(entry.PlayerCommand, context.Command))
                movingIndex = entries.Count;
            entries.Add(entry);
            occupiedOrders.Add(Mathf.Max(1, entry.OccupiedOrders));
            if (entry.IsPlayer && entry.PlayerCommand != null &&
                BattleActionOrderUtility.HasSwift(entry.PlayerCommand) == context.HasSwift)
            {
                eligibleEntryIndices.Add(entries.Count - 1);
                eligiblePlayerEntries.Add(entry);
                eligibleCenters.Add(orderRect.anchoredPosition.x);
            }
        }

        int eligibleInsertion = TimelineReservationLayoutUtility.FindNearestInsertion(
            localPoint.x,
            eligibleCenters);
        if (eligiblePlayerEntries.Count == 0)
        {
            dragPreviewPlayerInsertion = context.HasSwift ? 0 : GetPlayerCommandCount();
        }
        else
        {
            dragPreviewPlayerInsertion = eligibleInsertion >= eligiblePlayerEntries.Count
                ? eligiblePlayerEntries[eligiblePlayerEntries.Count - 1].PlayerCommandIndex + 1
                : Mathf.Max(0, eligiblePlayerEntries[eligibleInsertion].PlayerCommandIndex);
        }

        int insertion;
        if (eligibleEntryIndices.Count == 0)
            insertion = context.HasSwift ? 0 : entries.Count;
        else if (eligibleInsertion >= eligibleEntryIndices.Count)
            insertion = eligibleEntryIndices[eligibleEntryIndices.Count - 1] + 1;
        else
            insertion = eligibleEntryIndices[eligibleInsertion];

        if (movingIndex >= 0 && movingIndex < insertion)
            insertion--;

        TimelineReservationLayoutUtility.InsertionPreviewLayout layout =
            TimelineReservationLayoutUtility.BuildInsertionPreview(
                occupiedOrders,
                movingIndex,
                insertion,
                context.OccupiedOrders,
                5);
        if (layout == null)
        {
            dragPreviewPlayerInsertion = -1;
            return;
        }

        dragPreviewContext = context;

        float spacing = GetOrderSpacing();
        float firstX = GetOrderPositionX(0);
        for (int i = 0; i < entries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = entries[i];
            if (entry == null || i == movingIndex || layout.ItemStarts[i] < 0)
                continue;

            Transform order = transform.Find("Order" + (entry.OrderIndex + 1).ToString("00"));
            RectTransform rect = order as RectTransform;
            if (rect == null)
                continue;

            dragPreviewOriginalPositions[rect] = rect.anchoredPosition;
            Vector2 shifted = rect.anchoredPosition;
            shifted.x = firstX + spacing * layout.ItemStarts[i];
            rect.anchoredPosition = shifted;
        }

        if (movingIndex >= 0 && movingIndex < entries.Count)
        {
            BattleTimelinePreviewEntry movingEntry = entries[movingIndex];
            Transform movingOrder = transform.Find(
                "Order" + (movingEntry.OrderIndex + 1).ToString("00"));
            if (movingOrder != null)
            {
                dragPreviewHiddenOrderGroup = movingOrder.GetComponent<CanvasGroup>();
                if (dragPreviewHiddenOrderGroup == null)
                    dragPreviewHiddenOrderGroup = movingOrder.gameObject.AddComponent<CanvasGroup>();
                dragPreviewHiddenOrderOriginalAlpha = dragPreviewHiddenOrderGroup.alpha;
                dragPreviewHiddenOrderGroup.alpha = 0f;
            }
        }

        EnsureDragReservationHighlight(groupRect);
        Image highlightImage = dragReservationHighlight.GetComponent<Image>();
        if (highlightImage != null)
        {
            highlightImage.sprite = ResolveReservationDragHighlightSprite(
                context.OccupiedOrders,
                reservationDragHighlight1,
                reservationDragHighlight2,
                reservationDragHighlight3);
            highlightImage.color = reservationDragHighlightColor;
        }
        Vector2 highlightPosition = dragReservationHighlight.anchoredPosition;
        highlightPosition.x = firstX + spacing * layout.PlaceholderStart -
                              Mathf.Abs(spacing) * 0.5f;
        dragReservationHighlight.anchoredPosition = highlightPosition;
        dragReservationHighlight.sizeDelta = new Vector2(
            Mathf.Abs(spacing) * context.OccupiedOrders,
            dragReservationHighlight.sizeDelta.y);
        dragReservationHighlight.gameObject.SetActive(true);
    }

    public void ClearReservationDragPreview()
    {
        foreach (KeyValuePair<RectTransform, Vector2> item in dragPreviewOriginalPositions)
        {
            if (item.Key != null)
                item.Key.anchoredPosition = item.Value;
        }
        dragPreviewOriginalPositions.Clear();
        if (dragPreviewHiddenOrderGroup != null)
            dragPreviewHiddenOrderGroup.alpha = dragPreviewHiddenOrderOriginalAlpha;
        dragPreviewHiddenOrderGroup = null;
        dragPreviewContext = null;
        dragPreviewPlayerInsertion = -1;
        if (dragReservationHighlight != null)
            dragReservationHighlight.gameObject.SetActive(false);
    }

    private float GetOrderPositionX(int orderIndex)
    {
        Transform order = transform.Find("Order" + (orderIndex + 1).ToString("00"));
        return order is RectTransform rect ? rect.anchoredPosition.x : 0f;
    }

    private float GetOrderSpacing()
    {
        float spacing = GetOrderPositionX(1) - GetOrderPositionX(0);
        return Mathf.Abs(spacing) > 0.01f ? spacing : 50f;
    }

    private void EnsureDragReservationHighlight(RectTransform groupRect)
    {
        if (dragReservationHighlight != null)
            return;

        GameObject highlight = new GameObject(
            "ReservationDragHighlight",
            typeof(RectTransform),
            typeof(CanvasGroup),
            typeof(Image));
        dragReservationHighlight = highlight.GetComponent<RectTransform>();
        dragReservationHighlight.SetParent(groupRect, false);
        dragReservationHighlight.SetAsLastSibling();
        dragReservationHighlight.anchorMin = new Vector2(0.5f, 0.5f);
        dragReservationHighlight.anchorMax = new Vector2(0.5f, 0.5f);
        dragReservationHighlight.pivot = new Vector2(0f, 0.5f);
        dragReservationHighlight.sizeDelta = new Vector2(50f, 50f);
        Image image = highlight.GetComponent<Image>();
        image.color = reservationDragHighlightColor;
        image.raycastTarget = false;
        CanvasGroup canvasGroup = highlight.GetComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        highlight.SetActive(false);
    }

    public static Sprite ResolveReservationDragHighlightSprite(
        int occupiedOrders,
        Sprite oneOrder,
        Sprite twoOrders,
        Sprite threeOrders)
    {
        return Mathf.Clamp(occupiedOrders, 1, 3) switch
        {
            1 => oneOrder,
            2 => twoOrders,
            _ => threeOrders
        };
    }

    public bool ContainsScreenPointInDropArea(Vector2 screenPoint, Camera eventCamera)
    {
        RectTransform groupRect = transform as RectTransform;
        if (groupRect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                groupRect,
                screenPoint,
                eventCamera,
                out Vector2 localPoint))
        {
            return false;
        }

        // TimelineSlot 루트 폭은 70이지만 Order01~Order05는 오른쪽 60~260 위치까지
        // 루트 밖으로 뻗어 있습니다. 루트 Rect만 검사하면 실제 행동 표시 영역에 놓은
        // 드롭을 놓치므로 활성 자식 전체의 시각 경계를 하나의 연속 드롭 영역으로 봅니다.
        Bounds visualBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(groupRect);
        return localPoint.x >= visualBounds.min.x && localPoint.x <= visualBounds.max.x &&
               localPoint.y >= visualBounds.min.y && localPoint.y <= visualBounds.max.y;
    }

    private int GetPlayerCommandCount()
    {
        int count = 0;
        for (int i = 0; i < currentEntries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            if (entry != null && entry.IsPlayer && entry.PlayerCommand != null)
                count = Mathf.Max(count, entry.PlayerCommandIndex + 1);
        }
        return count;
    }

    // The first order is drawn underneath later siblings in some TimelineSlot
    // prefabs. Ignore the later monster's raycast where an earlier player order
    // occupies the same screen area, so the player's reservation receives the click.
    public bool IsEarlierPlayerOrderAtPosition(int orderIndex, Vector2 screenPoint, Camera eventCamera)
    {
        if (orderIndex < 0 || orderIndex >= currentEntries.Count ||
            currentEntries[orderIndex] == null || !currentEntries[orderIndex].IsMonster)
            return false;

        for (int i = 0; i < orderIndex; i++)
        {
            BattleTimelinePreviewEntry earlier = currentEntries[i];
            if (earlier == null || !earlier.IsPlayer)
                continue;

            Transform earlierOrder = FindChildRecursive(transform, "Order" + (i + 1).ToString("00"));
            RectTransform earlierRect = earlierOrder as RectTransform;
            if (earlierRect != null && earlierRect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(earlierRect, screenPoint, eventCamera))
                return true;
        }

        return false;
    }

    public bool HasOrderEntry(int orderIndex)
    {
        return orderIndex >= 0 && orderIndex < currentEntries.Count &&
               currentEntries[orderIndex] != null;
    }

    internal GameObject GetOrderGamepadSelect(int orderIndex) =>
        GetActiveOrderSkillRoot(orderIndex)?.Find("Select")?.gameObject;

    internal TimelineSkillIconHoverUI GetOrderGamepadSkillHover(int orderIndex)
    {
        if (!HasOrderEntry(orderIndex))
            return null;

        Transform root = GetActiveOrderSkillRoot(orderIndex);
        Image image = root != null ? FindUseSkillImage(root) : null;
        if (image == null && useSkillIconImages != null && orderIndex < useSkillIconImages.Length)
            image = useSkillIconImages[orderIndex];

        GameObject hoverObject = GetSkillHoverObject(image);
        return hoverObject != null && hoverObject.activeInHierarchy
            ? hoverObject.GetComponent<TimelineSkillIconHoverUI>()
            : null;
    }

    private Transform GetActiveOrderSkillRoot(int orderIndex)
    {
        if (!HasOrderEntry(orderIndex))
            return null;

        int size = Mathf.Clamp(currentEntries[orderIndex].OccupiedOrders, 1, 3);
        Transform root = FindSizeRoot(orderIndex, size);
        return root != null && root.gameObject.activeInHierarchy ? root : null;
    }

    private int lastMonsterOrderFrame = -1;
    private int lastMonsterOrderIndex = -1;

    public void OnOrderClicked(int orderIndex)
    {
        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        if (cachedTurnExecutor != null && !cachedTurnExecutor.CanAcceptPlayerInput)
            return;

        if (IsBattleEnded())
            return;

        if (orderIndex < 0 || BattleBossCinematicInputGate.IsBlocked)
            return;

        // Button and TimelineOrderClickTarget can both receive the same pointer click.
        if (lastMonsterOrderFrame == Time.frameCount && lastMonsterOrderIndex == orderIndex)
            return;

        var clicked = orderIndex < currentEntries.Count ? currentEntries[orderIndex] : null;
        if (clicked?.IsMonster == true)
        {
            lastMonsterOrderFrame = Time.frameCount;
            lastMonsterOrderIndex = orderIndex;
            string runtimeId = clicked.MonsterRuntimeId;
            owner?.OnTimelineSlotClicked(slotIndex);
            TimelineReservationHoverPreview.HideCurrent();
            FindTimelineMonster(runtimeId)?.SelectForInfoFromTimeline();
            return;
        }

        if (owner != null)
            owner.OnTimelineSlotClicked(slotIndex);

        if (orderIndex >= currentEntries.Count)
            return;

        BattleTimelinePreviewEntry entry = currentEntries[orderIndex];

        if (entry == null)
            return;

        TimelineReservationHoverPreview.HideCurrent();

        if (owner != null)
            owner.OnEntryClicked(entry);
    }

    private void AutoFindReferences()
    {
        if (turnMarkTransform == null)
            turnMarkTransform = FindChildRecursive(transform, "TurnMark");

        if (turnMarkImage == null && turnMarkTransform != null)
            turnMarkImage = turnMarkTransform.GetComponent<Image>();

        if (turnText == null && turnMarkTransform != null)
        {
            Transform turnTextTransform = FindChildRecursive(turnMarkTransform, "Turn_Text");
            if (turnTextTransform != null)
                turnText = turnTextTransform.GetComponent<TMP_Text>();
        }

        if (firstIconRootImage == null)
            firstIconRootImage = FindRootImage("OwnerIcon01") ?? FindRootImage("First_Icon");

        if (firstIconImage == null)
            firstIconImage = FindImage("OwnerIcon01", "image") ?? FindImage("First_Icon", "image");

        if (laterIconRootImage == null)
            laterIconRootImage = FindRootImage("OwnerIcon02") ?? FindRootImage("Later_Icon");

        if (laterIconImage == null)
            laterIconImage = FindImage("OwnerIcon02", "image") ?? FindImage("Later_Icon", "image");

        if (playerIconRootImage == null)
            playerIconRootImage = FindRootImage("Player_Icon");

        if (playerIconImage == null)
            playerIconImage = FindImage("Player_Icon", "image");

        if (enemyIconRootImage == null)
            enemyIconRootImage = FindRootImage("Enemy_Icon");

        if (enemyIconImage == null)
            enemyIconImage = FindImage("Enemy_Icon", "image");

        // The prefab hierarchy may have changed since serialized references were assigned.
        useSkillIconImages = FindOrderUseSkillImages();
        useSkillValueTexts = FindOrderUseSkillTexts();
        for (int orderIndex = 0; orderIndex < 5; orderIndex++)
            for (int size = 1; size <= 3; size++)
                CacheSizeRootAppearance(FindSizeRoot(orderIndex, size));

        EnsureButton();
        SetupTurnMarkClickTarget();
        SetupOrderClickTargets();
    }

    private void CacheTrailingVisualDefaults()
    {
        if (hasCachedTrailingVisualDefaults)
            return;

        int count = useSkillIconImages != null ? useSkillIconImages.Length : 0;
        useSkillRootNormalSprites = new Sprite[count];
        useSkillRootNormalColors = new Color[count];

        for (int i = 0; i < count; i++)
        {
            Image skillIcon = useSkillIconImages[i];
            GameObject root = GetSkillHoverObject(skillIcon);
            Image rootImage = root != null ? root.GetComponent<Image>() : null;

            if (rootImage == null)
                continue;

            useSkillRootNormalSprites[i] = rootImage.sprite;
            useSkillRootNormalColors[i] = rootImage.color;
        }

        hasCachedTrailingVisualDefaults = true;
    }

    public void PrepareTrailingDecorationVisuals()
    {
        AutoFindReferences();
        CacheTurnMarkNormalVisual();
        CacheTrailingVisualDefaults();

        SetActiveTimelineSlot(false);
        SetOwnerIconsVisible(false);

        if (turnMarkTransform != null)
            turnMarkTransform.gameObject.SetActive(true);

        // Keep the authored TurnMark image color and alpha unchanged.
        ApplyTurnMarkSelectedVisual(false);

        if (useSkillIconImages != null)
        {
            for (int i = 0; i < useSkillIconImages.Length; i++)
            {
                Image skillIcon = useSkillIconImages[i];
                if (skillIcon == null)
                    continue;

                GameObject root = GetSkillHoverObject(skillIcon);
                if (root != null)
                {
                    Image rootImage = root.GetComponent<Image>();
                    if (rootImage != null)
                    {
                        if (useSkillRootNormalSprites != null && i < useSkillRootNormalSprites.Length &&
                            useSkillRootNormalSprites[i] != null)
                        {
                            rootImage.sprite = useSkillRootNormalSprites[i];
                        }

                        Color color = Color.white;
                        if (useSkillRootNormalColors != null && i < useSkillRootNormalColors.Length)
                            color = useSkillRootNormalColors[i];

                        color.a = 1f;
                        rootImage.color = color;
                        rootImage.enabled = true;
                        rootImage.raycastTarget = false;
                    }

                    // 아직 행동이 등록되지 않은 Next 슬롯의 Order 프레임은 표시하지 않습니다.
                    SetSkillLineColor(root, Color.white, false);
                    root.SetActive(false);
                }

                skillIcon.sprite = null;
                skillIcon.color = Color.white;
                skillIcon.enabled = false;
                skillIcon.gameObject.SetActive(false);
                skillIcon.raycastTarget = false;
            }
        }

        ClearSkillValueTexts(useSkillValueTexts);
    }

    private void CacheTurnMarkNormalVisual()
    {
        if (hasCachedTurnMarkVisual)
            return;

        if (turnMarkTransform == null)
            return;

        hasCachedTurnMarkVisual = true;
    }

    private void ApplyTurnMarkSelectedVisual(bool selected)
    {
        CacheTurnMarkNormalVisual();
        CacheTrailingVisualDefaults();

        if (turnMarkTransform == null)
            return;

        if (turnMarkFront == null)
        {
            Transform front = turnMarkTransform.Find("Front");
            if (front != null) turnMarkFront = front.gameObject;
        }

        if (turnMarkLine == null || !turnMarkLine.transform.IsChildOf(turnMarkTransform))
        {
            Transform line = turnMarkTransform.Find("Line");
            turnMarkLine = line != null ? line.gameObject : null;
        }

        if (turnMarkFront != null && !turnMarkFront.activeSelf)
            turnMarkFront.SetActive(true);

        // Line is the permanent border. Only its GlowImage follows Select overlay.
        if (turnMarkLine == null)
            return;

        if (!turnMarkLine.activeSelf)
            turnMarkLine.SetActive(true);

        // GlowImage is explicitly assigned on each TimelineSlot in the Inspector.
        // Do not search children or change the GlowImage material.
        bool showGlow = selected && isActive && isActiveAndEnabled && !IsBattleEnded();
        if (turnMarkGlowImage != null && turnMarkGlowImage.activeSelf != showGlow)
            turnMarkGlowImage.SetActive(showGlow);
    }

    public ReserveTurnSlotUI GetOrCreateReserveTurnSlot(BattleTimelineController controller, int targetSlotIndex)
    {
        ReserveTurnSlotUI slot = GetComponent<ReserveTurnSlotUI>();

        if (slot == null)
            slot = gameObject.AddComponent<ReserveTurnSlotUI>();

        slot.SetAutoBindButtonsInChildren(false);
        slot.Init(controller, targetSlotIndex);
        return slot;
    }

    private void SetupTurnMarkClickTarget()
    {
        if (turnMarkTransform == null)
            return;

        Image image = turnMarkTransform.GetComponent<Image>();
        if (image == null)
        {
            image = turnMarkTransform.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
        }

        image.raycastTarget = true;

        Button button = turnMarkTransform.GetComponent<Button>();
        if (button == null)
            button = turnMarkTransform.gameObject.AddComponent<Button>();

        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnClickTimelineSlot);
    }

    private void EnsureButton()
    {
        Button button = GetComponent<Button>();

        if (button == null)
            button = gameObject.AddComponent<Button>();

        button.transition = Selectable.Transition.None;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(OnClickTimelineSlot);

        Image image = GetComponent<Image>();

        if (image == null)
        {
            image = gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
        }

        image.raycastTarget = true;
    }

    private void OnClickTimelineSlot()
    {
        if (IsBattleEnded())
            return;

        if (owner != null)
            owner.OnTimelineSlotClicked(slotIndex);
    }

    private static bool IsBattleEnded()
    {
        return BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded;
    }

    private void SetupOrderClickTargets()
    {
        for (int i = 1; i <= 5; i++)
        {
            Transform order = FindChildRecursive(transform, "Order" + i.ToString("00"));

            if (order == null)
                continue;

            int capturedIndex = i - 1;

            Image image = order.GetComponent<Image>();

            if (image == null)
            {
                image = order.gameObject.AddComponent<Image>();
                image.color = new Color(1f, 1f, 1f, 0f);
            }

            image.raycastTarget = true;

            TimelineOrderClickTarget clickTarget =
                order.GetComponent<TimelineOrderClickTarget>();

            if (clickTarget == null)
                clickTarget = order.gameObject.AddComponent<TimelineOrderClickTarget>();

            clickTarget.Init(this, capturedIndex);

            Button button = order.GetComponent<Button>();

            if (button == null)
                button = order.gameObject.AddComponent<Button>();

            button.transition = Selectable.Transition.None;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                OnOrderClicked(capturedIndex);
            });
        }
    }

    // Each order contains Use_skill1, Use_skill2, and/or Use_skill3.
    // Only the starting order hosts the action; subsequent orders are occupied.
    private Transform FindSizeRoot(int orderIndex, int size)
    {
        EnsureTransformCache();
        return transformCache.GetSizeRoot(orderIndex, size);
    }

    // Store the authored frame sprite for each size separately. The skill icon
    // (Skill_Image) is dynamic, but Use_skill1/2/3 are prefab-owned frames.
    private readonly Dictionary<Image, Sprite> originalSizeRootSprites = new Dictionary<Image, Sprite>();
    private readonly Dictionary<Image, Color> originalSizeRootColors = new Dictionary<Image, Color>();

    private void CacheSizeRootAppearance(Transform root)
    {
        if (root == null) return;
        Image frame = root.GetComponent<Image>();
        if (frame == null || originalSizeRootSprites.ContainsKey(frame)) return;
        originalSizeRootSprites.Add(frame, frame.sprite);
        originalSizeRootColors.Add(frame, frame.color);
    }

    private void RestoreSizeRootAppearance(Transform root)
    {
        if (root == null) return;
        Image frame = root.GetComponent<Image>();
        if (frame == null) return;
        CacheSizeRootAppearance(root);
        frame.sprite = originalSizeRootSprites[frame];
        frame.color = originalSizeRootColors[frame];
        frame.enabled = true;
    }

    private void HideAllSizeRoots(int orderIndex)
    {
        for (int size = 1; size <= 3; size++)
        {
            Transform root = FindSizeRoot(orderIndex, size);
            if (root == null) continue;
            RestoreSizeRootAppearance(root);
            SetSkillLineColor(root.gameObject, Color.white, false);
            SetMergedFlipLine(root, false, Color.clear);
            ClearSkillHoverComponents(root.gameObject);
            TMP_Text value = FindUseSkillText(root);
            if (value != null) { value.text = ""; value.gameObject.SetActive(false); }
            Image skillImage = FindUseSkillImage(root);
            if (skillImage != null)
            {
                skillImage.sprite = null;
                skillImage.enabled = false;
                skillImage.raycastTarget = false;
            }
            root.gameObject.SetActive(false);
        }
    }

    private Image ResolveEntrySizeImage(int orderIndex, int occupiedOrders, Image fallback)
    {
        int size = Mathf.Clamp(occupiedOrders, 1, 3);
        HideAllSizeRoots(orderIndex);
        Transform selectedRoot = FindSizeRoot(orderIndex, size);
        if (selectedRoot == null) return fallback;
        RestoreSizeRootAppearance(selectedRoot);
        SetSkillLineColor(selectedRoot.gameObject, Color.white, false);
        selectedRoot.gameObject.SetActive(true);
        return FindUseSkillImage(selectedRoot) ?? fallback;
    }

    private void SetSkillValueTextForEntry(int orderIndex, int occupiedOrders, string text)
    {
        Transform root = FindSizeRoot(orderIndex, Mathf.Clamp(occupiedOrders, 1, 3));
        TMP_Text label = root != null ? FindUseSkillText(root) : null;
        if (label == null)
        {
            SetSkillValueText(useSkillValueTexts, orderIndex, text);
            return;
        }
        bool show = !string.IsNullOrWhiteSpace(text);
        label.text = show ? text : "";
        label.gameObject.SetActive(show);
        displayedOrderValues[label] = label.text;
        if (!orderValueBaseScales.ContainsKey(label))
            orderValueBaseScales[label] = label.rectTransform.localScale;
    }

    private bool IsOccupiedContinuation(int orderIndex)
    {
        for (int i = 0; i < currentEntries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            if (entry == null) continue;
            if (entry.OrderIndex < orderIndex &&
                entry.OrderIndex + Mathf.Max(1, entry.OccupiedOrders) > orderIndex)
                return true;
        }
        return false;
    }

    private Image[] FindOrderUseSkillImages()
    {
        List<Image> images = new();

        for (int i = 1; i <= 5; i++)
        {
            Transform root = FindOrderUseSkillRoot(i);

            if (root == null)
                continue;

            Image image = FindUseSkillImage(root);

            if (image != null)
                images.Add(image);
        }

        return images.ToArray();
    }

    private TMP_Text[] FindOrderUseSkillTexts()
    {
        List<TMP_Text> texts = new();

        for (int i = 1; i <= 5; i++)
        {
            Transform root = FindOrderUseSkillRoot(i);

            if (root == null)
                continue;

            TMP_Text text = FindUseSkillText(root);

            if (text != null)
                texts.Add(text);
        }

        return texts.ToArray();
    }

    private Transform FindOrderUseSkillRoot(int orderNumber)
    {
        Transform order = FindChildRecursive(transform, "Order" + orderNumber.ToString("00"));

        if (order == null)
            return null;

        return order.Find("Use_skill1") ?? order.Find("Use_skill");
    }

    private Image FindUseSkillImage(Transform root)
    {
        if (root == null)
            return null;

        Transform imageTransform = FindChildRecursive(root, "Skill_Image");

        if (imageTransform == null)
            imageTransform = FindChildRecursive(root, "image");

        if (imageTransform != null)
        {
            Image childImage = imageTransform.GetComponent<Image>();

            if (childImage != null)
                return childImage;
        }

        return root.GetComponent<Image>();
    }

    private TMP_Text FindUseSkillText(Transform root)
    {
        EnsureTransformCache();
        return transformCache.GetValueText(root);
    }

    private void EnsureTransformCache()
    {
        transformCache ??= new BattleTimelineTransformCache(transform);
    }

    private Image FindRootImage(string rootName)
    {
        Transform root = FindChildRecursive(transform, rootName);

        if (root == null)
            return null;

        return root.GetComponent<Image>();
    }

    private Image FindImage(string rootName, string imageName)
    {
        Transform root = FindChildRecursive(transform, rootName);

        if (root == null)
            return null;

        Transform imageTransform = FindChildRecursive(root, imageName);

        if (imageTransform == null)
            return null;

        return imageTransform.GetComponent<Image>();
    }

    private void ApplyTurnText()
    {
        if (turnText == null)
            return;

        turnText.text = GetRomanTurnText(slotIndex);
        turnText.gameObject.SetActive(true);
    }

    private static string GetRomanTurnText(int index)
    {
        switch (index)
        {
            case 0: return "\u2160";
            case 1: return "\u2161";
            case 2: return "\u2162";
            case 3: return "\u2163";
            case 4: return "\u2164";
            default: return string.Empty;
        }
    }

    public static float ResolveOwnerIconAnchoredX(int queueIndex, float overlapX)
    {
        return Mathf.Max(0, queueIndex) * Mathf.Max(0f, overlapX);
    }

    public static float ResolveOwnerIconAlpha(int queueIndex, float queuedAlpha)
    {
        return queueIndex <= 0 ? 1f : Mathf.Clamp01(queuedAlpha);
    }

    public static float ResolveOwnerIconAlpha(int queueIndex, int hoveredIndex, float queuedAlpha)
    {
        return hoveredIndex >= 0
            ? (queueIndex == hoveredIndex ? 1f : Mathf.Clamp01(queuedAlpha))
            : ResolveOwnerIconAlpha(queueIndex, queuedAlpha);
    }

    public static int[] ResolveOwnerIconDrawOrder(int queueCount, int hoveredIndex)
    {
        if (queueCount <= 0)
            return System.Array.Empty<int>();

        int clampedHoveredIndex = hoveredIndex >= 0 && hoveredIndex < queueCount
            ? hoveredIndex
            : -1;
        List<int> order = new(queueCount);
        for (int i = queueCount - 1; i >= 0; i--)
        {
            if (i != clampedHoveredIndex)
                order.Add(i);
        }
        if (clampedHoveredIndex >= 0)
            order.Add(clampedHoveredIndex);
        return order.ToArray();
    }

    public static int ResolveHoveredOwnerIconIndex(
        IReadOnlyList<string> ownerKeys,
        IReadOnlyList<IReadOnlyList<int>> orderIndexGroups,
        string hoveredOwnerKey,
        int hoveredOrderIndex)
    {
        if (ownerKeys == null || string.IsNullOrEmpty(hoveredOwnerKey))
            return -1;

        int fallback = -1;
        for (int i = 0; i < ownerKeys.Count; i++)
        {
            if (ownerKeys[i] != hoveredOwnerKey)
                continue;

            if (fallback < 0)
                fallback = i;

            if (orderIndexGroups != null && i < orderIndexGroups.Count && orderIndexGroups[i] != null)
            {
                IReadOnlyList<int> group = orderIndexGroups[i];
                for (int orderIndex = 0; orderIndex < group.Count; orderIndex++)
                {
                    if (group[orderIndex] == hoveredOrderIndex)
                        return i;
                }
            }
        }

        return fallback;
    }

    public void SetHoveredOwner(BattleTimelinePreviewEntry entry)
    {
        string ownerKey = ResolveOwnerIconKey(entry);
        if (string.IsNullOrEmpty(ownerKey))
            return;

        hoveredOwnerIconKey = ownerKey;
        hoveredOwnerIconOrderIndex = entry.OrderIndex;
        ApplyOwnerIconHoverPresentation();
    }

    public void ClearHoveredOwner(BattleTimelinePreviewEntry entry)
    {
        if (string.IsNullOrEmpty(hoveredOwnerIconKey))
            return;

        string ownerKey = ResolveOwnerIconKey(entry);
        if (!string.IsNullOrEmpty(ownerKey) && ownerKey != hoveredOwnerIconKey)
            return;

        hoveredOwnerIconKey = string.Empty;
        hoveredOwnerIconOrderIndex = -1;
        ApplyOwnerIconHoverPresentation();
    }

    public static bool ShouldHideOwnerIconsWhenTurnMarkPasses(bool isEmptySlot)
    {
        return isEmptySlot;
    }

    public static string[] ResolveConsecutiveOwnerIconGroups(
        IReadOnlyList<string> ownerKeys,
        int capacity)
    {
        if (ownerKeys == null || capacity <= 0)
            return System.Array.Empty<string>();

        List<string> groups = new();
        string previous = null;
        for (int i = 0; i < ownerKeys.Count && groups.Count < capacity; i++)
        {
            string ownerKey = ownerKeys[i];
            if (string.IsNullOrEmpty(ownerKey) || ownerKey == previous)
                continue;
            groups.Add(ownerKey);
            previous = ownerKey;
        }
        return groups.ToArray();
    }

    public static int[] ResolveOwnerIconOrderIndices(IReadOnlyList<int> orderIndices, int capacity)
    {
        if (orderIndices == null || capacity <= 0)
            return System.Array.Empty<int>();

        List<int> sorted = new();
        for (int i = 0; i < orderIndices.Count; i++)
        {
            int orderIndex = orderIndices[i];
            if (orderIndex < 0 || sorted.Contains(orderIndex))
                continue;
            sorted.Add(orderIndex);
        }

        sorted.Sort();
        if (sorted.Count > capacity)
            sorted.RemoveRange(capacity, sorted.Count - capacity);
        return sorted.ToArray();
    }

    public static int[] ResolveRemainingOwnerIconOrderIndices(
        IReadOnlyList<int> currentOrderIndices,
        IReadOnlyList<int> executedOrderIndices)
    {
        if (currentOrderIndices == null)
            return System.Array.Empty<int>();

        HashSet<int> executed = new();
        if (executedOrderIndices != null)
            for (int i = 0; i < executedOrderIndices.Count; i++)
                executed.Add(executedOrderIndices[i]);

        List<int> remaining = new();
        for (int i = 0; i < currentOrderIndices.Count; i++)
            if (!executed.Contains(currentOrderIndices[i]))
                remaining.Add(currentOrderIndices[i]);
        return remaining.ToArray();
    }

    public IEnumerator PlayOwnerIconsAfterActionRoutine(IReadOnlyList<int> orderIndices)
    {
        DisableExecutedOrderHoverTargets(orderIndices);
        if (ExecutionLocked || ownerIconsSuppressed)
            yield break;
        EnsureOwnerIconQueue();
        if (orderIndices == null || ownerIconEntries.Count == 0)
            yield break;

        HashSet<int> targets = new();
        for (int i = 0; i < orderIndices.Count; i++)
            targets.Add(orderIndices[i]);

        List<int> fadingViewIndices = new();
        for (int i = 0; i < ownerIconEntries.Count; i++)
        {
            OwnerIconQueueItem item = ownerIconEntries[i];
            if (item != null && targets.Contains(item.LastOrderIndex))
                fadingViewIndices.Add(i);
        }

        if (fadingViewIndices.Count == 0)
            yield break;

        for (int i = 0; i < fadingViewIndices.Count; i++)
        {
            OwnerIconQueueItem item = ownerIconEntries[fadingViewIndices[i]];
            for (int orderIndex = 0; orderIndex < item.OrderIndices.Count; orderIndex++)
            {
                var entry = currentEntries[item.OrderIndices[orderIndex]];
                consumedOwnerCommands.Add(OwnerCommand(entry));
            }
        }
        RefreshOwnerIconQueue();
    }

    private void DisableExecutedOrderHoverTargets(IReadOnlyList<int> orderIndices)
    {
        if (orderIndices == null)
            return;

        for (int i = 0; i < orderIndices.Count; i++)
        {
            int orderIndex = orderIndices[i];
            if (orderIndex < 0 || orderIndex >= currentEntries.Count)
                continue;

            BattleTimelinePreviewEntry entry = currentEntries[orderIndex];
            if (entry == null)
                continue;

            Transform sizeRoot = FindSizeRoot(orderIndex, Mathf.Clamp(entry.OccupiedOrders, 1, 3));
            Image skillImage = sizeRoot != null ? FindUseSkillImage(sizeRoot) : null;
            if (skillImage == null && useSkillIconImages != null && orderIndex < useSkillIconImages.Length)
                skillImage = useSkillIconImages[orderIndex];

            ClearSkillHoverTarget(skillImage);
            GameObject hoverObject = GetSkillHoverObject(skillImage);
            Image hoverImage = hoverObject != null ? hoverObject.GetComponent<Image>() : null;
            if (hoverImage != null)
                hoverImage.raycastTarget = false;
            if (skillImage != null)
                skillImage.raycastTarget = false;
        }
    }

    private void EnsureOwnerIconQueue()
    {
        const int capacity = 4;
        if (ownerIconRootImages == null || ownerIconRootImages.Length != capacity)
            System.Array.Resize(ref ownerIconRootImages, capacity);
        if (ownerIconImages == null || ownerIconImages.Length != capacity)
            System.Array.Resize(ref ownerIconImages, capacity);

        ownerIconRootImages[0] ??= firstIconRootImage;
        ownerIconImages[0] ??= firstIconImage;
        ownerIconRootImages[1] ??= laterIconRootImage;
        ownerIconImages[1] ??= laterIconImage;

        Image cloneSource = ownerIconRootImages[1] != null
            ? ownerIconRootImages[1]
            : ownerIconRootImages[0];
        for (int i = 0; i < capacity; i++)
        {
            string iconName = "OwnerIcon" + (i + 1).ToString("00");
            bool created = false;
            if (ownerIconRootImages[i] == null)
            {
                Transform found = FindChildRecursive(transform, iconName);
                if (found != null)
                    ownerIconRootImages[i] = found.GetComponent<Image>();
            }
            if (ownerIconRootImages[i] == null && cloneSource != null)
            {
                ownerIconRootImages[i] = Instantiate(cloneSource, cloneSource.transform.parent);
                created = true;
            }
            if (ownerIconRootImages[i] == null)
                continue;

            ownerIconRootImages[i].name = iconName;
            if (ownerFadeGroups[i] == null)
            {
                GameObject root = ownerIconRootImages[i].gameObject;
                ownerRestScales[i] = root.transform.localScale;
                ownerFadeGroups[i] = root.TryGetComponent<CanvasGroup>(out var existing) ? existing : root.AddComponent<CanvasGroup>();
            }
            if (ownerIconImages[i] == null)
            {
                Transform content = FindChildRecursive(ownerIconRootImages[i].transform, "image");
                if (content != null)
                    ownerIconImages[i] = content.GetComponent<Image>();
            }

            if (created && ownerIconRootImages[0] != null)
            {
                Vector2 step = new(ownerIconOverlapX, 0f);
                if (ownerIconRootImages[1] != null)
                    step = ownerIconRootImages[1].rectTransform.anchoredPosition -
                           ownerIconRootImages[0].rectTransform.anchoredPosition;
                ownerIconRootImages[i].rectTransform.anchoredPosition =
                    ownerIconRootImages[0].rectTransform.anchoredPosition + step * i;
            }
        }

        firstIconRootImage = ownerIconRootImages[0];
        firstIconImage = ownerIconImages[0];
        laterIconRootImage = ownerIconRootImages[1];
        laterIconImage = ownerIconImages[1];

        for (int i = capacity - 1; i >= 0; i--)
            if (ownerIconRootImages[i] != null)
                ownerIconRootImages[i].transform.SetAsLastSibling();

    }

    private static object OwnerCommand(BattleTimelinePreviewEntry entry) =>
        (object)entry.PlayerCommand ?? (object)entry.MonsterCommand ?? entry;

    private void BeginOwnerFadeOut()
    {
        if (ownerIconsSuppressed) return;
        ownerIconsSuppressed = true;
        ClearEnemyOwnerIconHudHoverTarget();
        ClearPlayerOwnerIconHudHoverTarget();
        ResetOwnerIconScaleImmediate();
    }

    private void BeginOwnerFadeIn()
    {
        if (!ownerIconsSuppressed || IsBattleEnded()) return;
        ownerIconsSuppressed = false;
        RefreshOwnerIconQueue();
        if (ownerIconContainer != null)
            ownerIconContainer.SetActive(true);
    }

    private void LateUpdate()
    {
        if (IsBattleEnded()) return;
        if (ExecutionLocked)
            BeginOwnerFadeOut();
        else if (ownerIconsSuppressed && cachedTurnExecutor != null && !cachedTurnExecutor.IsExecuting)
            BeginOwnerFadeIn();

        AdvanceOwnerFade(Time.unscaledDeltaTime);
    }

    private void UpdateOwnerPulse()
    {
        var unit = BattleHudMonsterTabController.FocusedMonster;
        var focused = unit != null && !ownerIconsSuppressed && !IsBattleEnded() ? unit.RuntimeData : null;
        float scale = 1.125f - 0.125f * Mathf.Cos(Time.unscaledTime * (2f * Mathf.PI / 2.4f));
        float fade = Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, ownerVisibility));
        for (int i = 0; i < ownerPulsing.Length; i++)
        {
            if (ownerIconRootImages == null || i >= ownerIconRootImages.Length) break;
            var icon = ownerIconRootImages[i];
            if (icon == null) continue;
            var entry = i < ownerIconEntries.Count ? ownerIconEntries[i].Entry : null;
            bool match = focused != null && !focused.IsDead && entry != null && entry.IsMonster &&
                (ReferenceEquals(entry.MonsterRuntime, focused) ||
                 (!string.IsNullOrEmpty(focused.RuntimeId) && entry.MonsterRuntimeId == focused.RuntimeId));
            if (!match && !ownerPulsing[i]) continue;
            ownerPulsing[i] = match;
            icon.rectTransform.localScale = ownerRestScales[i] * (fade * (match ? scale : 1f));
        }
    }

    private void AdvanceOwnerFade(float deltaTime)
    {
        if (ownerIconsSuppressed && ownerVisibility <= 0f)
        {
            HideExecutedOwnerIcons();
            return;
        }
        if (!ownerIconsSuppressed && (ownerVisibility >= 1f || ownerIconEntries.Count == 0))
            return;

        ownerVisibility = Mathf.MoveTowards(ownerVisibility, ownerIconsSuppressed ? 0f : 1f,
            deltaTime / OwnerFadeDuration);
        ApplyOwnerVisibility();
    }

    private void HideExecutedOwnerIcons()
    {
        if (ownerIconContainer != null && ownerIconContainer.activeSelf)
            ownerIconContainer.SetActive(false);
        foreach (Image icon in ownerIconRootImages)
            if (icon != null && icon.gameObject.activeSelf)
                icon.gameObject.SetActive(false);
    }

    private void ApplyOwnerVisibility()
    {
        float alpha = Mathf.SmoothStep(0f, 1f, ownerVisibility);
        for (int i = 0; i < ownerFadeGroups.Length; i++)
        {
            CanvasGroup group = ownerFadeGroups[i];
            if (group == null) continue;
            group.alpha = alpha;
            group.blocksRaycasts = !ownerIconsSuppressed;
            group.transform.localScale = ownerRestScales[i] * Mathf.Lerp(0.8f, 1f, alpha);
        }
        if (ownerIconsSuppressed && ownerVisibility <= 0f)
            HideExecutedOwnerIcons();
    }

    private void RefreshOwnerIconQueue()
    {
        if (ExecutionLocked || ownerIconsSuppressed)
            return;
        EnsureOwnerIconQueue();
        ownerIconEntries.Clear();
        for (int i = 0; i < currentEntries.Count && ownerIconEntries.Count < 4; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            if (entry == null || consumedOwnerCommands.Contains(OwnerCommand(entry)))
                continue;

            string ownerKey = ResolveOwnerIconKey(entry);
            OwnerIconQueueItem previous = ownerIconEntries.Count > 0
                ? ownerIconEntries[ownerIconEntries.Count - 1]
                : null;
            if (previous != null && previous.OwnerKey == ownerKey)
            {
                previous.OrderIndices.Add(entry.OrderIndex);
                continue;
            }

            OwnerIconQueueItem item = new()
            {
                Entry = entry,
                OwnerKey = ownerKey
            };
            item.OrderIndices.Add(entry.OrderIndex);
            ownerIconEntries.Add(item);
        }

        for (int i = 0; i < ownerIconRootImages.Length; i++)
        {
            BattleTimelinePreviewEntry entry = i < ownerIconEntries.Count
                ? ownerIconEntries[i].Entry
                : null;
            ApplyOwnerOrderIcon(ownerIconRootImages[i], ownerIconImages[i], entry);
        }

        firstOwnerEntry = ownerIconEntries.Count > 0 ? ownerIconEntries[0].Entry : null;
        laterOwnerEntry = ownerIconEntries.Count > 1 ? ownerIconEntries[1].Entry : null;
        firstOwnerDeadState = IsEntryOwnerDead(firstOwnerEntry);
        laterOwnerDeadState = IsEntryOwnerDead(laterOwnerEntry);
        SetupOwnerIconInteractionTarget(ownerIconImages.Length > 0 ? ownerIconImages[0] : null, firstOwnerEntry);
        ApplyOwnerIconHoverPresentation();
    }

    private void ApplyOwnerIconHoverPresentation()
    {
        EnsureOwnerIconQueue();

        int hoveredIndex = -1;
        if (!string.IsNullOrEmpty(hoveredOwnerIconKey))
        {
            List<string> ownerKeys = new(ownerIconEntries.Count);
            List<IReadOnlyList<int>> orderIndexGroups = new(ownerIconEntries.Count);
            for (int i = 0; i < ownerIconEntries.Count; i++)
            {
                OwnerIconQueueItem item = ownerIconEntries[i];
                ownerKeys.Add(item != null ? item.OwnerKey : string.Empty);
                orderIndexGroups.Add(item != null ? item.OrderIndices : null);
            }
            hoveredIndex = ResolveHoveredOwnerIconIndex(
                ownerKeys,
                orderIndexGroups,
                hoveredOwnerIconKey,
                hoveredOwnerIconOrderIndex);
        }

        if (hoveredIndex < 0)
        {
            hoveredOwnerIconKey = string.Empty;
            hoveredOwnerIconOrderIndex = -1;
        }

        int count = ownerIconRootImages != null ? ownerIconRootImages.Length : 0;
        int[] drawOrder = ResolveOwnerIconDrawOrder(count, hoveredIndex);
        for (int i = 0; i < drawOrder.Length; i++)
        {
            int index = drawOrder[i];
            if (ownerIconRootImages[index] != null)
                ownerIconRootImages[index].transform.SetAsLastSibling();
        }

        for (int i = 0; i < count; i++)
            SetOwnerIconQueueColor(i, hoveredIndex);
    }

    private static string ResolveOwnerIconKey(BattleTimelinePreviewEntry entry)
    {
        if (entry == null)
            return string.Empty;
        if (entry.IsMonster)
            return "monster:" + entry.MonsterRuntimeId;
        return "player:" + entry.OwnerId;
    }

    private void HideOwnerIconQueue()
    {
        // Preserve the outgoing sprites if an order refresh occurs during the fade.
        if ((ownerIconsSuppressed || ExecutionLocked) && ownerVisibility > 0f && isActiveAndEnabled && !IsBattleEnded())
            return;
        EnsureOwnerIconQueue();
        hoveredOwnerIconKey = string.Empty;
        hoveredOwnerIconOrderIndex = -1;
        ownerIconEntries.Clear();
        for (int i = 0; i < ownerIconRootImages.Length; i++)
            SetOwnerIconImage(ownerIconRootImages[i], ownerIconImages[i], null, false, Color.white);
    }

    private void SetOwnerIconQueueColor(int index, int hoveredIndex)
    {
        if (index < 0 || index >= ownerIconEntries.Count)
            return;

        BattleTimelinePreviewEntry entry = ownerIconEntries[index].Entry;
        bool dead = IsEntryOwnerDead(entry);
        Color rootColor = dead ? deadReservationColor : (entry.IsMonster ? enemyReservedColor : playerReservedColor);
        rootColor.a = 1f;
        if (ownerIconRootImages[index] != null)
            ownerIconRootImages[index].color = rootColor;

        bool highlighted = hoveredIndex >= 0 ? index == hoveredIndex : index == 0;
        Color contentColor = dead ? deadReservationColor : Color.white;
        if (!highlighted)
        {
            contentColor.r *= queuedOwnerIconColor.r;
            contentColor.g *= queuedOwnerIconColor.g;
            contentColor.b *= queuedOwnerIconColor.b;
        }
        contentColor.a = 1f;
        if (ownerIconImages[index] != null)
            ownerIconImages[index].color = contentColor;
    }

    private void ApplyOwnerOrderIcon(Image rootImage, Image contentImage, BattleTimelinePreviewEntry entry)
    {
        if (entry == null)
        {
            SetOwnerIconImage(rootImage, contentImage, null, false, Color.white);
            return;
        }

        Color color = entry.IsMonster ? enemyReservedColor : playerReservedColor;
        SetOwnerIconImage(rootImage, contentImage, entry.OwnerIcon, true, color);
        ApplyOwnerReservationColor(rootImage, contentImage, entry, IsEntryOwnerDead(entry));
    }

    private void UpdateDeadReservationVisuals()
    {
        int count = Mathf.Min(currentEntries.Count, useSkillIconImages != null ? useSkillIconImages.Length : 0);

        for (int i = 0; i < count; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            bool ownerDead = IsEntryOwnerDead(entry);

            if (i < currentEntryOwnerDeadStates.Count && currentEntryOwnerDeadStates[i] == ownerDead)
                continue;

            while (currentEntryOwnerDeadStates.Count <= i)
                currentEntryOwnerDeadStates.Add(false);

            currentEntryOwnerDeadStates[i] = ownerDead;
            if (entry == null) continue;
            Transform activeSizeRoot = FindSizeRoot(i, Mathf.Clamp(entry.OccupiedOrders, 1, 3));
            Image activeIcon = activeSizeRoot != null ? FindUseSkillImage(activeSizeRoot) : useSkillIconImages[i];
            ApplySkillReservationColor(activeIcon, entry, ownerDead);
        }

        int hoveredIndex = -1;
        if (!string.IsNullOrEmpty(hoveredOwnerIconKey))
        {
            List<string> ownerKeys = new(ownerIconEntries.Count);
            List<IReadOnlyList<int>> orderIndexGroups = new(ownerIconEntries.Count);
            foreach (OwnerIconQueueItem item in ownerIconEntries)
            {
                ownerKeys.Add(item != null ? item.OwnerKey : string.Empty);
                orderIndexGroups.Add(item != null ? item.OrderIndices : null);
            }
            hoveredIndex = ResolveHoveredOwnerIconIndex(ownerKeys, orderIndexGroups,
                hoveredOwnerIconKey, hoveredOwnerIconOrderIndex);
        }
        for (int i = 0; i < ownerIconEntries.Count && i < ownerIconRootImages.Length; i++)
            SetOwnerIconQueueColor(i, hoveredIndex);
    }

    private bool IsEntryOwnerDead(BattleTimelinePreviewEntry entry)
    {
        if (entry == null)
            return false;

        if (entry.IsPlayer)
            return entry.CharacterRuntime != null && entry.CharacterRuntime.IsDead;

        if (entry.IsMonster)
            return entry.MonsterRuntime != null && entry.MonsterRuntime.IsDead;

        return false;
    }

    private void ApplySkillReservationColor(
        Image skillImage,
        BattleTimelinePreviewEntry entry,
        bool ownerDead)
    {
        if (skillImage == null || entry == null)
            return;

        Color rootColor = ownerDead
            ? deadReservationColor
            : (entry.IsMonster ? enemyReservedColor : playerReservedColor);
        Color contentColor = ownerDead ? deadReservationColor : Color.white;

        GameObject root = GetSkillHoverObject(skillImage);
        if (root != null)
        {
            SetSkillLineColor(root, rootColor, true);
            ResolveMergedFlipLinePresentation(
                entry.HasMergedFacingFlip,
                entry.IsMonster,
                playerReservedColor,
                enemyReservedColor,
                out bool showFlipLine,
                out Color flipLineColor);
            SetMergedFlipLine(root.transform, showFlipLine, flipLineColor);
        }

        skillImage.color = contentColor;
    }

    public static void ResolveMergedFlipLinePresentation(
        bool hasMergedFlip,
        bool isMonster,
        Color playerColor,
        Color monsterColor,
        out bool visible,
        out Color color)
    {
        visible = hasMergedFlip;
        color = hasMergedFlip ? (isMonster ? monsterColor : playerColor) : Color.clear;
    }

    private void ApplyOwnerReservationColor(
        Image rootImage,
        Image contentImage,
        BattleTimelinePreviewEntry entry,
        bool ownerDead)
    {
        if (entry == null)
            return;

        Color rootColor = ownerDead
            ? deadReservationColor
            : (entry.IsMonster ? enemyReservedColor : playerReservedColor);
        Color contentColor = ownerDead ? deadReservationColor : Color.white;

        if (rootImage != null)
            rootImage.color = rootColor;

        if (contentImage != null)
            contentImage.color = contentColor;
    }

    private void SetImage(Image image, Sprite sprite, bool visible)
    {
        SetImage(image, sprite, visible, Color.white);
    }

    private void SetImage(Image image, Sprite sprite, bool visible, Color color)
    {
        if (image == null)
            return;

        bool show = visible && sprite != null;

        image.sprite = sprite;
        image.color = show ? color : Color.white;
        image.enabled = show;
        image.gameObject.SetActive(show);
        image.raycastTarget = false;
    }

    private void SetOwnerIconImage(
        Image rootImage,
        Image contentImage,
        Sprite sprite,
        bool visible,
        Color reservedColor)
    {
        bool show = visible && sprite != null;
        if (rootImage != null)
        {
            rootImage.color = reservedColor;
            rootImage.enabled = true;
            rootImage.gameObject.SetActive(show);
        }

        if (contentImage == null)
            return;

        contentImage.sprite = sprite;
        contentImage.enabled = show;
        contentImage.gameObject.SetActive(show);
        contentImage.raycastTarget = false;
    }

    private void SetSkillImage(Image image, Sprite sprite, bool visible, Color borderColor)
    {
        if (image == null)
            return;

        bool show = visible && sprite != null;
        GameObject hoverObject = GetSkillHoverObject(image);

        if (hoverObject != null)
        {
            SetSkillLineColor(hoverObject, borderColor, show);
            hoverObject.SetActive(show);

            Image rootImage = hoverObject.GetComponent<Image>();

            if (rootImage != null)
                rootImage.raycastTarget = show;
        }

        image.gameObject.SetActive(show);
        image.sprite = sprite;
        image.color = Color.white;
        image.enabled = show;
        image.raycastTarget = show;
    }

    private static void ApplySkillIconRotation(Image image, float rotationZ)
    {
        if (image == null)
            return;

        Vector3 localEulerAngles = image.rectTransform.localEulerAngles;
        localEulerAngles.z = rotationZ;
        image.rectTransform.localEulerAngles = localEulerAngles;
    }

    private void ShowEmptyUseSkillSlot(GameObject useSkillRoot)
    {
        if (useSkillRoot == null)
            return;

        useSkillRoot.SetActive(true);
        SetSkillLineColor(useSkillRoot, Color.white, false);

        Image rootImage = useSkillRoot.GetComponent<Image>();

        if (rootImage != null)
        {
            rootImage.color = emptyUseSkillColor;
            rootImage.enabled = true;
            // Keep empty order frames clickable without enabling skill hover visuals.
            rootImage.raycastTarget = true;
        }
    }

    private void HideEmptyUseSkillSlot(GameObject useSkillRoot)
    {
        if (useSkillRoot == null)
            return;

        useSkillRoot.SetActive(false);
    }

    public void SetEmptyUseSkillSlotsVisible(bool visible)
    {
        emptyUseSkillSlotsVisible = visible;

        if (useSkillIconImages == null)
            return;

        for (int i = 0; i < useSkillIconImages.Length; i++)
        {
            if ((i < currentEntries.Count && currentEntries[i] != null) || IsOccupiedContinuation(i))
                continue;
            Image image = useSkillIconImages[i];

            if (image == null)
                continue;

            GameObject hoverObject = GetSkillHoverObject(image);

            if (hoverObject == null)
                continue;

            if (visible)
                ShowEmptyUseSkillSlot(hoverObject);
            else
                HideEmptyUseSkillSlot(hoverObject);
        }
    }

    private void SetSkillValueText(TMP_Text[] texts, int index, string valueText)
    {
        if (texts == null || index < 0 || index >= texts.Length)
            return;

        TMP_Text text = texts[index];
        if (text == null)
            return;

        bool show = !string.IsNullOrWhiteSpace(valueText);
        text.text = show ? valueText : "";
        text.gameObject.SetActive(show);
        displayedOrderValues[text] = text.text;
        if (!orderValueBaseScales.ContainsKey(text))
            orderValueBaseScales[text] = text.rectTransform.localScale;
    }

    // The existing preview calculator includes unconditional equipment bonuses.
    // Only recalculate a displayed order while the actual turn is executing:
    // do not predict status effects from earlier reserved slots.
    private void RefreshExecutingOrderValues()
    {
        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        if (cachedTurnExecutor == null || !cachedTurnExecutor.IsExecuting)
            return;

        // Find the Value under the actual occupied Use_skill1/2/3 object.
        // Serialized useSkillValueTexts may point at an inactive size variant.
        for (int i = 0; i < currentEntries.Count; i++)
        {
            BattleTimelinePreviewEntry entry = currentEntries[i];
            if (entry == null)
                continue;

            Transform sizeRoot = FindSizeRoot(i, Mathf.Clamp(entry.OccupiedOrders, 1, 3));
            TMP_Text label = sizeRoot != null ? FindUseSkillText(sizeRoot) : null;
            if (label == null && useSkillValueTexts != null && i < useSkillValueTexts.Length)
                label = useSkillValueTexts[i];
            if (label == null || !label.gameObject.activeInHierarchy)
                continue;

            string newValue = entry.SkillValueText ?? "";
            string oldValue = displayedOrderValues.TryGetValue(label, out string cachedValue)
                ? cachedValue : label.text;
            if (oldValue == newValue)
                continue;

            displayedOrderValues[label] = newValue;
            label.text = newValue;
            if (!string.IsNullOrEmpty(oldValue) && !string.IsNullOrEmpty(newValue))
                PlayOrderValuePulse(label);
        }
    }

    private void PlayOrderValuePulse(TMP_Text label)
    {
        if (orderValuePulseRoutines.TryGetValue(label, out Coroutine oldRoutine) && oldRoutine != null)
        {
            StopCoroutine(oldRoutine);
            RestoreOrderValueScale(label);
        }

        if (!orderValueBaseScales.TryGetValue(label, out Vector3 baseScale))
        {
            baseScale = label.rectTransform.localScale;
            orderValueBaseScales[label] = baseScale;
        }
        label.rectTransform.localScale = baseScale;
        orderValuePulseRoutines[label] = StartCoroutine(PulseOrderValue(label, baseScale));
    }

    private IEnumerator PulseOrderValue(TMP_Text label, Vector3 baseScale)
    {
        float duration = Mathf.Max(0.01f, orderValuePulseDuration);
        float elapsed = 0f;
        while (elapsed < duration && label != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float phase = Mathf.Clamp01(elapsed / duration);
            float multiplier = ResolveOrderValuePulseMultiplier(phase, orderValuePulseScale);
            label.rectTransform.localScale = baseScale * multiplier;
            yield return null;
        }
        if (label != null)
        {
            label.rectTransform.localScale = baseScale;
            orderValuePulseRoutines.Remove(label);
        }
    }

    public static float ResolveOrderValuePulseMultiplier(float phase, float pulseScale)
    {
        float normalized = Mathf.Clamp01(phase);
        return Mathf.Lerp(1f, Mathf.Max(1f, pulseScale), Mathf.Sin(normalized * Mathf.PI));
    }

    private void RestoreOrderValueScale(TMP_Text label)
    {
        if (label != null && orderValueBaseScales.TryGetValue(label, out Vector3 baseScale))
            label.rectTransform.localScale = baseScale;
    }

    private void ResetOrderValueAnimations()
    {
        foreach (KeyValuePair<TMP_Text, Coroutine> pair in orderValuePulseRoutines)
        {
            if (pair.Value != null)
                StopCoroutine(pair.Value);
            RestoreOrderValueScale(pair.Key);
        }
        orderValuePulseRoutines.Clear();
        foreach (KeyValuePair<TMP_Text, Vector3> pair in orderValueBaseScales)
            if (pair.Key != null)
                pair.Key.rectTransform.localScale = pair.Value;
        displayedOrderValues.Clear();
    }

    private void ClearSkillValueTexts(TMP_Text[] texts)
    {
        if (texts == null)
            return;

        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
                continue;

            texts[i].text = "";
            texts[i].gameObject.SetActive(false);
        }
    }

    // Only the child line indicates the reservation owner; keep the authored frame tint.
    private void SetSkillLineColor(GameObject root, Color color, bool visible)
    {
        if (root == null) return;
        Transform line = root.transform.Find("line");
        if (line == null) return;
        Image lineImage = line.GetComponent<Image>();
        if (lineImage != null)
        {
            lineImage.color = color;
            lineImage.enabled = visible;
        }
        line.gameObject.SetActive(visible);
    }

    private void SetMergedFlipLine(Transform root, bool visible, Color color)
    {
        if (root == null)
            return;

        Transform flipLine = FindChildRecursive(root, "FipLine");
        if (flipLine == null)
            return;

        Image flipLineImage = flipLine.GetComponent<Image>();
        if (flipLineImage != null)
            flipLineImage.color = color;

        flipLine.gameObject.SetActive(visible);
    }

    private void SetRootImageColor(GameObject root, Color color)
    {
        if (root == null)
            return;

        Image image = root.GetComponent<Image>();

        if (image != null)
            image.color = color;
    }

    private Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null)
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (child.name == childName)
                return child;

            Transform found = FindChildRecursive(child, childName);

            if (found != null)
                return found;
        }

        return null;
    }

    private string GetPath(Transform target)
    {
        if (target == null)
            return "";

        string path = target.name;

        Transform current = target.parent;

        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }

        return path;
    }
}
