using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

/// <summary>
/// Lobby Info_Panel�� CharacterSelect�� ����/������ ���� ������ �����մϴ�.
///
/// ����:
/// 1. Info_Panel/Relic �Ǵ� Compound ����� ������ Ŭ���� �������� �����մϴ�.
/// 2. CharacterSelect/CharBtn_0~4�� Relic/Back �Ǵ� Compound/Back�� ���콺�� �ø���
///    ���� ������ ��� Back�� #3C4476���� ǥ�õ˴ϴ�.
/// 3. Back�� Ŭ���ϸ� �ش� CharBtn�� CharacterId�� �������� ���� �������� �ٷ� �����մϴ�.
///
/// ���� �巡�� �� ����� LobbyEquipPanelUI�� ��� ����ϸ� �� ��ũ��Ʈ�� Ŭ�� ������ �����մϴ�.
/// </summary>
[DisallowMultipleComponent]
public sealed class LobbyInfoPanelUI : MonoBehaviour
{
    [Header("Equipment Result Sound")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string equipmentEquipSfxId = AudioIds.Sfx.LobbyEquipmentEquip;

    private const string InfoPanelName = "Info_Panel";

    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private GameObject craftingLockOverlay;

    [Header("Character Select")]
    [Tooltip("Info_Panel/CharacterSelect. ����θ� �̸����� �ڵ� �����մϴ�.")]
    [SerializeField] private Transform characterSelectRoot;

    [Header("Inventory")]
    [Tooltip("Info_Panel/Relic. ����θ� �̸����� �ڵ� �����մϴ�.")]
    [SerializeField] private Transform relicInventoryRoot;
    [Tooltip("Info_Panel/Compound. ����θ� �̸����� �ڵ� �����մϴ�.")]
    [SerializeField] private Transform compoundInventoryRoot;
    [SerializeField] private LobbyConsumablePanelUI consumablePanel;

    [Header("Tooltip")]
    [SerializeField] private GameObject readyTooltipPrefab;
    private GameObject tooltipPanel;
    private TMP_Text tooltipNameText;
    private TMP_Text tooltipDescriptionText;
    [SerializeField] private UnitStatusEffectTooltipItemUI compoundEffectItemPrefab;
    private readonly List<UnitStatusEffectTooltipItemUI> compoundEffectItems = new();
    [Tooltip("수평 간격입니다. 왼쪽에 표시할 때도 같은 간격을 사용합니다.")]
    [Min(0f)][SerializeField] private float tooltipOffsetX = 8f;
    [Tooltip("아이콘 윗변을 기준으로 한 세로 오프셋입니다.")]
    [SerializeField] private float tooltipOffsetY = 0f;
    [Header("Tooltip Screen Bounds")]
    [SerializeField] private bool keepTooltipInsideScreen = true;
    [Min(0f)][SerializeField] private float tooltipScreenPadding = 12f;

    [Min(0f)][SerializeField] private float tooltipFadeInDuration = 0.25f;
    [Min(0f)][SerializeField] private float tooltipFadeOutDuration = 0.05f;

    private CharPick characterPicker;
    private BattleBagItemSlotUI selectedInventorySlot;
    private string selectedItemId;
    private bool selectedItemIsCompound;
    internal bool? PressedCompound { get; set; }
    internal bool ShowRelicGuide => PressedCompound.HasValue ? !PressedCompound.Value : GamepadHasSelection && !selectedItemIsCompound;

    private readonly List<BattleBagItemSlotUI> relicInventorySlots = new();
    private readonly List<BattleBagItemSlotUI> compoundInventorySlots = new();
    private CanvasGroup tooltipCanvasGroup;
    private Coroutine tooltipFadeCoroutine;
    private string tooltipOwnerKey;
    private RectTransform tooltipAnchor;
    private ScrollRect tooltipScroll;
    private RectTransform tooltipBody;
    private Canvas readyTooltipLayer;

    // Relic/Compound Content�� ������ Info_Panel�� ���� �ڿ��� ��Ÿ�ӿ� ���� ������ �� �ֽ��ϴ�.
    // �� ������ ������ ���� �����Ӻ��� �ٷ� Hover/Click relay�� �����ϱ� ���� ���� ��ȭ�� ��� Ȯ���մϴ�.
    private int lastRelicContentChildCount = -1;
    private int lastCompoundContentChildCount = -1;

    private void Awake()
    {
        ResolveReferences();
        EnsureCharacterSelectActive();
        HideTooltipImmediate();
        BindInventorySelectionTargets();
        BindCharacterEquipmentTargets();
    }

    private void OnEnable()
    {
        RefreshCraftingLock();
        ResolveReferences();
        EnsureCharacterSelectActive();
        HideTooltipImmediate();
        RefreshCharacterData();
    }

    private void OnDisable()
    {
        ShowingGamepadEffects = false;
        HideTooltipImmediate();
    }

    private void OnDestroy()
    {
        if (readyTooltipLayer != null)
            Destroy(readyTooltipLayer.gameObject);
    }

    private void Start()
    {
        // LobbyEquipPanelUI�� �������� ����/������ ���Ա��� �� �� �� �����մϴ�.
        BindInventorySelectionTargets();
        BindCharacterEquipmentTargets();
        CacheInventoryContentChildCounts();
    }

    private void RefreshCraftingLock()
    {
        if (craftingLockOverlay == null) return;
        bool locked = !LobbyFeatureLocks.IsUnlocked(LobbyFeature.Crafting);
        if (craftingLockOverlay.activeSelf == locked) return;
        craftingLockOverlay.SetActive(locked);
        foreach (var slot in relicInventorySlots)
            if (slot != null) slot.ConfigureReadyInventory(locked);
        foreach (var slot in compoundInventorySlots)
            if (slot != null) slot.ConfigureReadyInventory(locked);
        if (locked) HideTooltipImmediate();
    }

    private void LateUpdate()
    {
        RefreshCraftingLock();
        // ReadyRelicSlot / ReadyCompoundSlot �������� �г��� �̹� Ȱ��ȭ�� �ڿ� ������ �� �ֽ��ϴ�.
        // Content�� �ڽ� ���� �ٲ� �����ӿ� �� ������ �ٽ� ã�� relay�� �����մϴ�.
        if (!HasInventoryContentHierarchyChanged())
            return;

        BindInventorySelectionTargets();
        CacheInventoryContentChildCounts();
    }

    /// <summary>
    /// ���� PartyRuntimeStore ���¸� CharacterSelect�� �ٽ� �ݿ��ϰ�,
    /// �������� ������ ����/������ ���� �� CharBtn ���� Ÿ���� �ٽ� �����մϴ�.
    /// </summary>
    public void RefreshCharacterData()
    {
        ResolveReferences();
        EnsureCharacterSelectActive();
        characterPicker?.RefreshFromPartyRuntime();
        BindInventorySelectionTargets();
        CacheInventoryContentChildCounts();
        BindCharacterEquipmentTargets();
        ValidateSelectedInventorySlot();
    }

    public static void RefreshAll()
    {
        LobbyInfoPanelUI[] panels = FindObjectsByType<LobbyInfoPanelUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null)
                panels[i].RefreshCharacterData();
        }
    }

    private void ResolveReferences()
    {
        GameObject root = ResolvePanelRoot();
        if (root == null)
            return;

        Transform rootTransform = root.transform;

        if (characterSelectRoot == null || !characterSelectRoot.IsChildOf(rootTransform))
            characterSelectRoot = rootTransform.Find("CharacterSelect") ?? FindChildRecursive(rootTransform, "CharacterSelect");

        if (relicInventoryRoot == null || !relicInventoryRoot.IsChildOf(rootTransform))
            relicInventoryRoot = rootTransform.Find("Relic");

        if (compoundInventoryRoot == null || !compoundInventoryRoot.IsChildOf(rootTransform))
            compoundInventoryRoot = rootTransform.Find("Compound");

        if (characterSelectRoot != null)
        {
            characterPicker = characterSelectRoot.GetComponent<CharPick>()
                ?? characterSelectRoot.GetComponentInChildren<CharPick>(true);
        }
    }

    private void EnsureCharacterSelectActive()
    {
        if (characterSelectRoot != null && !characterSelectRoot.gameObject.activeSelf)
            characterSelectRoot.gameObject.SetActive(true);
    }

    private void BindInventorySelectionTargets()
    {
        relicInventorySlots.Clear();
        compoundInventorySlots.Clear();

        CollectAndBindInventorySlots(relicInventoryRoot, false, relicInventorySlots);
        CollectAndBindInventorySlots(compoundInventoryRoot, true, compoundInventorySlots);
    }

    private bool HasInventoryContentHierarchyChanged()
    {
        int relicChildCount = GetInventoryContentChildCount(relicInventoryRoot);
        int compoundChildCount = GetInventoryContentChildCount(compoundInventoryRoot);

        return relicChildCount != lastRelicContentChildCount ||
               compoundChildCount != lastCompoundContentChildCount;
    }

    private void CacheInventoryContentChildCounts()
    {
        lastRelicContentChildCount = GetInventoryContentChildCount(relicInventoryRoot);
        lastCompoundContentChildCount = GetInventoryContentChildCount(compoundInventoryRoot);
    }

    private static int GetInventoryContentChildCount(Transform inventoryRoot)
    {
        if (inventoryRoot == null)
            return -1;

        Transform content = FindChildRecursive(inventoryRoot, "Content");
        return content != null ? content.childCount : -1;
    }

    private void CollectAndBindInventorySlots(
        Transform inventoryRoot,
        bool isCompound,
        List<BattleBagItemSlotUI> destination)
    {
        if (inventoryRoot == null)
            return;

        Transform content = FindChildRecursive(inventoryRoot, "Content");
        if (content == null)
            return;

        BattleBagItemSlotUI[] slots = content.GetComponentsInChildren<BattleBagItemSlotUI>(true);
        for (int i = 0; i < slots.Length; i++)
        {
            BattleBagItemSlotUI slot = slots[i];
            if (slot == null)
                continue;

            destination.Add(slot);
            slot.ConfigureReadyInventory(craftingLockOverlay != null && craftingLockOverlay.activeSelf);

            LobbyInfoInventorySelectionRelay relay =
                slot.GetComponent<LobbyInfoInventorySelectionRelay>();
            if (relay == null)
                relay = slot.gameObject.AddComponent<LobbyInfoInventorySelectionRelay>();

            relay.Configure(this, slot, isCompound);
        }
    }

    private void BindCharacterEquipmentTargets()
    {
        if (characterSelectRoot == null)
            return;

        CharBtn[] buttons = characterSelectRoot.GetComponentsInChildren<CharBtn>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            CharBtn charButton = buttons[i];
            if (charButton == null)
                continue;

            BindCharacterEquipmentTarget(charButton, "Relic", false);
        }
    }

    private void BindCharacterEquipmentTarget(CharBtn charButton, string rootName, bool isCompound)
    {
        Transform itemRoot = charButton.transform.Find(rootName)
            ?? FindChildRecursive(charButton.transform, rootName);
        if (itemRoot == null)
            return;

        Transform back = itemRoot.Find("Back") ?? FindChildRecursive(itemRoot, "Back");
        if (back == null)
            return;

        Image backImage = back.GetComponent<Image>();
        if (backImage == null)
            backImage = back.GetComponentInChildren<Image>(true);

        if (backImage != null)
            backImage.raycastTarget = true;

        // Back�� ����, ���� ���� �������� Raycast Target�� ������ �־
        // ���� ����/���� �Է����� ó���մϴ�. Icon�� Back�� �ڽ��� �ƴ϶�
        // ���� ������Ʈ�̹Ƿ� Back���� �̺�Ʈ�� ���̸� Icon Ŭ���� ���޵��� �ʽ��ϴ�.
        BindEquipmentPointerRelay(back, charButton, isCompound, backImage, itemRoot);

        Transform icon = itemRoot.Find("Icon") ?? FindChildRecursive(itemRoot, "Icon");
        if (icon != null)
            BindEquipmentPointerRelay(icon, charButton, isCompound, backImage, itemRoot);

        // ������ ���� �̹����� Relic/Compound �̸����� ���� ��ġ�� ��쿡��
        // �� �̹����� Raycast�� ������ �����ϰ� Ŭ�� ������ �� �ֵ��� �����մϴ�.
        Transform itemImage = itemRoot.Find(rootName);
        if (itemImage != null && itemImage != itemRoot)
            BindEquipmentPointerRelay(itemImage, charButton, isCompound, backImage, itemRoot);
    }

    private void BindEquipmentPointerRelay(
        Transform target,
        CharBtn charButton,
        bool isCompound,
        Image backImage,
        Transform slotRoot)
    {
        if (target == null)
            return;

        foreach (DBAudioSource audio in target.GetComponentsInChildren<DBAudioSource>(true))
            audio.SetClickSoundEnabled(false);
        foreach (UISoundTrigger audio in target.GetComponentsInChildren<UISoundTrigger>(true))
            audio.SetClickSoundEnabled(false);
        foreach (ButtonAnimationCoroutine audio in target.GetComponentsInChildren<ButtonAnimationCoroutine>(true))
            audio.SetClickSoundEnabled(false);

        Image targetImage = target.GetComponent<Image>();
        if (targetImage != null)
            targetImage.raycastTarget = true;

        LobbyInfoEquipmentTargetRelay relay = target.GetComponent<LobbyInfoEquipmentTargetRelay>();
        if (relay == null)
            relay = target.gameObject.AddComponent<LobbyInfoEquipmentTargetRelay>();

        relay.Configure(this, charButton, isCompound, backImage, slotRoot);
    }

    internal void SelectInventorySlot(BattleBagItemSlotUI slot, bool isCompound)
    {
        if (slot == null || slot.InteractionLocked || !slot.HasItem || string.IsNullOrWhiteSpace(slot.ItemId))
            return;

        string itemId = slot.ItemId.Trim();
        if (!IsMatchingItemType(itemId, isCompound) ||
            (!isCompound && !LobbyEquipPanelUI.CanStartRelicEquip()))
            return;

        if (isCompound && consumablePanel != null)
        {
            consumablePanel.TryEquipFirstEmpty(itemId);
            return;
        }

        if (selectedInventorySlot != null && selectedInventorySlot != slot)
            selectedInventorySlot.SetSelected(false);

        selectedInventorySlot = slot;
        selectedItemId = itemId;
        selectedItemIsCompound = isCompound;
        selectedInventorySlot.SetSelected(true);

        // �ݴ� Ÿ�� ��Ͽ��� ���� �ִ� ���� ǥ�ø� �����մϴ�.
        List<BattleBagItemSlotUI> otherSlots = isCompound ? relicInventorySlots : compoundInventorySlots;
        for (int i = 0; i < otherSlots.Count; i++)
        {
            if (otherSlots[i] != null)
                otherSlots[i].SetSelected(false);
        }
    }

    public bool TryGetSelectedSharedCompound(out string itemId)
    {
        itemId = selectedItemIsCompound ? selectedItemId : null;
        return !string.IsNullOrWhiteSpace(itemId);
    }

    public bool GamepadHasSelection => !string.IsNullOrWhiteSpace(selectedItemId);
    public void CollectGamepadEquipmentTargets(List<GameObject> targets, Transform scopeRoot)
    {
        targets.Clear();
        if (!GamepadHasSelection || scopeRoot == null) return;
        if (selectedItemIsCompound)
        {
            foreach (var slot in scopeRoot.GetComponentsInChildren<LobbyConsumableSlotUI>(false))
                if (GamepadNavigationScope.IsUsable(slot.gameObject)) targets.Add(slot.gameObject);
            return;
        }
        if (characterSelectRoot == null) return;
        var seen = new HashSet<Transform>();
        foreach (var relay in characterSelectRoot.GetComponentsInChildren<LobbyInfoEquipmentTargetRelay>(false))
            if (relay.IsGamepadTargetFor(this) && GamepadNavigationScope.IsUsable(relay.gameObject) &&
                seen.Add(relay.GamepadTargetKey)) targets.Add(relay.gameObject);
    }



    public void ClearSharedCompoundSelection() => ClearInventorySelection();

    internal bool CanUseEquipmentTarget(CharBtn charButton, bool isCompound)
    {
        if (isCompound) return false;
        if (!TryGetCharacterRuntime(charButton, out CharacterRuntimeData runtime))
            return false;

        // ���� ���Կ��� �ٸ� ĳ������ �� �������� �ű� ����
        // ��� ����� ȣ�� ������ �����ݴϴ�. Ŭ��/������ ���� ������
        // �巡�װ� ���� �� �״�� ����մϴ�.
        if (LobbyReadyDragHoverGate.IsDragging)
            return LobbyReadyDragHoverGate.AllowsEquipmentTargetHover(isCompound);

        // �κ��丮 �������� ���õǾ� ������ ���� ������ ���� ��� Ȱ��ȭ�մϴ�.
        if (!string.IsNullOrWhiteSpace(selectedItemId))
        {
            return selectedItemIsCompound == isCompound &&
                   IsMatchingItemType(selectedItemId, isCompound);
        }

        // ���� ���� �������� ���� ���� ���� �������� �ִ� Back�� Ȱ��ȭ�մϴ�.
        // �� ���¿��� Ŭ���ϸ� �ش� ��� �����մϴ�.
        return HasEquippedItem(runtime, isCompound);
    }

    internal bool HandleEquipmentTargetClick(CharBtn charButton, bool isCompound)
    {
        if (isCompound) return false;
        if (!TryGetCharacterRuntime(charButton, out CharacterRuntimeData runtime))
            return false;

        string characterId = charButton.CharacterId;
        bool changed;

        if (!string.IsNullOrWhiteSpace(selectedItemId))
        {
            // �������� ������ ���¿����� ������ �켱�մϴ�.
            if (selectedItemIsCompound != isCompound ||
                !IsMatchingItemType(selectedItemId, isCompound))
            {
                return false;
            }

            string itemId = selectedItemId;
            changed = EquipRelic(characterId, itemId);

            if (!changed)
                return false;

            ClearInventorySelection();
            PlayEquipmentEquipSound();
        }
        else
        {
            // �ƹ� �����۵� �������� ���� ���¿��� �̹� ������ Back�� Ŭ���ϸ� �����մϴ�.
            changed = UnequipRelic(characterId, runtime);

            if (!changed)
                return false;

            PlayEquipmentUnequipSound();
        }

        RefreshAfterEquipmentChange();
        return true;
    }

    // ���� �ܺ� ȣ����� ȣȯ�� ���� �����մϴ�.
    internal bool TryEquipSelectedToCharacter(CharBtn charButton, bool isCompound)
    {
        if (string.IsNullOrWhiteSpace(selectedItemId))
            return false;

        return HandleEquipmentTargetClick(charButton, isCompound);
    }

    internal bool ShowingGamepadEffects { get; private set; }

    internal void EnableGamepadEffects() => ShowingGamepadEffects = true;

    internal void ToggleGamepadEffects(GameObject selection)
    {
        if (ShowingGamepadEffects)
        {
            HideGamepadEffects();
            return;
        }

        EnableGamepadEffects();
        UpdateGamepadEffects(selection);
    }

    internal void UpdateGamepadEffects(GameObject selection)
    {
        if (!ShowingGamepadEffects)
            return;

        if (selection != null && selection.TryGetComponent(out BattleBagItemSlotUI slot) && !slot.InteractionLocked && slot.HasItem)
        {
            if (compoundInventoryRoot != null && slot.transform.IsChildOf(compoundInventoryRoot))
            {
                ShowInventoryTooltip(slot, true);
                return;
            }
            if (relicInventoryRoot != null && slot.transform.IsChildOf(relicInventoryRoot))
            {
                ShowInventoryTooltip(slot, false);
                return;
            }
        }

        HideTooltip();
    }

    internal void HideGamepadEffects()
    {
        ShowingGamepadEffects = false;
        HideTooltipImmediate();
    }

    internal void ShowEquippedRelicTooltip(CharBtn button, Transform slot)
    {
        if (TryGetCharacterRuntime(button, out CharacterRuntimeData runtime) && HasEquippedItem(runtime, false))
            ShowEquippedTooltip(slot, runtime.EquippedRelicIds[LobbyEquipPanelUI.InfoPanelRelicSlotIndex], false);
    }

    internal void ShowEquippedTooltip(Transform slot, string itemId, bool isCompound)
    {
        if (slot == null || LobbyReadyDragHoverGate.IsDragging || string.IsNullOrWhiteSpace(itemId))
            return;

        ShowTooltipForItem(itemId.Trim(), isCompound, slot as RectTransform, $"equipped:{slot.GetInstanceID()}");
    }

    internal void HideEquippedTooltip(Transform slot)
    {
        if (slot != null && tooltipOwnerKey == $"equipped:{slot.GetInstanceID()}")
            HideTooltip();
    }

    internal void ShowInventoryTooltip(BattleBagItemSlotUI slot, bool isCompound)
    {
        if (slot == null || slot.InteractionLocked || !slot.HasItem || string.IsNullOrWhiteSpace(slot.ItemId))
            return;

        string itemId = slot.ItemId.Trim();
        if (!IsMatchingItemType(itemId, isCompound))
            return;

        ShowTooltipForItem(itemId, isCompound, slot.transform as RectTransform ?? slot.TooltipAnchor, $"inventory:{itemId}:{slot.GetInstanceID()}");
    }

    internal void HideInventoryTooltip(BattleBagItemSlotUI slot)
    {
        if (slot == null)
            return;

        // ���� ������ PointerExit�� �� ������ PointerEnter���� �ʰ� ������ ��찡 �����Ƿ�
        // ���� ������ ������ �� ������ ownerKey�� ��Ȯ�� ��ġ�� ���� �ݽ��ϴ�.
        string itemId = slot.ItemId?.Trim() ?? string.Empty;
        string key = $"inventory:{itemId}:{slot.GetInstanceID()}";
        if (string.Equals(tooltipOwnerKey, key, StringComparison.Ordinal))
            HideTooltip();
    }

    internal void PlayEquipmentEquipSound() => AudioManager.Instance?.PlaySfx(equipmentEquipSfxId);

    internal static void PlayEquipmentUnequipSound() =>
        AudioManager.Instance?.PlaySfx(AudioIds.Sfx.LobbySkillMaterialRemove);

    private void ShowTooltipForItem(string itemId, bool isCompound, RectTransform anchorRect, string ownerKey)
    {
        if (string.IsNullOrWhiteSpace(itemId) || anchorRect == null || DataManager.Instance == null)
            return;

        BindTooltipIfNeeded();
        if (tooltipPanel == null)
            return;

        // ���� ���Կ��� ���۵� ���̵尡 ���� ������ �� ������ ǥ�ø� ������ �� �����Ƿ�
        // �� ���� �����͸� �����ϱ� ���� �ݵ�� �ߴ��մϴ�.
        if (tooltipFadeCoroutine != null)
        {
            StopCoroutine(tooltipFadeCoroutine);
            tooltipFadeCoroutine = null;
        }

        string displayName = itemId;
        string description = string.Empty;

        if (isCompound)
        {
            if (DataManager.Instance.CompoundDatabase == null ||
                !DataManager.Instance.CompoundDatabase.TryGet(itemId, out CompoundData compound) ||
                compound == null)
            {
                return;
            }

            displayName = GameDataLocalization.CompoundName(compound);
            description = RelicDescriptionFormatter.Format(GameDataLocalization.CompoundEffectDescription(compound));
        }
        else
        {
            if (DataManager.Instance.RelicDatabase == null ||
                !DataManager.Instance.RelicDatabase.TryGet(itemId, out RelicData relic) ||
                relic == null)
            {
                return;
            }

            displayName = GameDataLocalization.RelicName(relic);
            description = RelicDescriptionFormatter.Format(GameDataLocalization.RelicEffectDescription(relic));
        }

        tooltipOwnerKey = ownerKey;
        tooltipPanel.transform.SetAsLastSibling();

        // TooltipPanel�� ���� Ȱ��ȭ�� �� ���� �ؽ�Ʈ�� ����մϴ�.
        // ��Ȱ�� ���¿��� ���� ����ϸ� Ȱ��ȭ �� Localization ������Ʈ�� ���� ������ �ٽ� ��� �� �ֽ��ϴ�.
        if (!tooltipPanel.activeSelf)
        {
            if (tooltipCanvasGroup != null)
                tooltipCanvasGroup.alpha = 0f;
            tooltipPanel.SetActive(true);
        }

        ProtectDynamicTooltipText(tooltipNameText);
        ProtectDynamicTooltipText(tooltipDescriptionText);

        if (tooltipNameText != null)
        {
            tooltipNameText.text = displayName ?? string.Empty;
            LocaleTMPFontGuard.Prepare(tooltipNameText);
            tooltipNameText.ForceMeshUpdate();
        }

        if (tooltipDescriptionText != null)
        {
            tooltipDescriptionText.text = description ?? string.Empty;
            LocaleTMPFontGuard.Prepare(tooltipDescriptionText);
            tooltipDescriptionText.ForceMeshUpdate();
        }

        SetTooltipAnchor(anchorRect);
        RectTransform panel = (RectTransform)tooltipPanel.transform;
        LobbySlotTooltipPosition.ShowLinkedEffects(panel, tooltipBody, tooltipDescriptionText,
            compoundEffectItemPrefab, compoundEffectItems);
        StartTooltipFade(1f, tooltipFadeInDuration, false);
    }

    private void SetTooltipAnchor(RectTransform anchor)
    {
        ScrollRect scroll = anchor != null ? anchor.GetComponentInParent<ScrollRect>() : null;
        if (tooltipScroll != scroll)
        {
            if (tooltipScroll != null)
                tooltipScroll.onValueChanged.RemoveListener(OnTooltipScrollChanged);
            tooltipScroll = scroll;
            if (tooltipScroll != null)
                tooltipScroll.onValueChanged.AddListener(OnTooltipScrollChanged);
        }

        tooltipAnchor = anchor;
        if (tooltipAnchor != null)
            PositionTooltipBeside(tooltipAnchor);
    }

    private void OnTooltipScrollChanged(Vector2 _)
    {
        if (tooltipAnchor != null && tooltipAnchor.gameObject.activeInHierarchy)
            PositionTooltipBeside(tooltipAnchor);
        else
            HideTooltip();
    }

    private void HideTooltip()
    {
        tooltipOwnerKey = null;
        SetTooltipAnchor(null);
        if (tooltipPanel == null || !tooltipPanel.activeSelf)
            return;

        StartTooltipFade(0f, tooltipFadeOutDuration, true);
    }

    public void HideTooltipForReadyDrag()
    {
        HideTooltipImmediate();
    }

    internal void HideTooltipImmediate()
    {
        tooltipOwnerKey = null;
        SetTooltipAnchor(null);

        if (tooltipFadeCoroutine != null)
        {
            StopCoroutine(tooltipFadeCoroutine);
            tooltipFadeCoroutine = null;
        }

        if (tooltipCanvasGroup != null)
            tooltipCanvasGroup.alpha = 0f;
        if (tooltipPanel != null)
            tooltipPanel.SetActive(false);
    }

    private void BindTooltipIfNeeded()
    {
        GameObject root = ResolvePanelRoot();
        if (root == null)
            return;

        if (tooltipPanel == null)
        {
            if (readyTooltipPrefab == null || !isActiveAndEnabled)
                return;

            Canvas infoCanvas = root.GetComponentInParent<Canvas>(true);
            if (infoCanvas == null)
                return;

            // Keep an active sorting layer outside both Ready panels, just below the drag ghost.
            if (readyTooltipLayer == null)
            {
                Canvas rootCanvas = infoCanvas.rootCanvas;
                var layer = new GameObject("ReadyTooltipLayer", typeof(RectTransform), typeof(Canvas));
                layer.layer = rootCanvas.gameObject.layer;
                var rect = (RectTransform)layer.transform;
                rect.SetParent(rootCanvas.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                readyTooltipLayer = layer.GetComponent<Canvas>();
                readyTooltipLayer.overrideSorting = true;
                readyTooltipLayer.sortingLayerID = rootCanvas.sortingLayerID;
                readyTooltipLayer.sortingOrder = 10009;
                readyTooltipLayer.additionalShaderChannels = rootCanvas.additionalShaderChannels;
            }

            tooltipPanel = Instantiate(readyTooltipPrefab, readyTooltipLayer.transform, false);
            tooltipBody = tooltipPanel.transform.Find("Background") as RectTransform
                ?? (RectTransform)tooltipPanel.transform;
            tooltipPanel.SetActive(false);
            tooltipNameText = FindChildRecursive(tooltipPanel.transform, "NameText")?.GetComponent<TMP_Text>();
            tooltipDescriptionText = FindChildRecursive(tooltipPanel.transform, "DescriptionText")?.GetComponent<TMP_Text>();
        }

        if (tooltipCanvasGroup == null && !tooltipPanel.TryGetComponent(out tooltipCanvasGroup))
            tooltipCanvasGroup = tooltipPanel.AddComponent<CanvasGroup>();

        tooltipCanvasGroup.interactable = false;
        tooltipCanvasGroup.blocksRaycasts = false;

        ProtectDynamicTooltipText(tooltipNameText);
        ProtectDynamicTooltipText(tooltipDescriptionText);
    }

    private static void ProtectDynamicTooltipText(TMP_Text text)
    {
        if (text == null)
            return;

        if (text.GetComponent<LocalizationIgnore>() == null)
            text.gameObject.AddComponent<LocalizationIgnore>();

        LocalizedTMPText fixedLocalizer = text.GetComponent<LocalizedTMPText>();
        if (fixedLocalizer != null)
            fixedLocalizer.enabled = false;

        DynamicLocalizedTMPText dynamicLocalizer = text.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicLocalizer != null)
            dynamicLocalizer.enabled = false;

        LocalizeStringEvent legacyLocalizer = text.GetComponent<LocalizeStringEvent>();
        if (legacyLocalizer != null)
            legacyLocalizer.enabled = false;
    }

    private void PositionTooltipBeside(RectTransform sourceRect)
    {
        if (sourceRect == null || tooltipPanel == null || tooltipPanel.transform is not RectTransform tooltipRect)
            return;

        Canvas canvas = tooltipRect.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.rootCanvas.transform is not RectTransform canvasRect)
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRect);
        Bounds tooltipBounds = LobbySlotTooltipPosition.GetRectBounds(canvasRect, tooltipBody);
        Bounds slotBounds = LobbySlotTooltipPosition.GetRectBounds(canvasRect, sourceRect);
        float x = slotBounds.min.x - Mathf.Max(0f, tooltipOffsetX) - tooltipBounds.max.x;
        float y = slotBounds.max.y + tooltipOffsetY - tooltipBounds.max.y;

        if (keepTooltipInsideScreen)
        {
            Rect view = canvasRect.rect;
            float left = view.xMin + tooltipScreenPadding;
            float right = view.xMax - tooltipScreenPadding;
            float bottom = view.yMin + tooltipScreenPadding;
            float top = view.yMax - tooltipScreenPadding;
            x = ClampTooltipOffset(x, tooltipBounds.min.x, tooltipBounds.max.x, left, right);
            y = ClampTooltipOffset(y, tooltipBounds.min.y, tooltipBounds.max.y, bottom, top);
        }

        tooltipRect.position += canvasRect.TransformVector(new Vector3(x, y, 0f));
    }

    private static float ClampTooltipOffset(float offset, float min, float max, float viewMin, float viewMax)
    {
        if (max - min > viewMax - viewMin)
            return (viewMin + viewMax - min - max) * 0.5f;

        return Mathf.Clamp(offset, viewMin - min, viewMax - max);
    }

    private void StartTooltipFade(float targetAlpha, float duration, bool deactivateAfterFade)
    {
        if (tooltipCanvasGroup == null)
            return;

        if (tooltipFadeCoroutine != null)
            StopCoroutine(tooltipFadeCoroutine);

        tooltipFadeCoroutine = StartCoroutine(FadeTooltipRoutine(targetAlpha, Mathf.Max(0f, duration), deactivateAfterFade));
    }

    private System.Collections.IEnumerator FadeTooltipRoutine(float targetAlpha, float duration, bool deactivateAfterFade)
    {
        float startAlpha = tooltipCanvasGroup != null ? tooltipCanvasGroup.alpha : targetAlpha;
        if (duration <= 0f)
        {
            if (tooltipCanvasGroup != null)
                tooltipCanvasGroup.alpha = targetAlpha;
        }
        else
        {
            float elapsed = 0f;
            while (tooltipCanvasGroup != null && elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                tooltipCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                yield return null;
            }

            if (tooltipCanvasGroup != null)
                tooltipCanvasGroup.alpha = targetAlpha;
        }

        if (deactivateAfterFade && targetAlpha <= 0f && tooltipPanel != null && string.IsNullOrEmpty(tooltipOwnerKey))
            tooltipPanel.SetActive(false);

        tooltipFadeCoroutine = null;
    }

    private bool TryGetCharacterRuntime(CharBtn charButton, out CharacterRuntimeData runtime)
    {
        runtime = null;

        if (charButton == null || charButton.IsLocked || string.IsNullOrWhiteSpace(charButton.CharacterId))
            return false;

        DataManager dataManager = DataManager.Instance;
        if (dataManager?.CharacterRuntimeStore == null)
            return false;

        return dataManager.CharacterRuntimeStore.TryGet(charButton.CharacterId, out runtime);
    }

    private static bool HasEquippedItem(CharacterRuntimeData runtime, bool isCompound)
    {
        if (runtime == null)
            return false;

        ActiveRelicRuntimeUtility.EnsureRelicSlots(runtime);
        int slotIndex = isCompound
            ? ActiveRelicRuntimeUtility.ActiveRelicSlotIndex
            : LobbyEquipPanelUI.InfoPanelRelicSlotIndex;

        return runtime.EquippedRelicIds != null &&
               slotIndex >= 0 &&
               slotIndex < runtime.EquippedRelicIds.Length &&
               !string.IsNullOrWhiteSpace(runtime.EquippedRelicIds[slotIndex]);
    }

    private void RefreshAfterEquipmentChange()
    {
        LobbyEquipPanelUI.RefreshAllCharacterData();
        RelicEquipPanelUI.RefreshAll();
        RefreshCharacterData();

        if (SaveSystem.Instance != null)
            SaveSystem.Instance.SaveCurrentProgress();
    }

    private bool EquipRelic(string characterId, string relicId)
    {
        DataManager dataManager = DataManager.Instance;
        if (dataManager?.CharacterRuntimeStore == null ||
            dataManager.RelicDatabase == null ||
            string.IsNullOrWhiteSpace(characterId) ||
            string.IsNullOrWhiteSpace(relicId))
        {
            return false;
        }

        LobbyRuntimeData lobby = dataManager.LobbyRuntimeStore?.GetOrCreate();
        if (lobby?.OwnedRelicIds == null)
            return false;

        RelicEquipService service = new RelicEquipService(
            dataManager.CharacterRuntimeStore,
            lobby.OwnedRelicIds,
            dataManager.RelicDatabase);

        return service.EquipRelic(characterId, LobbyEquipPanelUI.InfoPanelRelicSlotIndex, relicId);
    }

    private bool UnequipRelic(string characterId, CharacterRuntimeData runtime)
    {
        DataManager dataManager = DataManager.Instance;
        if (dataManager?.CharacterRuntimeStore == null ||
            dataManager.RelicDatabase == null ||
            runtime == null ||
            string.IsNullOrWhiteSpace(characterId))
        {
            return false;
        }

        ActiveRelicRuntimeUtility.EnsureRelicSlots(runtime);
        const int runtimeRelicSlotIndex = LobbyEquipPanelUI.InfoPanelRelicSlotIndex;
        if (runtime.EquippedRelicIds == null ||
            runtimeRelicSlotIndex >= runtime.EquippedRelicIds.Length ||
            string.IsNullOrWhiteSpace(runtime.EquippedRelicIds[runtimeRelicSlotIndex]))
        {
            return false;
        }

        LobbyRuntimeData lobby = dataManager.LobbyRuntimeStore?.GetOrCreate();
        if (lobby?.OwnedRelicIds == null)
            return false;

        RelicEquipService service = new RelicEquipService(
            dataManager.CharacterRuntimeStore,
            lobby.OwnedRelicIds,
            dataManager.RelicDatabase);

        return service.UnequipRelic(characterId, runtimeRelicSlotIndex);
    }

    private static int FindStoredItemIndex(IList<string> ids, string targetId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(targetId))
            return -1;

        string normalized = targetId.Trim();
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i]?.Trim(), normalized, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    private bool IsMatchingItemType(string itemId, bool isCompound)
    {
        if (string.IsNullOrWhiteSpace(itemId) || DataManager.Instance == null)
            return false;

        string normalized = itemId.Trim();

        if (isCompound)
        {
            return DataManager.Instance.CompoundDatabase != null &&
                   DataManager.Instance.CompoundDatabase.TryGet(normalized, out _);
        }

        return DataManager.Instance.RelicDatabase != null &&
               DataManager.Instance.RelicDatabase.TryGet(normalized, out RelicData relic) &&
               !ActiveRelicEffectResolver.IsActiveRelic(relic);
    }

    private void ValidateSelectedInventorySlot()
    {
        if (selectedInventorySlot == null ||
            !selectedInventorySlot.HasItem ||
            string.IsNullOrWhiteSpace(selectedInventorySlot.ItemId) ||
            !string.Equals(selectedInventorySlot.ItemId.Trim(), selectedItemId, StringComparison.Ordinal))
        {
            ClearInventorySelection();
            return;
        }

        selectedInventorySlot.SetSelected(true);
    }

    private void ClearInventorySelection()
    {
        if (selectedInventorySlot != null)
            selectedInventorySlot.SetSelected(false);

        selectedInventorySlot = null;
        selectedItemId = null;
        selectedItemIsCompound = false;
    }

    private GameObject ResolvePanelRoot()
    {
        if (panelRoot != null && string.Equals(panelRoot.name, InfoPanelName, StringComparison.OrdinalIgnoreCase))
            return panelRoot;

        if (string.Equals(gameObject.name, InfoPanelName, StringComparison.OrdinalIgnoreCase))
        {
            panelRoot = gameObject;
            return panelRoot;
        }

        GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindChildRecursive(roots[i].transform, InfoPanelName);
            if (found == null)
                continue;

            panelRoot = found.gameObject;
            return panelRoot;
        }

        return panelRoot;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrWhiteSpace(targetName))
            return null;

        if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase))
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), targetName);
            if (found != null)
                return found;
        }

        return null;
    }
}

