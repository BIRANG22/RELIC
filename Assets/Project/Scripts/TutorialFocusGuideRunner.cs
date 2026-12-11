using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TutorialFocusTargetCache
{
    private Transform root;
    private readonly List<Transform> nodes = new();
    private readonly List<int[]> childIds = new();

    public bool NeedsRefresh(Transform target)
    {
        if (target == null || target != root || nodes.Count == 0)
            return true;

        for (int i = 0; i < nodes.Count; i++)
        {
            Transform node = nodes[i];
            int[] expectedChildren = childIds[i];
            if (node == null || node.childCount != expectedChildren.Length)
                return true;

            for (int childIndex = 0; childIndex < expectedChildren.Length; childIndex++)
            {
                if (node.GetChild(childIndex).GetInstanceID() != expectedChildren[childIndex])
                    return true;
            }
        }

        return false;
    }

    public void Capture(Transform target)
    {
        root = target;
        nodes.Clear();
        childIds.Clear();
        CaptureRecursive(target);
    }

    private void CaptureRecursive(Transform node)
    {
        if (node == null)
            return;

        nodes.Add(node);
        int[] ids = new int[node.childCount];
        childIds.Add(ids);
        for (int i = 0; i < node.childCount; i++)
        {
            Transform child = node.GetChild(i);
            ids[i] = child.GetInstanceID();
            CaptureRecursive(child);
        }
    }
}

/// <summary>
/// Runs the new interactive Tutorial sheet rows AFTER the index guide is closed.
/// Tooltip positioning follows HighlightTarget; TooltipPosition 0 means screen center.
/// Advancement is driven by selected character/slot and actual reserved commands, not button click counts.
/// </summary>
public sealed class TutorialFocusGuideRunner : MonoBehaviour
{
    public const int DefaultOverlaySortingOrder = 29800;
    private const int ForegroundTooltipSortingOffset = 130;

    public static TutorialFocusGuideRunner Active { get; private set; }
    public static bool IsRunning => Active != null && Active.running && !Active.tutorial03TurnExecutionPending;
    public static int ForegroundTooltipSortingOrder => GetForegroundTooltipSortingOrder(
        Active != null ? Active.overlaySortingOrder : DefaultOverlaySortingOrder);
    public static int ForegroundSortingLayerId
    {
        get
        {
            Canvas focusCanvas = Active != null && Active.dimRoot != null
                ? Active.dimRoot.GetComponentInParent<Canvas>()
                : null;
            return focusCanvas != null
                ? focusCanvas.sortingLayerID
                : SortingLayer.NameToID("Default");
        }
    }

    private const float TooltipGap = 10f;
    [SerializeField] private Vector2 highlightPadding = new Vector2(14f, 14f);
    [SerializeField] private string tooltipObjectName = "TutorialTooltip";
    [SerializeField] private string highlightObjectName = "HighlightFrame";

    private Coroutine routine;
    private bool running;
    private bool moveWasSelected;
    private bool tutorial03Continuation;
    private bool tutorial05Running;
    private bool tutorial05CompoundUsed;
    private bool tutorial05HistoryPerformed;
    private string tutorial05Skill01Id;
    private string tutorial05UltimateId;
    private int tutorial05SkillCount;
    private BattleTimelineController tutorial05HistoryTimeline;
    private bool tutorial03WorldCharacterClicked;
    // Pause only the tutorial input lock while the reserved turn executes.
    // Do not alter canvas/sorting or the normal battle HUD.
    private bool tutorial03TurnExecutionPending;
    private bool tutorial03TurnEndAccepted;
    private bool tutorial03TurnReturned;
    private bool tutorial03TurnEventSubscribed;

    private void OnTutorial03PlayerTurnReturned()
    {
        if (tutorial03TurnEndAccepted) tutorial03TurnReturned = true;
    }

    private void UnsubscribeTutorial03TurnReturned()
    {
        if (!tutorial03TurnEventSubscribed) return;
        BattleTurnExecutor.PlayerTurnReturned -= OnTutorial03PlayerTurnReturned;
        tutorial03TurnEventSubscribed = false;
    }

    private int tutorial03InitialFlipCount;
    private int tutorial03InitialSkillCount;
    private TutorialData step;
    private BattleTimelineController timeline;
    private RectTransform tooltip;
    private RectTransform highlight;
    private RectTransform highlightLine;
    [Header("Highlight border (fixed-size corners; no 9-slice)")]
    [SerializeField, Min(1f)] private float highlightCornerBorderPixels = 24f;
    private Image originalLineImage;
    private bool originalLineImageEnabled;
    private readonly RawImage[] linePieces = new RawImage[4];
    private float cornerDisplaySize;
    private bool tooltipPositionLocked;
    private readonly List<GameObject> generatedLinePieces = new();

    private RectTransform uiTarget;
    private Transform worldTarget;
    private readonly TutorialFocusTargetCache focusTargetCache = new();
    private MonsterInfoSkillItemUI[] cachedSkillItems = Array.Empty<MonsterInfoSkillItemUI>();
    private MonsterInfoStatusItemUI[] cachedStatusItems = Array.Empty<MonsterInfoStatusItemUI>();
    private RectTransform[] cachedTargetRects = Array.Empty<RectTransform>();
    private TMP_Text tooltipText;
    private TMP_Text tooltipCompleteText;
    private int initialCommandCount;
    private int initialMatchingCount;
    // Reuse TutorialMode/FocusOverlay (Top, Bottom, Left, Right).
    // Each element receives its own explicit canvas order so the battle HUD cannot cover it.
    [SerializeField] private int overlaySortingOrder = DefaultOverlaySortingOrder;
    [Header("Focus overlay entrance")]
    [SerializeField, Min(0f)] private float focusOverlayEnterDuration = 0.35f;
    private float focusOverlayEnterStart;
    private bool focusOverlayEntering;
    private RectTransform dimRoot;
    private Transform presentationRoot;
    private RectTransform presentationViewport;
    private RectTransform skipButton;
    // An independent overlay canvas prevents the focus mask / viewport from
    // covering or clipping the tutorial explanation.
    private GameObject tooltipForegroundRoot;
    private Transform originalTooltipParent;
    private int originalTooltipSibling;

    private bool skipOriginallyActive;
    private bool skipStateSaved;
    private bool rootOriginallyActive;
    private bool viewportOriginallyActive;
    private bool hierarchyStateSaved;
    private readonly Image[] dimParts = new Image[4];
    private readonly List<CanvasState> canvasStates = new();
    private readonly HashSet<GameObject> raisedTooltipRoots = new();
    private readonly Dictionary<Canvas, int> foregroundTooltipCanvases = new();
    private readonly List<GraphicRaycaster> addedRaycasters = new();

    private sealed class CanvasState
    {
        public Canvas Canvas;
        public bool Added;
        public bool OriginalOverride;
        public int OriginalOrder;
        public int OriginalLayer;
    }

    private void OnEnable()
    {
        Canvas.preWillRenderCanvases -= EnforceForegroundTooltipLayers;
        Canvas.preWillRenderCanvases += EnforceForegroundTooltipLayers;
    }

    private void Awake()
    {
        // The scene may serialize HighlightFrame as active. Hide it before the
        // first rendered frame; DisplayStep enables it for an actual focus.
        Transform tutorialMode = FindTutorialMode();
        Transform frame = tutorialMode != null ? FindDescendant(tutorialMode, highlightObjectName) : null;
        if (frame != null) frame.gameObject.SetActive(false);
    }

    // Map_30: the four opening dialogue rows are followed directly by focus steps 5-11.
    public void BeginTutorial05(string mapId)
    {
        if (routine != null) StopCoroutine(routine);
        running = false;
        routine = StartCoroutine(RunTutorial05(mapId));
    }

    public static bool AllowsTutorial05HistoryButton(PlayerReservationHistoryAction action) =>
        IsRunning && Active.tutorial05Running && Active.step != null &&
        ((Active.step.Order == 9 && action == PlayerReservationHistoryAction.Undo) ||
         (Active.step.Order == 10 && action == PlayerReservationHistoryAction.Redo));

    public static void NotifyTutorial05CompoundUsed()
    {
        if (IsRunning && Active.tutorial05Running && Active.step != null && Active.step.Order == 6)
            Active.tutorial05CompoundUsed = true;
    }

    private void OnTutorial05ReservationHistory(PlayerReservationHistoryAction action)
    {
        if (!tutorial05Running || step == null) return;
        if ((step.Order == 9 && action == PlayerReservationHistoryAction.Undo) ||
            (step.Order == 10 && action == PlayerReservationHistoryAction.Redo))
            tutorial05HistoryPerformed = true;
    }

    private int CountTutorial05Skill(string skillId)
    {
        if (timeline == null || string.IsNullOrEmpty(skillId)) return 0;
        int count = 0;
        for (int slot = 0; slot < 5; slot++)
        {
            var commands = timeline.GetPlayerCommands(slot);
            if (commands == null) continue;
            foreach (var command in commands)
                if (command != null && command.CharacterId == "Char_03" &&
                    !command.IsFacingFlipCommand &&
                    string.Equals(command.SkillId, skillId, StringComparison.OrdinalIgnoreCase)) count++;
        }
        return count;
    }

