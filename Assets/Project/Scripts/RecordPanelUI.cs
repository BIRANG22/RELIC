using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 도감 탭과 캐릭터별 기억 목록을 관리합니다.
/// 아이콘 선택 시 Info 패널을 열고 닫는 기능을 제공합니다.
/// </summary>
public sealed class RecordPanelUI : MonoBehaviour
{
    private enum RecordTab { Skill, Fragment, Relic, Compound, Monster }

    [Header("Shared Record Layout")]
    [SerializeField] private RectTransform recordGridContent;
    [SerializeField] private ScrollRect recordScrollRect;
    [SerializeField] private Scrollbar categoryScrollbar;
    [SerializeField] private RecordIconSlotUI iconSlotPrefab;

    [Header("Memory Layout")]
    [SerializeField] private RectTransform memoryRoot;
    [SerializeField] private RectTransform memoryScrollContent;
    [SerializeField] private ScrollRect memoryCategoryScroll;
    [SerializeField] private RectTransform memoryCharacterButtons;
    [SerializeField] private Button memoryCharacterButtonPrefab;
    [SerializeField] private RectTransform memoryPassiveSlots;
    [SerializeField] private RectTransform memoryUltimateSlots;
    [SerializeField] private RectTransform memoryAbilitySlots;
    [SerializeField] private RectTransform memoryCoreSlots;

    [Header("Fragment Layout")]
    [SerializeField] private RectTransform fragmentRoot;
    [SerializeField] private RectTransform fragmentScrollContent;
    [SerializeField] private ScrollRect fragmentCategoryScroll;
    [SerializeField] private RectTransform fragmentCategoryButtons;
    [SerializeField] private RectTransform fragmentExclusiveSlots;
    [SerializeField] private RectTransform fragmentSharedSlots;
    [SerializeField, Min(0f)] private float fragmentScrollBottomPadding = 40f;

    [Header("Monster Layout")]
    [SerializeField] private RectTransform monsterRoot;
    [SerializeField] private ScrollRect monsterCategoryScroll;
    [SerializeField] private RectTransform monsterListContent;
    [SerializeField] private Image monsterPreviewImage;
    [SerializeField] private Image monsterOwnedItemIcon;
    [SerializeField] private RectTransform monsterActionRoot;
    [SerializeField] private MonsterInfoSkillItemUI monsterActionItemPrefab;
    [SerializeField] private RectTransform monsterCharacteristicRoot;
    [SerializeField] private RectTransform monsterCharacteristicItemPrefab;
    [SerializeField] private UnitStatusEffectTooltipItemUI monsterEffectTooltipPrefab;
    [SerializeField] private RectTransform monsterGamepadTooltipRoot;
    [SerializeField] private Button monsterPhaseOneButton;
    [SerializeField] private Button monsterPhaseTwoButton;
    [SerializeField] private TMP_Text monsterPhasePreviousHint;
    [SerializeField] private TMP_Text monsterPhaseNextHint;

    [Header("Record Tab Buttons")]
    [SerializeField] private Button skillTabButton;
    [SerializeField] private Button fragmentTabButton;
    [SerializeField] private Button relicTabButton;
    [SerializeField] private Button compoundTabButton;
    [SerializeField] private Button monsterTabButton;

    [Header("Record Number")]
    [SerializeField] private TMP_Text skillNumberText;

    [Header("Rarity Colors (Shared With Other UI)")]
    [SerializeField] private Color commonRarityColor = Color.white;
    [SerializeField] private Color rareRarityColor = Color.white;
    [SerializeField] private Color epicRarityColor = Color.white;
    [SerializeField] private Color uniqueRarityColor = Color.white;
    [SerializeField] private Color exclusiveRarityColor = new Color(1f, 0.82f, 0.2f, 1f);

    private static bool hasCachedRarityPalette;
    private static Color cachedCommonRarityColor;
    private static Color cachedRareRarityColor;
    private static Color cachedEpicRarityColor;
    private static Color cachedUniqueRarityColor;
    private static Color cachedExclusiveRarityColor;

    private readonly List<RecordIconSlotUI> createdSlots = new();
    private readonly Dictionary<Button, ColorBlock> originalButtonColors = new();
    private readonly Dictionary<RecordIconSlotUI, string> monsterIdsBySlot = new();
    private readonly Dictionary<RecordIconSlotUI, (DataManager Manager, CompoundData Compound, Sprite Icon)> compoundsBySlot = new();
    private readonly Dictionary<RecordIconSlotUI, (RelicData Relic, Sprite Icon)> relicsBySlot = new();
    private readonly Dictionary<RecordIconSlotUI, (DataManager Manager, RuneData Rune, Sprite Icon)> runesBySlot = new();
    private readonly Dictionary<RecordIconSlotUI, (DataManager Manager, SkillMasterData Skill, Sprite Icon)> skillsBySlot = new();
    [Header("Name Tooltip")]
    [SerializeField] private RectTransform nameTooltip;
    [SerializeField] private TMP_Text nameTooltipText;
    [SerializeField] private float tooltipOffset = 8f;

    [Header("Record Details")]
    [SerializeField] private GameObject infoPanel;
    [SerializeField] private TMP_Text undiscoveredInfoLabel;
    [SerializeField] private RectTransform compoundInfoRoot;
    [SerializeField] private Image compoundInfoIcon;
    [SerializeField] private TMP_Text compoundInfoName;
    [SerializeField] private TMP_Text compoundInfoDetail;
    [SerializeField] private RectTransform relicInfoRoot;
    [SerializeField] private Image relicInfoIcon;
    [SerializeField] private TMP_Text relicInfoName;
    [SerializeField] private TMP_Text relicInfoDetail;
    [SerializeField] private TMP_Text relicInfoLore;
    [SerializeField] private RectTransform fragmentInfoRoot;
    [SerializeField] private Image fragmentInfoIcon;
    [SerializeField] private TMP_Text fragmentInfoName;
    [SerializeField] private TMP_Text fragmentInfoDetail;
    [SerializeField] private TMP_Text fragmentInfoLore;
    [SerializeField] private TMP_Text fragmentInfoExclusive;
    [Header("Skill Info")]
    [SerializeField] private RectTransform skillInfoRoot;
    [SerializeField] private Sprite skillInfoManaIcon;
    [SerializeField] private Sprite skillInfoHpIcon;
    [SerializeField] private Sprite skillInfoKarmaIcon;
    private Image skillInfoIcon;
    private TMP_Text skillInfoName;
    private TMP_Text skillInfoDetail;
    private const float SkillFastBadgeGap = 8f;
    private RectTransform skillInfoFastBadge;
    private TMP_Text skillInfoFastLabel;
    private Vector4 skillInfoNameMargin;
    private Image skillInfoRange;
    private Image skillInfoResourceIcon;
    private TMP_Text skillInfoResourceValue;
    private GameObject skillInfoContinuation;
    private GameObject[] skillInfoEntryBacks;
    private TMP_Text skillInfoEntryText;
    private int skillInfoOccupiedEntries;
    private Image[] compoundMaterialIcons;
    private readonly ItemData[] compoundMaterialItems = new ItemData[3];

    private bool IsInfoOpen => infoPanel != null && infoPanel.activeInHierarchy;

    private RecordIconSlotUI selectedInfoSlot;
    public Button GamepadSelectedCategory { get; private set; }
    public bool GamepadStartsInIconGrid => currentTab is RecordTab.Relic or RecordTab.Compound;

    private RectTransform hoveredTooltipTarget;
    private Transform nameTooltipOriginalParent;
    private readonly Vector3[] nameTooltipCorners = new Vector3[4];
    private ItemData monsterOwnedItem;
    private RelicHoverRelay monsterOwnedItemHoverRelay;
    private RecordIconSlotUI runtimeIconSlotTemplate;
    private RecordTab currentTab = RecordTab.Skill;
    public IReadOnlyList<Button> GamepadCategories => currentTab switch
    {
        RecordTab.Skill => createdMemoryCharacterButtons,
        RecordTab.Fragment => createdFragmentCategoryButtons,
        RecordTab.Monster => createdMonsterButtons,
        _ => Array.Empty<Button>()
    };
    internal bool CanEnterGamepadView(GameObject target) =>
        (currentTab is RecordTab.Skill or RecordTab.Fragment) &&
        target != null && target.TryGetComponent(out Button button) && GamepadCategories.Contains(button);

    public Button GamepadActiveTab => currentTab switch
    {
        RecordTab.Skill => skillTabButton, RecordTab.Fragment => fragmentTabButton,
        RecordTab.Relic => relicTabButton, RecordTab.Compound => compoundTabButton,
        _ => monsterTabButton
    };
    public Transform GamepadCategoryContent => currentTab switch
    {
        RecordTab.Skill => memoryRoot, RecordTab.Fragment => fragmentRoot,
        RecordTab.Monster => monsterRoot, _ => null
    };
    private bool initialized;
    private bool debugRevealAll;
    private readonly List<Button> createdMemoryCharacterButtons = new();
    private string selectedMemoryCharacterId;
    private readonly List<Button> createdFragmentCategoryButtons = new();
    private readonly List<Button> createdMonsterButtons = new();
    private GameObject[] monsterUnknownIndicators;
    private UnitStatusEffectTooltipItemUI monsterEffectTooltip;
    private RectTransform monsterGamepadTooltipContent;
    private MonsterSkillEffectLinkTooltip monsterEffectTooltipOwner;
    private readonly List<(MonsterSkillEffectLinkTooltip Owner, int LinkIndex)> gamepadEffectLinks = new();
    private readonly ReusableComponentPool<UnitStatusEffectTooltipItemUI> gamepadEffectTooltips = new();
    private readonly ReusableComponentPool<UnitStatusEffectTooltipItemUI> monsterGamepadEffectTooltips = new();
    public bool ShowingGamepadEffects { get; private set; }
    private readonly Vector3[] monsterEffectTooltipCorners = new Vector3[4];
    private readonly ReusableComponentPool<MonsterInfoSkillItemUI> monsterActionItems = new();
    private bool monsterActionTemplatesResolved;
    private readonly ReusableComponentPool<RectTransform> monsterCharacteristicItems = new();
    private bool monsterCharacteristicTemplatesResolved;
    private RectTransform defaultRecordViewport;
    private ScrollRect activeCategoryScroll;
    private Coroutine monsterPreviewAnimation;
    private Vector2? monsterPreviewLayoutPosition;
    private ColorBlock? monsterPhaseOneColors;
    private ColorBlock? monsterPhaseTwoColors;
    private bool showingMonsterPhaseTwo;
    private UnityEngine.Events.UnityAction showMonsterPhaseOne;
    private UnityEngine.Events.UnityAction showMonsterPhaseTwo;

    private void Awake()
    {
        CacheRarityPalette();
        ResolveReferences();
        defaultRecordViewport = recordScrollRect != null ? recordScrollRect.viewport : null;
        BindButtons();
        CacheButtonColors();
        initialized = true;
    }

    private void OnEnable()
    {
        CacheRarityPalette();
        ResolveReferences();
        if (!initialized)
        {
            BindButtons();
            CacheButtonColors();
            initialized = true;
        }
        HideNameTooltip();
        if (TryGetComponent(out GamepadNavigationScope scope)) scope.selected = null;
        ShowSkillTab();
    }

    private void OnDisable()
    {
        ShowingGamepadEffects = false;
        ClearInfoSelection();
        HideNameTooltip();
        ClearMonsterPreview();
    }

