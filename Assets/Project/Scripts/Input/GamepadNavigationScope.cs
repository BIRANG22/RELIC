using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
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
    public bool selectOnMove;
    public bool allowShortcuts;
    public bool hidePrompt;
    public bool directConfirmation;
    public Button yesButton;
    public Button secondaryButton;
    public string secondaryLabel;
    public TMPro.TMP_Text secondaryHint;
    public bool confirmSecondary;
    public bool primaryUsesCancel;
    public bool cancelInnerOnTab;
    public bool requireTargets;
    public Transform eventChoiceRoot;
    public EventRoomController eventRoom;
    public int eventChoicePriority = 46;
    public int InputPriority
    {
        get
        {
            if (eventRoom != null && eventRoom.GamepadChoicesAvailable && eventChoiceRoot != null && eventChoiceRoot.gameObject.activeInHierarchy)
                foreach (var choice in eventChoiceRoot.GetComponentsInChildren<EventChoiceSlotUI>())
                    if (choice.GamepadButton != null && IsUsable(choice.GamepadButton.gameObject)) return eventChoicePriority;
            return priority;
        }
    }
    public TMPro.TMP_Text yesHint;
    public TMPro.TMP_Text noHint;

    public ScrollRect mapScroll;
    public GamepadBattleNavigation battle;
    public SpawnGridPanel placement;
    public LobbyEquipPanelUI readyPanel;
    public Button readyUnequipButton;
    public TMPro.TMP_Text readyUnequipHint;
    public Image readyUnequipHoldFill;
    [Min(0.1f)] public float readyActionHoldDuration = 0.5f;
    public Image readyPlayHoldFill;
    internal const int ReadyCharacterRegion = 0;
    internal const int ReadyRelicRegion = 1;
    internal const int ReadyCompoundRegion = 2;
    [SerializeField, Tooltip("Focus lines in Ready region order: CharacterSelect, Relic, Compound.")]
    private Graphic[] readyRegionLines = System.Array.Empty<Graphic>();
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
        if (readyUnequipHint != null)
            readyUnequipHint.transform.parent.gameObject.SetActive(false);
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
        Transform focus = visible && selected != null && selected.activeInHierarchy ? selected.transform : null;
        for (int i = 0; i < readyRegionLines.Length; i++)
        {
            Graphic line = readyRegionLines[i];
            if (line == null)
                continue;

            if (captureOriginals)
                readyRegionOriginalColors[i] = line.color;

            bool focused = focus != null && i < regions.Length && regions[i] != null && focus.IsChildOf(regions[i]);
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
            if (readyPanel != null && !readyPanel.IsOpen) return false;
            if (slidingPanelButton != null && !slidingPanelButton.IsMovePanelOpen()) return false;
            foreach (var group in GetComponentsInParent<CanvasGroup>())
            { if (group.alpha < 0.05f || !group.interactable) return false; if (group.ignoreParentGroups) break; }
            return true;
        }
    }
    public Transform CurrentRoot => regions != null && regions.Length > 0
        ? regions[Mathf.Clamp(regionIndex, 0, regions.Length - 1)] : transform;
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
        if (directConfirmation)
        {
            if (yesButton != null && IsUsable(yesButton.gameObject)) targets.Add(yesButton.gameObject);
            if (cancelButton != null && IsUsable(cancelButton.gameObject)) targets.Add(cancelButton.gameObject);
            return;
        }
        if (battle != null && battle.IsInspectingTimelineOrders)
        { battle.CollectTimelineTargets(targets); return; }
        if (battle != null && battle.IsSelectingConsumable)
        { battle.CollectConsumableTargets(targets); return; }
        if (battleSetting != null)
        {
            battleSetting.CollectGamepadTargets(targets);
            if (cancelButton != null && IsUsable(cancelButton.gameObject)) targets.Add(cancelButton.gameObject);
            return;
        }
        if (equipmentSelection != null && equipmentSelection.GamepadHasSelection)
        {
            equipmentSelection.CollectGamepadEquipmentTargets(targets, transform);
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
            foreach (var target in explicitTargets)
                if (target != optionsPrimary && target != optionsSave && IsUsable(target) && !targets.Contains(target)) targets.Add(target);
            return;
        }
        Transform root = placement != null && placement.GamepadHasSelection && placementRoot != null ? placementRoot : CurrentRoot;
        if (root == null) return;
        foreach (var dropdown in GetComponentsInChildren<TMPro.TMP_Dropdown>())
        {
            if (!dropdown.IsExpanded) continue;
            foreach (var toggle in dropdown.GetComponentsInChildren<Toggle>())
                if (IsUsable(toggle.gameObject)) targets.Add(toggle.gameObject);
            if (targets.Count > 0) return;
        }
        CollectRoot(root, targets, optionsPrimary, optionsSave);
        int regionWithAdditionalRoots = readyPanel != null ? ReadyCompoundRegion : 1;
        if (regionIndex == regionWithAdditionalRoots && !(placement != null && placement.GamepadHasSelection))
        {
            foreach (var additionalRoot in secondRegionAdditionalRoots)
                if (additionalRoot != null && additionalRoot != root) CollectRoot(additionalRoot, targets, optionsPrimary, optionsSave);
        }
    }
    void CollectRoot(Transform root, List<GameObject> targets, GameObject optionsPrimary, GameObject optionsSave)
    {
        bool battleActionFocus = regionIndex == 0 && battle?.timeline != null && battle.timeline.IsPlayerReservationInputActive;
        foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(false))
        {
            // Audio observes clicks; it does not make a panel an actionable control.
            // Real buttons/slot handlers on the same object are collected separately.
            if (component is DBAudioSource || (readyPanel != null && component is Scrollbar)) continue;
            if (!(component is Selectable) && !(component is IPointerClickHandler) &&
                !(component is CompoundRecipeMaterialInteraction)) continue;
            if (!component.isActiveAndEnabled || targets.Contains(component.gameObject)) continue;
            if (component.GetComponentInParent<GamepadNavigationScope>() != this) continue;
            if (readyPanel != null && regionIndex == ReadyRelicRegion && root == CurrentRoot &&
                (!component.TryGetComponent(out BattleBagItemSlotUI relicSlot) || !relicSlot.HasItem)) continue;
            if (switchRegionsWithLeftStick && characterSetting == null &&
                !component.TryGetComponent<CompoundRecipeMaterialInteraction>(out _) &&
                !component.TryGetComponent<BattleBagItemSlotUI>(out _)) continue;
            if (component.gameObject == optionsPrimary || component.gameObject == optionsSave ||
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
                (switchRegionsWithLeftStick && component.TryGetComponent<CultureTankInventorySlotClickRelay>(out _)))
                targets.Add(component.gameObject);
        }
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
        if (bagSlot != null && !bagSlot.HasItem) return false;
        var recipe = target.GetComponent<CompoundRecipeMaterialInteraction>();
        if (recipe != null && !recipe.GamepadInteractable) return false;
        var selectable = target.GetComponent<Selectable>();
        if (selectable != null && (!selectable.isActiveAndEnabled || !selectable.IsInteractable())) return false;
        foreach (var group in target.GetComponentsInParent<CanvasGroup>())
        { if (group.alpha < 0.05f || !group.interactable) return false; if (group.ignoreParentGroups) break; }
        return true;
    }
}