/// <summary>
/// Info_Panel�� ����/������ �κ��丮 ���� Ŭ���� LobbyInfoPanelUI�� �����մϴ�.
/// BattleBagItemSlotUI�� ���� Ŭ��/�巡�� ������ �Բ� �����մϴ�.
/// </summary>
public sealed class LobbyInfoInventorySelectionRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private LobbyInfoPanelUI owner;
    private BattleBagItemSlotUI slot;
    private bool isCompound;

    public void Configure(LobbyInfoPanelUI newOwner, BattleBagItemSlotUI newSlot, bool compound)
    {
        owner = newOwner;
        slot = newSlot;
        isCompound = compound;
    }

    private bool pressing;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || owner == null || slot == null || slot.InteractionLocked || !slot.HasItem)
            return;
        pressing = true;
        owner.PressedCompound = isCompound;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) ReleaseGuide();
    }

    private void OnDisable() => ReleaseGuide();

    private void ReleaseGuide()
    {
        if (pressing && owner != null) owner.PressedCompound = null;
        pressing = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (LobbyReadyDragHoverGate.BlockHover(eventData)) return;
        if (!GamepadNavigationRouter.UsingGamepad)
            owner?.ShowInventoryTooltip(slot, isCompound);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.UsingGamepad)
            owner?.HideInventoryTooltip(slot);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        owner?.SelectInventorySlot(slot, isCompound);
    }
}