    private IEnumerator RunTutorial05(string mapId)
    {
        yield return null;
        while (TutorialGuideController.IsModalOpen) yield return null;
        var all = DataManager.Instance?.TutorialDatabase?.GetForMap(mapId);
        if (all == null) yield break;
        var guideSteps = new List<TutorialData>();
        foreach (var item in all)
            if (item != null && item.TutorialId == "Tutorial_05" &&
                item.Order >= 5 && item.Order <= 11 &&
                string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                guideSteps.Add(item);
        guideSteps.Sort((a, b) => a.Order.CompareTo(b.Order));
        if (guideSteps.Count != 7)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] Tutorial_05 requires orders 5-11.", this);
            yield break;
        }
        tutorial05Running = true;
        Active = this;
        running = true;
        timeline = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
        tutorial05HistoryTimeline = timeline;
        if (tutorial05HistoryTimeline != null)
            tutorial05HistoryTimeline.PlayerReservationHistoryPerformed += OnTutorial05ReservationHistory;
        ResolvePresentation();
        try
        {
            foreach (var item in guideSteps)
            {
                if (!running) break;
                // Dedicated history buttons were removed; optional bindings are configured in settings.
                if (item.Order == 9 || item.Order == 10) continue;
                step = item;
                tutorial05HistoryPerformed = false;
                tutorial05CompoundUsed = false;
                CharacterRuntimeData haze = DataManager.Instance?.CharacterRuntimeStore?.Get("Char_03");
                tutorial05Skill01Id = haze?.AbilitySkillId;
                tutorial05UltimateId = haze?.UniqueSkillId;
                if (item.Order == 7) tutorial05SkillCount = CountTutorial05Skill(tutorial05Skill01Id);
                if (item.Order == 8) tutorial05SkillCount = CountTutorial05Skill(tutorial05UltimateId);
                DisplayStep(item);
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                yield return null;
                while (Input.GetMouseButton(0)) yield return null;
                while (running && !IsTutorial05StepComplete(item))
                {
                    UpdatePresentation();
                    yield return null;
                }
                yield return null;
            }
        }
        finally
        {
            if (tutorial05HistoryTimeline != null)
                tutorial05HistoryTimeline.PlayerReservationHistoryPerformed -= OnTutorial05ReservationHistory;
            tutorial05HistoryTimeline = null;
            HidePresentation();
            tutorial05Running = false;
            running = false;
            if (Active == this) Active = null;
            step = null;
            routine = null;
        }
    }

    private bool IsTutorial05StepComplete(TutorialData item)
    {
        if (timeline == null) return false;
        switch (item.Order)
        {
            case 5: return string.Equals(timeline.SelectedCharacter?.CharacterId, "Char_03", StringComparison.OrdinalIgnoreCase);
            case 6: return tutorial05CompoundUsed;
            case 7: return CountTutorial05Skill(tutorial05Skill01Id) > tutorial05SkillCount;
            case 8: return CountTutorial05Skill(tutorial05UltimateId) > tutorial05SkillCount;
            case 9:
            case 10: return tutorial05HistoryPerformed;
            case 11: return Input.GetMouseButtonDown(0);
            default: return false;
        }
    }

    public void BeginAfterPanel(string mapId)
    {
        if (routine != null) StopCoroutine(routine);
        running = false;
        routine = StartCoroutine(Run(mapId));
    }

    private IEnumerator Run(string mapId)
    {
        // The panel is spawned synchronously; wait for it to close, not just for its Close() request.
        yield return null;
        while (TutorialGuideController.IsModalOpen)
            yield return null;
        yield return null;

        var all = DataManager.Instance?.TutorialDatabase?.GetForMap(mapId);
        if (all == null) yield break;
        var guideSteps = new List<TutorialData>();
        foreach (var item in all)
            if (item != null && item.Order >= 5 && item.Order <= 12 &&
                string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                guideSteps.Add(item);
        if (guideSteps.Count == 0) yield break;
        guideSteps.Sort((a, b) => a.Order.CompareTo(b.Order));

        Active = this;
        running = true;
        timeline = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
        ResolvePresentation();
        if (tooltip == null || highlight == null)
            Debug.LogWarning("[TutorialFocusGuideRunner] TutorialTooltip/HighlightFrame not found. Progression remains active, but the presentation is missing.", this);

        foreach (var item in guideSteps)
        {
            step = item;
            moveWasSelected = false;
            initialCommandCount = CountCommands(SlotForStep(item.Order));
            initialMatchingCount = CountMatchingCommands(item.Order);
            DisplayStep(item);
            // State-based completion. Do not advance on merely clicking a skill button.
            while (running && !IsStepComplete(item))
            {
                UpdatePresentation();
                yield return null;
            }
            if (!running) break;
            // Prevent the action that completed this step from being processed as the next step.
            yield return null;
        }
        HidePresentation();
        running = false;
        if (Active == this) Active = null;
        step = null;
        routine = null;
    }

    // Tutorial_03 Order 27: guide the player to choose the center memory reward.
    public static bool IsTutorial03RewardSelectionStep => IsRunning && Active.step != null &&
        Active.step.Order == 27 && string.Equals(Active.step.TutorialId, "Tutorial_03", StringComparison.OrdinalIgnoreCase);

    private bool tutorial03RewardSelected;

    public static void NotifyTutorial03RewardSelected(int cardIndex)
    {
        if (cardIndex == 1 && IsTutorial03RewardSelectionStep)
            Active.tutorial03RewardSelected = true;
    }

    public void BeginTutorial03RewardGuide(string mapId)
    {
        if (routine != null) StopCoroutine(routine);
        running = false;
        routine = StartCoroutine(RunTutorial03RewardGuide(mapId));
    }

    private IEnumerator RunTutorial03RewardGuide(string mapId)
    {
        var all = DataManager.Instance?.TutorialDatabase?.GetForMap(mapId);
        TutorialData rewardStep = null;
        if (all != null)
            foreach (TutorialData item in all)
                if (item != null && item.Order == 27 && item.TutorialId == "Tutorial_03" &&
                    string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                { rewardStep = item; break; }
        if (rewardStep == null)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] Missing Tutorial_03 reward focus tooltip at Order 27.", this);
            routine = null;
            yield break;
        }

        Active = this;
        running = true;
        step = rewardStep;
        tutorial03RewardSelected = false;
        ResolvePresentation();
        DisplayStep(rewardStep);
        if (skipButton != null) skipButton.gameObject.SetActive(false);
        if (uiTarget != null)
            SetFrontCanvas(uiTarget.gameObject, overlaySortingOrder + 20, true);

        // A previous dialogue acknowledgement must not select the memory.
        yield return null;
        while (Input.GetMouseButton(0)) yield return null;
        while (running && !tutorial03RewardSelected)
        {
            UpdatePresentation();
            yield return null;
        }
        HidePresentation();
        running = false;
        step = null;
        if (Active == this) Active = null;
        routine = null;
    }

    // Tutorial_03: inspect the world monster, then the dynamically populated info panel.
    public void BeginMonsterInfoAfterPanel(string mapId)
    {
        if (routine != null) StopCoroutine(routine);
        running = false;
        routine = StartCoroutine(RunMonsterInfoGuide(mapId));
    }

    private IEnumerator RunMonsterInfoGuide(string mapId)
    {
        yield return null;
        while (TutorialGuideController.IsModalOpen) yield return null;
        yield return null;

        var all = DataManager.Instance?.TutorialDatabase?.GetForMap(mapId);
        var steps = new List<TutorialData>();
        if (all != null)
            foreach (var item in all)
                if (item != null && item.Order >= 5 && item.Order <= 8 &&
                    string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                    steps.Add(item);
        steps.Sort((a, b) => a.Order.CompareTo(b.Order));
        if (steps.Count != 4)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] Tutorial_03 requires Tooltip orders 5-8 in the Tutorial sheet.", this);
            yield break;
        }

        Active = this;
        running = true;
        tutorial03Continuation = false;
        ResolvePresentation();
        BattleMonsterInfoCanvasUI panel = FindFirstObjectByType<BattleMonsterInfoCanvasUI>(FindObjectsInactive.Include);
        try
        {
            foreach (TutorialData item in steps)
            {
                step = item;
                // Allow the monster's real Collider2D to receive the initial click.
                if (item.Order == 5)
                {
                    MonsterUnit monster = FindTutorialMonster();
                    worldTarget = monster != null ? monster.transform : null;
                    DisplayStep(item);
                    if (skipButton != null) skipButton.gameObject.SetActive(false);
                    uiTarget = null;
                    worldTarget = monster != null ? monster.transform : null;
                    UpdatePresentation();
                    while (running && (monster == null || MonsterUnit.CurrentInfoSelectedMonster != monster))
                    {
                        UpdatePresentation();
                        yield return null;
                    }
                    // Wait for the monster-info panel's reveal and spawned UI.
                    while (running && !IsMonsterInfoReady(panel)) yield return null;
                }
                else
                {
                    // The actual list roots contain instantiated skill/status prefabs.
                    string path = item.Order == 6 ? "MonsterInfoPanel/SkillList" :
                                  item.Order == 7 ? "MonsterInfoPanel/StatusEffectList" :
                                  "MonsterInfoPanel/BackButton";
                    RectTransform target = FindUi(path);
                    if (target == null)
                    {
                        // Older prefab variants may have additional wrappers.
                        string leaf = item.Order == 6 ? "SkillList" : item.Order == 7 ? "StatusEffectList" : "BackButton";
                        Transform panelRoot = panel != null ? FindDescendant(panel.transform, "MonsterInfoPanel") : null;
                        target = FindDescendant(panelRoot, leaf) as RectTransform;
                    }
                    DisplayStep(item, target);
                    // Guided inspection is mandatory; don't let SkipButton bypass it.
                    if (skipButton != null) skipButton.gameObject.SetActive(false);
                    if (item.Order == 6 || item.Order == 7)
                    {
                        yield return null;
                        while (Input.GetMouseButton(0)) yield return null;
                        while (running && !Input.GetMouseButtonDown(0))
                        {
                            UpdatePresentation();
                            yield return null;
                        }
                    }
                    else
                    {
                        while (running && MonsterUnit.CurrentInfoSelectedMonster != null)
                        {
                            UpdatePresentation();
                            yield return null;
                        }
                    }
                }
                yield return null;
            }

            // The info/menu panels must be fully closed before the next guided actions.
            while (running && (MonsterUnit.CurrentInfoSelectedMonster != null ||
                               TutorialGuideController.IsModalOpen || UIPanelButton.IsMenuPanelOpen))
                yield return null;
            yield return new WaitForEndOfFrame();

            timeline = FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Exclude);
            tutorial03Continuation = true;
            tutorial03TurnExecutionPending = false;
            tutorial03TurnEndAccepted = false;
            tutorial03TurnReturned = false;
            UnsubscribeTutorial03TurnReturned();
            BattleTurnExecutor.PlayerTurnReturned += OnTutorial03PlayerTurnReturned;
            tutorial03TurnEventSubscribed = true;
            var continuation = new List<TutorialData>();
            if (all != null)
                foreach (TutorialData item in all)
                    if (item != null && item.Order >= 9 && item.Order <= 25 &&
                        string.Equals(item.TutorialId, "Tutorial_03", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                        continuation.Add(item);
            continuation.Sort((a, b) => a.Order.CompareTo(b.Order));
            foreach (TutorialData item in continuation)
            {
                if (!running) break;
                if (item.Order == 25)
                {
                    // The end-turn click is not the end of the execution. Wait for
                    // the reservation turn to return before presenting Order 25.
                    while (running && !tutorial03TurnReturned) yield return null;
                    if (!running) break;
                    // Allow the restored world HUD/Canvas to settle. Do not change
                    // any canvas sorting order; restore the existing tutorial UI.
                    yield return new WaitForEndOfFrame();
                    yield return null;
                    tutorial03TurnExecutionPending = false;
                    ResolvePresentation();
                }
                step = item;
                moveWasSelected = false;
                tutorial03WorldCharacterClicked = false;
                int slot = Tutorial03SlotForOrder(item.Order);
                initialCommandCount = CountCommands(slot);
                tutorial03InitialFlipCount = CountTutorial03Flips(1);
                tutorial03InitialSkillCount = CountTutorial03Skills(slot, item.Order >= 16 ? "Char_01" : "Char_02");
                if (item.Order == 9)
                {
                    BattleCharacter kaya = FindTutorial03Kaya();
                    // Resolve the world target before the first presentation pass.
                    // "카야 Collider2D" is a semantic target, not a UI hierarchy path.
                    DisplayStep(item, null, kaya != null ? kaya.transform : null);
                }
                else DisplayStep(item);
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                // The previous UI click must not immediately satisfy a ClickAny step.
                yield return null;
                while (Input.GetMouseButton(0)) yield return null;
                while (running && !IsTutorial03ContinuationComplete(item))
                {
                    UpdatePresentation();
                    yield return null;
                }
                yield return null;
            }
        }
        finally
        {
            UnsubscribeTutorial03TurnReturned();
            tutorial03TurnExecutionPending = false;
            tutorial03TurnEndAccepted = false;
            tutorial03Continuation = false;
            HidePresentation();
            running = false;
            step = null;
            if (Active == this) Active = null;
            routine = null;
        }
    }


    private static BattleCharacter FindTutorial03Kaya()
    {
        foreach (BattleCharacter unit in FindObjectsByType<BattleCharacter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (unit != null && unit.RuntimeData != null &&
                string.Equals(unit.RuntimeData.CharacterId, "Char_02", StringComparison.OrdinalIgnoreCase))
                return unit;
        return null;
    }

    public static bool IsTutorial03WorldSelectStep => IsRunning && Active.tutorial03Continuation &&
        Active.step != null && Active.step.Order == 9;

    public static bool AllowsTutorial03WorldCharacter(string id) =>
        IsRunning && Active.tutorial03Continuation && Active.step != null &&
        Active.step.Order == 9 && string.Equals(id, "Char_02", StringComparison.OrdinalIgnoreCase);

    public static void NotifyTutorial03WorldCharacterClicked(string id)
    {
        if (AllowsTutorial03WorldCharacter(id) && Active.timeline != null &&
            string.Equals(Active.timeline.SelectedCharacter?.CharacterId, id, StringComparison.OrdinalIgnoreCase))
            Active.tutorial03WorldCharacterClicked = true;
    }

    private int CountTutorial03Flips(int slot)
    {
        int count = 0;
        var commands = timeline?.GetPlayerCommands(slot);
        if (commands != null)
            foreach (var cmd in commands)
                if (cmd != null && cmd.CharacterId == "Char_02" &&
                    (cmd.IsFacingFlipCommand || cmd.FlipBeforeAction)) count++;
        return count;
    }

    private int CountTutorial03Skills(int slot, string characterId = "Char_02")
    {
        int count = 0;
        var commands = timeline?.GetPlayerCommands(slot);
        if (commands != null)
            foreach (var cmd in commands)
                if (cmd != null && cmd.CharacterId == characterId && !cmd.IsFacingFlipCommand &&
                    string.Equals(cmd.SkillId, timeline?.SelectedCharacter?.AbilitySkillId, StringComparison.OrdinalIgnoreCase)) count++;
        return count;
    }

    private static int Tutorial03SlotForOrder(int order)
    {
        if (order >= 21) return 4;
        if (order >= 18) return 2;
        if (order >= 13) return 1;
        return 0;
    }

    private bool IsTutorial03ContinuationComplete(TutorialData item)
    {
        if (timeline == null) return false;
        switch (item.Order)
        {
            case 9: return tutorial03WorldCharacterClicked;
            case 10: return Input.GetMouseButtonDown(0);
            case 11: return moveWasSelected;
            case 12: return IsSelected("Char_02", 0) && HasNewMoveAtGrid(0, "Char_02", 7);
            case 13: return timeline.ActiveSlotIndex == 1;
            case 14: return IsSelected("Char_02", 1) && CountTutorial03Flips(1) > tutorial03InitialFlipCount;
            case 15: return IsSelected("Char_02", 1) && CountTutorial03Skills(1) > tutorial03InitialSkillCount;
            case 16: return string.Equals(timeline.SelectedCharacter?.CharacterId, "Char_01", StringComparison.OrdinalIgnoreCase);
            case 17: return Input.GetMouseButtonDown(0);
            case 18: return timeline.ActiveSlotIndex == 2;
            case 19: return moveWasSelected && IsSelected("Char_01", 2);
            case 20: return IsSelected("Char_01", 2) && HasNewMoveAtGrid(2, "Char_01", 17);
            case 21: return timeline.ActiveSlotIndex == 4;
            case 22:
            case 23: return IsSelected("Char_01", 4) && CountTutorial03Skills(4, "Char_01") > tutorial03InitialSkillCount;
            // Turn ending completes in AllowsEndTurn, before the battle executor starts.
            case 24: return tutorial03TurnEndAccepted;
            case 25: return Input.GetMouseButtonDown(0);
            default: return false;
        }
    }
    private static MonsterUnit FindTutorialMonster()
    {
        // Tutorial_03 inspects Draugr (Mon_07), not the first active monster.
        // RuntimeData.MonsterId remains stable when hierarchy names/order change.
        foreach (MonsterUnit monster in FindObjectsByType<MonsterUnit>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead &&
                string.Equals(monster.RuntimeData.MonsterId, "Mon_07", StringComparison.OrdinalIgnoreCase))
                return monster;
        return null;
    }

    private static bool IsMonsterInfoReady(BattleMonsterInfoCanvasUI canvas)
    {
        if (canvas == null || MonsterUnit.CurrentInfoSelectedMonster == null) return false;
        Transform root = FindDescendant(canvas.transform, "MonsterInfoPanel");
        if (root == null || !root.gameObject.activeInHierarchy) return false;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        return group == null || (group.alpha >= 0.999f && group.blocksRaycasts);
    }

    public static bool IsMonsterInspectClickStep => IsRunning && Active.step != null &&
        Active.step.Order == 5 && string.Equals(Active.step.TutorialId, "Tutorial_03", StringComparison.OrdinalIgnoreCase);

    public static bool AllowsMonsterInfoWorldClick(MonsterUnit monster) =>
        IsRunning && Active.step != null && Active.step.Order == 5 &&
        monster != null && monster == FindTutorialMonster();

    // End the focus overlay before the equipped slot's existing VFX begins.
    private bool relicEquipFocusClosed;

    public void CloseFirstRelicEquipFocus()
    {
        if (!running || step == null || step.Order != 19 || relicEquipFocusClosed) return;
        relicEquipFocusClosed = true;
        HidePresentation();
    }

    // Separate reward-panel tutorial. Reuse the existing overlay/tooltip layout,
    // without adding orders 18-19 to the battle timeline reservation guide.
    public IEnumerator PlayFirstRelicRewardGuide(BattleRewardRelicPanelUI rewardPanel)
    {
        if (rewardPanel == null) yield break;
        var all = DataManager.Instance?.TutorialDatabase?.GetForMap("Map_26");
        if (all == null) yield break;
        var rewardSteps = new List<TutorialData>();
        foreach (var item in all)
            if (item != null && item.Order >= 18 && item.Order <= 19 &&
                string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                rewardSteps.Add(item);
        rewardSteps.Sort((a, b) => a.Order.CompareTo(b.Order));
        if (rewardSteps.Count == 0) yield break;

        Active = this;
        running = true;
        relicEquipFocusClosed = false;
        // Reward UI can be in a higher sorting canvas than the battle HUD.
        int normalOverlayOrder = overlaySortingOrder;
        overlaySortingOrder = 32500;
        ResolvePresentation();
        rewardPanel.SetFirstTutorialRelicEquipStep(false);
        try
        {
            foreach (TutorialData item in rewardSteps)
            {
                step = item;
                // Focus the complete item container rather than its ItemImage child.
                RectTransform relicItem = item.Order == 18
                    ? rewardPanel.transform.Find("item") as RectTransform : null;
                DisplayStep(item, relicItem);
                // Skip is not allowed during the first relic equip walkthrough.
                if (skipButton != null) skipButton.gameObject.SetActive(false);
                if (item.Order == 18)
                {
                    // Do not consume the click that dismissed the previous dialogue.
                    yield return null;
                    yield return new WaitUntil(() => Input.GetMouseButtonDown(0));
                    yield return null;
                }
                else if (item.Order == 19)
                {
                    rewardPanel.SetFirstTutorialRelicEquipStep(true);
                    while (!rewardPanel.FirstTutorialHiltEquipCommitted)
                    {
                        if (!relicEquipFocusClosed) UpdatePresentation();
                        yield return null;
                    }
                }
            }
        }
        finally
        {
            rewardPanel.SetFirstTutorialRelicEquipStep(false);
            HidePresentation();
            overlaySortingOrder = normalOverlayOrder;
            running = false;
            if (Active == this) Active = null;
            step = null;
        }
    }

    // Tutorial_02 reward continuation; retained alongside Tutorial_03 guides.
    public IEnumerator PlaySecondTutorialRelicRewardGuide(BattleRewardRelicPanelUI rewardPanel)
    {
        if (rewardPanel == null) yield break;
        var all = DataManager.Instance?.TutorialDatabase?.GetForMap("Map_27");
        TutorialData equipStep = null;
        if (all != null)
            foreach (TutorialData item in all)
                if (item != null && item.TutorialId == "Tutorial_02" && item.Order == 5 &&
                    string.Equals(item.TextOutput, "TutorialTooltip", StringComparison.OrdinalIgnoreCase))
                    equipStep = item;
        if (equipStep == null) yield break;
        Active = this;
        running = true;
        relicEquipFocusClosed = false;
        int normalOverlayOrder = overlaySortingOrder;
        overlaySortingOrder = 32500;
        ResolvePresentation();
        try
        {
            step = equipStep;
            // Use the actual reward panel character container, not a similarly named HUD object.
            RectTransform kayaTarget = rewardPanel.transform.Find("content/Char2") as RectTransform;
            DisplayStep(equipStep, kayaTarget);
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            rewardPanel.SetFirstTutorialRelicEquipStep(true);
            while (!rewardPanel.SecondTutorialKayaEquipCommitted)
            {
                if (!relicEquipFocusClosed) UpdatePresentation();
                yield return null;
            }
        }
        finally
        {
            rewardPanel.SetFirstTutorialRelicEquipStep(false);
            HidePresentation();
            overlaySortingOrder = normalOverlayOrder;
            running = false;
            if (Active == this) Active = null;
            step = null;
        }
    }

    private void Update()
    {
        if (!running || relicEquipFocusClosed) return;
        UpdatePresentation();
    }

    public static void NotifyMoveSelected()
    {
        if (IsRunning && Active.step != null &&
            ((Active.tutorial03Continuation &&
              ((Active.step.Order == 11 && Active.IsSelected("Char_02", 0)) ||
               (Active.step.Order == 19 && Active.IsSelected("Char_01", 2)))) ||
             (!Active.tutorial03Continuation && Active.step.Order == 5 && Active.IsSelected("Char_01", 0))))
            Active.moveWasSelected = true;
    }

    public static void NotifySkillSelected() { /* Skill selection alone never completes a reservation. */ }

    private bool IsStepComplete(TutorialData current)
    {
        if (timeline == null) return false;
        switch (current.Order)
        {
            case 5: return moveWasSelected;
            case 6: return IsSelected("Char_01", 0) && HasNewMoveAtGrid(0, "Char_01", 16);
            case 7: return IsSelected("Char_01", 0) && CountMatchingCommands(7) > initialMatchingCount;
            case 8: return timeline.ActiveSlotIndex == 1;
            case 9: return IsSelected("Char_02", 1);
            case 10:
            case 11:
                return IsSelected("Char_02", 1) &&
                CountMatchingCommands(current.Order) > initialMatchingCount;
            // Turn end completes via CanClickTutorialEndTurn, immediately before executing the turn.
            case 12: return false;
            default: return true;
        }
    }

    private bool IsSelected(string characterId, int slot) =>
        timeline != null && timeline.ActiveSlotIndex == slot &&
        string.Equals(timeline.SelectedCharacter?.CharacterId, characterId, StringComparison.OrdinalIgnoreCase);

    private int SlotForStep(int order) => order <= 7 ? 0 : 1;

    private int CountCommands(int slot) => timeline?.GetPlayerCommands(slot)?.Count ?? 0;

    private int CountMatchingCommands(int order)
    {
        int slot = order <= 7 ? 0 : 1;
        string character = order <= 7 ? "Char_01" : "Char_02";
        var commands = timeline?.GetPlayerCommands(slot);
        if (commands == null) return 0;
        string expectedSkill = timeline?.SelectedCharacter?.AbilitySkillId;
        int count = 0;
        foreach (var cmd in commands)
            if (cmd != null && string.Equals(cmd.CharacterId, character, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrEmpty(expectedSkill) &&
                string.Equals(cmd.SkillId, expectedSkill, StringComparison.OrdinalIgnoreCase) &&
                !cmd.IsFacingFlipCommand)
                count++;
        return count;
    }

    private bool HasNewMoveAtGrid(int slot, string character, int gridIndex)
    {
        var commands = timeline?.GetPlayerCommands(slot);
        if (commands == null || commands.Count <= initialCommandCount) return false;
        foreach (var cmd in commands)
            if (cmd != null && string.Equals(cmd.CharacterId, character, StringComparison.OrdinalIgnoreCase) &&
                cmd.ReservedMoveGridIndex == gridIndex)
                return true;
        return false;
    }

    public static bool AllowsSkill(string skillId, string moveId, string firstSkillId)
    {
        if (!IsRunning) return true;
        if (Active.tutorial05Running)
        {
            int stage = Active.step?.Order ?? -1;
            return stage == 7 ? string.Equals(skillId, Active.tutorial05Skill01Id, StringComparison.OrdinalIgnoreCase) :
                   stage == 8 && string.Equals(skillId, Active.tutorial05UltimateId, StringComparison.OrdinalIgnoreCase);
        }
        int order = Active.step?.Order ?? -1;
        bool isMove = !string.IsNullOrEmpty(moveId) && string.Equals(skillId, moveId, StringComparison.OrdinalIgnoreCase);
        bool first = !string.IsNullOrEmpty(firstSkillId) && string.Equals(skillId, firstSkillId, StringComparison.OrdinalIgnoreCase);
        if (Active.tutorial03Continuation)
            return (order == 11 || order == 12 || order == 19 || order == 20) ? isMove : (order == 15 || order == 22 || order == 23) && first;
        return (order == 5 || order == 6) ? isMove : (order == 7 || order == 10 || order == 11) && first;
    }

    private static bool IsTimelineNavigationKey(KeyCode key) =>
        key == BattleKeyboardShortcutBindings.TimelineLeft || key == BattleKeyboardShortcutBindings.TimelineRight;

    public static bool AllowsShortcut(KeyCode key)
    {
        if (!IsRunning) return true;
        if (key == KeyCode.Escape) return true;
        if (Active.tutorial05Running)
        {
            int order05 = Active.step?.Order ?? -1;
            return (order05 == 6 && key == BattleKeyboardShortcutBindings.Compound) ||
                   (order05 == 7 && key == BattleKeyboardShortcutBindings.Skill01) ||
                   (order05 == 8 && key == BattleKeyboardShortcutBindings.Skill04) ||
                   (order05 == 9 && key == BattleKeyboardShortcutBindings.Undo) ||
                   (order05 == 10 && key == BattleKeyboardShortcutBindings.Redo);
        }
        if (Active.tutorial03Continuation)
        {
            int order = Active.step?.Order ?? -1;
            return order == 11 ? key == BattleKeyboardShortcutBindings.Move :
                   order == 13 ? IsTimelineNavigationKey(key) :
                   order == 14 ? key == BattleKeyboardShortcutBindings.Flip :
                   order == 15 ? key == BattleKeyboardShortcutBindings.Skill01 :
                   order == 18 ? IsTimelineNavigationKey(key) :
                   order == 19 ? key == BattleKeyboardShortcutBindings.Move :
                   order == 21 ? IsTimelineNavigationKey(key) :
                   (order == 22 || order == 23) ? key == BattleKeyboardShortcutBindings.Skill01 :
                   order == 24 && key == BattleKeyboardShortcutBindings.EndTurn;
        }
        switch (Active.step?.Order ?? -1)
        {
            case 5: return key == BattleKeyboardShortcutBindings.Move;
            case 7:
            case 10:
            case 11: return key == BattleKeyboardShortcutBindings.Skill01;
            case 8: return IsTimelineNavigationKey(key);
            case 9: return key == BattleKeyboardShortcutBindings.GetCharacterKey(1);
            case 12: return key == BattleKeyboardShortcutBindings.EndTurn;
            default: return false;
        }
    }

    public static bool AllowsSlot(int slot)
    {
        if (!IsRunning) return true;
        int order = Active.step?.Order ?? -1;
        if (Active.tutorial05Running) return true;
        if (Active.tutorial03Continuation) return slot == Tutorial03SlotForOrder(order);
        return order == 8 ? slot == 1 : (order <= 7 ? slot == 0 : slot == 1);
    }

    public static bool AllowsCharacter(string id)
    {
        if (!IsRunning) return true;
        int order = Active.step?.Order ?? -1;
        if (Active.tutorial05Running)
            return string.Equals(id, "Char_03", StringComparison.OrdinalIgnoreCase);
        if (Active.tutorial03Continuation)
            return string.Equals(id, order >= 16 ? "Char_01" : "Char_02", StringComparison.OrdinalIgnoreCase);
        return string.Equals(id, order >= 9 ? "Char_02" : "Char_01", StringComparison.OrdinalIgnoreCase);
    }

    public static bool AllowsGrid(int index)
    {
        if (!IsRunning) return true;
        int order = Active.step?.Order ?? -1;
        if (Active.tutorial05Running) return order == 7 || order == 8;
        if (Active.tutorial03Continuation) return (order == 12 && index == 7) || (order == 20 && index == 17);
        return order == 6 ? index == 16 : order == 7 || order == 10 || order == 11;
    }

    public static bool AllowsCommand(PlayerReservedCommand command, BattleTimelineController controller)
    {
        if (!IsRunning) return true;
        if (command == null || controller == null) return false;
        int order = Active.step?.Order ?? -1;
        if (Active.tutorial05Running)
            return command.CharacterId == "Char_03" &&
                ((order == 7 && string.Equals(command.SkillId, Active.tutorial05Skill01Id, StringComparison.OrdinalIgnoreCase)) ||
                 (order == 8 && string.Equals(command.SkillId, Active.tutorial05UltimateId, StringComparison.OrdinalIgnoreCase)));
        if (Active.tutorial03Continuation)
        {
            if (command.CharacterId != (order >= 16 ? "Char_01" : "Char_02")) return false;
            if (order == 20) return controller.ActiveSlotIndex == 2 && command.ReservedMoveGridIndex == 17;
            if (order == 22 || order == 23) return controller.ActiveSlotIndex == 4 && !command.IsFacingFlipCommand &&
                string.Equals(command.SkillId, controller.SelectedCharacter?.AbilitySkillId, StringComparison.OrdinalIgnoreCase);
            if (order == 12) return controller.ActiveSlotIndex == 0 && command.ReservedMoveGridIndex == 7;
            if (order == 14) return controller.ActiveSlotIndex == 1 && command.IsFacingFlipCommand;
            if (order == 15) return controller.ActiveSlotIndex == 1 && !command.IsFacingFlipCommand &&
                string.Equals(command.SkillId, controller.SelectedCharacter?.AbilitySkillId, StringComparison.OrdinalIgnoreCase);
            return false;
        }
        if (order == 6)
            return controller.ActiveSlotIndex == 0 && command.CharacterId == "Char_01" &&
                command.ReservedMoveGridIndex == 16;
        if (order == 7 || order == 10 || order == 11)
        {
            string expectedCharacter = order == 7 ? "Char_01" : "Char_02";
            int expectedSlot = order == 7 ? 0 : 1;
            string expectedSkill = controller.SelectedCharacter?.AbilitySkillId;
            return controller.ActiveSlotIndex == expectedSlot &&
                command.CharacterId == expectedCharacter &&
                !string.IsNullOrEmpty(expectedSkill) &&
                string.Equals(command.SkillId, expectedSkill, StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public static bool AllowsMove(PlayerReservedCommand command) =>
        !IsRunning || (Active.tutorial03Continuation && Active.step?.Order == 12 &&
            command != null && command.CharacterId == "Char_02" && command.ReservedMoveGridIndex == 7) ||
            (Active.tutorial03Continuation && Active.step?.Order == 20 && command != null &&
             command.CharacterId == "Char_01" && command.ReservedMoveGridIndex == 17) || (Active.step?.Order == 6 && command != null &&
            command.CharacterId == "Char_01" && command.ReservedMoveGridIndex == 16);

    public static bool AllowsEndTurn()
    {
        if (!IsRunning) return true;
        if (Active.step?.Order != (Active.tutorial03Continuation ? 24 : 12)) return false;
        if (Active.tutorial03Continuation)
        {
            if (Active.tutorial03TurnEndAccepted) return false;
            // Release tutorial input restrictions for turn execution, while
            // keeping its coroutine alive until the next reservation turn.
            Active.tutorial03TurnEndAccepted = true;
            Active.tutorial03TurnExecutionPending = true;
            Active.HidePresentation();
            return true;
        }
        // Tutorial_01 keeps the original end-turn behavior.
        Active.HidePresentation();
        Active.running = false;
        return true;
    }

    private void ResolvePresentation()
    {
        // The actual hierarchy is TutorialMode / Resolution Viewport / (FocusOverlay,
        // HighlightFrame, TutorialTooltip). The viewport or its children can be inactive.
        presentationRoot = FindTutorialMode();
        if (presentationRoot != null)
        {
            presentationViewport = FindDescendant(presentationRoot, "Resolution Viewport") as RectTransform;
            if (!hierarchyStateSaved)
            {
                rootOriginallyActive = presentationRoot.gameObject.activeSelf;
                viewportOriginallyActive = presentationViewport != null && presentationViewport.gameObject.activeSelf;
                hierarchyStateSaved = true;
            }
            presentationRoot.gameObject.SetActive(true);
            if (presentationViewport != null) presentationViewport.gameObject.SetActive(true);
            Transform searchRoot = presentationViewport != null ? presentationViewport : presentationRoot;
            tooltip = FindDescendant(searchRoot, tooltipObjectName) as RectTransform;
            highlight = FindDescendant(searchRoot, highlightObjectName) as RectTransform;
            skipButton = FindDescendant(searchRoot, "SkipButton") as RectTransform;
            if (skipButton != null && !skipStateSaved)
            {
                skipOriginallyActive = skipButton.gameObject.activeSelf;
                skipStateSaved = true;
            }
        }
        if (tooltip == null || highlight == null)
        {
            foreach (var rect in Resources.FindObjectsOfTypeAll<RectTransform>())
            {
                if (!rect.gameObject.scene.IsValid() || rect.gameObject.scene != gameObject.scene) continue;
                if (tooltip == null && rect.name == tooltipObjectName) tooltip = rect;
                if (highlight == null && rect.name == highlightObjectName) highlight = rect;
            }
        }
        if (highlight != null)
        {
            highlightLine = FindDescendant(highlight, "Line") as RectTransform;
            if (highlightLine == null)
                Debug.LogWarning("[TutorialFocusGuideRunner] HighlightFrame/Line missing.", this);
        }
        if (highlight != null)
            foreach (var graphic in highlight.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        if (tooltip != null)
        {
            foreach (var graphic in tooltip.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            TMP_Text[] labels = tooltip.GetComponentsInChildren<TMP_Text>(true);
            foreach (var candidate in labels)
                if (candidate != null && (candidate.name == "Guide" || candidate.name == "Text" || candidate.name == "GuideText"))
                { tooltipText = candidate; break; }
            if (tooltipText == null && labels.Length > 0) tooltipText = labels[0];
            foreach (var candidate in labels)
                if (candidate != null && candidate.name == "TextComplete")
                { tooltipCompleteText = candidate; break; }
            if (tooltipText != null)
            {
                var local = tooltipText.GetComponent<LocalizedTMPText>();
                if (local != null) local.enabled = false;
                var dynamic = tooltipText.GetComponent<DynamicLocalizedTMPText>();
                if (dynamic != null) dynamic.enabled = false;
            }
        }
        BindExistingFocusOverlay();
        SetupHighlightLinePieces();
        CreateTooltipForegroundCanvas();
        SetupFocusLayerOrder();
    }

    private static Transform FindDescendant(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private Transform FindTutorialMode()
    {
        // Resources.FindObjectsOfTypeAll includes inactive GameObjects, as used by
        // the original TutorialBattleSequence. Restrict results to this scene.
        foreach (Transform candidate in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (candidate.name != "TutorialMode" || !candidate.gameObject.scene.IsValid() ||
                candidate.gameObject.scene != gameObject.scene) continue;
            if (FindDescendant(candidate, "FocusOverlay") != null) return candidate;
        }
        return null;
    }

    private void CreateTooltipForegroundCanvas()
    {
        if (tooltip == null || tooltipForegroundRoot != null || presentationRoot == null) return;
        originalTooltipParent = tooltip.parent;
        originalTooltipSibling = tooltip.GetSiblingIndex();

        tooltipForegroundRoot = new GameObject("__TutorialFocusTooltipForeground",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        tooltipForegroundRoot.transform.SetParent(presentationRoot.parent, false);
        RectTransform rootRect = tooltipForegroundRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        Canvas rootCanvas = tooltipForegroundRoot.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.overrideSorting = true;
        rootCanvas.sortingLayerID = SortingLayer.NameToID("Default");
        rootCanvas.sortingOrder = overlaySortingOrder + 100;

        CanvasScaler scaler = tooltipForegroundRoot.GetComponent<CanvasScaler>();
        CanvasScaler originalScaler = originalTooltipParent != null
            ? originalTooltipParent.GetComponentInParent<CanvasScaler>() : null;
        if (originalScaler != null)
        {
            scaler.uiScaleMode = originalScaler.uiScaleMode;
            scaler.referenceResolution = originalScaler.referenceResolution;
            scaler.screenMatchMode = originalScaler.screenMatchMode;
            scaler.matchWidthOrHeight = originalScaler.matchWidthOrHeight;
            scaler.referencePixelsPerUnit = originalScaler.referencePixelsPerUnit;
            scaler.scaleFactor = originalScaler.scaleFactor;
        }
        // Position is updated with screen coordinates every frame, so changing
        // the parent does not change where the bubble is anchored.
        tooltip.SetParent(rootRect, false);
        tooltip.SetAsLastSibling();
    }

    private void RestoreTooltipForegroundCanvas()
    {
        if (tooltip != null && originalTooltipParent != null)
        {
            tooltip.SetParent(originalTooltipParent, false);
            tooltip.SetSiblingIndex(Mathf.Clamp(originalTooltipSibling, 0,
                Mathf.Max(0, originalTooltipParent.childCount - 1)));
        }
        originalTooltipParent = null;
        if (tooltipForegroundRoot != null) Destroy(tooltipForegroundRoot);
        tooltipForegroundRoot = null;
    }

    // The Line art contains four corner ornaments, not a scalable rectangular frame.
    // Draw only the four untouched corner regions at fixed size; move them to the
    // highlighted bounds without stretching the original sprite or its ornaments.
    private void SetupHighlightLinePieces()
    {
        if (highlightLine == null || originalLineImage != null) return;
        Image source = highlightLine.GetComponent<Image>();
        if (source == null || source.sprite == null) return;
        Sprite sprite = source.sprite;
        Rect tr = sprite.textureRect;
        float pixels = Mathf.Min(highlightCornerBorderPixels, tr.width * 0.5f, tr.height * 0.5f);
        if (pixels < 1f) return;

        // Convert source texture pixels into the actual size of the original UI artwork.
        // RawImage UV cropping alone does not preserve the original visual scale.
        // Capture the prefab size BEFORE the highlight frame is resized.
        Rect originalRect = highlightLine.rect;
        float sourceScaleX = originalRect.width / Mathf.Max(1f, sprite.rect.width);
        float sourceScaleY = originalRect.height / Mathf.Max(1f, sprite.rect.height);
        cornerDisplaySize = pixels * Mathf.Min(sourceScaleX, sourceScaleY);
        if (cornerDisplaySize <= 0f)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] HighlightFrame/Line has no initial size; cannot preserve the corner artwork.", this);
            return;
        }

        originalLineImage = source;
        originalLineImageEnabled = source.enabled;
        // Bottom-left, bottom-right, top-left, top-right; independent of sprite border.
        for (int i = 0; i < 4; i++)
        {
            bool right = (i % 2) == 1;
            bool top = i >= 2;
            var go = new GameObject("__TutorialFixedCorner_" + i,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(highlightLine, false);
            var image = go.GetComponent<RawImage>();
            image.texture = sprite.texture;
            image.color = source.color;
            image.raycastTarget = false;
            float px = tr.x + (right ? tr.width - pixels : 0f);
            float py = tr.y + (top ? tr.height - pixels : 0f);
            image.uvRect = new Rect(px / sprite.texture.width,
                py / sprite.texture.height,
                pixels / sprite.texture.width, pixels / sprite.texture.height);
            linePieces[i] = image;
            generatedLinePieces.Add(go);
        }
        source.enabled = false;
        UpdateHighlightLinePieces();
    }

    private void UpdateHighlightLinePieces()
    {
        if (highlightLine == null || linePieces[0] == null) return;
        float halfW = highlightLine.rect.width * 0.5f;
        float halfH = highlightLine.rect.height * 0.5f;
        // Fixed pixel size regardless of the highlight dimensions.
        float size = cornerDisplaySize;
        for (int i = 0; i < 4; i++)
        {
            RawImage image = linePieces[i];
            if (image == null) continue;
            bool right = (i % 2) == 1;
            bool top = i >= 2;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(
                (right ? 1f : -1f) * (halfW - size * 0.5f),
                (top ? 1f : -1f) * (halfH - size * 0.5f));
        }
    }

    private void RestoreHighlightLinePieces()
    {
        foreach (GameObject go in generatedLinePieces)
            if (go != null) Destroy(go);
        generatedLinePieces.Clear();
        for (int i = 0; i < linePieces.Length; i++) linePieces[i] = null;
        if (originalLineImage != null)
            originalLineImage.enabled = originalLineImageEnabled;
        originalLineImage = null;
        cornerDisplaySize = 0f;
    }

    private void SetFrontCanvas(GameObject target, int order, bool needsRaycaster = false)
    {
        if (target == null) return;
        Canvas canvas = target.GetComponent<Canvas>();
        bool added = canvas == null;
        if (added) canvas = target.AddComponent<Canvas>();
        canvasStates.Add(new CanvasState
        {
            Canvas = canvas,
            Added = added,
            OriginalOverride = canvas.overrideSorting,
            OriginalOrder = canvas.sortingOrder,
            OriginalLayer = canvas.sortingLayerID
        });
        canvas.overrideSorting = true;
        // A sorting order is only comparable within the same sorting layer.
        // All tutorial canvases must share one layer, even if the HUD uses another.
        // Match the actual parent canvas, not the separate viewport branch.
        // TutorialTooltip is deliberately moved to an independent overlay canvas.
        Canvas rootCanvas = target.transform.parent != null
            ? target.transform.parent.GetComponentInParent<Canvas>() : null;
        if (rootCanvas != null && rootCanvas != canvas)
            canvas.sortingLayerID = rootCanvas.sortingLayerID;
        canvas.sortingOrder = order;
        if (needsRaycaster && target.GetComponent<GraphicRaycaster>() == null)
            addedRaycasters.Add(target.AddComponent<GraphicRaycaster>());
    }

    private void SetupFocusLayerOrder()
    {
        // The old TutorialMode presentation is in a different canvas branch from
        // BattleHUDCanvas. Give each presentation element a deterministic order,
        // including SkipButton. Merely changing sibling order is insufficient.
        if (presentationViewport != null)
            SetFrontCanvas(presentationViewport.gameObject, overlaySortingOrder - 10);
        if (dimRoot != null)
            SetFrontCanvas(dimRoot.gameObject, overlaySortingOrder, true);
        if (highlight != null)
            SetFrontCanvas(highlight.gameObject, overlaySortingOrder + 10);
        if (tooltip != null)
        {
            SetFrontCanvas(tooltip.gameObject, overlaySortingOrder + 120);
            // Any nested canvases in the tooltip can otherwise render in their
            // original sort order, behind the dimming mask.
            foreach (Canvas nested in tooltip.GetComponentsInChildren<Canvas>(true))
                if (nested != null && nested.gameObject != tooltip.gameObject)
                    SetFrontCanvas(nested.gameObject, overlaySortingOrder + 121);
        }
        if (skipButton != null)
        {
            SetFrontCanvas(skipButton.gameObject, overlaySortingOrder + 110, true);
            foreach (Graphic graphic in skipButton.GetComponentsInChildren<Graphic>(true))
                if (graphic != null && (graphic.GetComponent<Selectable>() != null ||
                    graphic.GetComponentInParent<Selectable>() != null))
                    graphic.raycastTarget = true;
        }

        // Force correct order even when there are other canvases under TutorialMode.
        if (dimRoot != null) dimRoot.SetAsFirstSibling();
        if (highlight != null) highlight.SetAsLastSibling();
        if (tooltip != null) tooltip.SetAsLastSibling();
        if (skipButton != null) skipButton.SetAsLastSibling();
        // Keep the tutorial explanation above dimming and skip overlays.
        if (tooltip != null) tooltip.SetAsLastSibling();
        RefreshForegroundTooltipRegistry();
    }

    public static int GetForegroundTooltipSortingOrder(int overlayOrder) =>
        overlayOrder + ForegroundTooltipSortingOffset;

    public void RefreshForegroundTooltipRegistry()
    {
        foreach (var rect in FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            RegisterForegroundTooltip(rect);
        }
    }

    public void RegisterForegroundTooltip(Transform candidate)
    {
        if (candidate == null || !candidate.gameObject.scene.IsValid()) return;
        if (!IsForegroundTooltip(candidate)) return;
        if (tooltip != null && candidate.IsChildOf(tooltip)) return;

        int rootOrder = GetForegroundTooltipSortingOrder(overlaySortingOrder);
        raisedTooltipRoots.Add(candidate.gameObject);
        Canvas rootCanvas = candidate.GetComponent<Canvas>();
        if (!IsCanvasStateSaved(rootCanvas))
            SetFrontCanvas(candidate.gameObject, rootOrder);
        else
            ApplyForegroundCanvas(candidate.gameObject, rootOrder);
        rootCanvas = candidate.GetComponent<Canvas>();
        if (rootCanvas != null)
            foregroundTooltipCanvases[rootCanvas] = rootOrder;

        foreach (Canvas nested in candidate.GetComponentsInChildren<Canvas>(true))
        {
            if (nested == null || nested.gameObject == candidate.gameObject)
                continue;

            if (!IsCanvasStateSaved(nested))
                SetFrontCanvas(nested.gameObject, rootOrder + 1);
            else
                ApplyForegroundCanvas(nested.gameObject, rootOrder + 1);
            foregroundTooltipCanvases[nested] = rootOrder + 1;
        }
    }

    private bool IsCanvasStateSaved(Canvas canvas)
    {
        if (canvas == null)
            return false;

        for (int i = 0; i < canvasStates.Count; i++)
            if (canvasStates[i].Canvas == canvas)
                return true;

        return false;
    }

    private void EnforceForegroundTooltipLayers()
    {
        if (running)
            EnforceRegisteredForegroundTooltipLayers();
    }

    public void EnforceRegisteredForegroundTooltipLayers()
    {
        foreach (KeyValuePair<Canvas, int> entry in foregroundTooltipCanvases)
        {
            Canvas canvas = entry.Key;
            if (canvas == null)
                continue;

            canvas.overrideSorting = true;
            canvas.sortingLayerID = ForegroundSortingLayerId;
            canvas.sortingOrder = entry.Value;
        }
    }

    private static void ApplyForegroundCanvas(GameObject target, int order)
    {
        if (target == null)
            return;

        Canvas canvas = target.GetComponent<Canvas>();
        if (canvas == null)
            return;

        canvas.overrideSorting = true;
        canvas.sortingLayerID = ForegroundSortingLayerId;
        canvas.sortingOrder = order;
    }

    public static bool IsForegroundTooltip(Transform candidate)
    {
        if (candidate == null)
            return false;

        if (candidate.name == "TooltipPanel" || candidate.name == "TooltipUI")
            return true;

        return candidate.GetComponent<UnitStatusEffectTooltipUI>() != null ||
               candidate.GetComponent<GridEffectTooltipUI>() != null ||
               candidate.GetComponent<TimelineSkillHoverPopupUI>() != null;
    }

    private void RestoreFocusLayerOrder()
    {
        foreach (var raycaster in addedRaycasters)
            if (raycaster != null) Destroy(raycaster);
        addedRaycasters.Clear();
        for (int i = canvasStates.Count - 1; i >= 0; i--)
        {
            CanvasState state = canvasStates[i];
            if (state.Canvas == null) continue;
            if (state.Added) Destroy(state.Canvas);
            else
            {
                state.Canvas.overrideSorting = state.OriginalOverride;
                state.Canvas.sortingOrder = state.OriginalOrder;
                state.Canvas.sortingLayerID = state.OriginalLayer;
            }
        }
        canvasStates.Clear();
        raisedTooltipRoots.Clear();
        foregroundTooltipCanvases.Clear();
    }

    private void DisplayStep(TutorialData current, RectTransform overrideTarget = null,
        Transform overrideWorldTarget = null)
    {
        tooltipPositionLocked = false;
        if (tooltip != null) tooltip.gameObject.SetActive(true);
        // Position 0 with no target is a full-screen guidance step:
        // keep the whole-screen dimming overlay and centered tooltip, without a highlight frame.
        bool fullScreenGuide = current.TooltipPosition?.Trim() == "0" &&
            string.IsNullOrWhiteSpace(current.HighlightTarget) &&
            overrideTarget == null && overrideWorldTarget == null;
        if (highlight != null) highlight.gameObject.SetActive(!fullScreenGuide);
        if (dimRoot != null) dimRoot.gameObject.SetActive(true);
        focusOverlayEnterStart = Time.unscaledTime;
        focusOverlayEntering = focusOverlayEnterDuration > 0f;
        if (skipButton != null) skipButton.gameObject.SetActive(true);
        // The timeline slots are nested under BattleSlot/TimelineBar in the live HUD.
        // Prefer that concrete hierarchy, even when the Excel path omits TimelineBar.
        uiTarget = overrideWorldTarget != null ? null :
            (overrideTarget != null ? overrideTarget : FindTimelineSlotTarget(current.HighlightTarget));
        if (uiTarget == null && overrideWorldTarget == null)
            uiTarget = FindUi(current.HighlightTarget);
        // Tutorial_05 9/10: resolve the actual direct children of BattleCharacterPanel.
        // This also handles older data paths that incorrectly include /Active/.
        if (uiTarget == null && overrideWorldTarget == null &&
            current.TutorialId == "Tutorial_05" && (current.Order == 9 || current.Order == 10))
        {
            string buttonName = current.Order == 9 ? "UndoButton" : "RedoButton";
            foreach (BattleCharacterPanelUI panel in FindObjectsByType<BattleCharacterPanelUI>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (panel == null || panel.gameObject.scene != gameObject.scene ||
                    !panel.gameObject.activeInHierarchy) continue;
                Transform button = panel.transform.Find(buttonName);
                if (button != null && button.gameObject.activeInHierarchy)
                {
                    uiTarget = button as RectTransform;
                    break;
                }
            }
        }
        worldTarget = overrideWorldTarget != null ? overrideWorldTarget :
            (uiTarget == null ? FindGrid(current.HighlightTarget) : null);
        if (worldTarget == null && IsMonsterInspectClickStep)
        {
            MonsterUnit monster = FindTutorialMonster();
            if (monster != null) worldTarget = monster.transform;
        }
        if (uiTarget == null && worldTarget == null && !string.IsNullOrWhiteSpace(current.HighlightTarget))
            Debug.LogWarning($"[TutorialFocusGuideRunner] Highlight target missing: {current.HighlightTarget} (order {current.Order})", this);
        if (tooltipText != null)
        {
            string fallback = current.TextKO ?? string.Empty;
            tooltipText.text = string.IsNullOrWhiteSpace(current.TextKey)
                ? fallback : GameLocalization.Get(current.TextKey, fallback);
            LocaleTMPFontGuard.Prepare(tooltipText);
        }
        if (tooltipCompleteText != null)
        {
            string fallback = current.CompleteTextKO ?? string.Empty;
            tooltipCompleteText.text = string.IsNullOrWhiteSpace(current.CompleteTextKey)
                ? fallback : GameLocalization.Get(current.CompleteTextKey, fallback);
            LocaleTMPFontGuard.Prepare(tooltipCompleteText);
        }
        // Resolve the text layout before taking the one-time tooltip position.
        Canvas.ForceUpdateCanvases();
        UpdatePresentation();
    }

    private static RectTransform FindUi(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string[] names = path.Split('/');
        if (names.Length == 0) return null;
        string leaf = names[names.Length - 1];

        foreach (var rect in FindObjectsByType<RectTransform>(
                     FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (rect.name != leaf || !rect.gameObject.scene.IsValid()) continue;

            // Match EVERY consecutive parent, not an ordered subsequence.
            // For example, Active/Move must not match Active/Move/Move.
            Transform node = rect;
            int cursor = names.Length - 1;
            while (node != null && cursor >= 0 && node.name == names[cursor])
            {
                node = node.parent;
                cursor--;
            }
            if (cursor < 0) return rect;
        }
        return null;
    }

    // Excel refers to BattleSlot/TimelineSlot02, but the actual hierarchy is
    // BattleSlot/TimelineBar/TimelineSlot02/Order01..Order05.
    private RectTransform FindTimelineSlotTarget(string path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            !(path.EndsWith("TimelineSlot02", StringComparison.OrdinalIgnoreCase) ||
              path.EndsWith("TimelineSlot03", StringComparison.OrdinalIgnoreCase) ||
              path.EndsWith("TimelineSlot05", StringComparison.OrdinalIgnoreCase)))
            return null;

        string slotName = path.Substring(path.LastIndexOf('/') + 1);
        foreach (RectTransform rect in FindObjectsByType<RectTransform>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rect.name != slotName || rect.gameObject.scene != gameObject.scene)
                continue;
            Transform parent = rect.parent;
            if (parent == null || parent.name != "TimelineBar") continue;
            if (parent.parent == null || parent.parent.name != "BattleSlot") continue;
            return rect;
        }

        Debug.LogWarning($"[TutorialFocusGuideRunner] BattleSlot/TimelineBar/{slotName} not found.", this);
        return null;
    }

    // The slot's own RectTransform may represent only the selection header.
    // Include all five Order cells so the frame and focus opening cover the
    // complete timeline column, without including adjacent timeline slots.
    private static void ExpandTimelineSlotScreenBounds(
        RectTransform slot, ref Vector2 screenMin, ref Vector2 screenMax)
    {
        if (slot == null || !(slot.name == "TimelineSlot02" || slot.name == "TimelineSlot03" || slot.name == "TimelineSlot05")) return;
        bool foundOrder = false;
        for (int i = 1; i <= 5; i++)
        {
            Transform order = slot.Find($"Order{i:00}");
            if (!(order is RectTransform orderRect)) continue;
            AddRectScreenBounds(orderRect, ref screenMin, ref screenMax);
            foundOrder = true;
        }
        if (!foundOrder)
            Debug.LogWarning($"[TutorialFocusGuideRunner] {slot.name} has no Order01-Order05 RectTransforms.", slot);
    }

    private static void AddRectScreenBounds(
        RectTransform rect, ref Vector2 screenMin, ref Vector2 screenMax)
    {
        if (rect == null) return;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        foreach (Vector3 corner in corners)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
            screenMin = Vector2.Min(screenMin, point);
            screenMax = Vector2.Max(screenMax, point);
        }
    }

    private static Transform FindGrid(string target)
    {
        if (string.IsNullOrEmpty(target) || !target.StartsWith("Grid_", StringComparison.OrdinalIgnoreCase)) return null;
        if (!int.TryParse(target.Substring(5), out int index)) return null;
        foreach (var cell in FindObjectsByType<GridCell>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (cell.Index == index) return cell.transform;
        return null;
    }

    private void UpdatePresentation()
    {
        if (highlight == null || (uiTarget == null && worldTarget == null))
        {
            // A targetless centered guide dims the ENTIRE screen. The previous
            // step's four-part cutout must not remain visible.
            if (step != null && step.TooltipPosition?.Trim() == "0" &&
                string.IsNullOrWhiteSpace(step.HighlightTarget))
                SetFullScreenDimmingMask();
            if (tooltip != null && !tooltipPositionLocked && step?.TooltipPosition?.Trim() == "0")
            {
                SetScreenCenter(tooltip, new Vector3(Screen.width * 0.5f, Screen.height * 0.5f));
                tooltipPositionLocked = true;
            }
            return;
        }

        // Compute the target bounds in screen coordinates first. RectTransform local units
        // cannot be used directly when the target and highlight have different canvases.
        Vector2 screenMin;
        Vector2 screenMax;
        if (uiTarget != null)
        {
            RefreshFocusTargetCacheIfNeeded();
            screenMin = new Vector2(float.MaxValue, float.MaxValue);
            screenMax = new Vector2(float.MinValue, float.MinValue);
            // For monster-info lists, fit the actual instantiated item prefabs.
            // The list/viewport RectTransform can be wider than its visible items.
            bool foundItems = false;
            if (uiTarget.name == "SkillList")
            {
                foreach (MonsterInfoSkillItemUI item in cachedSkillItems)
                {
                    if (item == null || !item.gameObject.activeInHierarchy) continue;
                    if (item.transform is RectTransform itemRect)
                    {
                        AddRectScreenBounds(itemRect, ref screenMin, ref screenMax);
                        foundItems = true;
                    }
                }
            }
            else if (uiTarget.name == "StatusEffectList")
            {
                foreach (MonsterInfoStatusItemUI item in cachedStatusItems)
                {
                    if (item == null || !item.gameObject.activeInHierarchy) continue;
                    if (item.transform is RectTransform itemRect)
                    {
                        AddRectScreenBounds(itemRect, ref screenMin, ref screenMax);
                        foundItems = true;
                    }
                }
            }
            else if (step != null && step.Order == 17 &&
                     step.TutorialId == "Tutorial_03" && uiTarget.name == "Artifact")
            {
                // The Artifact parent covers a different area from the six actual
                // artifact slots. Frame only Artifact01-Artifact06, preserving their
                // existing hover handlers and tooltips.
                foreach (RectTransform child in cachedTargetRects)
                {
                    if (child == null || child == uiTarget || !child.gameObject.activeInHierarchy) continue;
                    string name = child.name;
                    if (name.Length != 10 || !name.StartsWith("Artifact", StringComparison.Ordinal)) continue;
                    if (name[8] != '0' || name[9] < '1' || name[9] > '6') continue;
                    AddRectScreenBounds(child, ref screenMin, ref screenMax);
                    foundItems = true;
                }
                if (!foundItems)
                    Debug.LogWarning("[TutorialFocusGuideRunner] Tutorial_03 Order 17: Artifact01-Artifact06 not found; using Artifact parent bounds.", uiTarget);
            }
            if (!foundItems)
            {
                AddRectScreenBounds(uiTarget, ref screenMin, ref screenMax);
                ExpandTimelineSlotScreenBounds(uiTarget, ref screenMin, ref screenMax);
            }
        }
        else
        {
            // Grid cells live in world space. Derive the focus opening from the
            // actual tile bounds, not a fixed 76-pixel square. This stays aligned
            // when the battle camera moves, zooms, or changes resolution.
            if (!TryGetGridScreenBounds(worldTarget, out screenMin, out screenMax)) return;
        }

        RectTransform parent = highlight.parent as RectTransform;
        if (parent == null) return;
        Canvas canvas = highlight.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenMin, cam, out Vector2 localMin) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenMax, cam, out Vector2 localMax)) return;

        // Parent canvas units can differ from target canvas units. Fit the rect in
        // its own parent's local space, ignoring the prefab's old size/rotation.
        highlight.localRotation = Quaternion.identity;
        highlight.localScale = Vector3.one;
        highlight.anchorMin = new Vector2(0.5f, 0.5f);
        highlight.anchorMax = new Vector2(0.5f, 0.5f);
        highlight.pivot = new Vector2(0.5f, 0.5f);
        Vector2 center = (localMin + localMax) * 0.5f;
        Vector2 dimensions = new Vector2(Mathf.Abs(localMax.x - localMin.x),
                                         Mathf.Abs(localMax.y - localMin.y));
        highlight.anchoredPosition = center;
        highlight.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            Mathf.Max(1f, dimensions.x + highlightPadding.x));
        highlight.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(1f, dimensions.y + highlightPadding.y));
        // The visible border belongs to HighlightFrame/Line, not HighlightFrame.
        // Keep the parent as the positioned frame and fit its Line to exactly
        // that frame, regardless of the prefab's previous anchored size.
        if (highlightLine != null)
        {
            highlightLine.localRotation = Quaternion.identity;
            highlightLine.localScale = Vector3.one;
            highlightLine.anchorMin = new Vector2(0.5f, 0.5f);
            highlightLine.anchorMax = new Vector2(0.5f, 0.5f);
            highlightLine.pivot = new Vector2(0.5f, 0.5f);
            highlightLine.anchoredPosition = Vector2.zero;
            highlightLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, highlight.rect.width);
            highlightLine.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, highlight.rect.height);
            UpdateHighlightLinePieces();
        }
        // Set the tooltip once, measuring the visible Line after its frame size
        // has been updated. The 10-pixel gap is from the actual focus border,
        // not the unpadded target. Hover scale changes cannot move the tooltip.
        if (tooltip != null && !tooltipPositionLocked)
        {
            Vector2 borderMin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 borderMax = new Vector2(float.MinValue, float.MinValue);
            AddRectScreenBounds(highlightLine != null ? highlightLine : highlight,
                ref borderMin, ref borderMax);
            SetScreenCenter(tooltip, GetTooltipScreenPosition(borderMin, borderMax));
            tooltipPositionLocked = true;
        }
        UpdateDimmingMask((screenMin + screenMax) * 0.5f);
    }

    private void RefreshFocusTargetCacheIfNeeded()
    {
        if (!focusTargetCache.NeedsRefresh(uiTarget))
            return;

        focusTargetCache.Capture(uiTarget);
        cachedSkillItems = uiTarget != null
            ? uiTarget.GetComponentsInChildren<MonsterInfoSkillItemUI>(false)
            : Array.Empty<MonsterInfoSkillItemUI>();
        cachedStatusItems = uiTarget != null
            ? uiTarget.GetComponentsInChildren<MonsterInfoStatusItemUI>(false)
            : Array.Empty<MonsterInfoStatusItemUI>();
        cachedTargetRects = uiTarget != null
            ? uiTarget.GetComponentsInChildren<RectTransform>(false)
            : Array.Empty<RectTransform>();
    }

    // Project the eight corners of a cell's world-space bounds. Using the cell's
    // own Renderer first avoids including its much larger hover/preview children.
    // Collider is a fallback for cells without a usable renderer.
    private static bool TryGetGridScreenBounds(Transform gridTransform,
        out Vector2 screenMin, out Vector2 screenMax)
    {
        screenMin = Vector2.zero;
        screenMax = Vector2.zero;
        Camera camera = Camera.main;
        if (gridTransform == null || camera == null) return false;

        Bounds bounds;
        // World-character focus uses the same clickable Collider2D as BattleCharacter's
        // HUD binding (root collider first, then a child collider). Do not use the
        // sprite/prefab bounds: they can be much larger than the clickable area.
        BattleCharacter battleCharacter = gridTransform.GetComponent<BattleCharacter>();
        Collider2D characterCollider = battleCharacter != null
            ? battleCharacter.GetComponent<Collider2D>() : null;
        if (characterCollider == null && battleCharacter != null)
            characterCollider = battleCharacter.GetComponentInChildren<Collider2D>();
        // Monster focus must likewise use its actual 2D click collider.
        MonsterUnit monster = gridTransform.GetComponent<MonsterUnit>();
        Collider2D monsterCollider = monster != null ? monster.GetClickCollider2D() : null;
        Renderer cellRenderer = gridTransform.GetComponent<Renderer>();
        Collider cellCollider = gridTransform.GetComponent<Collider>();
        if (characterCollider != null && characterCollider.enabled &&
            characterCollider.gameObject.activeInHierarchy &&
            characterCollider.bounds.size.sqrMagnitude > 0.000001f)
            bounds = characterCollider.bounds;
        else if (monsterCollider != null && monsterCollider.bounds.size.sqrMagnitude > 0.000001f)
            bounds = monsterCollider.bounds;
        else if (cellRenderer != null && cellRenderer.enabled &&
            cellRenderer.bounds.size.sqrMagnitude > 0.000001f)
            bounds = cellRenderer.bounds;
        else if (cellCollider != null && cellCollider.bounds.size.sqrMagnitude > 0.000001f)
            bounds = cellCollider.bounds;
        else
        {
            Vector3 centerPoint = camera.WorldToScreenPoint(gridTransform.position);
            if (centerPoint.z <= 0f) return false;
            Vector2 center = new Vector2(centerPoint.x, centerPoint.y);
            screenMin = center - Vector2.one * 38f;
            screenMax = center + Vector2.one * 38f;
            return true;
        }

        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        Vector2 low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                {
                    Vector3 worldCorner = new Vector3(x == 0 ? min.x : max.x,
                        y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
                    Vector3 projected = camera.WorldToScreenPoint(worldCorner);
                    if (projected.z <= 0f) return false;
                    Vector2 point = new Vector2(projected.x, projected.y);
                    low = Vector2.Min(low, point);
                    high = Vector2.Max(high, point);
                }
        screenMin = low;
        screenMax = high;
        return true;
    }

    private Vector3 GetTooltipScreenPosition(Vector2 targetMin, Vector2 targetMax)
    {
        string placement = step?.TooltipPosition?.Trim();
        if (placement == "0")
            return new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        Vector2 center = (targetMin + targetMax) * 0.5f;
        float gap = TooltipGap;
        float tooltipHalfWidth = GetScreenWidth(tooltip) * 0.5f;
        float tooltipHalfHeight = GetScreenHeight(tooltip) * 0.5f;
        if (string.Equals(placement, "Left", StringComparison.OrdinalIgnoreCase))
            return new Vector3(targetMin.x - tooltipHalfWidth - gap, center.y, 0f);
        if (string.Equals(placement, "Right", StringComparison.OrdinalIgnoreCase))
            return new Vector3(targetMax.x + tooltipHalfWidth + gap, center.y, 0f);
        if (string.Equals(placement, "Below", StringComparison.OrdinalIgnoreCase))
            return new Vector3(center.x,
                targetMin.y - tooltipHalfHeight - gap, 0f);
        // Above, including a blank value, maintains a small gap from the target edge.
        return new Vector3(center.x,
            targetMax.y + tooltipHalfHeight + gap, 0f);
    }

    private static float GetScreenHeight(RectTransform rect)
    {
        if (rect == null) return 0f;
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        Vector2 bottom = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        Vector2 top = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
        return Vector2.Distance(bottom, top);
    }

    private static float GetScreenWidth(RectTransform rect)
    {
        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
        return Vector2.Distance(left, right);
    }

    private static void SetScreenCenter(RectTransform rect, Vector3 position)
    {
        RectTransform parent = rect.parent as RectTransform;
        if (parent == null) return;
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera : null;

        // RectTransform.position is the pivot, not the visible rectangle center.
        // Move by the actual screen-space center delta so all four edge gaps
        // remain correct even when the tooltip pivot is not (0.5, 0.5).
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Vector2 currentCenter = (RectTransformUtility.WorldToScreenPoint(camera, corners[0]) +
                                 RectTransformUtility.WorldToScreenPoint(camera, corners[2])) * 0.5f;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, currentCenter, camera, out Vector2 from) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, position, camera, out Vector2 to))
            rect.anchoredPosition += to - from;
    }

    private void BindExistingFocusOverlay()
    {
        if (dimRoot != null) return;
        Transform tutorialRoot = FindTutorialMode();
        if (tutorialRoot == null)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] Scene TutorialMode/FocusOverlay not found (including inactive objects).", this);
            return;
        }
        Transform overlay = FindDescendant(
            presentationViewport != null ? (Transform)presentationViewport : tutorialRoot,
            "FocusOverlay");
        dimRoot = overlay as RectTransform;
        if (dimRoot == null)
        {
            Debug.LogWarning("[TutorialFocusGuideRunner] FocusOverlay needs a RectTransform.", this);
            return;
        }
        if (dimRoot.TryGetComponent(out Graphic rootGraphic)) rootGraphic.raycastTarget = false;
        string[] names = { "Top", "Bottom", "Left", "Right" };
        for (int i = 0; i < names.Length; i++)
        {
            Transform part = overlay.Find(names[i]);
            if (part == null || !part.TryGetComponent(out Image graphic))
            {
                Debug.LogWarning($"[TutorialFocusGuideRunner] FocusOverlay/{names[i]} Image missing.", this);
                continue;
            }
            dimParts[i] = graphic;
            graphic.raycastTarget = true;
            // Position the four masks in FocusOverlay-local coordinates.
            var rect = graphic.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }
        dimRoot.anchorMin = Vector2.zero;
        dimRoot.anchorMax = Vector2.one;
        dimRoot.offsetMin = Vector2.zero;
        dimRoot.offsetMax = Vector2.zero;
        dimRoot.gameObject.SetActive(true);
    }

    private void UpdateDimmingMask(Vector3 screenFocus)
    {
        if (dimRoot == null || highlight == null) return;
        Canvas canvas = dimRoot.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(dimRoot, screenFocus, cam, out var focus)) return;
        Rect dimBounds = dimRoot.rect;
        float left = dimBounds.xMin, right = dimBounds.xMax;
        float bottom = dimBounds.yMin, top = dimBounds.yMax;
        // The highlight is sized in local units of its parent. Use its screen-space corners
        // for the mask so it also works when the tooltip and focus have different ancestors.
        Vector3[] corners = new Vector3[4];
        highlight.GetWorldCorners(corners);
        Canvas highlightCanvas = highlight.GetComponentInParent<Canvas>();
        Camera highlightCam = highlightCanvas != null && highlightCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? highlightCanvas.worldCamera : null;
        Vector2 low, high;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(dimRoot,
            RectTransformUtility.WorldToScreenPoint(highlightCam, corners[0]), cam, out low);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(dimRoot,
            RectTransformUtility.WorldToScreenPoint(highlightCam, corners[2]), cam, out high);
        float x0 = Mathf.Clamp(Mathf.Min(low.x, high.x), left, right);
        float x1 = Mathf.Clamp(Mathf.Max(low.x, high.x), left, right);
        float y0 = Mathf.Clamp(Mathf.Min(low.y, high.y), bottom, top);
        float y1 = Mathf.Clamp(Mathf.Max(low.y, high.y), bottom, top);
        // Slide each of the four mask panels inward from the outer screen edges.
        // Unlike fading the entire overlay, this preserves a clear focus opening.
        float progress = 1f;
        if (focusOverlayEntering)
        {
            progress = focusOverlayEnterDuration <= 0f ? 1f :
                Mathf.Clamp01((Time.unscaledTime - focusOverlayEnterStart) / focusOverlayEnterDuration);
            progress = progress * progress * (3f - 2f * progress);
            if (progress >= 1f) focusOverlayEntering = false;
        }
        float movingTop = Mathf.Lerp(top, y1, progress);
        float movingBottom = Mathf.Lerp(bottom, y0, progress);
        float movingLeft = Mathf.Lerp(left, x0, progress);
        float movingRight = Mathf.Lerp(right, x1, progress);
        SetDimPart(0, left, right, movingTop, top);
        SetDimPart(1, left, right, bottom, movingBottom);
        SetDimPart(2, left, movingLeft, y0, y1);
        SetDimPart(3, movingRight, right, y0, y1);
    }

    private void SetFullScreenDimmingMask()
    {
        if (dimRoot == null) return;
        Rect bounds = dimRoot.rect;
        // Fill the whole viewport with one existing mask. Do not create a
        // cutout, and leave HighlightFrame inactive for this guide step.
        SetDimPart(0, bounds.xMin, bounds.xMax, bounds.yMin, bounds.yMax);
        for (int i = 1; i < dimParts.Length; i++)
            SetDimPart(i, bounds.xMin, bounds.xMin, bounds.yMin, bounds.yMin);
    }

    private void SetDimPart(int i, float left, float right, float bottom, float top)
    {
        if (dimParts[i] == null) return;
        RectTransform rect = dimParts[i].rectTransform;
        rect.anchoredPosition = new Vector2((left + right) / 2f, (bottom + top) / 2f);
        rect.sizeDelta = new Vector2(Mathf.Max(0f, right - left), Mathf.Max(0f, top - bottom));
    }

    private void HidePresentation()
    {
        focusOverlayEntering = false;
        tooltipPositionLocked = false;
        if (tooltip != null) tooltip.gameObject.SetActive(false);
        if (highlight != null) highlight.gameObject.SetActive(false);
        if (dimRoot != null) dimRoot.gameObject.SetActive(false);
        if (skipButton != null && skipStateSaved) skipButton.gameObject.SetActive(skipOriginallyActive);
        RestoreFocusLayerOrder();
        RestoreTooltipForegroundCanvas();
        RestoreHighlightLinePieces();
        if (hierarchyStateSaved)
        {
            if (presentationViewport != null) presentationViewport.gameObject.SetActive(viewportOriginallyActive);
            if (presentationRoot != null) presentationRoot.gameObject.SetActive(rootOriginallyActive);
            hierarchyStateSaved = false;
        }
    }

    private void OnDisable()
    {
        Canvas.preWillRenderCanvases -= EnforceForegroundTooltipLayers;
        UnsubscribeTutorial03TurnReturned();
        if (tutorial05HistoryTimeline != null)
            tutorial05HistoryTimeline.PlayerReservationHistoryPerformed -= OnTutorial05ReservationHistory;
        tutorial05HistoryTimeline = null;
        tutorial05Running = false;
        tutorial03TurnExecutionPending = false;
        HidePresentation();
        running = false;
        if (Active == this) Active = null;
        // FocusOverlay belongs to the scene; never destroy it.
    }
}
