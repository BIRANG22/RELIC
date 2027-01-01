using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Pool;
using UnityEngine.UI;

// Authored on each screen/prefab. Descendant lookup stays inside explicitly assigned roots.
public sealed class GamepadNavigationScope : MonoBehaviour
{
    internal static readonly List<GamepadNavigationScope> Active = new List<GamepadNavigationScope>();
    public int priority = 10;
    [Tooltip("Optional screen owner when this scope is on an always-active shared Canvas.")]
    public GameObject visibilityRoot;
    [Tooltip("Sibling controls that can show independently of the screen owner, such as a shared Continue button.")]
    public GameObject[] additionalVisibilityRoots = System.Array.Empty<GameObject>();
    public Transform[] regions = System.Array.Empty<Transform>();
    public bool switchRegionsWithLeftStick;
    [Tooltip("Additional lists navigated together with region 1, without adding a tab stop.")]
    public Transform[] secondRegionAdditionalRoots = System.Array.Empty<Transform>();
    public GameObject[] explicitTargets = System.Array.Empty<GameObject>();
    [Tooltip("이 범위 밖에 있어도 함께 이동 대상에 넣을 루트입니다. (예: 가방 탭의 소모품 칸)")]
    public Transform[] alwaysIncludeRoots = System.Array.Empty<Transform>();
    [Tooltip("켜면 클릭 버튼이 아니어도 호버를 받는 오브젝트(예: 상태이상 아이콘)를 이동 대상에 포함합니다.")]
    public bool includeHoverTargets;
    public Transform placementRoot;
    [System.NonSerialized] public GameObject returnSelection;
    public GameObject firstSelection;
    public Button cancelButton;
    public UnityEvent onCancel = new UnityEvent();
    public Button primaryButton;
    public string primaryLabel;
    public TMPro.TMP_Text primaryHint;
    public bool confirmPrimary;
    public bool confirmCancel;
    public Button[] tabs = System.Array.Empty<Button>();
    public bool tabsSelectImmediately = true;
    public GamepadNavigationScope lobbyIconBar;
    public Button lobbyPanelIcon;
    public Button previousTabButton;
    public Button nextTabButton;
    public TMPro.TMP_Text previousTabHint;
    public TMPro.TMP_Text nextTabHint;
    public bool horizontalList;
    public bool verticalList;
    public bool showHorizontalDpadHint;
    public bool showVerticalDpadHint;
    public string confirmLabel;
    [Tooltip("Use the configured main-action button to select the focused control.")]
    public bool confirmUsesMainAction;
    [Tooltip("Suppress the cancel shortcut and its prompt in this scope.")]
    public bool disableCancel;
    public bool selectOnMove;
    public bool allowShortcuts;
    public bool hidePrompt;
    [Tooltip("Only use the confirm action and show its button icon in this scope.")]
    public bool confirmOnly;
    public bool directConfirmation;
    public Button yesButton;
    public Button secondaryButton;
    public string secondaryLabel;
    public TMPro.TMP_Text secondaryHint;
    public bool confirmSecondary;
    public bool primaryUsesCancel;
    public bool useWestForSkip;
    public bool useWestForPrimary;
    public bool cancelInnerOnTab;
    public bool requireTargets;
    public Transform eventChoiceRoot;
    public EventRoomController eventRoom;
    public RestRoomShopPanel eventShop;
    public ExplorationResultPanelUI explorationResult;
    internal bool BlocksBattleLogScroll { get; private set; }
    public int eventChoicePriority = 46;
    public BattleRewardPanelUI rewardPanel;
    public bool stageChoiceShortcuts;
    public RestRoomController restRoom;
    public BattleRewardRelicPanelUI relicRewardPanel;
    internal Button WestActionButton
    {
        get
        {
            if (useWestForPrimary)
                return primaryButton != null && IsUsable(primaryButton.gameObject) ? primaryButton : null;

            return rewardPanel != null
                ? eventRoom?.GamepadContinueButton ?? restRoom?.GamepadContinueButton ?? rewardPanel.GamepadNextButton
                : null;
        }
    }
    internal bool HasActiveEventChoices => eventRoom != null && eventRoom.GamepadChoicesAvailable &&
        eventChoiceRoot != null && eventChoiceRoot.gameObject.activeInHierarchy;
    public int InputPriority
    {
        get
        {
            // Reports cover battle tabs (80), but the pause menu (100) still takes precedence.
            if (explorationResult != null) return Mathf.Max(priority, 90);
            if (HasActiveEventChoices)
                foreach (var choice in eventChoiceRoot.GetComponentsInChildren<EventChoiceSlotUI>())
                    if (choice.GamepadButton != null && IsUsable(choice.GamepadButton.gameObject)) return eventChoicePriority;
            return priority;
        }
    }
    public TMPro.TMP_Text yesHint;
    public TMPro.TMP_Text noHint;