    public void Close()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.HideRecord();
        else
            gameObject.SetActive(false);
    }

    public void SetDebugRevealAll(bool revealAll)
    {
        debugRevealAll = revealAll;
        if (isActiveAndEnabled)
            ShowTab(currentTab);
    }

    public void ShowSkillTab() => ShowTab(RecordTab.Skill);
    public void ShowFragmentTab() => ShowTab(RecordTab.Fragment);
    public void ShowRelicTab() => ShowTab(RecordTab.Relic);
    public void ShowCompoundTab() => ShowTab(RecordTab.Compound);
    public void ShowMonsterTab() => ShowTab(RecordTab.Monster);

    public void ShowPreviousTab() => MoveTab(-1);
    public void ShowNextTab() => MoveTab(1);

    public GameObject GetFirstGamepadIcon() => FindGamepadIcon(0, 1);

    public GameObject GetAdjacentGamepadIcon(RecordIconSlotUI current, int direction)
    {
        if (currentTab == RecordTab.Skill && memoryRoot != null && memoryCoreSlots != null)
            return GetAdjacentMemoryGamepadIcon(current, direction);

        int index = createdSlots.IndexOf(current);
        if (index < 0) return null;

        var next = FindGamepadIcon(index + direction, direction);
        if (next != null || currentTab is not (RecordTab.Fragment or RecordTab.Relic or RecordTab.Compound))
            return next;

        return FindGamepadIcon(direction < 0 ? createdSlots.Count - 1 : 0, direction);
    }

    private GameObject GetAdjacentMemoryGamepadIcon(RecordIconSlotUI current, int direction)
    {
        IEnumerable<RecordIconSlotUI> InSection(RectTransform section) =>
            createdSlots.Where(slot => slot != null && slot.transform.parent == section);

        int columns = memoryCoreSlots.TryGetComponent(out GridLayoutGroup grid)
            ? Mathf.Max(1, grid.constraintCount)
            : 3;
        var cores = InSection(memoryCoreSlots).ToArray();
        var ultimates = InSection(memoryUltimateSlots).ToArray();

        // The ultimate group spans the second and third core rows.
        if (direction < 0 && current == cores.Skip(columns * 2).Take(columns).FirstOrDefault(IsUsableGamepadIcon))
        {
            var lastUltimate = ultimates.LastOrDefault(IsUsableGamepadIcon);
            if (lastUltimate != null)
                return lastUltimate.gameObject;
        }

        var order = InSection(memoryPassiveSlots)
            .Concat(cores.Take(columns))
            .Concat(ultimates)
            .Concat(cores.Skip(columns).Take(columns * 2))
            .Concat(InSection(memoryAbilitySlots))
            .Concat(cores.Skip(columns * 3))
            .Where(IsUsableGamepadIcon)
            .ToList();
        int index = order.IndexOf(current);
        return index >= 0 ? order[(index + direction + order.Count) % order.Count].gameObject : null;
    }

    private static bool IsUsableGamepadIcon(RecordIconSlotUI slot) =>
        slot != null && GamepadNavigationScope.IsUsable(slot.gameObject);

    private GameObject FindGamepadIcon(int index, int direction)
    {
        for (; index >= 0 && index < createdSlots.Count; index += direction)
        {
            var slot = createdSlots[index];
            if (IsUsableGamepadIcon(slot))
                return slot.gameObject;
        }

        return null;
    }

    public void SelectGamepadIcon(GameObject target)
    {
        if (target != null && target.TryGetComponent(out RecordIconSlotUI slot))
            SelectInfoSlot(slot);
    }

    private void SelectInfoSlot(RecordIconSlotUI slot)
    {
        if (slot == null || slot == selectedInfoSlot || !slot.isActiveAndEnabled || !createdSlots.Contains(slot))
            return;

        ClearInfoSelection();
        selectedInfoSlot = slot;
        selectedInfoSlot.SetSelected(true);
        if (infoPanel == null) return;

        if (undiscoveredInfoLabel != null && !slot.IsDiscovered)
        {
            undiscoveredInfoLabel.text = slot.DisplayName;
            undiscoveredInfoLabel.gameObject.SetActive(true);
        }
        if (monsterIdsBySlot.TryGetValue(slot, out string monsterId))
            BindMonsterInfo(monsterId);

        (DataManager Manager, CompoundData Compound, Sprite Icon) compoundDetails = default;
        bool showCompound = compoundInfoRoot != null && slot != null &&
            compoundsBySlot.TryGetValue(slot, out compoundDetails);
        if (compoundInfoRoot != null)
            compoundInfoRoot.gameObject.SetActive(showCompound);

        (RelicData Relic, Sprite Icon) relicDetails = default;
        bool showRelic = relicInfoRoot != null && slot != null &&
            relicsBySlot.TryGetValue(slot, out relicDetails);
        if (relicInfoRoot != null)
            relicInfoRoot.gameObject.SetActive(showRelic);

        (DataManager Manager, RuneData Rune, Sprite Icon) fragmentDetails = default;
        bool showFragment = fragmentInfoRoot != null && slot != null &&
            runesBySlot.TryGetValue(slot, out fragmentDetails);
        if (fragmentInfoRoot != null)
            fragmentInfoRoot.gameObject.SetActive(showFragment);

        (DataManager Manager, SkillMasterData Skill, Sprite Icon) skillDetails = default;
        bool showSkill = skillInfoRoot != null && slot != null &&
            skillsBySlot.TryGetValue(slot, out skillDetails);
        if (skillInfoRoot != null)
            skillInfoRoot.gameObject.SetActive(showSkill);

        if (showCompound)
            BindCompoundInfo(compoundDetails.Manager, compoundDetails.Compound, compoundDetails.Icon, slot.DisplayName);
        if (showRelic)
        {
            SetInfoPanelIcon(relicInfoIcon, relicDetails.Icon);
            SetInfoPanelName(relicInfoName, slot.DisplayName);
            SetInfoPanelEffectDescription(relicInfoDetail, GameDataLocalization.RecordRelicEffectDescription(relicDetails.Relic));
            if (relicInfoLore != null)
            {
                LocalizedTMPText.ProtectDynamicOwnership(relicInfoLore);
                relicInfoLore.text = relicDetails.Relic.Lore ?? string.Empty;
            }
        }
        if (showFragment)
            BindFragmentInfo(fragmentDetails.Manager, fragmentDetails.Rune, fragmentDetails.Icon, slot.DisplayName);
        if (showSkill)
            BindSkillInfo(skillDetails.Manager, skillDetails.Skill, skillDetails.Icon, slot.DisplayName);

        RefreshGamepadEffectTooltips();
    }

    public void ClearInfoSelection()
    {
        skillInfoOccupiedEntries = 0;
        HandleSkillEntryHover(false);
        if (selectedInfoSlot != null)
            selectedInfoSlot.SetSelected(false);
        selectedInfoSlot = null;
        HideNameTooltip();
        ClearEffectTooltips();
        if (compoundInfoRoot != null)
            compoundInfoRoot.gameObject.SetActive(false);
        if (relicInfoRoot != null)
            relicInfoRoot.gameObject.SetActive(false);
        if (fragmentInfoRoot != null)
            fragmentInfoRoot.gameObject.SetActive(false);
        if (skillInfoRoot != null)
            skillInfoRoot.gameObject.SetActive(false);
        if (undiscoveredInfoLabel != null)
            undiscoveredInfoLabel.gameObject.SetActive(false);
    }

    private void ResolveReferences()
    {
        if (infoPanel == null)
        {
            Transform info = transform.Find("Info");
            if (info != null) infoPanel = info.gameObject;
        }
        ResolveCompoundInfoReferences();
        ResolveFragmentInfoReferences();
        ResolveSkillInfoReferences();
        if (infoPanel != null)
        {
            if (relicInfoRoot == null)
                relicInfoRoot = infoPanel.transform.Find("Relic") as RectTransform;
            if (relicInfoRoot != null)
            {
                if (relicInfoIcon == null)
                    relicInfoIcon = relicInfoRoot.Find("Icon")?.GetComponent<Image>();
                if (relicInfoName == null)
                    relicInfoName = relicInfoRoot.Find("Name")?.GetComponent<TMP_Text>();
                if (relicInfoDetail == null)
                    relicInfoDetail = relicInfoRoot.Find("Detail")?.GetComponent<TMP_Text>();
                if (relicInfoLore == null)
                    relicInfoLore = relicInfoRoot.Find("Lore")?.GetComponent<TMP_Text>();
            }
        }
        if (nameTooltip == null)
            nameTooltip = transform.Find("NameTooltip") as RectTransform;
        if (nameTooltip != null && nameTooltipOriginalParent == null)
            nameTooltipOriginalParent = nameTooltip.parent;
        if (nameTooltipText == null && nameTooltip != null)
        {
            Transform label = nameTooltip.Find("Name");
            if (label != null) nameTooltipText = label.GetComponent<TMP_Text>();
        }
        // NameTooltip/Name is a dynamic label. A prefab's static localization key
        // would overwrite the hovered item's name when the tooltip is enabled.
        if (nameTooltipText != null)
        {
            LocalizedTMPText staticLocalization = nameTooltipText.GetComponent<LocalizedTMPText>();
            if (staticLocalization != null && staticLocalization.enabled)
                staticLocalization.enabled = false;
        }
        if (recordGridContent == null)
            recordGridContent = transform.Find("Scroll View/Viewport/Content") as RectTransform;
        if (recordScrollRect == null)
        {
            Transform scroll = transform.Find("Scroll View");
            if (scroll != null) recordScrollRect = scroll.GetComponent<ScrollRect>();
        }

        skillTabButton ??= FindTabButton("Skill");
        fragmentTabButton ??= FindTabButton("Fragment");
        relicTabButton ??= FindTabButton("Relic");
        compoundTabButton ??= FindTabButton("Compound");
        monsterTabButton ??= FindTabButton("Monster");
        monsterTabButton ??= FindTabButton("Item");
        Button obsoleteEffectButton = FindTabButton("Effect");
        if (obsoleteEffectButton != null) obsoleteEffectButton.gameObject.SetActive(false);
        if (skillNumberText == null)
        {
            Transform number = transform.Find("SkillNumber");
            if (number != null) skillNumberText = number.GetComponent<TMP_Text>();
        }
        if (iconSlotPrefab == null && recordGridContent != null)
        {
            Transform template = recordGridContent.Find("RecordIconSlot");
            if (template != null) iconSlotPrefab = template.GetComponent<RecordIconSlotUI>();
        }
        if (iconSlotPrefab != null && recordGridContent != null &&
            iconSlotPrefab.transform.IsChildOf(recordGridContent))
            iconSlotPrefab.gameObject.SetActive(false);

        if (recordScrollRect != null)
        {
            if (recordScrollRect.verticalScrollbarVisibility != ScrollRect.ScrollbarVisibility.AutoHide)
                recordScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }
        if (monsterRoot == null && defaultRecordViewport != null)
            monsterRoot = defaultRecordViewport.Find("Monster") as RectTransform;
        if (monsterRoot != null)
        {

            monsterPreviewImage ??= monsterRoot.Find("Content/Preview")?.GetComponent<Image>();
            monsterOwnedItemIcon ??= monsterRoot.Find("Content/OwnedItems/Icon")?.GetComponent<Image>();
            if (monsterOwnedItemIcon != null && monsterOwnedItemHoverRelay == null)
            {
                monsterOwnedItemHoverRelay = BindRecordIconHover(monsterOwnedItemIcon, HandleMonsterOwnedItemHover);
            }
            monsterUnknownIndicators ??= new[]
            {
                monsterRoot.Find("Content/Preview/Unknown")?.gameObject,
                monsterRoot.Find("Content/OwnedItems/Unknown")?.gameObject,
                monsterRoot.Find("Content/Action/Unknown")?.gameObject,
                monsterRoot.Find("Content/Characteristic/Unknown")?.gameObject
            };
            monsterActionRoot ??= monsterRoot.Find("Content/Action") as RectTransform;
            monsterCharacteristicRoot ??= monsterRoot.Find("Content/Characteristic") as RectTransform;
            monsterGamepadTooltipRoot ??= monsterRoot.Find("Content/TooltipUI") as RectTransform;
            monsterGamepadTooltipContent ??= monsterGamepadTooltipRoot?.Find("Text01") as RectTransform;
            monsterPhaseOneButton ??= monsterRoot.Find("Content/Charbutton01")?.GetComponent<Button>();
            monsterPhaseTwoButton ??= monsterRoot.Find("Content/Charbutton02")?.GetComponent<Button>();
            if (monsterPhaseOneButton != null)
                monsterPhaseOneColors ??= monsterPhaseOneButton.colors;
            if (monsterPhaseTwoButton != null)
                monsterPhaseTwoColors ??= monsterPhaseTwoButton.colors;
        }
    }

    private Button FindTabButton(string tabName)
    {
        Transform tab = transform.Find("Buttons/" + tabName);
        return tab != null ? tab.GetComponent<Button>() : null;
    }

    private void BindButtons()
    {
        BindButton(skillTabButton, ShowSkillTab);
        BindButton(fragmentTabButton, ShowFragmentTab);
        BindButton(relicTabButton, ShowRelicTab);
        BindButton(compoundTabButton, ShowCompoundTab);
        BindButton(monsterTabButton, ShowMonsterTab);
    }

    private static void BindButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null) return;
        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
    }

    private void CacheButtonColors()
    {
        foreach (Button button in GetTabButtons())
            if (button != null && !originalButtonColors.ContainsKey(button))
                originalButtonColors.Add(button, button.colors);
    }

    private IEnumerable<Button> GetTabButtons()
    {
        yield return skillTabButton;
        yield return fragmentTabButton;
        yield return relicTabButton;
        yield return compoundTabButton;
        yield return monsterTabButton;
    }

    private void MoveTab(int direction)
    {
        Button[] tabs = GetTabButtons().ToArray();
        int index = (int)currentTab;
        for (int i = 1; i < tabs.Length; i++)
        {
            index = (index + direction + tabs.Length) % tabs.Length;
            Button tab = tabs[index];
            if (tab == null || !GamepadNavigationScope.IsUsable(tab.gameObject)) continue;
            tab.onClick.Invoke();
            return;
        }
    }

    private void ShowTab(RecordTab tab)
    {
        ResolveReferences();
        currentTab = tab;
        GamepadSelectedCategory = null;
        RefreshSelectedButton();
        bool showMemory = tab == RecordTab.Skill && memoryRoot != null;
        bool showFragment = tab == RecordTab.Fragment && fragmentRoot != null;
        bool showMonster = tab == RecordTab.Monster && monsterRoot != null;
        SetRecordContent(showMemory, showFragment, showMonster);
        ClearSlots();
        if (infoPanel != null) infoPanel.SetActive(tab != RecordTab.Monster);
        ClearGeneratedButtons(createdMemoryCharacterButtons);
        ClearGeneratedButtons(createdFragmentCategoryButtons);
        ClearGeneratedButtons(createdMonsterButtons);
        ClearMonsterPreview();
        ClearMonsterPhaseButtons();
        if (!showMemory && !showFragment && !showMonster && recordGridContent == null)
        {
            Debug.LogWarning("[RecordPanelUI] Scroll View/Viewport/Content를 찾을 수 없습니다.", this);
            return;
        }

        DataManager data = DataManager.Instance != null
            ? DataManager.Instance
            : FindFirstObjectByType<DataManager>(FindObjectsInactive.Include);
        if (data == null)
        {
            Debug.LogWarning("[RecordPanelUI] DataManager를 찾을 수 없습니다.", this);
            return;
        }

        if (showMonster)
        {
            BuildMonsterButtons(data);
            RefreshRecordNumber(data, tab);
            return;
        }

        if (iconSlotPrefab == null && recordGridContent != null)
            iconSlotPrefab = CreateRuntimeIconTemplate();
        if (iconSlotPrefab == null) return;

        if (showMemory)
        {
            BuildMemoryCharacterButtons(data);
            RefreshRecordNumber(data, tab);
            return;
        }

        if (showFragment)
        {
            BuildFragmentCategoryButtons(data);
            RefreshRecordNumber(data, tab);
            return;
        }

        switch (tab)
        {
            case RecordTab.Skill:
                if (data.SkillDatabase != null)
                    foreach (SkillMasterData skill in data.SkillDatabase.GetAll()
                        .Where(x => x != null && x.Category != Category.Move)
                        .OrderBy(x => GetRecordRarityOrder(SkillRarityUtility.GetCanonicalName(x.Rarity)))
                        .ThenBy(x => x.SkillId, StringComparer.OrdinalIgnoreCase))
                    {
                        AddMemorySlot(data, recordGridContent, skill);
                    }
                break;
            case RecordTab.Fragment:
                if (data.RuneDatabase != null)
                    foreach (RuneData rune in GetSortedRecordRunes(data.RuneDatabase))
                        AddRuneSlot(data, rune, recordGridContent);
                break;
            case RecordTab.Relic:
                if (data.RelicDatabase != null)
                    foreach (RelicData relic in data.RelicDatabase.GetAll().Where(x => x != null).OrderBy(x => GetRecordRarityOrder(x.Rarity))
                        .ThenBy(x => x.FragmentId, StringComparer.OrdinalIgnoreCase))
                    {
                        Sprite icon = null;
                        if (data.RelicIconDatabase != null) data.RelicIconDatabase.TryGetIcon(relic.FragmentId, out icon);
                        bool discovered = debugRevealAll || RecordDiscoveryService.IsRelicDiscovered(data, relic.FragmentId);
                        RecordIconSlotUI slot = AddSlot(icon, RecordDisplayNameResolver.RelicName(relic), discovered, relic.Rarity);
                        if (discovered && slot != null)
                            relicsBySlot[slot] = (relic, icon);
                    }
                break;
            case RecordTab.Compound:
                if (data.CompoundDatabase != null)
                    foreach (CompoundData compound in data.CompoundDatabase.GetAll().Where(x => x != null).OrderBy(x => GetRecordRarityOrder(x.Rarity))
                        .ThenBy(x => x.CompoundId, StringComparer.OrdinalIgnoreCase))
                    {
                        Sprite icon = null;
                        if (data.RelicIconDatabase != null)
                        {
                            data.RelicIconDatabase.TryGetIcon(compound.CompoundId, out icon);
                            if (icon == null && compound.CompoundId.StartsWith("Compound_", StringComparison.OrdinalIgnoreCase))
                                data.RelicIconDatabase.TryGetIcon("Relic_A_" + compound.CompoundId.Substring("Compound_".Length), out icon);
                        }
                        bool discovered = debugRevealAll || RecordDiscoveryService.IsCompoundDiscovered(data, compound.CompoundId);
                        RecordIconSlotUI slot = AddSlot(icon, GameDataLocalization.CompoundName(compound), discovered, compound.Rarity);
                        if (discovered && slot != null)
                            compoundsBySlot[slot] = (data, compound, icon);
                    }
                break;
            case RecordTab.Monster:
                if (data.MonsterDatabase != null)
                    foreach (MonsterMasterData monster in data.MonsterDatabase.GetAll().Values.Where(x => x != null)
                        .OrderBy(x => x.Name).ThenBy(x => x.MonsterId, StringComparer.OrdinalIgnoreCase))
                    {
                        Sprite icon = null;
                        data.MonsterIconDatabase?.TryGetIcon(monster.MonsterId, out icon);
                        bool discovered = debugRevealAll || RecordDiscoveryService.IsMonsterDiscovered(data, monster.MonsterId);
                        RecordIconSlotUI slot = AddSlot(icon, string.IsNullOrWhiteSpace(monster.Name) ? monster.MonsterId : monster.Name, discovered);
                        if (discovered && slot != null) monsterIdsBySlot[slot] = monster.MonsterId;
                    }
                break;
        }

        RefreshRecordNumber(data, tab);
        Canvas.ForceUpdateCanvases();
        ResetRecordScrollPosition();
    }

    private void ResetRecordScrollPosition() => ResetScrollPosition(recordScrollRect);

    private static void ResetScrollPosition(ScrollRect scroll)
    {
        if (scroll == null || scroll.content == null)
            return;

        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    public bool TryGetGamepadScrollEdge(ScrollRect scroll, RectTransform target, out float normalizedPosition)
    {
        normalizedPosition = 1f;
        if (!scroll.vertical) return false;

        IEnumerable<Component> entries;
        if (scroll == activeCategoryScroll)
            entries = GamepadCategories;
        else if (scroll == recordScrollRect && target.TryGetComponent<RecordIconSlotUI>(out _))
            entries = createdSlots;
        else
            return false;

        RectTransform viewport = scroll.viewport;
        float targetY = viewport.InverseTransformPoint(target.TransformPoint(target.rect.center)).y;
        bool hasEntryAbove = false;
        bool hasEntryBelow = false;
        foreach (var entry in entries)
        {
            if (entry == null || !entry.gameObject.activeInHierarchy || entry.transform is not RectTransform rect ||
                !rect.IsChildOf(scroll.content))
                continue;

            float entryY = viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).y;
            hasEntryAbove |= entryY > targetY + 1f;
            hasEntryBelow |= entryY < targetY - 1f;
            if (hasEntryAbove && hasEntryBelow) return false;
        }

        if (hasEntryAbove) normalizedPosition = 0f;
        return true;
    }

    private void SetRecordContent(bool showMemory, bool showFragment, bool showMonster)
    {
        if (activeCategoryScroll != null)
        {
            activeCategoryScroll.StopMovement();
            activeCategoryScroll.verticalScrollbar = null;
        }
        if (memoryRoot != null)
            memoryRoot.gameObject.SetActive(showMemory);
        if (fragmentRoot != null)
            fragmentRoot.gameObject.SetActive(showFragment);
        if (monsterRoot != null)
            monsterRoot.gameObject.SetActive(showMonster);
        if (recordGridContent != null)
            recordGridContent.gameObject.SetActive(!showMemory && !showFragment && !showMonster);
        activeCategoryScroll = showMemory ? memoryCategoryScroll :
            showFragment ? fragmentCategoryScroll : showMonster ? monsterCategoryScroll : null;
        if (activeCategoryScroll != null)
        {
            activeCategoryScroll.verticalScrollbar = categoryScrollbar;
            ResetScrollPosition(activeCategoryScroll);
        }

        if (recordScrollRect != null)
        {
            recordScrollRect.StopMovement();
            recordScrollRect.content = showMonster ? null : showMemory ? memoryScrollContent :
                showFragment ? fragmentScrollContent : recordGridContent;
            if (showMonster && recordScrollRect.verticalScrollbar != null)
                recordScrollRect.verticalScrollbar.gameObject.SetActive(false);
            ResetRecordScrollPosition();
        }
    }

    private static void ClearGeneratedButtons(List<Button> buttons)
    {
        foreach (Button button in buttons)
        {
            if (button == null)
                continue;

            button.gameObject.SetActive(false);
            Destroy(button.gameObject);
        }
        buttons.Clear();
    }

    private void BuildMemoryCharacterButtons(DataManager data)
    {
        if (memoryCharacterButtons == null || memoryCharacterButtonPrefab == null ||
            memoryPassiveSlots == null || memoryUltimateSlots == null ||
            memoryAbilitySlots == null || memoryCoreSlots == null)
        {
            Debug.LogWarning("[RecordPanelUI] Memory Layout 인스펙터 연결을 확인해 주세요.", this);
            return;
        }

        if (data.CharacterDatabase == null)
            return;

        CharacterMasterData initialCharacter = null;
        Button initialButton = null;
        foreach (CharacterMasterData character in GetNamedRecordCharacters(data.CharacterDatabase))
        {
            Button button = Instantiate(memoryCharacterButtonPrefab, memoryCharacterButtons, false);
            if (initialCharacter == null ||
                string.Equals(character.CharacterId, selectedMemoryCharacterId, StringComparison.OrdinalIgnoreCase))
            {
                initialCharacter = character;
                initialButton = button;
            }

            TMP_Text nameLabel = button.transform.Find("Name")?.GetComponent<TMP_Text>();
            if (nameLabel != null)
                nameLabel.text = GameDataLocalization.CharacterName(character);

            button.onClick.AddListener(() =>
            {
                if (currentTab != RecordTab.Skill)
                    return;

                ClearSlots();
                ShowCharacterMemory(data, character, button);
            });
            button.gameObject.SetActive(true);
            createdMemoryCharacterButtons.Add(button);
        }

        if (initialCharacter != null)
            ShowCharacterMemory(data, initialCharacter, initialButton);
        else
            RefreshListScrollBounds(memoryScrollContent);
    }

    private void RefreshGeneratedButtonColors(IEnumerable<Button> buttons, Button selectedButton, ColorBlock prefabColors)
    {
        GamepadSelectedCategory = selectedButton;
        foreach (Button button in buttons)
            ApplyRecordButtonColors(button, button == selectedButton, prefabColors);
    }

    private static void ApplyRecordButtonColors(Button button, bool selected, ColorBlock prefabColors)
    {
        if (button == null)
            return;

        ColorBlock colors = prefabColors;
        if (selected)
        {
            colors.normalColor = prefabColors.selectedColor;
            colors.highlightedColor = prefabColors.selectedColor;
        }
        else
        {
            colors.selectedColor = prefabColors.normalColor;
        }

        button.colors = colors;
        if (button.targetGraphic != null)
            button.targetGraphic.CrossFadeColor(
                (button.interactable ? colors.normalColor : colors.disabledColor) * colors.colorMultiplier, 0f, true, true);
    }

    private void ShowCharacterMemory(DataManager data, CharacterMasterData character, Button selectedButton)
    {
        selectedMemoryCharacterId = character.CharacterId;
        RefreshGeneratedButtonColors(createdMemoryCharacterButtons, selectedButton, memoryCharacterButtonPrefab.colors);
        SkillDatabase skills = data.SkillDatabase;
        if (skills == null)
        {
            RefreshListScrollBounds(memoryScrollContent);
            return;
        }

        AddConfiguredMemorySlots(data, memoryPassiveSlots, character.PassiveSkill1, character.PassiveSkill2);
        AddConfiguredMemorySlots(data, memoryUltimateSlots, character.UniqueSkill1, character.UniqueSkill2, character.UniqueSkill3);
        AddConfiguredMemorySlots(data, memoryAbilitySlots, character.CharacterSkill1, character.CharacterSkill2, character.CharacterSkill3);

        foreach (SkillMasterData skill in skills.GetAll()
            .Where(skill => skill != null && skill.Category == Category.Core &&
                string.Equals(skill.CharacterId?.Trim(), character.CharacterId?.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(skill => GetRecordRarityOrder(SkillRarityUtility.GetCanonicalName(skill.Rarity)))
            .ThenBy(skill => skill.SkillId, StringComparer.OrdinalIgnoreCase))
        {
            AddMemorySlot(data, memoryCoreSlots, skill);
        }

        RefreshListScrollBounds(memoryScrollContent, memoryPassiveSlots, memoryUltimateSlots,
            memoryAbilitySlots, memoryCoreSlots);
    }

    private void AddConfiguredMemorySlots(DataManager data, RectTransform parent, params string[] skillIds)
    {
        foreach (string skillId in skillIds)
        {
            if (!string.IsNullOrWhiteSpace(skillId) &&
                data.SkillDatabase.TryGet(skillId.Trim(), out SkillMasterData skill) &&
                skill != null)
            {
                AddMemorySlot(data, parent, skill);
            }
        }
    }

    private void AddMemorySlot(DataManager data, RectTransform parent, SkillMasterData skill)
    {
        Sprite icon = skill.Icon;
        if (icon == null)
            data.SkillIconDatabase?.TryGetIcon(skill.SkillId, out icon);

        bool discovered = debugRevealAll || RecordDiscoveryService.IsSkillDiscovered(data, skill.SkillId);
        RecordIconSlotUI slot = AddSlot(icon, RecordDisplayNameResolver.SkillName(skill), discovered,
            SkillRarityUtility.GetCanonicalName(skill.Rarity), parent: parent);
        if (discovered && slot != null)
            skillsBySlot[slot] = (data, skill, icon);
    }

    private static IEnumerable<CharacterMasterData> GetNamedRecordCharacters(CharacterDatabase characters)
    {
        if (characters == null)
            return Enumerable.Empty<CharacterMasterData>();

        return characters.GetAll().Values
            .Where(character => character != null && !string.IsNullOrWhiteSpace(character.Name))
            .OrderBy(character => character.CharacterId, StringComparer.OrdinalIgnoreCase);
    }

    private void BuildFragmentCategoryButtons(DataManager data)
    {
        if (fragmentCategoryButtons == null || fragmentExclusiveSlots == null ||
            fragmentSharedSlots == null || memoryCharacterButtonPrefab == null)
        {
            Debug.LogWarning("[RecordPanelUI] Fragment Layout 인스펙터 연결을 확인해 주세요.", this);
            return;
        }

        Button exclusiveButton = CreateFragmentCategoryButton(data, "전용파편", true);
        CreateFragmentCategoryButton(data, "공용파편", false);
        ShowFragmentCategory(data, true, exclusiveButton);
    }

    private Button CreateFragmentCategoryButton(DataManager data, string label, bool exclusive)
    {
        Button button = Instantiate(memoryCharacterButtonPrefab, fragmentCategoryButtons, false);
        TMP_Text nameLabel = button.transform.Find("Name")?.GetComponent<TMP_Text>();
        if (nameLabel != null)
            nameLabel.text = label;

        button.onClick.AddListener(() => ShowFragmentCategory(data, exclusive, button));
        button.gameObject.SetActive(true);
        createdFragmentCategoryButtons.Add(button);
        return button;
    }

    private void ShowFragmentCategory(DataManager data, bool exclusive, Button selectedButton)
    {
        if (currentTab != RecordTab.Fragment)
            return;

        ClearSlots();
        fragmentExclusiveSlots.gameObject.SetActive(exclusive);
        fragmentSharedSlots.gameObject.SetActive(!exclusive);
        RefreshGeneratedButtonColors(createdFragmentCategoryButtons, selectedButton, memoryCharacterButtonPrefab.colors);

        IEnumerable<RuneData> runes = data.RuneDatabase != null
            ? GetSortedRecordRunes(data.RuneDatabase)
            : Enumerable.Empty<RuneData>();
        if (exclusive)
        {
            var runesByCharacter = runes
                .Where(rune => !string.IsNullOrWhiteSpace(rune.TargetCharacterId))
                .ToLookup(rune => rune.TargetCharacterId.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (CharacterMasterData character in GetNamedRecordCharacters(data.CharacterDatabase))
            {
                foreach (RuneData rune in runesByCharacter[character.CharacterId.Trim()])
                    AddRuneSlot(data, rune, fragmentExclusiveSlots);
            }
        }
        else
        {
            foreach (RuneData rune in runes)
                if (string.Equals(rune.TargetCharacterId?.Trim(), "All", StringComparison.OrdinalIgnoreCase))
                    AddRuneSlot(data, rune, fragmentSharedSlots);
        }

        RefreshFragmentScrollBounds(exclusive ? fragmentExclusiveSlots : fragmentSharedSlots);
    }

    private static IEnumerable<RuneData> GetSortedRecordRunes(RuneDatabase runes)
    {
        return runes.GetAll()
            .Where(rune => rune != null)
            .OrderBy(rune => GetRecordRarityOrder(rune.Rarity))
            .ThenBy(rune => rune.RuneId, StringComparer.OrdinalIgnoreCase);
    }

    private void AddRuneSlot(DataManager data, RuneData rune, RectTransform parent)
    {
        Sprite icon = null;
        data.RuneIconDatabase?.TryGetIcon(rune.RuneId, out icon);
        bool discovered = debugRevealAll || RecordDiscoveryService.IsRuneDiscovered(data, rune.RuneId);
        RecordIconSlotUI slot = AddSlot(icon, RecordDisplayNameResolver.RuneName(rune), discovered, rune.Rarity, parent: parent);
        if (discovered && slot != null)
            runesBySlot[slot] = (data, rune, icon);
    }

    private void RefreshFragmentScrollBounds(RectTransform section)
    {
        if (fragmentScrollContent == null || !section.IsChildOf(fragmentScrollContent))
            return;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(section);
        float top = fragmentScrollContent.rect.yMax;
        float bottom = top;
        foreach (RecordIconSlotUI slot in createdSlots)
        {
            if (slot == null || !slot.gameObject.activeInHierarchy)
                continue;

            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(fragmentScrollContent, slot.transform);
            bottom = Mathf.Min(bottom, bounds.min.y);
        }

        float height = top - bottom;
        if (recordScrollRect != null)
        {
            RectTransform viewport = recordScrollRect.viewport != null
                ? recordScrollRect.viewport
                : (RectTransform)recordScrollRect.transform;
            Vector3 worldHeight = fragmentScrollContent.TransformVector(Vector3.up * height);
            float heightInViewport = Mathf.Abs(viewport.InverseTransformVector(worldHeight).y);
            if (heightInViewport > viewport.rect.height + 0.01f)
                height += Mathf.Max(0f, fragmentScrollBottomPadding);
        }

        SetListScrollHeight(fragmentScrollContent, height);
    }

    private void RefreshListScrollBounds(RectTransform scrollContent, params RectTransform[] sections)
    {
        if (scrollContent == null)
            return;

        Canvas.ForceUpdateCanvases();
        float top = scrollContent.rect.yMax;
        float bottom = top;
        foreach (RectTransform section in sections)
        {
            if (section == null || !section.IsChildOf(scrollContent))
                continue;

            LayoutRebuilder.ForceRebuildLayoutImmediate(section);
            Bounds sectionBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scrollContent, section);
            bottom = Mathf.Min(bottom, sectionBounds.min.y);
        }

        SetListScrollHeight(scrollContent, top - bottom);
    }

    private void SetListScrollHeight(RectTransform scrollContent, float height)
    {
        // Keep the same top edge and section offsets when the prefab uses a centered pivot.
        float top = scrollContent.rect.yMax;
        Vector3 topPosition = scrollContent.TransformPoint(Vector3.up * top);
        Vector3[] childPositions = new Vector3[scrollContent.childCount];
        for (int i = 0; i < childPositions.Length; i++)
            childPositions[i] = scrollContent.GetChild(i).localPosition - Vector3.up * top;

        Vector2 pivot = scrollContent.pivot;
        pivot.y = 1f;
        scrollContent.pivot = pivot;
        scrollContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        scrollContent.position = topPosition;
        for (int i = 0; i < childPositions.Length; i++)
            scrollContent.GetChild(i).localPosition = childPositions[i];

        ResetRecordScrollPosition();
    }

    private static IEnumerable<MonsterMasterData> GetRecordMonsters(MonsterDatabase monsters)
    {
        if (monsters == null)
            return Enumerable.Empty<MonsterMasterData>();

        return monsters.GetAll().Values
            .Where(monster => monster != null && !string.IsNullOrWhiteSpace(monster.MonsterId) &&
                !(monster.MonsterId.EndsWith("_2", StringComparison.Ordinal) &&
                  monsters.TryGet(monster.MonsterId.Substring(0, monster.MonsterId.Length - 2) + "_1", out _)))
            .OrderBy(monster => monster.MonsterId, StringComparer.OrdinalIgnoreCase);
    }

    private bool CanShowMonster(DataManager data, string monsterId)
    {
        return debugRevealAll || RecordDiscoveryService.IsMonsterDiscovered(data, monsterId);
    }

    private void BuildMonsterButtons(DataManager data)
    {
        ResolveMonsterActionTemplates();
        ResolveMonsterCharacteristicTemplates();
        if (monsterListContent == null || monsterPreviewImage == null || memoryCharacterButtonPrefab == null)
        {
            Debug.LogWarning("[RecordPanelUI] Monster Layout 인스펙터 연결을 확인해 주세요.", this);
            return;
        }

        monsterPreviewLayoutPosition ??= monsterPreviewImage.rectTransform.anchoredPosition;
        MonsterMasterData initialMonster = null;
        Button initialButton = null;
        foreach (MonsterMasterData monster in GetRecordMonsters(data.MonsterDatabase))
        {
            Button button = Instantiate(memoryCharacterButtonPrefab, monsterListContent, false);
            bool discovered = CanShowMonster(data, monster.MonsterId);
            string label = discovered ? GetRecordMonsterName(monster) : "???";
            SetMonsterButtonLabel(button, label);
            button.interactable = discovered;
            button.onClick.AddListener(() => SelectRecordMonster(data, monster, button));
            button.gameObject.SetActive(true);
            createdMonsterButtons.Add(button);

            if (discovered && initialMonster == null)
            {
                initialMonster = monster;
                initialButton = button;
            }
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(monsterListContent);
        Canvas.ForceUpdateCanvases();
        ResetScrollPosition(monsterCategoryScroll);

        if (initialMonster != null)
            SelectRecordMonster(data, initialMonster, initialButton);
        else
            SetMonsterUnknownVisible(createdMonsterButtons.Count > 0);
    }

    private static string GetRecordMonsterName(MonsterMasterData monster)
    {
        string fallback = string.IsNullOrWhiteSpace(monster.Name) ? monster.MonsterId : monster.Name;
        return GameDataLocalization.MonsterName(monster.MonsterId, fallback);
    }

    private static void SetMonsterButtonLabel(Button button, string label)
    {
        TMP_Text nameLabel = button.transform.Find("Name")?.GetComponent<TMP_Text>();
        if (nameLabel != null)
            nameLabel.text = label;
    }

    private void SelectRecordMonster(DataManager data, MonsterMasterData monster, Button selectedButton)
    {
        if (currentTab != RecordTab.Monster || !CanShowMonster(data, monster.MonsterId))
            return;

        RefreshGeneratedButtonColors(createdMonsterButtons, selectedButton, memoryCharacterButtonPrefab.colors);
        string monsterId = monster.MonsterId;
        string phaseTwoId = GetMonsterPhaseTwoId(monsterId);
        ClearMonsterPhaseButtons();
        if (phaseTwoId != null && data.MonsterDatabase.TryGet(phaseTwoId, out _) &&
            monsterPhaseOneButton != null && monsterPhaseTwoButton != null)
            BindMonsterPhaseButtons(data, monsterId, phaseTwoId);

        ShowMonsterPreview(data, monsterId);
    }

    private static string GetMonsterPhaseTwoId(string monsterId)
    {
        return monsterId.EndsWith("_1", StringComparison.Ordinal)
            ? monsterId.Substring(0, monsterId.Length - 2) + "_2"
            : null;
    }

    private void ClearMonsterPhaseButtons()
    {
        if (monsterPhaseOneButton != null)
        {
            if (showMonsterPhaseOne != null)
                monsterPhaseOneButton.onClick.RemoveListener(showMonsterPhaseOne);
            monsterPhaseOneButton.gameObject.SetActive(false);
        }
        if (monsterPhaseTwoButton != null)
        {
            if (showMonsterPhaseTwo != null)
                monsterPhaseTwoButton.onClick.RemoveListener(showMonsterPhaseTwo);
            monsterPhaseTwoButton.gameObject.SetActive(false);
        }
        showMonsterPhaseOne = null;
        showMonsterPhaseTwo = null;
    }

    private void BindMonsterPhaseButtons(DataManager data, string phaseOneId, string phaseTwoId)
    {
        showMonsterPhaseOne = () => SelectMonsterPhase(data, phaseOneId, false);
        showMonsterPhaseTwo = () => SelectMonsterPhase(data, phaseTwoId, true);
        monsterPhaseOneButton.onClick.AddListener(showMonsterPhaseOne);
        monsterPhaseTwoButton.onClick.AddListener(showMonsterPhaseTwo);
        monsterPhaseOneButton.interactable = true;
        monsterPhaseTwoButton.interactable = CanShowMonster(data, phaseTwoId);
        monsterPhaseOneButton.gameObject.SetActive(true);
        monsterPhaseTwoButton.gameObject.SetActive(true);
        RefreshMonsterPhaseButtonColors(false);
    }

    public TMP_Text MonsterPhasePreviousHint => monsterPhasePreviousHint;
    public TMP_Text MonsterPhaseNextHint => monsterPhaseNextHint;
    public bool CanCycleMonsterPhase => currentTab == RecordTab.Monster &&
        monsterPhaseOneButton != null && monsterPhaseOneButton.isActiveAndEnabled && monsterPhaseOneButton.IsInteractable() &&
        monsterPhaseTwoButton != null && monsterPhaseTwoButton.isActiveAndEnabled && monsterPhaseTwoButton.IsInteractable();

    public void CycleMonsterPhase()
    {
        if (!CanCycleMonsterPhase) return;

        // With two phases, both directions wrap to the other phase.
        var nextPhase = showingMonsterPhaseTwo ? monsterPhaseOneButton : monsterPhaseTwoButton;
        nextPhase.onClick.Invoke();
    }

    private void SelectMonsterPhase(DataManager data, string monsterId, bool phaseTwo)
    {
        if (currentTab != RecordTab.Monster || !CanShowMonster(data, monsterId))
            return;

        RefreshMonsterPhaseButtonColors(phaseTwo);
        ShowMonsterPreview(data, monsterId);
    }

    private void RefreshMonsterPhaseButtonColors(bool phaseTwo)
    {
        showingMonsterPhaseTwo = phaseTwo;
        ApplyRecordButtonColors(monsterPhaseOneButton, !phaseTwo, monsterPhaseOneColors.Value);
        ApplyRecordButtonColors(monsterPhaseTwoButton, phaseTwo, monsterPhaseTwoColors.Value);
    }

    private void ShowMonsterPreview(DataManager data, string monsterId)
    {
        ClearMonsterPreview();
        if (data.MonsterDatabase.TryGet(monsterId, out MonsterMasterData monster))
        {
            ShowMonsterOwnedItem(data, monster);
            RebuildMonsterActions(data.MonsterSkillDatabase, monster);
            RebuildMonsterCharacteristics(data, monster);
        }

        RefreshGamepadEffectTooltips();
        if (data.MonsterPrefabDatabase == null ||
            !data.MonsterPrefabDatabase.TryGetEntry(monsterId, out MonsterPrefabDatabase.Entry entry))
            return;

        // Pair entries can share a battle prefab but have different authored preview frames.
        Sprite[] frames = entry.idlePreviewSprites?.Where(sprite => sprite != null).ToArray() ?? Array.Empty<Sprite>();
        Sprite preview = frames.Length > 0 ? frames[0] : entry.prefab != null
            ? entry.prefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite
            : null;
        RectTransform previewRect = monsterPreviewImage.rectTransform;
        previewRect.sizeDelta = entry.previewSize;
        previewRect.anchoredPosition = monsterPreviewLayoutPosition.GetValueOrDefault() + entry.previewOffset;
        monsterPreviewImage.sprite = preview;
        monsterPreviewImage.preserveAspect = true;
        monsterPreviewImage.raycastTarget = false;
        monsterPreviewImage.enabled = preview != null;
        if (frames.Length > 1)
            monsterPreviewAnimation = StartCoroutine(AnimateMonsterPreview(frames, entry.previewFramesPerSecond));
    }

    private IEnumerator AnimateMonsterPreview(Sprite[] frames, float framesPerSecond)
    {
        var frameWait = new WaitForSecondsRealtime(1f / Mathf.Max(0.01f, framesPerSecond));
        int frame = 0;
        while (true)
        {
            yield return frameWait;
            frame = (frame + 1) % frames.Length;
            monsterPreviewImage.sprite = frames[frame];
        }
    }

    private void ClearMonsterPreview()
    {
        ClearEffectTooltips();
        SetMonsterUnknownVisible(false);
        monsterActionItems.DeactivateAll();
        monsterCharacteristicItems.DeactivateAll();
        monsterOwnedItem = null;
        if (monsterOwnedItemIcon != null)
        {
            if (hoveredTooltipTarget == monsterOwnedItemIcon.rectTransform)
                HideNameTooltip();
            monsterOwnedItemIcon.sprite = null;
            monsterOwnedItemIcon.enabled = false;
        }

        if (monsterPreviewAnimation != null)
        {
            StopCoroutine(monsterPreviewAnimation);
            monsterPreviewAnimation = null;
        }
        if (monsterPreviewImage != null)
        {
            monsterPreviewImage.sprite = null;
            monsterPreviewImage.enabled = false;
        }
    }

    private void SetMonsterUnknownVisible(bool visible)
    {
        if (monsterUnknownIndicators == null)
            return;

        foreach (GameObject indicator in monsterUnknownIndicators)
        {
            if (indicator != null)
                indicator.SetActive(visible);
        }
    }

    private void ShowMonsterOwnedItem(DataManager data, MonsterMasterData monster)
    {
        if (monsterOwnedItemIcon == null)
            return;

        string phaseTwoId = GetMonsterPhaseTwoId(monster.MonsterId);
        if (phaseTwoId != null && data.MonsterDatabase.TryGet(phaseTwoId, out MonsterMasterData phaseTwo))
            monster = phaseTwo;

        string itemId = monster.UniqueItemId?.Trim();
        if (string.IsNullOrEmpty(itemId) || itemId == "0")
            return;

        ItemData item = data.ItemDatabase?.Get(itemId);
        if (item == null || item.RewardStage > 0)
            return;

        if (data.ItemIconDatabase != null && data.ItemIconDatabase.TryGetIcon(itemId, out Sprite sprite))
        {
            monsterOwnedItem = item;
            monsterOwnedItemIcon.sprite = sprite;
            monsterOwnedItemIcon.enabled = true;
        }
    }

    private void ResolveMonsterActionTemplates()
    {
        if (monsterActionRoot == null || monsterActionTemplatesResolved)
            return;

        foreach (Transform child in monsterActionRoot)
        {
            if (!child.TryGetComponent(out MonsterInfoSkillItemUI example))
                continue;

            monsterActionItemPrefab ??= example;
            example.gameObject.SetActive(false);
        }

        monsterActionTemplatesResolved = true;
    }

    private void RebuildMonsterActions(MonsterSkillDatabase skills, MonsterMasterData monster)
    {
        if (monsterActionRoot == null || monsterActionItemPrefab == null || skills == null)
            return;

        List<MonsterSkillData> actions = new();
        foreach (string actionId in monster.GetPossibleSkillIds())
        {
            MonsterSkillData action = skills.Get(actionId);
            if (action != null)
                actions.Add(action);
        }

        monsterActionItems.Prepare(actions.Count, () => Instantiate(monsterActionItemPrefab, monsterActionRoot, false));
        for (int i = 0; i < actions.Count; i++)
        {
            MonsterInfoSkillItemUI item = monsterActionItems[i];
            item.Bind(actions[i]);
            MonsterSkillEffectLinkTooltip link = item.GetComponentInChildren<MonsterSkillEffectLinkTooltip>(true);
            if (link != null)
            {
                link.UseRecordTooltip(monsterEffectTooltipPrefab != null ? this : null);
                link.CollectGamepadEffectLinks(gamepadEffectLinks);
            }
        }
    }

    private void ResolveMonsterCharacteristicTemplates()
    {
        if (monsterCharacteristicRoot == null || monsterCharacteristicTemplatesResolved)
            return;

        foreach (Transform child in monsterCharacteristicRoot)
        {
            if (!(child is RectTransform example) || example.Find("Icon") == null || example.Find("Desc") == null)
                continue;

            monsterCharacteristicItemPrefab ??= example;
            example.gameObject.SetActive(false);
        }

        monsterCharacteristicTemplatesResolved = true;
    }

    private void RebuildMonsterCharacteristics(DataManager data, MonsterMasterData monster)
    {
        if (monsterCharacteristicRoot == null || monsterCharacteristicItemPrefab == null || data.EffectDatabase == null)
            return;

        string innateEffectId = MonsterRuntimeData.GetInitialInnateTrait(monster.MonsterId).EffectId;
        List<EffectMasterData> effects = new(3);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string effectId in new[] { monster.Characteristic01, monster.Characteristic02, innateEffectId })
        {
            if (data.EffectDatabase.TryGet(effectId?.Trim(), out EffectMasterData effect) && seen.Add(effect.EffectId))
                effects.Add(effect);
        }

        monsterCharacteristicItems.Prepare(effects.Count,
            () => Instantiate(monsterCharacteristicItemPrefab, monsterCharacteristicRoot, false));
        for (int i = 0; i < effects.Count; i++)
        {
            RectTransform item = monsterCharacteristicItems[i];
            EffectMasterData effect = effects[i];
            Image icon = item.Find("Icon")?.GetComponent<Image>();
            if (icon != null)
            {
                Sprite sprite = null;
                data.StatusEffectIconDatabase?.TryGetIcon(effect.EffectId, out sprite);
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }

            TMP_Text description = item.Find("Desc")?.GetComponent<TMP_Text>();
            if (description != null)
            {
                LocalizedTMPText.ProtectDynamicOwnership(description);
                string name = SkillDescriptionFormatter.ColorEffectName(
                    MonsterInfoDataNameResolver.ResolveEffectName(effect, effect.EffectId), effect.EffectType);
                string effectDescription = RelicDescriptionFormatter.Format(GameDataLocalization.EffectTooltip(effect));
                description.richText = true;
                description.text = SkillDescriptionFormatter.FormatDisplayNumbers(
                    string.IsNullOrWhiteSpace(effectDescription) ? name : $"{name} : <color=#DDDDDD>{effectDescription}</color>");
                if (!description.TryGetComponent(out MonsterSkillEffectLinkTooltip link))
                    link = description.gameObject.AddComponent<MonsterSkillEffectLinkTooltip>();
                link.UseRecordTooltip(monsterEffectTooltipPrefab != null ? this : null);
                link.Bind(description);
                link.CollectGamepadEffectLinks(gamepadEffectLinks);
            }
        }
    }

    public bool CanShowMonsterEffectTooltip => isActiveAndEnabled &&
        (currentTab == RecordTab.Monster ||
         (IsInfoOpen &&
          ((currentTab == RecordTab.Compound && compoundInfoRoot != null && compoundInfoRoot.gameObject.activeInHierarchy) ||
           (currentTab == RecordTab.Relic && relicInfoRoot != null && relicInfoRoot.gameObject.activeInHierarchy) ||
           (currentTab == RecordTab.Fragment && fragmentInfoRoot != null && fragmentInfoRoot.gameObject.activeInHierarchy) ||
           (currentTab == RecordTab.Skill && skillInfoRoot != null && skillInfoRoot.gameObject.activeInHierarchy))));

    public bool HasGamepadEffectLinks => gamepadEffectLinks.Count > 0 && CanShowMonsterEffectTooltip &&
        (currentTab != RecordTab.Monster || monsterGamepadTooltipContent != null);

    public void ToggleGamepadEffectTooltips()
    {
        if (ShowingGamepadEffects)
        {
            HideGamepadEffectTooltips();
            return;
        }

        ShowingGamepadEffects = true;
        HideMonsterEffectTooltip(monsterEffectTooltipOwner);
        RefreshGamepadEffectTooltips();
    }

    public void HideGamepadEffectTooltips()
    {
        ShowingGamepadEffects = false;
        DeactivateGamepadEffectTooltips();
    }

    private void DeactivateGamepadEffectTooltips()
    {
        gamepadEffectTooltips.DeactivateAll();
        monsterGamepadEffectTooltips.DeactivateAll();
        if (monsterGamepadTooltipRoot != null)
            monsterGamepadTooltipRoot.gameObject.SetActive(false);
    }

    private void RefreshGamepadEffectTooltips()
    {
        if (!ShowingGamepadEffects || !HasGamepadEffectLinks)
        {
            DeactivateGamepadEffectTooltips();
            return;
        }

        bool isMonster = currentTab == RecordTab.Monster;
        var effects = new List<(string EffectId, GridEffectData Grid)>(gamepadEffectLinks.Count);
        var seen = isMonster || currentTab == RecordTab.Skill
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : null;
        Canvas.ForceUpdateCanvases();
        foreach (var link in gamepadEffectLinks)
        {
            if (link.Owner != null &&
                link.Owner.TryGetGamepadEffectLink(link.LinkIndex, requireVisible: !isMonster, out var effectId, out var gridData) &&
                (seen == null || seen.Add(effectId)))
                effects.Add((effectId, gridData));
        }

        if (effects.Count == 0)
        {
            DeactivateGamepadEffectTooltips();
            return;
        }

        if (isMonster)
            monsterGamepadTooltipRoot.gameObject.SetActive(true);

        var pool = isMonster ? monsterGamepadEffectTooltips : gamepadEffectTooltips;
        Transform parent = isMonster ? monsterGamepadTooltipContent : transform;
        pool.Prepare(effects.Count, () => CreateEffectTooltipItem(parent));
        for (int i = 0; i < effects.Count; i++)
            BindEffectTooltip(pool[i], effects[i].EffectId, effects[i].Grid);

        if (isMonster)
        {
            PositionMonsterGamepadEffects(effects.Count);
            return;
        }

        Canvas.ForceUpdateCanvases();
        if (infoPanel != null && infoPanel.transform is RectTransform infoRect)
            PositionGamepadEffectsUnderInfo(infoRect, effects.Count, new List<Rect>(effects.Count));
    }

    private void PositionMonsterGamepadEffects(int count)
    {
        const float spacing = 8f;
        Vector2 topCenter = new(0.5f, 1f);
        Vector2 bottomCenter = new(0.5f, 0f);
        float y = -spacing;

        for (int i = 0; i < count; i++)
        {
            var rect = (RectTransform)monsterGamepadEffectTooltips[i].transform;
            rect.anchorMin = rect.anchorMax = bottomCenter;
            rect.pivot = topCenter;
            rect.anchoredPosition = new Vector2(0f, y);
            y -= rect.rect.height + spacing;
        }
    }

    private void PositionGamepadEffectsUnderInfo(RectTransform infoRect, int count, List<Rect> placed)
    {
        Camera camera = GetEffectTooltipCamera(infoRect);
        infoRect.GetWorldCorners(monsterEffectTooltipCorners);
        Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(camera, monsterEffectTooltipCorners[0]);
        topLeft.y -= 8f;
        for (int i = 0; i < count; i++)
        {
            PositionEffectTooltip(gamepadEffectTooltips[i], topLeft, placed);
            if (placed.Count > 0)
                topLeft.y = placed[placed.Count - 1].yMin - 8f;
        }
    }

    private void ClearEffectTooltips()
    {
        HideMonsterEffectTooltip(monsterEffectTooltipOwner);
        DeactivateGamepadEffectTooltips();
        gamepadEffectLinks.Clear();
    }

    private UnitStatusEffectTooltipItemUI CreateEffectTooltipItem(Transform parent)
    {
        var item = Instantiate(monsterEffectTooltipPrefab, parent, false);
        foreach (Graphic graphic in item.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        return item;
    }

    private static void BindEffectTooltip(UnitStatusEffectTooltipItemUI item, string effectId, GridEffectData gridEffect)
    {
        if (gridEffect != null)
            item.SetGridEffect(gridEffect);
        else
            item.Set(new StatusEffectRuntimeData(effectId, 1), recordEffectTokensOnly: true);
        item.transform.SetAsLastSibling();
    }

    public bool ShowMonsterEffectTooltip(
        MonsterSkillEffectLinkTooltip owner, string effectId, GridEffectData gridEffect, Vector2 cursor)
    {
        if (!CanShowMonsterEffectTooltip || monsterEffectTooltipPrefab == null)
            return false;

        if (monsterEffectTooltip == null)
            monsterEffectTooltip = CreateEffectTooltipItem(transform);

        monsterEffectTooltipOwner = owner;
        BindEffectTooltip(monsterEffectTooltip, effectId, gridEffect);
        Canvas.ForceUpdateCanvases();
        UpdateMonsterEffectTooltipPosition(owner, cursor);
        return true;
    }

    public void HideMonsterEffectTooltip(MonsterSkillEffectLinkTooltip owner)
    {
        if (monsterEffectTooltipOwner != owner)
            return;

        monsterEffectTooltipOwner = null;
        if (monsterEffectTooltip != null)
            monsterEffectTooltip.gameObject.SetActive(false);
    }

    public void UpdateMonsterEffectTooltipPosition(MonsterSkillEffectLinkTooltip owner, Vector2 cursor)
    {
        if (monsterEffectTooltipOwner == owner && monsterEffectTooltip != null)
            PositionEffectTooltip(monsterEffectTooltip, cursor + new Vector2(12f, -8f));
    }

    private void PositionEffectTooltip(UnitStatusEffectTooltipItemUI item, Vector2 topLeft, List<Rect> placed = null)
    {
        if (item.transform is not RectTransform rect || rect.parent is not RectTransform parent)
            return;

        Camera camera = GetEffectTooltipCamera(rect);
        rect.GetWorldCorners(monsterEffectTooltipCorners);
        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, monsterEffectTooltipCorners[0]);
        Vector2 topRight = RectTransformUtility.WorldToScreenPoint(camera, monsterEffectTooltipCorners[2]);
        Vector2 size = topRight - bottomLeft;
        Rect screen = Rect.MinMaxRect(8f, 8f, Screen.width - 8f, Screen.height - 8f);
        topLeft = FitEffectTooltip(topLeft, size, screen, placed);
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, topLeft, camera, out Vector3 position))
            return;

        rect.position += position - monsterEffectTooltipCorners[1];
        placed?.Add(EffectTooltipBounds(topLeft, size));
    }

    private static Camera GetEffectTooltipCamera(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (canvas.worldCamera != null ? canvas.worldCamera : Camera.main)
            : null;
    }

    private static Vector2 FitEffectTooltip(Vector2 anchor, Vector2 size, Rect screen, List<Rect> placed)
    {
        float maxX = Mathf.Max(screen.xMin, screen.xMax - size.x);
        float minY = Mathf.Min(screen.yMax, screen.yMin + size.y);
        Vector2 Clamp(float x, float y) => new(Mathf.Clamp(x, screen.xMin, maxX), Mathf.Clamp(y, minY, screen.yMax));

        Vector2 best = Clamp(anchor.x, anchor.y);
        if (placed == null || !placed.Any(bounds => bounds.Overlaps(EffectTooltipBounds(best, size))))
            return best;

        const float gap = 8f;
        var xs = new List<float> { best.x, screen.xMin, maxX };
        var ys = new List<float> { best.y, minY, screen.yMax };
        foreach (Rect bounds in placed)
        {
            xs.Add(bounds.xMin - size.x - gap);
            xs.Add(bounds.xMax + gap);
            ys.Add(bounds.yMin - gap);
            ys.Add(bounds.yMax + size.y + gap);
        }

        float bestDistance = float.PositiveInfinity;
        foreach (float y in ys)
            foreach (float x in xs)
            {
                Vector2 candidate = Clamp(x, y);
                Rect bounds = EffectTooltipBounds(candidate, size);
                if (placed.Any(other => other.Overlaps(bounds))) continue;

                float distance = (candidate - anchor).sqrMagnitude;
                if (candidate.y > anchor.y) distance += screen.height * screen.height;
                if (distance >= bestDistance) continue;

                best = candidate;
                bestDistance = distance;
            }

        return best;
    }

    private static Rect EffectTooltipBounds(Vector2 topLeft, Vector2 size) =>
        new(topLeft.x, topLeft.y - size.y, size.x, size.y);


    private void RefreshRecordNumber(DataManager data, RecordTab tab)
    {
        if (skillNumberText == null || data == null)
            return;

        int total = 0;
        int discovered = 0;

        switch (tab)
        {
            case RecordTab.Skill:
                if (data.SkillDatabase != null)
                    foreach (SkillMasterData skill in data.SkillDatabase.GetAll())
                    {
                        if (skill == null || skill.Category == Category.Move)
                            continue;
                        total++;
                        if (RecordDiscoveryService.IsSkillDiscovered(data, skill.SkillId)) discovered++;
                    }
                break;
            case RecordTab.Fragment:
                if (data.RuneDatabase != null)
                    foreach (RuneData rune in data.RuneDatabase.GetAll())
                    {
                        if (rune == null) continue;
                        total++;
                        if (RecordDiscoveryService.IsRuneDiscovered(data, rune.RuneId)) discovered++;
                    }
                break;
            case RecordTab.Relic:
                if (data.RelicDatabase != null)
                    foreach (RelicData relic in data.RelicDatabase.GetAll())
                    {
                        if (relic == null) continue;
                        total++;
                        if (RecordDiscoveryService.IsRelicDiscovered(data, relic.FragmentId)) discovered++;
                    }
                break;
            case RecordTab.Compound:
                if (data.CompoundDatabase != null)
                    foreach (CompoundData compound in data.CompoundDatabase.GetAll())
                    {
                        if (compound == null) continue;
                        total++;
                        if (RecordDiscoveryService.IsCompoundDiscovered(data, compound.CompoundId)) discovered++;
                    }
                break;
            case RecordTab.Monster:
                if (data.MonsterDatabase != null)
                    foreach (MonsterMasterData monster in monsterRoot != null
                        ? GetRecordMonsters(data.MonsterDatabase)
                        : data.MonsterDatabase.GetAll().Values)
                    {
                        if (monster == null) continue;
                        total++;
                        if (RecordDiscoveryService.IsMonsterDiscovered(data, monster.MonsterId)) discovered++;
                    }
                break;
        }

        skillNumberText.text = $"{discovered}/{total}";
    }

    private void RefreshSelectedButton()
    {
        Button[] buttons = { skillTabButton, fragmentTabButton, relicTabButton, compoundTabButton, monsterTabButton };
        int selectedIndex = (int)currentTab;
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null) continue;
            if (!originalButtonColors.TryGetValue(button, out ColorBlock original))
            {
                original = button.colors;
                originalButtonColors[button] = original;
            }
            bool selected = i == selectedIndex;
            ColorBlock colors = original;
            if (selected)
            {
                colors.normalColor = original.selectedColor;
                colors.highlightedColor = original.selectedColor;
            }
            else
                colors.selectedColor = original.normalColor;
            button.colors = colors;
            if (button.targetGraphic != null)
                button.targetGraphic.CrossFadeColor((selected ? original.selectedColor : original.normalColor) * colors.colorMultiplier, 0f, true, true);
            ButtonAnimationCoroutine animation = button.GetComponent<ButtonAnimationCoroutine>();
            if (animation == null) animation = button.GetComponentInChildren<ButtonAnimationCoroutine>(true);
            if (animation != null) animation.ForceSetClickedState(selected, false);
        }
    }

    private void ResolveSkillInfoReferences()
    {
        if (infoPanel == null)
            return;

        if (skillInfoRoot == null)
            skillInfoRoot = infoPanel.transform.Find("Skill") as RectTransform;
        if (skillInfoRoot == null || skillInfoEntryBacks != null)
            return;

        skillInfoIcon = skillInfoRoot.Find("Icon")?.GetComponent<Image>();
        skillInfoName = skillInfoRoot.Find("Name")?.GetComponent<TMP_Text>();
        skillInfoDetail = skillInfoRoot.Find("Detail")?.GetComponent<TMP_Text>();
        skillInfoFastBadge = skillInfoRoot.Find("Name/Type") as RectTransform;
        skillInfoFastLabel = skillInfoFastBadge?.Find("Type_text")?.GetComponent<TMP_Text>();
        if (skillInfoName != null)
            skillInfoNameMargin = skillInfoName.margin;
        skillInfoRange = skillInfoRoot.Find("Range")?.GetComponent<Image>();
        skillInfoResourceIcon = skillInfoRoot.Find("Resources/Icon")?.GetComponent<Image>();
        skillInfoResourceValue = skillInfoRoot.Find("Resources/Value")?.GetComponent<TMP_Text>();
        skillInfoContinuation = skillInfoRoot.Find("Resources/Continuation")?.gameObject;
        if (skillInfoHpIcon == null && skillInfoResourceIcon != null)
            skillInfoHpIcon = skillInfoResourceIcon.sprite;

        Transform entrySlot = skillInfoRoot.Find("Entry_Slot");
        skillInfoEntryBacks = new GameObject[3];
        for (int i = 0; i < skillInfoEntryBacks.Length; i++)
            skillInfoEntryBacks[i] = entrySlot?.Find($"Entry{i + 1:00}/Back")?.gameObject;

        skillInfoEntryText = skillInfoRoot.Find("Entry_Text")?.GetComponent<TMP_Text>();
        if (skillInfoEntryText == null)
            return;

        skillInfoEntryText.raycastTarget = false;
        skillInfoEntryText.gameObject.SetActive(false);
        if (entrySlot == null)
            return;

        if (!entrySlot.TryGetComponent(out Image entryHoverImage))
        {
            entryHoverImage = entrySlot.gameObject.AddComponent<Image>();
            entryHoverImage.color = Color.clear;
        }
        BindRecordIconHover(entryHoverImage, HandleSkillEntryHover);
    }

    private void BindSkillInfo(DataManager data, SkillMasterData skill, Sprite icon, string displayName)
    {
        SetInfoPanelIcon(skillInfoIcon, icon);
        BindSkillInfoName(displayName, skill.IsFastSkill == 1);

        string description = SkillDescriptionFormatter.Format(GameDataLocalization.SkillDetailsTemplate(skill), skill);
        SetInfoPanelEffectDescription(skillInfoDetail, description);

        Sprite range = null;
        if (!string.IsNullOrWhiteSpace(skill.RangeId))
            data.SkillRangeIconDatabase?.TryGetIcon(skill.RangeId.Trim(), out range);
        SetInfoPanelIcon(skillInfoRange, range);

        bool passive = skill.Category == Category.Passive;
        Sprite resourceIcon = skill.ReferenceResource switch
        {
            ReferenceResource.HP => skillInfoHpIcon,
            ReferenceResource.UniqueResource => skillInfoKarmaIcon,
            _ => skillInfoManaIcon
        };
        SetInfoPanelIcon(skillInfoResourceIcon, passive ? null : resourceIcon);
        if (skillInfoContinuation != null)
            skillInfoContinuation.SetActive(passive);
        if (skillInfoResourceValue != null)
        {
            skillInfoResourceValue.gameObject.SetActive(!passive);
            if (!passive)
                SetInfoPanelName(skillInfoResourceValue, SkillDescriptionFormatter.GetResourceCostDisplayText(skill));
        }

        skillInfoOccupiedEntries = Mathf.Clamp(skill.Entry, 0, skillInfoEntryBacks.Length);
        HandleSkillEntryHover(false);
        for (int i = 0; i < skillInfoEntryBacks.Length; i++)
        {
            if (skillInfoEntryBacks[i] != null)
                skillInfoEntryBacks[i].SetActive(i < skillInfoOccupiedEntries);
        }
    }

    private void HandleSkillEntryHover(bool entered)
    {
        if (skillInfoEntryText == null)
            return;

        bool show = entered && skillInfoOccupiedEntries > 0 && skillInfoRoot.gameObject.activeInHierarchy;
        skillInfoEntryText.gameObject.SetActive(show);
        if (show)
            SetInfoPanelName(skillInfoEntryText, $"{skillInfoOccupiedEntries}칸");
    }

    private void BindSkillInfoName(string displayName, bool isFast)
    {
        bool showBadge = isFast && skillInfoName != null && skillInfoFastLabel != null;
        if (skillInfoFastBadge != null)
            skillInfoFastBadge.gameObject.SetActive(showBadge);

        if (skillInfoName == null)
            return;

        Vector4 margin = skillInfoNameMargin;
        if (showBadge)
            margin.z += skillInfoFastBadge.rect.width + SkillFastBadgeGap;
        skillInfoName.margin = margin;

        LocaleTMPFontGuard.Prepare(skillInfoName);
        SetInfoPanelName(skillInfoName, displayName);
        if (!showBadge)
            return;

        LocaleTMPFontGuard.Prepare(skillInfoFastLabel);
        SetInfoPanelName(skillInfoFastLabel, GameLocalization.Get("ui.record.fast_skill"));

        Vector3 position = skillInfoFastBadge.localPosition;
        position.x = skillInfoName.textBounds.max.x + SkillFastBadgeGap
            + skillInfoFastBadge.rect.width * skillInfoFastBadge.pivot.x;
        skillInfoFastBadge.localPosition = position;
    }
    private void ResolveFragmentInfoReferences()
    {
        if (infoPanel == null)
            return;

        if (fragmentInfoRoot == null)
            fragmentInfoRoot = infoPanel.transform.Find("Fragment") as RectTransform;
        if (fragmentInfoRoot == null)
            return;

        if (fragmentInfoIcon == null)
            fragmentInfoIcon = fragmentInfoRoot.Find("Icon")?.GetComponent<Image>();
        if (fragmentInfoName == null)
            fragmentInfoName = fragmentInfoRoot.Find("Name")?.GetComponent<TMP_Text>();
        if (fragmentInfoDetail == null)
            fragmentInfoDetail = fragmentInfoRoot.Find("Detail")?.GetComponent<TMP_Text>();
        if (fragmentInfoLore == null)
            fragmentInfoLore = fragmentInfoRoot.Find("Lore")?.GetComponent<TMP_Text>();
        if (fragmentInfoExclusive == null)
            fragmentInfoExclusive = fragmentInfoRoot.Find("Exclusive")?.GetComponent<TMP_Text>();
    }

    private void BindFragmentInfo(DataManager data, RuneData rune, Sprite icon, string displayName)
    {
        SetInfoPanelIcon(fragmentInfoIcon, icon);
        SetInfoPanelName(fragmentInfoName, displayName);
        SetInfoPanelName(fragmentInfoLore, rune.Lore ?? string.Empty);

        string ownerId = rune.TargetCharacterId?.Trim() ?? string.Empty;
        string ownerName = ownerId;
        if (string.Equals(ownerId, "All", StringComparison.OrdinalIgnoreCase))
            ownerName = "공용";
        else if (ownerId.Length > 0 && data.CharacterDatabase != null &&
            data.CharacterDatabase.TryGet(ownerId, out CharacterMasterData character))
            ownerName = GameDataLocalization.CharacterName(character);
        SetInfoPanelName(fragmentInfoExclusive, string.IsNullOrWhiteSpace(ownerName) ? string.Empty : $"- {ownerName} -");

        string description = GameDataLocalization.RuneEffectDescription(rune);
        SetInfoPanelEffectDescription(fragmentInfoDetail, description);
    }

    private void ResolveCompoundInfoReferences()
    {
        if (infoPanel == null)
            return;

        compoundInfoRoot ??= infoPanel.transform.Find("Compound") as RectTransform;
        if (compoundInfoRoot == null || compoundMaterialIcons != null)
            return;

        compoundInfoIcon ??= compoundInfoRoot.Find("Icon")?.GetComponent<Image>();
        compoundInfoName = compoundInfoRoot.Find("Name")?.GetComponent<TMP_Text>() ?? compoundInfoName;
        compoundInfoDetail ??= compoundInfoRoot.Find("Detail")?.GetComponent<TMP_Text>();
        LocalizedTMPText.ProtectDynamicOwnership(compoundInfoName);
        LocalizedTMPText.ProtectDynamicOwnership(compoundInfoDetail);

        compoundMaterialIcons = new Image[3];
        Transform materials = compoundInfoRoot.Find("Materials");
        for (int i = 0; i < compoundMaterialIcons.Length; i++)
        {
            Image icon = materials?.Find($"Icon{i + 1:00}")?.GetComponent<Image>();
            compoundMaterialIcons[i] = icon;
            if (icon != null)
            {
                int materialIndex = i;
                BindRecordIconHover(icon, entered => HandleCompoundMaterialHover(materialIndex, entered));
            }
        }
    }

    private void BindCompoundInfo(DataManager data, CompoundData compound, Sprite icon, string displayName)
    {
        SetInfoPanelIcon(compoundInfoIcon, icon);
        SetInfoPanelName(compoundInfoName, displayName);
        if (compoundInfoDetail != null)
        {
            SetInfoPanelEffectDescription(compoundInfoDetail, GameDataLocalization.CompoundEffectDescription(compound));
        }

        string[] materialIds = { compound.MaterialId1, compound.MaterialId2, compound.MaterialId3 };
        for (int i = 0; i < materialIds.Length; i++)
        {
            string itemId = materialIds[i]?.Trim();
            ItemData item = string.IsNullOrEmpty(itemId) ? null : data?.ItemDatabase?.Get(itemId);
            Sprite sprite = null;
            if (item != null)
                data.ItemIconDatabase?.TryGetIcon(itemId, out sprite);

            compoundMaterialItems[i] = item;
            SetInfoPanelIcon(compoundMaterialIcons[i], sprite);
        }
    }

    private static void SetInfoPanelName(TMP_Text title, string displayName)
    {
        if (title == null)
            return;

        LocalizedTMPText.ProtectDynamicOwnership(title);
        title.text = displayName;
        title.ForceMeshUpdate();
    }

    private void SetInfoPanelEffectDescription(TMP_Text detail, string description)
    {
        if (detail == null)
            return;

        LocalizedTMPText.ProtectDynamicOwnership(detail);
        if (detail.TryGetComponent(out SkillEffectInlineIconRenderer inlineIcons))
            inlineIcons.enabled = false;
        detail.richText = true;
        detail.text = MonsterInfoSkillItemUI.FormatDetailForEffectHover(description);

        if (!detail.TryGetComponent(out MonsterSkillEffectLinkTooltip link))
            link = detail.gameObject.AddComponent<MonsterSkillEffectLinkTooltip>();
        link.ClearHover();
        link.UseRecordTooltip(monsterEffectTooltipPrefab != null ? this : null);
        link.Bind(detail);
        link.CollectGamepadEffectLinks(gamepadEffectLinks);
    }

    private static void SetInfoPanelIcon(Image image, Sprite sprite)
    {
        if (image == null)
            return;

        image.sprite = sprite;
        image.enabled = sprite != null;
        image.preserveAspect = true;
    }

    private static RelicHoverRelay BindRecordIconHover(Image image, Action<bool> callback)
    {
        image.raycastTarget = true;
        if (!image.TryGetComponent(out RelicHoverRelay hover))
            hover = image.gameObject.AddComponent<RelicHoverRelay>();
        hover.SetHoverCallback(callback);
        return hover;
    }

    private void HandleCompoundMaterialHover(int index, bool entered)
    {
        Image icon = compoundMaterialIcons[index];
        if (icon == null)
            return;

        RectTransform target = icon.rectTransform;
        if (!entered)
        {
            if (hoveredTooltipTarget == target)
                HideNameTooltip();
            return;
        }

        ItemData item = compoundMaterialItems[index];
        if (IsInfoOpen && icon.isActiveAndEnabled && item != null)
            ShowNameTooltip(target, RecordDisplayNameResolver.ItemName(item), infoPanel.transform);
    }

    private void BindMonsterInfo(string monsterId)
    {
        DataManager data = DataManager.Instance;
        if (infoPanel == null || data == null || !data.MonsterDatabase.TryGet(monsterId, out MonsterMasterData monster)) return;
        TMP_Text text = infoPanel.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        IEnumerable<MonsterPatternInfoData> patterns = data.MonsterPatternInfoDatabase.GetByMonsterId(monsterId);
        string patternText = string.Join("\n\n", patterns.Select(p => $"[{p.Order}] {p.SkillInfo}\n{p.Description}"));
        text.text = $"{monster.Name}\n\n{patternText}";
    }

    private void HideNameTooltip()
    {
        hoveredTooltipTarget = null;
        if (nameTooltip == null)
            return;

        nameTooltip.gameObject.SetActive(false);
        if (nameTooltipOriginalParent != null && nameTooltip.parent != nameTooltipOriginalParent)
            nameTooltip.SetParent(nameTooltipOriginalParent, false);
    }

    private void HandleSlotHover(RecordIconSlotUI slot, bool entered)
    {
        if (slot == null)
            return;

        RectTransform target = slot.transform as RectTransform;
        if (!entered)
        {
            if (hoveredTooltipTarget == target) HideNameTooltip();
            return;
        }

        ShowNameTooltip(target, slot.DisplayName);
    }

    private void HandleMonsterOwnedItemHover(bool entered)
    {
        if (monsterOwnedItemIcon == null)
            return;

        RectTransform target = monsterOwnedItemIcon.rectTransform;
        if (!entered)
        {
            if (hoveredTooltipTarget == target) HideNameTooltip();
            return;
        }

        if (currentTab == RecordTab.Monster && monsterOwnedItem != null && monsterOwnedItemIcon.isActiveAndEnabled)
        {
            Transform tooltipParent = defaultRecordViewport != null && nameTooltipOriginalParent == defaultRecordViewport
                ? defaultRecordViewport.parent
                : null;
            ShowNameTooltip(target, RecordDisplayNameResolver.ItemName(monsterOwnedItem), tooltipParent);
        }
    }

    private void ShowNameTooltip(RectTransform target, string displayName, Transform tooltipParent = null)
    {
        if (target == null)
            return;

        ResolveReferences();
        if (nameTooltip == null) return;
        hoveredTooltipTarget = target;

        Transform parent = tooltipParent != null ? tooltipParent : nameTooltipOriginalParent;
        if (parent != null && nameTooltip.parent != parent)
            nameTooltip.SetParent(parent, false);

        // 툴팁의 이미지와 텍스트가 슬롯의 포인터 이벤트를 가로채지 않게 합니다.
        foreach (Graphic graphic in nameTooltip.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        nameTooltip.gameObject.SetActive(true);
        // Apply after activation as well, so no OnEnable writer can replace it.
        if (nameTooltipText != null) nameTooltipText.text = displayName;
        nameTooltip.SetAsLastSibling();
        PositionNameTooltip(target);
    }

    private void LateUpdate()
    {
        if (nameTooltip == null || !nameTooltip.gameObject.activeSelf)
            return;

        if (hoveredTooltipTarget == null || !hoveredTooltipTarget.gameObject.activeInHierarchy)
            HideNameTooltip();
        else
            PositionNameTooltip(hoveredTooltipTarget);
    }

    private void PositionNameTooltip(RectTransform target)
    {
        RectTransform parent = nameTooltip.parent as RectTransform;
        if (parent == null) return;
        Canvas canvas = nameTooltip.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        target.GetWorldCorners(nameTooltipCorners);
        Vector3 bottomCenter = (nameTooltipCorners[0] + nameTooltipCorners[3]) * 0.5f;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, bottomCenter);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, camera, out Vector2 localPoint)) return;
        nameTooltip.pivot = new Vector2(0.5f, 1f);
        nameTooltip.position = parent.TransformPoint(localPoint + Vector2.down * tooltipOffset);
    }

    private void ClearSlots()
    {
        ClearInfoSelection();
        monsterIdsBySlot.Clear();
        compoundsBySlot.Clear();
        relicsBySlot.Clear();
        runesBySlot.Clear();
        skillsBySlot.Clear();
        HideNameTooltip();
        foreach (RecordIconSlotUI slot in createdSlots)
        {
            if (slot == null)
                continue;

            slot.gameObject.SetActive(false);
            Destroy(slot.gameObject);
        }
        createdSlots.Clear();
    }

    private RecordIconSlotUI AddSlot(Sprite icon, string displayName, bool discovered, string rarity = null, Color? backColor = null, Transform parent = null)
    {
        RecordIconSlotUI slot = Instantiate(iconSlotPrefab, parent != null ? parent : recordGridContent, false);
        slot.gameObject.SetActive(true);
        string slotDisplayName = discovered
            ? displayName
            : GameLocalization.Get(LocalizationKeys.Record.Undiscovered);
        slot.Initialize(discovered ? icon : null, slotDisplayName, (selected, _) => SelectInfoSlot(selected), discovered, HandleSlotHover);
        if (backColor.HasValue)
            slot.SetBackColor(backColor.Value);
        else if (!string.IsNullOrWhiteSpace(rarity))
            slot.SetBackColor(GetRarityDisplayColor(rarity));
        createdSlots.Add(slot);
        return slot;
    }

    private RecordIconSlotUI CreateRuntimeIconTemplate()
    {
        GameObject root = new GameObject("RecordIconSlot_Template", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(recordGridContent, false);
        root.GetComponent<RectTransform>().sizeDelta = new Vector2(90f, 90f);
        Image background = root.GetComponent<Image>();
        background.color = new Color(0.22f, 0.25f, 0.3f, 0.5f);
        GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(root.transform, false);
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.1f, 0.1f);
        rect.anchorMax = new Vector2(0.9f, 0.9f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        icon.GetComponent<Image>().raycastTarget = false;
        runtimeIconSlotTemplate = root.AddComponent<RecordIconSlotUI>();
        root.SetActive(false);
        return runtimeIconSlotTemplate;
    }

    private static int GetRecordRarityOrder(string rarity)
    {
        if (string.Equals(rarity, "Common", StringComparison.OrdinalIgnoreCase)) return 0;
        if (string.Equals(rarity, "Rare", StringComparison.OrdinalIgnoreCase)) return 1;
        if (string.Equals(rarity, "Epic", StringComparison.OrdinalIgnoreCase)) return 2;
        if (string.Equals(rarity, "Unique", StringComparison.OrdinalIgnoreCase)) return 3;
        if (string.Equals(rarity, "Exclusive", StringComparison.OrdinalIgnoreCase)) return 4;
        return 5;
    }

    private void CacheRarityPalette()
    {
        cachedCommonRarityColor = commonRarityColor;
        cachedRareRarityColor = rareRarityColor;
        cachedEpicRarityColor = epicRarityColor;
        cachedUniqueRarityColor = uniqueRarityColor;
        cachedExclusiveRarityColor = exclusiveRarityColor;
        hasCachedRarityPalette = true;
    }

    // 여러 전투/로비 UI에서 사용하는 기존 공용 API입니다.
    public static bool TryGetCachedRarityDisplayColor(string rarity, out Color color)
    {
        color = Color.white;
        if (!hasCachedRarityPalette) return false;
        if (string.Equals(rarity, "Exclusive", StringComparison.OrdinalIgnoreCase)) color = cachedExclusiveRarityColor;
        else if (string.Equals(rarity, "Rare", StringComparison.OrdinalIgnoreCase)) color = cachedRareRarityColor;
        else if (string.Equals(rarity, "Epic", StringComparison.OrdinalIgnoreCase)) color = cachedEpicRarityColor;
        else if (string.Equals(rarity, "Unique", StringComparison.OrdinalIgnoreCase)) color = cachedUniqueRarityColor;
        else color = cachedCommonRarityColor;
        return true;
    }

    public Color GetRarityDisplayColor(string rarity)
    {
        TryGetCachedRarityDisplayColor(rarity, out Color color);
        return color;
    }
}