/// <summary>
/// CharacterSelect/CharBtn_x�� Relic/Compound Back �� ���� Icon�� ȣ��/Ŭ���� ó���մϴ�.
/// </summary>
public sealed class LobbyInfoEquipmentTargetRelay : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerClickHandler
{
    private LobbyInfoPanelUI owner;
    private CharBtn charButton;
    private bool isCompound;
    private Image backImage;
    private Transform slotRoot;
    private Color normalColor = Color.white;
    private bool hasNormalColor;
    public bool GamepadInteractable => owner != null && owner.CanUseEquipmentTarget(charButton, isCompound);
    public Transform GamepadTargetKey => slotRoot != null ? slotRoot : transform;
    public bool IsGamepadTargetFor(LobbyInfoPanelUI panel) => owner == panel &&
        owner != null && owner.CanUseEquipmentTarget(charButton, isCompound);

    public void Configure(
        LobbyInfoPanelUI newOwner,
        CharBtn newCharButton,
        bool compound,
        Image targetBackImage,
        Transform targetSlotRoot)
    {
        owner = newOwner;
        charButton = newCharButton;
        isCompound = compound;
        backImage = targetBackImage;
        slotRoot = targetSlotRoot;

        if (backImage != null && !hasNormalColor)
        {
            normalColor = backImage.color;
            hasNormalColor = true;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // ���� ����� ��쿡�� �巡�� �� ���� ȣ���� ����մϴ�.
        // �巡�� �߿��� ������ ǥ������ �ʽ��ϴ�.
        if (LobbyReadyDragHoverGate.BlockHover(eventData) &&
            !LobbyReadyDragHoverGate.AllowsEquipmentTargetHover(isCompound)) return;

        if (!isCompound && owner != null && !LobbyReadyDragHoverGate.BlockHover(eventData))
            owner.ShowEquippedRelicTooltip(charButton, slotRoot);

        if (backImage == null || owner == null || !owner.CanUseEquipmentTarget(charButton, isCompound))
            return;

        Color hover = EquipHoverColorWithAlpha(backImage.color.a);
        backImage.color = hover;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null) owner.HideEquippedTooltip(slotRoot);
        RestoreColor();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            return;

        if (charButton != null && charButton.IsLocked)
        {
            charButton.ShowReadyLockWarning();
            return;
        }

        if (owner == null || !owner.CanUseEquipmentTarget(charButton, isCompound))
            return;

        owner.HideEquippedTooltip(slotRoot);
        owner.HandleEquipmentTargetClick(charButton, isCompound);
        RestoreColor();
    }

    private void RestoreColor()
    {
        if (backImage != null && hasNormalColor)
            backImage.color = normalColor;
    }

    internal static Color EquipHoverColorWithAlpha(float alpha)
    {
        Color color = UIHoverColor.LobbyBackHighlight;
        color.a = alpha;
        return color;
    }
}