    public ScrollRect mapScroll;
    public BattleErosionSelectedLevelsUI mapErosionList;
    internal bool CanToggleMapErosionList => mapScroll != null && mapErosionList != null && mapErosionList.isActiveAndEnabled;
    public GamepadBattleNavigation battle;
    public SpawnGridPanel placement;
    public LobbyEquipPanelUI readyPanel;
    [Min(0.1f)] public float readyActionHoldDuration = 0.5f;
    public Image readyPlayHoldFill;
    internal const int ReadyCharacterRegion = 0;
    internal const int ReadyRelicRegion = 1;
    internal const int ReadyCompoundRegion = 2;
    [SerializeField, Tooltip("Focus lines in Ready navigation order: Relic, Compound, CharacterSelect, Bag.")]
    private Graphic[] readyRegionLines = System.Array.Empty<Graphic>();
    [SerializeField] private GameObject readyBagMask;
    private Color[] readyRegionOriginalColors;
    public ErosionDifficultyCatalogUI erosionCatalog;
    public LobbyRelicShopPresenter relicShop;
    public UIPanelButton slidingPanelButton;
    public LobbyInfoPanelUI equipmentSelection;
    public Setting characterSetting;
    public Graphic skillRegionLine;
    public Graphic runeRegionLine;
    [Tooltip("선택된 영역의 Skill/Rune Line 색입니다.")]
    public Color regionLineActiveColor = Color.white;
    [Tooltip("선택되지 않은 영역의 Skill/Rune Line 색입니다.")]
    public Color regionLineInactiveColor = new Color32(0xA3, 0xA9, 0xB3, 0xFF);
    [Tooltip("Ready 패널에서 패드 포커스가 있는 영역의 Line 색입니다. 알파는 Line의 현재 값을 유지합니다.")]
    public Color readyRegionFocusColor = new Color32(0xDD, 0xDD, 0xDD, 0xFF);
    public TMPro.TMP_Text characterPreviousHint;
    public TMPro.TMP_Text characterNextHint;
    public BattleSettingPanelUI battleSetting;
    [System.NonSerialized] public GameObject selected;
    [System.NonSerialized] public int regionIndex;
    [System.NonSerialized] public int tabIndex;
    internal int opened;
    static int sequence;
    void OnEnable()
    {
        BlocksBattleLogScroll = battleSetting != null || relicRewardPanel != null ||
            TryGetComponent<BattleRewardSkillPanelUI>(out _);
        Active.Remove(this); Active.Add(this); opened = ++sequence;
        if (switchRegionsWithLeftStick)
        {
            regionIndex = 0;
            selected = null;
            returnSelection = null;
        }
        if (erosionCatalog != null && regionIndex == 1)
        {
            regionIndex = 0;
            selected = returnSelection;
        }
        if (directConfirmation)
            selected = cancelButton != null ? cancelButton.gameObject : null;
        else if (confirmUsesMainAction)
            selected = firstSelection;
    }
    void OnDisable()
    {
        Active.Remove(this);
        SetCharacterRegionHighlight(false);
        SetReadyRegionHighlight(false);
        if (characterPreviousHint != null)
            characterPreviousHint.transform.parent.gameObject.SetActive(false);
        if (characterNextHint != null)
            characterNextHint.transform.parent.gameObject.SetActive(false);
        if (primaryHint != null)
        {
            GameObject hintRoot = readyPanel != null ? primaryHint.transform.parent.gameObject : primaryHint.gameObject;
            hintRoot.SetActive(false);
        }
        if (secondaryHint != null)
            secondaryHint.gameObject.SetActive(false);
    }
    internal void SetCharacterRegionHighlight(bool visible)
    {
        if (skillRegionLine != null)
            skillRegionLine.color = visible && regionIndex == 0 ? regionLineActiveColor : regionLineInactiveColor;
        if (runeRegionLine != null)
            runeRegionLine.color = visible && regionIndex == 1 ? regionLineActiveColor : regionLineInactiveColor;
    }