// 다른 UI에서도 참조할 수 있도록 기존 이름 해석 API를 유지합니다.
public static class RecordDisplayNameResolver
{
    public static string SkillName(SkillMasterData data) => data == null ? string.Empty :
        ResolveDisplayName(data, data.SkillId, data.Name, GameDataLocalization.SkillName);
    public static string RuneName(RuneData data) => data == null ? string.Empty :
        ResolveDisplayName(data, data.RuneId, data.Name, GameDataLocalization.RuneName);
    public static string RelicName(RelicData data) => data == null ? string.Empty :
        ResolveDisplayName(data, data.FragmentId, data.Name, GameDataLocalization.RelicName);
    public static string ItemName(ItemData data) => data == null ? string.Empty :
        ResolveDisplayName(data, data.ItemId, data.Name, GameDataLocalization.ItemName);

    public static string ResolveDisplayName<T>(T data, string fallbackId, string sourceName, Func<T, string> localizer)
    {
        if (data == null) return string.Empty;
        string localized = null;
        if (localizer != null)
        {
            try { localized = localizer(data); }
            catch (Exception) { /* 데이터 언어 테이블 준비 전에는 원문을 표시합니다. */ }
        }
        if (!string.IsNullOrWhiteSpace(localized)) return localized;
        if (!string.IsNullOrWhiteSpace(sourceName)) return sourceName;
        return fallbackId?.Trim() ?? string.Empty;
    }
}