    internal void SetReadyRegionHighlight(bool visible)
    {
        if (readyRegionLines.Length == 0)
            return;

        bool captureOriginals = readyRegionOriginalColors == null;
        readyRegionOriginalColors ??= new Color[readyRegionLines.Length];
        int focusedRow = visible && selected != null && selected.activeInHierarchy
            ? GetReadyRowIndex(selected.transform)
            : -1;
        bool bagFocused = focusedRow == 3;
        if (readyBagMask != null && readyBagMask.activeSelf != bagFocused)
            readyBagMask.SetActive(bagFocused);

        // 같은 라인을 여러 영역이 함께 쓸 수 있으므로, 포커스된 영역의 라인인지로 판단합니다.
        Graphic focusedLine = focusedRow >= 0 && focusedRow < readyRegionLines.Length ? readyRegionLines[focusedRow] : null;
        // 원래 색은 색을 바꾸기 전에 한 번에 저장합니다. (같은 라인이 여러 번 들어 있어도 원래 색을 지킵니다)
        if (captureOriginals)
            for (int i = 0; i < readyRegionLines.Length; i++)
                if (readyRegionLines[i] != null) readyRegionOriginalColors[i] = readyRegionLines[i].color;
        for (int i = 0; i < readyRegionLines.Length; i++)
        {
            Graphic line = readyRegionLines[i];
            if (line == null)
                continue;

            bool focused = focusedLine != null && line == focusedLine;
            Color color = focused ? readyRegionFocusColor : readyRegionOriginalColors[i];
            color.a = line.color.a;
            if (line.color != color)
                line.color = color;
        }
    }

    public bool Visible
    {
        get
        {
            if (!isActiveAndEnabled) return false;
            if (visibilityRoot != null && !visibilityRoot.activeInHierarchy)
            {
                bool hasVisibleAlternative = false;
                foreach (var root in additionalVisibilityRoots)
                    if (root != null && root.activeInHierarchy) { hasVisibleAlternative = true; break; }
                if (!hasVisibleAlternative) return false;
            }
            if (relicRewardPanel != null && !relicRewardPanel.IsShowingReward) return false;
            if (rewardPanel != null && !rewardPanel.IsGamepadRewardFlowActive && WestActionButton == null) return false;
            if (readyPanel != null && !readyPanel.IsOpen) return false;
            if (slidingPanelButton != null && !slidingPanelButton.IsMovePanelOpen()) return false;
            foreach (var group in GetComponentsInParent<CanvasGroup>())
            { if (group.alpha < 0.05f || !group.interactable) return false; if (group.ignoreParentGroups) break; }
            return true;
        }
    }
    public Transform CurrentRoot => regions != null && regions.Length > 0
        ? regions[Mathf.Clamp(regionIndex, 0, regions.Length - 1)] : transform;
    /// <summary>
    /// Ready 패널 묶음 영역에서 커서가 있는 쪽에 맞게 regionIndex를 CharacterSelect/Relic/Compound로 맞춥니다.
    /// (연성제 스크롤 처리, 영역 라인 하이라이트 등이 이 값을 사용합니다)
    /// </summary>
    internal void SyncReadyRegionToSelection()
    {
        if (readyPanel == null || selected == null || regions.Length <= ReadyCompoundRegion)
            return;

        Transform current = selected.transform;
        if (regions[ReadyCharacterRegion] != null && current.IsChildOf(regions[ReadyCharacterRegion]))
            regionIndex = ReadyCharacterRegion;
        else if (regions[ReadyRelicRegion] != null && current.IsChildOf(regions[ReadyRelicRegion]))
            regionIndex = ReadyRelicRegion;
        else
            regionIndex = ReadyCompoundRegion;
    }
    /// <summary>
    /// Ready 패널 십자패드 위아래 이동 순서입니다. 0=Relic, 1=Compound, 2=CharacterSelect, 3~=Bag(추가 루트)
    /// </summary>
    internal int ReadyRowCount => 3 + (secondRegionAdditionalRoots != null ? secondRegionAdditionalRoots.Length : 0);

    internal int GetReadyRowIndex(Transform target)
    {
        if (readyPanel == null || target == null || regions.Length <= ReadyCompoundRegion)
            return -1;
        if (regions[ReadyRelicRegion] != null && target.IsChildOf(regions[ReadyRelicRegion]))
            return 0;
        if (regions[ReadyCompoundRegion] != null && target.IsChildOf(regions[ReadyCompoundRegion]))
            return 1;
        if (regions[ReadyCharacterRegion] != null && target.IsChildOf(regions[ReadyCharacterRegion]))
            return 2;
        if (secondRegionAdditionalRoots != null)
        {
            for (int i = 0; i < secondRegionAdditionalRoots.Length; i++)
                if (secondRegionAdditionalRoots[i] != null && target.IsChildOf(secondRegionAdditionalRoots[i]))
                    return 3 + i;
        }
        return -1;
    }
    public bool CancelInner()
    {
        foreach (var dropdown in GetComponentsInChildren<TMPro.TMP_Dropdown>())
            if (dropdown.IsExpanded) { dropdown.Hide(); selected = dropdown.gameObject; return true; }
        var options = GetComponent<OptionPanelUI>();
        if (options != null && options.GamepadCancelCapture()) return true;
        if (placement != null && placement.GamepadHasSelection) { placement.GamepadCancelSelection(); selected = returnSelection; return true; }
        if (equipmentSelection != null && equipmentSelection.GamepadHasSelection)
        { equipmentSelection.ClearSharedCompoundSelection(); selected = returnSelection; return true; }
        return false;
    }
    public void Collect(List<GameObject> targets)
    {
        targets.Clear();
        if (explorationResult != null)
            return;
        if (directConfirmation)
        {
            if (yesButton != null && IsUsable(yesButton.gameObject)) targets.Add(yesButton.gameObject);
            if (cancelButton != null && IsUsable(cancelButton.gameObject)) targets.Add(cancelButton.gameObject);
            return;
        }
        if (TryGetComponent(out BattleHudMonsterTabContent monsterTab))
        {
            monsterTab.CollectGamepadActions(targets);
            return;
        }
        if (battle != null && battle.IsInspectingTimelineOrders)
        { battle.CollectTimelineTargets(targets); return; }
        if (battle != null && battle.IsSelectingConsumable)
        { battle.CollectConsumableTargets(targets); return; }
        if (battleSetting != null)
        {
            battleSetting.CollectGamepadTargets(targets, selected);
            return;
        }
        if (rewardPanel != null)
        {
            rewardPanel.CollectGamepadRewards(targets);
            return;
        }
        if (relicRewardPanel != null)
        {
            relicRewardPanel.CollectGamepadTargets(targets);
            return;
        }
        if (equipmentSelection != null && equipmentSelection.GamepadHasSelection)
        {
            equipmentSelection.CollectGamepadEquipmentTargets(targets, transform);
            return;
        }
        if (eventShop != null)
        {
            eventShop.CollectGamepadTargets(targets);
            return;
        }
        if (eventChoiceRoot != null && eventChoiceRoot.gameObject.activeInHierarchy)
        {
            foreach (var choice in eventChoiceRoot.GetComponentsInChildren<EventChoiceSlotUI>())
                if (choice.GamepadButton != null && IsUsable(choice.GamepadButton.gameObject)) targets.Add(choice.GamepadButton.gameObject);
            if (targets.Count > 0) return;
        }
        TryGetComponent(out OptionPanelUI options);
        GameObject optionsPrimary = options != null && primaryButton != null ? primaryButton.gameObject : null;
        GameObject optionsSave = options != null && options.SaveOptionsButton != null ? options.SaveOptionsButton.gameObject : null;
        if (explicitTargets != null && explicitTargets.Length > 0)
        {
            if (TryGetComponent(out BattleRewardSkillPanelUI skillReward) && skillReward.IsSelectingReplacementSlot)
            {
                skillReward.CollectGamepadReplacementTargets(targets);
                return;
            }

            foreach (var target in explicitTargets)
                if (target != optionsPrimary && target != optionsSave && IsUsable(target) && !targets.Contains(target)) targets.Add(target);
            return;
        }
        Transform root = placement != null && placement.GamepadHasSelection && placementRoot != null ? placementRoot : CurrentRoot;
        // NextNodeSelectionRoot is a sibling of MainPanel, outside the Map scope.
        if (mapScroll != null && root != null && root.TryGetComponent(out BattleNextNodeSelectionPanel nodes))
        {
            nodes.CollectGamepadChoices(targets);
            return;
        }
        if (root == null) return;
        foreach (var dropdown in GetComponentsInChildren<TMPro.TMP_Dropdown>())
        {
            if (!dropdown.IsExpanded) continue;
            foreach (var toggle in dropdown.GetComponentsInChildren<Toggle>())
                if (IsUsable(toggle.gameObject)) targets.Add(toggle.gameObject);
            if (targets.Count > 0) return;
        }
        // Ready 패널: CharacterSelect, Relic, Compound(+추가 루트)를 하나의 영역으로 묶어 십자패드로 오갈 수 있게 합니다.
        if (readyPanel != null && regions.Length > ReadyCompoundRegion &&
            !(placement != null && placement.GamepadHasSelection))
        {
            for (int i = ReadyCharacterRegion; i <= ReadyCompoundRegion; i++)
                if (regions[i] != null) CollectRoot(regions[i], targets, optionsPrimary, optionsSave);
            foreach (var additionalRoot in secondRegionAdditionalRoots)
                if (additionalRoot != null) CollectRoot(additionalRoot, targets, optionsPrimary, optionsSave);
            return;
        }
        CollectRoot(root, targets, optionsPrimary, optionsSave);
        CollectAlwaysIncludedRoots(targets);
        int regionWithAdditionalRoots = readyPanel != null ? ReadyCompoundRegion : 1;
        if (regionIndex == regionWithAdditionalRoots && !(placement != null && placement.GamepadHasSelection))
        {
            foreach (var additionalRoot in secondRegionAdditionalRoots)
                if (additionalRoot != null && additionalRoot != root) CollectRoot(additionalRoot, targets, optionsPrimary, optionsSave);
        }
    }
    // alwaysIncludeRoots 아래의 사용 가능한 버튼을 이동 대상에 더합니다.
    void CollectAlwaysIncludedRoots(List<GameObject> targets)
    {
        if (alwaysIncludeRoots == null) return;
        foreach (var extraRoot in alwaysIncludeRoots)
        {
            if (extraRoot == null || !extraRoot.gameObject.activeInHierarchy) continue;
            foreach (var selectable in extraRoot.GetComponentsInChildren<Selectable>(false))
                if (!targets.Contains(selectable.gameObject) && IsUsable(selectable.gameObject))
                    targets.Add(selectable.gameObject);
        }
    }
    void CollectRoot(Transform root, List<GameObject> targets, GameObject optionsPrimary, GameObject optionsSave)
    {
        bool battleActionFocus = regionIndex == 0 && battle?.timeline != null && battle.timeline.IsPlayerReservationInputActive;
        using var pooledComponents = ListPool<MonoBehaviour>.Get(out var components);
        root.GetComponentsInChildren(false, components);
        foreach (var component in components)
        {
            // Audio observes clicks; it does not make a panel an actionable control.
            // Real buttons/slot handlers on the same object are collected separately.
            if (component is DBAudioSource || (readyPanel != null && component is Scrollbar)) continue;
            if (!(component is Selectable) && !(component is IPointerClickHandler) &&
                !(component is CompoundRecipeMaterialInteraction) &&
                !(includeHoverTargets && component is IPointerEnterHandler)) continue;
            if (!component.isActiveAndEnabled || targets.Contains(component.gameObject)) continue;
            // Active lives under MainPanel, outside the BattleHUDCanvas scope.
            bool directBattleAction = battleActionFocus && root == CurrentRoot &&
                component.transform.parent == root && component is Button &&
                component.TryGetComponent<BattleCharacterSkillHoverUI>(out _);
            if (!directBattleAction && component.GetComponentInParent<GamepadNavigationScope>() != this) continue;
            // Ready 패널: 캐릭터가 장착한 유물 칸(CharBtn/Relic 아래)은 이동 대상에서 뺍니다. (빈 유물 칸은 포함)
            if (readyPanel != null && IsExcludedReadyCharacterTarget(component.transform)) continue;
            if (switchRegionsWithLeftStick && characterSetting == null &&
                !component.TryGetComponent<CompoundRecipeMaterialInteraction>(out _) &&
                !component.TryGetComponent<BattleBagItemSlotUI>(out _)) continue;
            if (component.gameObject == optionsPrimary || component.gameObject == optionsSave ||
                (rewardPanel != null && component.gameObject == rewardPanel.SharedNextButton?.gameObject) ||
                // 배틀 가방은 X가 HUD 탭 전환이라, 버리기 버튼을 이동 대상(A로 누름)으로 둡니다.
                (useWestForPrimary && GetComponent<BattleBagPanelUI>() == null && component.gameObject == primaryButton?.gameObject) ||
                (characterPreviousHint != null && component.transform == characterPreviousHint.transform.parent) ||
                (characterNextHint != null && component.transform == characterNextHint.transform.parent) ||
                (previousTabButton != null && component.gameObject == previousTabButton.gameObject) ||
                (nextTabButton != null && component.gameObject == nextTabButton.gameObject)) continue;
            if (equipmentSelection != null && equipmentSelection.GamepadHasSelection &&
                primaryButton != null && component.gameObject == primaryButton.gameObject) continue;
            if (battle != null && regionIndex == 0 && battle.IsConsumableTarget(component.gameObject)) continue;
            bool canFocusAction = battleActionFocus && component is Button &&
                component.TryGetComponent(out BattleCharacterSkillHoverUI actionHover) && actionHover.HasGamepadFocusIndicator;
            if (canFocusAction || IsUsable(component.gameObject) ||
                (switchRegionsWithLeftStick && component.TryGetComponent<CultureTankInventorySlotClickRelay>(out _)) ||
                // Ready 패널: 빈 PartyConsumables 칸도 이동 대상에 포함합니다.
                (readyPanel != null && component.gameObject.activeInHierarchy && component.TryGetComponent<LobbyConsumableSlotUI>(out _)))
                targets.Add(component.gameObject);
        }
    }
    static bool IsExcludedReadyCharacterTarget(Transform target)
    {
        CharBtn charButton = target.GetComponentInParent<CharBtn>();
        if (charButton == null)
            return false;
        if (charButton.IsLocked)
            return target != charButton.transform;

        Transform relic = charButton.transform.Find("Relic");
        return relic != null && target.IsChildOf(relic);
    }
    public static bool IsUsable(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return false;
        var erosion = target.GetComponent<ErosionDifficultyLevelItemUI>();
        if (erosion != null && !erosion.IsSelectable) return false;
        var consumable = target.GetComponent<LobbyConsumableSlotUI>();
        if (consumable != null && !consumable.GamepadInteractable) return false;
        var equipment = target.GetComponent<LobbyInfoEquipmentTargetRelay>();
        if (equipment != null && !equipment.GamepadInteractable) return false;
        var bagSlot = target.GetComponent<BattleBagItemSlotUI>();
        if (bagSlot != null && !bagSlot.HasItem && !bagSlot.CanFocusEmpty) return false;
        var recipe = target.GetComponent<CompoundRecipeMaterialInteraction>();
        if (recipe != null && !recipe.GamepadInteractable) return false;
        var selectable = target.GetComponent<Selectable>();
        if (selectable != null && (!selectable.isActiveAndEnabled || !selectable.IsInteractable())) return false;
        using var pooledCanvasGroups = ListPool<CanvasGroup>.Get(out var canvasGroups);
        target.GetComponentsInParent(false, canvasGroups);
        foreach (var group in canvasGroups)
        { if (group.alpha < 0.05f || !group.interactable) return false; if (group.ignoreParentGroups) break; }
        return true;
    }
}
