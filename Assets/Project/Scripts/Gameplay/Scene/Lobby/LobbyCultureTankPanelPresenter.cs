using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class LobbyCultureTankPanelPresenter : MonoBehaviour
{
    internal static void ApplySlotLine(Image line, bool filled)
    {
        if (line == null) return;
        float value = filled ? 0.7f : 0.3f;
        line.color = new Color(value, value, value, line.color.a);
    }

    private const int StorageMinimumSlotCount = 12;
    private const float PassiveRefreshInterval = 0.25f;
    private static readonly Color32 InactiveRegionLineColor = new Color32(0xA3, 0xA9, 0xB3, 0xFF);

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private TMP_Text emptyText;
    [SerializeField] private Transform storageContentRoot;
    [SerializeField] private BattleBagItemSlotUI storageSlotPrefab;
    [SerializeField] private ScrollRect storageScrollRect;
    [SerializeField] private Scrollbar storageVerticalScrollbar;
    [SerializeField] private Graphic[] referenceRegionLines = Array.Empty<Graphic>();
    [SerializeField] private Graphic[] storageRegionLines = Array.Empty<Graphic>();
    [Tooltip("패드 포커스가 있는 영역의 Line 색입니다. 알파는 Line의 현재 값을 유지합니다.")]
    [SerializeField] private Color focusedRegionLineColor = new Color32(0xDD, 0xDD, 0xDD, 0xFF);
    private Color[] referenceRegionOriginalColors;
    private Color[] storageRegionOriginalColors;
    [SerializeField] private GameObject storageEffectTooltipPrefab;
    [SerializeField] private UnitStatusEffectTooltipItemUI compoundEffectItemPrefab;
    private readonly List<UnitStatusEffectTooltipItemUI> compoundEffectItems = new();
    private RectTransform storageEffectTooltip;
    private TMP_Text storageEffectName;
    private TMP_Text storageEffectDescription;
    private string lastStorageDescription;
    private RectTransform storageEffectBody;
    private BattleBagItemSlotUI mouseHoveredStorageSlot;
    private CompoundRecipeMaterialInteraction focusedRecipeSlot;
    internal bool ShowingStorageEffects { get; private set; }
    [SerializeField] private TankRow[] rows = new TankRow[3];
    [SerializeField] private Button combineButton;
    [SerializeField] private TMP_Text combineLabel;
    [SerializeField] private GameObject completionRoot;
    [SerializeField] private Button completionButton;
    [SerializeField] private Image completionIcon;

    [Header("Compound Combine VFX")]
    [Tooltip("조합 성공 시 활성화할 씬의 VFX 오브젝트입니다. 최초에는 비활성화 상태로 배치해 주세요.")]
    [SerializeField] private GameObject compoundCombineVfx;

    [Header("Ingredient Register Sound")]
    [Tooltip("Storage의 재료가 CultureTankRow에 실제로 등록되었을 때 재생할 SFX입니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string ingredientRegisterSoundId = AudioIds.Sfx.NormalButtonClick;

    [Tooltip("CultureTankRow 등록 사운드의 볼륨입니다.")]
    [SerializeField, Range(0f, 1f)]
    private float ingredientRegisterSoundVolume = 1f;

    [Header("Material Result Sounds")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string materialCombineSoundId = AudioIds.Sfx.LobbySkillMaterialCombine;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string materialRemoveSoundId = AudioIds.Sfx.LobbySkillMaterialRemove;

    [Header("Compound Transfer Sound")]
    [Tooltip("완성된 연성제 획득 이펙트가 타겟으로 이동하기 시작할 때 재생할 SFX입니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)]
    private string compoundTransferStartSoundId = string.Empty;

    [Tooltip("연성제 획득 이동 시작 사운드의 볼륨입니다.")]
    [SerializeField, Range(0f, 1f)]
    private float compoundTransferStartSoundVolume = 0.5f;

    [Header("Compound Transfer Animation")]
    [Tooltip("조합 완료 후 completion 아이콘을 잠깐 보여준 뒤 이동 연출을 시작하기까지의 시간입니다.")]
    [SerializeField, Min(0f)] private float compoundTransferStartDelay = 0.5f;
    [Tooltip("로비 유물 구매 때 사용하는 것과 같은 ScreenSpaceTransferOrbEffect 프리팹입니다.")]
    [SerializeField] private ScreenSpaceTransferOrbEffect screenSpaceTransferEffectPrefab;
    [Tooltip("완성된 연성제가 최종적으로 들어갈 Lobby_Icon/Icon_04(Storage) UI입니다. 비어 있으면 씬에서 자동 탐색합니다.")]
    [SerializeField] private RectTransform compoundTransferUiTarget;

    private readonly List<BattleBagItemSlotUI> storageSlots = new();
    private readonly List<string> storageItemOrder = new();
    private int selectedSlotIndex = -1;
    private float nextPassiveRefreshTime;
    private Coroutine automaticClaimCoroutine;
    internal bool IsCraftResultPending => automaticClaimCoroutine != null;
    private string lastCraftWarning;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
    private void Awake() { BindSceneObjects(); BindCultureStorageHeader(); BindButtons(); EnsureStorageSlots(); if (compoundCombineVfx != null) compoundCombineVfx.SetActive(false); }
    private void OnEnable() { BindSceneObjects(); BindCultureStorageHeader(); BindButtons(); EnsureStorageSlots(); RefreshAll(); RefreshPanelText(); }

    private void BindCultureStorageHeader()
    {
        Transform root = panelRoot != null ? panelRoot.transform : transform;
        Transform storage = Find(root, "Storage");
        Transform nameRoot = storage != null ? storage.Find("Name") : null;
        Transform nameTextTransform = nameRoot != null ? nameRoot.Find("NameText") : null;
        TMP_Text nameText = nameTextTransform != null ? nameTextTransform.GetComponent<TMP_Text>() : null;
        if (nameText == null)
            return;

        LocalizedTMPText localizer = nameText.GetComponent<LocalizedTMPText>();
        if (localizer == null)
            localizer = nameText.gameObject.AddComponent<LocalizedTMPText>();

        localizer.enabled = true;
        localizer.Configure(LocalizationKeys.Lobby.CultureMaterial, string.Empty, false);
    }

    private void Update()
    {
        if (!IsOpen || Time.unscaledTime < nextPassiveRefreshTime)
            return;

        RefreshAll();
    }

    private void LateUpdate()
    {
        if (GamepadNavigationRouter.UsingGamepad || !IsOpen)
        {
            if (mouseHoveredStorageSlot != null && !ShowingStorageEffects)
                HideStorageEffectTooltip();
            mouseHoveredStorageSlot = null;
            return;
        }

        BattleBagItemSlotUI hoveredSlot = null;
        RectTransform viewport = storageScrollRect != null ? storageScrollRect.viewport : null;
        if (viewport != null && !UIPanelButton.IsMenuPanelOpen &&
            (UIManager.Instance == null || !UIManager.Instance.IsConfirmDialogOpen))
        {
            Canvas canvas = viewport.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint(viewport, Input.mousePosition, camera))
            {
                foreach (BattleBagItemSlotUI slot in storageSlots)
                {
                    if (slot != null && slot.HasItem && IsPointerOverSlot(slot))
                    {
                        hoveredSlot = slot;
                        break;
                    }
                }
            }
        }

        if (hoveredSlot != null)
            ShowStorageEffects(hoveredSlot.gameObject);
        else if (mouseHoveredStorageSlot != null)
            HideStorageEffectTooltip();
        mouseHoveredStorageSlot = hoveredSlot;
    }

    internal void SetGamepadRegionHighlight(int regionIndex)
    {
        SetRegionLineColors(referenceRegionLines, regionIndex == 0, focusedRegionLineColor, ref referenceRegionOriginalColors);
        SetRegionLineColors(storageRegionLines, regionIndex == 1, focusedRegionLineColor, ref storageRegionOriginalColors);
    }

    private bool CanShowStorageEffects(GameObject selection)
    {
        return storageEffectTooltipPrefab != null && storageContentRoot != null && selection != null &&
            selection.transform.IsChildOf(storageContentRoot) &&
            selection.TryGetComponent(out BattleBagItemSlotUI slot) && slot.HasItem;
    }

    internal void ToggleStorageEffects(GameObject selection)
    {
        if (ShowingStorageEffects)
        {
            HideStorageEffects();
            return;
        }

        ShowingStorageEffects = true;
        UpdateStorageEffects(selection);
    }

    internal void UpdateStorageEffects(GameObject selection)
    {
        if (!ShowingStorageEffects) return;

        var next = selection != null ? selection.GetComponentInParent<CompoundRecipeMaterialInteraction>() : null;
        if (focusedRecipeSlot != next)
        {
            if (focusedRecipeSlot != null) focusedRecipeSlot.HideCompoundEffect();
            focusedRecipeSlot = next;
        }

        if (focusedRecipeSlot != null)
        {
            HideStorageEffectTooltip();
            focusedRecipeSlot.ShowCompoundEffect();
            return;
        }

        ShowStorageEffects(selection);
    }

    private void ShowStorageEffects(GameObject selection)
    {
        if (!CanShowStorageEffects(selection) || panelRoot.transform is not RectTransform parent)
        {
            if (storageEffectTooltip != null)
                storageEffectTooltip.gameObject.SetActive(false);
            return;
        }

        if (storageEffectTooltip == null)
        {
            storageEffectTooltip = Instantiate(storageEffectTooltipPrefab, parent, false).GetComponent<RectTransform>();
            storageEffectName = storageEffectTooltip.Find("NameText")?.GetComponent<TMP_Text>();
            storageEffectDescription = storageEffectTooltip.Find("DescriptionText")?.GetComponent<TMP_Text>();
            storageEffectBody = storageEffectTooltip.Find("Background/Back") as RectTransform;
            BindTooltipName(storageEffectName);
            LocalizedTMPText.ProtectDynamicOwnership(storageEffectDescription);
            foreach (Graphic graphic in storageEffectTooltip.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        bool opening = !storageEffectTooltip.gameObject.activeSelf;
        if (opening)
        {
            storageEffectTooltip.transform.SetAsLastSibling();
            storageEffectTooltip.gameObject.SetActive(true);
        }

        var slot = selection.GetComponent<BattleBagItemSlotUI>();
        var data = DataManager.Instance;
        var item = data?.ItemDatabase?.Get(slot.ItemId);
        string name = slot.ItemId;
        string description = string.Empty;
        if (item != null)
        {
            name = GameDataLocalization.ItemName(item);
            description = GameDataLocalization.ItemDescription(item);
        }
        else if (data?.CompoundDatabase != null && data.CompoundDatabase.TryGet(slot.ItemId, out var compound))
        {
            name = GameDataLocalization.CompoundName(compound);
            description = GameDataLocalization.CompoundEffectDescription(compound);
        }

        SetStorageEffectText(storageEffectName, name);
        if (storageEffectDescription != null && (opening || lastStorageDescription != description))
        {
            lastStorageDescription = description;
            LocaleTMPFontGuard.Prepare(storageEffectDescription);
            SkillEffectInlineIconUtility.SetTooltipTextWithoutIcons(storageEffectDescription, description);
            storageEffectDescription.ForceMeshUpdate();
            LobbySlotTooltipPosition.ShowLinkedEffects(storageEffectTooltip, storageEffectBody, storageEffectDescription,
                compoundEffectItemPrefab, compoundEffectItems);
        }
        LobbySlotTooltipPosition.Place(storageEffectTooltip, slot.TooltipAnchor, storageEffectBody, placeLeft: true);
    }

    internal void HideStorageEffects()
    {
        ShowingStorageEffects = false;
        if (focusedRecipeSlot != null) focusedRecipeSlot.HideCompoundEffect();
        focusedRecipeSlot = null;
        HideStorageEffectTooltip();
    }

    private void HideStorageEffectTooltip()
    {
        if (storageEffectTooltip != null)
            storageEffectTooltip.gameObject.SetActive(false);
    }

    internal static void BindTooltipName(TMP_Text label)
    {
        if (label == null) return;

        // GameDataLocalization supplies the current item name on each hover.
        if (!label.TryGetComponent<LocalizationAutoBindingIgnore>(out _))
            label.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
        LocalizedTMPText.ProtectDynamicOwnership(label);
        if (label.TryGetComponent<DynamicLocalizedTMPText>(out var writer))
            writer.enabled = false;
    }

    private static bool SetStorageEffectText(TMP_Text label, string value)
    {
        value ??= string.Empty;
        if (label == null || label.text == value)
            return false;

        label.text = value;
        LocaleTMPFontGuard.Prepare(label);
        label.ForceMeshUpdate();
        return true;
    }

    private static void SetRegionLineColors(Graphic[] lines, bool active, Color focusColor, ref Color[] originalColors)
    {
        bool captureColors = originalColors == null;
        originalColors ??= new Color[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            Graphic line = lines[i];
            if (line == null)
                continue;

            if (captureColors)
                originalColors[i] = line.color;

            Color color = active ? focusColor : originalColors[i];
            color.a = line.color.a;
            if (line.color != color)
                line.color = color;
        }
    }

    public void Open()
    {
        if (!LobbyFeatureLocks.TryOpen(LobbyFeature.Crafting))
            return;

        if (LobbyPositionModalInputBlocker.IsBlockedByAnother(this)) return;
        BindSceneObjects(); BindButtons();
        if (panelRoot == null) return;
        LobbyPositionModalInputBlocker.Block(this);
        LobbyPositionSharedModalBackground.ShowForPanel(panelRoot, this, Close);
        panelRoot.SetActive(true); RefreshAll(); RefreshPanelText();
    }

    public void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        LobbyPositionSharedModalBackground.HideForOwner(this);
        selectedSlotIndex = -1;
        ResetStorageSlotVisualStates();
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    public bool ControlsPanel(GameObject panel)
    {
        BindSceneObjects();
        return panel != null && panelRoot == panel;
    }

    private void OnDisable()
    {
        mouseHoveredStorageSlot = null;
        HideStorageEffects();
        SetGamepadRegionHighlight(-1);
        if (automaticClaimCoroutine != null)
        {
            StopCoroutine(automaticClaimCoroutine);
            automaticClaimCoroutine = null;
        }

        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);
    }
    private void OnDestroy()
    {
        LobbyPositionSharedModalBackground.HideForOwner(this);
        LobbyPositionModalInputBlocker.Unblock(this);
    }

    private void RefreshAll()
    {
        nextPassiveRefreshTime = Time.unscaledTime + PassiveRefreshInterval;
        RefreshRows();
        RefreshInventory();
        RefreshCompletion();
    }

    private void RefreshRows()
    {
        LobbyRuntimeData lobby = GetLobby();
        for (int i = 0; i < rows.Length; i++)
        {
            TankRow row = rows[i];
            if (row?.Root == null) continue;
            string slotId = GetSlotId(i);
            bool filled = CultureTankResearchService.TryGetTank(lobby, slotId, out CultureTankResearchRuntimeData slot);
            if (row.Label != null)
                row.Label.text = string.Format(
                    GameLocalization.Get("lobby.culture_tank_number"),
                    i + 1);
            if (row.StateLabel != null)
                row.StateLabel.text = filled
                    ? GameLocalization.Get("lobby.material_inserted")
                    : GameLocalization.Get("lobby.empty");
            Sprite icon = null;
            if (filled) DataManager.Instance?.ItemIconDatabase?.TryGetIcon(slot.ItemId, out icon);
            row.SetIcon(icon);
            row.ApplyVisualState(filled);
            if (row.Button != null) row.Button.interactable = filled && CanMutate();
        }
        if (emptyText != null) emptyText.gameObject.SetActive(false);
        bool canCombine = CanMutate() && lobby != null && lobby.CultureTankResearches.Count == 3 &&
                          string.IsNullOrEmpty(lobby.CompletedCultureTankCombinationId);
        if (combineButton != null)
            combineButton.interactable = canCombine;
        if (combineLabel != null)
            combineLabel.color = canCombine ? Color.white : InactiveRegionLineColor;
    }

    private void SelectRow(int index)
    {
        if (!CanMutate())
            return;

        LobbyRuntimeData lobby = GetLobby();
        if (CultureTankResearchService.TryRemoveIngredient(lobby, GetSlotId(index), out _))
            CompleteIngredientRemoval();
    }

    public bool TryRegisterRecipeMaterial(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return false;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || !CanMutate())
            return false;

        string normalizedItemId = itemId.Trim();

        // 조합식 재료도 Storage 슬롯과 동일하게 토글합니다.
        // 이미 배양조에 들어 있는 재료라면 다시 클릭했을 때 제거합니다.
        if (TryDeregisterIngredient(lobby, normalizedItemId))
            return true;

        return SelectInventoryItem(normalizedItemId);
    }

    public bool TryRegisterRecipeMaterials(string materialId1, string materialId2, string materialId3)
    {
        if (!CanMutate())
            return false;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || !string.IsNullOrWhiteSpace(lobby.CompletedCultureTankCombinationId))
            return false;

        string[] materialIds =
        {
            NormalizeRecipeMaterialId(materialId1),
            NormalizeRecipeMaterialId(materialId2),
            NormalizeRecipeMaterialId(materialId3)
        };

        if (Array.Exists(materialIds, string.IsNullOrEmpty))
            return false;

        CultureTankResearchService.Normalize(lobby);

        // 현재 배양조에 들어 있는 재료까지 포함해, 레시피 3종을 모두 보유했을 때만 한 번에 교체합니다.
        // 재료가 부족하면 기존 배양조 상태는 건드리지 않습니다.
        var availableCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var registeredCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (lobby.BagItemIds != null)
        {
            for (int i = 0; i < lobby.BagItemIds.Count; i++)
                AddRecipeMaterialCount(availableCounts, lobby.BagItemIds[i]);
        }

        if (lobby.CultureTankResearches != null)
        {
            for (int i = 0; i < lobby.CultureTankResearches.Count; i++)
                AddRecipeMaterialCount(registeredCounts, lobby.CultureTankResearches[i]?.ItemId);
        }

        var requiredCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < materialIds.Length; i++)
            AddRecipeMaterialCount(requiredCounts, materialIds[i]);

        bool allRecipeIngredientsRegistered = lobby.CultureTankResearches?.Count == materialIds.Length;
        foreach (KeyValuePair<string, int> required in requiredCounts)
        {
            availableCounts.TryGetValue(required.Key, out int available);
            registeredCounts.TryGetValue(required.Key, out int registered);
            if (available + registered < required.Value)
            {
                ShowInsufficientIngredientsWarning();
                return false;
            }
            allRecipeIngredientsRegistered &= registered == required.Value;
        }

        if (allRecipeIngredientsRegistered)
        {
            ReturnRecipeIngredientsToStorage(lobby);
            AudioManager.Instance?.PlaySfx(materialRemoveSoundId);
            selectedSlotIndex = -1;
            SaveAndPublish();
            RefreshAll();
            return true;
        }

        bool canKeepRegistered = true;
        foreach (KeyValuePair<string, int> registered in registeredCounts)
        {
            if (!requiredCounts.TryGetValue(registered.Key, out int required) || registered.Value > required)
            {
                canKeepRegistered = false;
                break;
            }
        }

        if (!canKeepRegistered)
        {
            ReturnRecipeIngredientsToStorage(lobby);
            registeredCounts.Clear();
        }

        int nextSlot = 0;
        for (int i = 0; i < materialIds.Length; i++)
        {
            string itemId = materialIds[i];
            if (registeredCounts.TryGetValue(itemId, out int registered) && registered > 0)
            {
                registeredCounts[itemId] = registered - 1;
                continue;
            }

            while (nextSlot < materialIds.Length &&
                CultureTankResearchService.TryGetTank(lobby, GetSlotId(nextSlot), out _))
                nextSlot++;

            if (!CultureTankResearchService.TryPlaceIngredient(lobby, GetSlotId(nextSlot++), itemId, out string error))
            {
                Debug.LogWarning($"[LobbyCultureTankPanelPresenter] 레시피 재료 자동 등록 실패: {error}");
                return false;
            }
        }

        PlayIngredientRegisterSound();
        selectedSlotIndex = -1;
        SaveAndPublish();
        RefreshAll();
        return true;
    }

    private static void ReturnRecipeIngredientsToStorage(LobbyRuntimeData lobby)
    {
        if (lobby.CultureTankResearches == null)
            return;

        lobby.BagItemIds ??= new List<string>();
        for (int i = lobby.CultureTankResearches.Count - 1; i >= 0; i--)
        {
            string itemId = NormalizeRecipeMaterialId(lobby.CultureTankResearches[i]?.ItemId);
            if (!string.IsNullOrEmpty(itemId))
                lobby.BagItemIds.Add(itemId);
        }
        lobby.CultureTankResearches.Clear();
    }

    private static string NormalizeRecipeMaterialId(string itemId)
    {
        return string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
    }

    private static void AddRecipeMaterialCount(Dictionary<string, int> counts, string itemId)
    {
        if (counts == null)
            return;

        string normalizedId = NormalizeRecipeMaterialId(itemId);
        if (string.IsNullOrEmpty(normalizedId))
            return;

        counts.TryGetValue(normalizedId, out int count);
        counts[normalizedId] = count + 1;
    }

    private bool SelectInventoryItem(string itemId)
    {
        LobbyRuntimeData lobby = GetLobby();
        bool hasCompletedCombination = !string.IsNullOrWhiteSpace(lobby?.CompletedCultureTankCombinationId);

        if (!CanMutate() || hasCompletedCombination || string.IsNullOrWhiteSpace(itemId))
            return false;

        // Storage의 재료를 바로 클릭하면 선택된 행이 있을 때는 그 행에,
        // 선택된 행이 없을 때는 CultureTankRow_1~3 중 첫 번째 빈 행에 자동 투입합니다.
        int targetSlotIndex = selectedSlotIndex >= 0
            ? selectedSlotIndex
            : FindFirstEmptyTankIndex(lobby);

        if (targetSlotIndex < 0)
        {
            Debug.LogWarning("[LobbyCultureTankPanelPresenter] 비어 있는 배양조가 없습니다.");
            return false;
        }

        if (!CultureTankResearchService.TryPlaceIngredient(lobby, GetSlotId(targetSlotIndex), itemId, out string error))
        {
            Debug.LogWarning($"[LobbyCultureTankPanelPresenter] {error}");
            return false;
        }

        PlayIngredientRegisterSound();
        selectedSlotIndex = -1;
        SaveAndPublish();
        RefreshAll();
        return true;
    }

    private void PlayIngredientRegisterSound()
    {
        if (string.IsNullOrWhiteSpace(ingredientRegisterSoundId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
            return;

        audioManager.PlaySfx(
            ingredientRegisterSoundId,
            Mathf.Clamp01(ingredientRegisterSoundVolume));
    }

    private void Combine()
    {
        if (UIPanelButton.IsMenuPanelOpen || (UIManager.Instance != null && UIManager.Instance.IsConfirmDialogOpen))
            return;

        DataManager data = DataManager.Instance;
        LobbyRuntimeData lobby = GetLobby();
        if (!CanMutate() || IsCraftResultPending || !string.IsNullOrWhiteSpace(lobby?.CompletedCultureTankCombinationId))
        {
            ShowCraftWarning(GameLocalization.Get("lobby.cannot_combine", "\uC9C0\uAE08\uC740 \uC870\uD569\uD560 \uC218 \uC5C6\uC2B5\uB2C8\uB2E4."));
            return;
        }

        if (lobby != null && lobby.CultureTankResearches.Count < 3)
        {
            ShowInsufficientIngredientsWarning();
            return;
        }

        // 이미 완성된 연성제가 남아 있다면 새 생성으로 취급하지 않습니다.
        bool hadCompletedCompound = !string.IsNullOrWhiteSpace(lobby?.CompletedCultureTankCombinationId);
        if (!CultureTankResearchService.TryCombine(lobby, data?.ItemDatabase, data?.CompoundDatabase, out string compoundId, out string error))
        {
            bool invalidRecipe = string.Equals(
                error,
                CultureTankResearchService.InvalidRecipeError,
                StringComparison.Ordinal);

            string warningMessage = invalidRecipe
                ? GameLocalization.Get(
                    LocalizationKeys.Warning.CompoundInvalidRecipe,
                    "조합이 올바르지 않습니다.")
                : GameLocalization.Get("lobby.cannot_combine");

            ShowCraftWarning(warningMessage);
            Debug.LogWarning($"[LobbyCultureTankPanelPresenter] {error}");
            return;
        }

        if (lastCraftWarning != null)
            SettingWarningUI.HideMessageIfShowing(lastCraftWarning);
        lastCraftWarning = null;

        // 조합이 성공한 순간 도감 발견 상태와 Reference 프리팹을 즉시 갱신합니다.
        // completion -> Storage 이동 연출은 별도로 0.5초 뒤 시작됩니다.
        if (!string.IsNullOrWhiteSpace(compoundId) && data != null)
            RecordDiscoveryService.RegisterCompound(data, compoundId);

        selectedSlotIndex = -1;
        SaveAndPublish();
        RefreshAll();
        RefreshCompoundReferenceNow();
        // 버튼 클릭이나 조합 시도만으로는 VFX가 나오지 않도록,
        // 실제 새 연성제 ID가 런타임 완료 상태에 등록되었는지 확인합니다.
        bool compoundCreated = !hadCompletedCompound &&
                               !string.IsNullOrWhiteSpace(compoundId) &&
                               string.Equals(lobby?.CompletedCultureTankCombinationId, compoundId, StringComparison.Ordinal);
        if (compoundCreated)
            PlayCompoundCombineVfx();

        AudioManager.Instance?.PlaySfx(materialCombineSoundId);
    }

    private void ShowInsufficientIngredientsWarning()
    {
        ShowCraftWarning(GameLocalization.Get(
            "warning.compound.ingredients_required",
            "\uC7AC\uB8CC\uAC00 \uBD80\uC871\uD569\uB2C8\uB2E4."));
    }

    private void ShowCraftWarning(string message)
    {
        if (SettingWarningUI.ShowMessage(message))
            lastCraftWarning = message;
    }

    private void PlayCompoundCombineVfx()
    {
        if (compoundCombineVfx == null)
            return;

        // 원본 VFX는 재사용 가능한 템플릿으로 유지하고 복제본만 실행/제거합니다.
        GameObject instance = Instantiate(compoundCombineVfx, compoundCombineVfx.transform.parent, false);
        instance.name = compoundCombineVfx.name + "(CombineVFX)";
        instance.SetActive(true);

        // 모니터는 프리젠터/패널이 꺼져도 복제본의 종료를 감지합니다.
        LobbyCompoundCombineVfxLifetime lifetime = instance.AddComponent<LobbyCompoundCombineVfxLifetime>();
        lifetime.Begin();
    }

    private void ClaimCompletion()
    {
        if (!CultureTankResearchService.TryClaimCompletedCombination(GetLobby(), DataManager.Instance?.CompoundDatabase, out string compoundId, out string error))
        { Debug.LogWarning($"[LobbyCultureTankPanelPresenter] {error}"); return; }

        RecordDiscoveryService.RegisterCompound(DataManager.Instance, compoundId);
        SaveAndPublish();
        RefreshAll();
        RefreshCompoundReferenceNow();
    }

    private static void RefreshCompoundReferenceNow()
    {
        LobbyCompoundReferenceUI[] references = FindObjectsByType<LobbyCompoundReferenceUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < references.Length; i++)
        {
            if (references[i] != null)
                references[i].RefreshNow(true);
        }
    }

    private void RefreshCompletion()
    {
        LobbyRuntimeData lobby = GetLobby();
        string id = lobby?.CompletedCultureTankCombinationId;
        CompoundData recipe = null;
        bool completed = !string.IsNullOrWhiteSpace(id) &&
                         DataManager.Instance?.CompoundDatabase != null &&
                         DataManager.Instance.CompoundDatabase.TryGet(id, out recipe);
        if (completionRoot != null) completionRoot.SetActive(ShouldShowCompletionRoot(completed));
        if (completionIcon != null)
        {
            Sprite icon = null;
            if (completed && DataManager.Instance?.RelicIconDatabase != null)
                DataManager.Instance.RelicIconDatabase.TryGetIcon(recipe.CompoundId, out icon);
            completionIcon.sprite = icon;
            completionIcon.enabled = completed && icon != null;
            completionIcon.preserveAspect = true;
        }
        // 조합 직후 completion에 완성 아이콘을 표시한 뒤 다음 프레임에 자동으로 보관함 수령 연출을 시작합니다.
        if (completionButton != null) completionButton.interactable = false;

        if (completed && CanMutate())
            StartAutomaticClaimIfNeeded();
    }

    private void StartAutomaticClaimIfNeeded()
    {
        if (automaticClaimCoroutine != null)
            return;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || string.IsNullOrWhiteSpace(lobby.CompletedCultureTankCombinationId))
            return;

        automaticClaimCoroutine = StartCoroutine(AutomaticClaimRoutine());
    }

    private IEnumerator AutomaticClaimRoutine()
    {
        // 조합 직후 RefreshCompletion()에서 completion 아이콘을 먼저 갱신합니다.
        // 아이콘이 눈에 들어올 정도의 짧은 시간만 보여준 뒤 Storage 이동 연출을 시작합니다.
        float startDelay = Mathf.Max(0f, compoundTransferStartDelay);
        if (startDelay > 0f)
            yield return new WaitForSecondsRealtime(startDelay);
        else
            yield return null;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || string.IsNullOrWhiteSpace(lobby.CompletedCultureTankCombinationId))
        {
            automaticClaimCoroutine = null;
            yield break;
        }

        // 유물 구매와 동일하게 결과 데이터는 즉시 보관함에 반영하고,
        // completion 위치에서 Storage 아이콘으로 이동하는 연출은 독립적으로 끝까지 재생합니다.
        PlayCompoundTransferEffect();
        automaticClaimCoroutine = null;
        ClaimCompletion();
    }

    private void PlayCompoundTransferEffect()
    {
        if (completionIcon == null ||
            compoundTransferUiTarget == null ||
            screenSpaceTransferEffectPrefab == null)
        {
            return;
        }

        RectTransform sourceRect = completionIcon.rectTransform;
        Camera sourceCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(sourceRect, Camera.main);
        Camera targetCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(compoundTransferUiTarget, Camera.main);
        Vector2 startScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(sourceRect, sourceCamera);
        Vector2 endScreenPosition = ScreenSpaceTransferOrbEffect.GetRectScreenCenter(compoundTransferUiTarget, targetCamera);
        Color rarityColor = ResolveCompletedCompoundRarityColor();

        PlayCompoundTransferStartSound();

        // LobbyRelicShopPresenter와 동일하게 Effect 자신이 코루틴을 실행합니다.
        // 패널 갱신/닫힘과 무관하게 Storage까지 연출이 끝까지 재생됩니다.
        ScreenSpaceTransferOrbEffect effect = Instantiate(screenSpaceTransferEffectPrefab);
        effect.PlayDetached(startScreenPosition, endScreenPosition, rarityColor);
    }

    private void PlayCompoundTransferStartSound()
    {
        if (string.IsNullOrWhiteSpace(compoundTransferStartSoundId))
            return;

        AudioManager audioManager = AudioManager.Instance;
        if (audioManager == null)
            return;

        audioManager.PlaySfx(
            compoundTransferStartSoundId,
            Mathf.Clamp01(compoundTransferStartSoundVolume));
    }

    private Color ResolveCompletedCompoundRarityColor()
    {
        Color fallbackColor = completionIcon != null ? completionIcon.color : Color.white;
        LobbyRuntimeData lobby = GetLobby();
        string compoundId = lobby?.CompletedCultureTankCombinationId;

        if (string.IsNullOrWhiteSpace(compoundId) ||
            DataManager.Instance?.CompoundDatabase == null ||
            !DataManager.Instance.CompoundDatabase.TryGet(compoundId, out CompoundData compoundData) ||
            compoundData == null || string.IsNullOrWhiteSpace(compoundData.Rarity))
        {
            return fallbackColor;
        }

        Color rarityColor;
        if (!RecordPanelUI.TryGetCachedRarityDisplayColor(compoundData.Rarity, out rarityColor))
        {
            RecordPanelUI[] panels = FindObjectsByType<RecordPanelUI>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            rarityColor = panels.Length > 0
                ? panels[0].GetRarityDisplayColor(compoundData.Rarity)
                : fallbackColor;
        }

        rarityColor.a = fallbackColor.a;
        return rarityColor;
    }

    private static ScreenSpaceTransferOrbEffect FindRelicShopTransferEffectPrefab()
    {
        LobbyRelicShopPresenter[] presenters = FindObjectsByType<LobbyRelicShopPresenter>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < presenters.Length; i++)
        {
            LobbyRelicShopPresenter presenter = presenters[i];
            if (presenter != null && presenter.ScreenSpaceTransferEffectPrefab != null)
                return presenter.ScreenSpaceTransferEffectPrefab;
        }

        return null;
    }

    private static RectTransform FindStorageTransferTarget()
    {
        RectTransform[] rects = FindObjectsByType<RectTransform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < rects.Length; i++)
        {
            RectTransform rect = rects[i];
            if (rect == null || !string.Equals(rect.name, "Icon_04", StringComparison.Ordinal))
                continue;

            Transform parent = rect.parent;
            if (parent != null && string.Equals(parent.name, "Lobby_Icon", StringComparison.Ordinal))
                return rect;
        }

        return null;
    }

    private void RefreshInventory()
    {
        EnsureStorageSlots();

        LobbyRuntimeData lobby = GetLobby();
        List<BagItemStack> stacks = BuildStorageStacksIncludingReserved(lobby);
        int stackCount = stacks != null ? stacks.Count : 0;
        int visibleSlotCount = Mathf.Max(StorageMinimumSlotCount, stackCount);
        EnsureStorageSlotCount(visibleSlotCount);

        bool hasCompletedCombination = !string.IsNullOrWhiteSpace(lobby?.CompletedCultureTankCombinationId);
        bool canSelect = CanMutate() && !hasCompletedCombination && HasEmptyTankSlot(lobby);

        for (int i = 0; i < storageSlots.Count; i++)
        {
            BattleBagItemSlotUI slot = storageSlots[i];
            if (slot == null)
                continue;

            string itemId = string.Empty;
            int itemCount = 0;
            if (i < stackCount)
            {
                BagItemStack stack = stacks[i];
                itemId = stack.ItemId;
                itemCount = stack.Count;

                bool needsSetup = !string.Equals(slot.ItemId, stack.ItemId, StringComparison.Ordinal) ||
                                  slot.Quantity != stack.Count;
                if (needsSetup)
                {
                    slot.SetupAllowZeroQuantity(
                        stack.ItemId,
                        stack.Count,
                        OnStorageSlotFocus,
                        OnStorageSlotExit,
                        null);
                }
            }
            else if (slot.HasItem)
            {
                slot.Clear(OnStorageSlotFocus, OnStorageSlotExit, null);
            }

            ApplySlotLine(slot.transform.Find("Line")?.GetComponent<Image>(), itemCount > 0);

            Button button = slot.GetComponent<Button>();
            CultureTankInventorySlotClickRelay relay =
                slot.GetComponent<CultureTankInventorySlotClickRelay>() ??
                slot.gameObject.AddComponent<CultureTankInventorySlotClickRelay>();

            BattleBagItemSlotUI capturedSlot = slot;
            bool selected = slot.HasItem &&
                            !string.IsNullOrWhiteSpace(itemId) &&
                            IsStorageItemSelectedInTank(lobby, itemId);

            relay.Configure(
                button,
                itemId,
                selected || (canSelect && slot.HasItem && itemCount > 0),
                selectedItemId => OnStorageItemClicked(capturedSlot, selectedItemId),
                (draggedItemId, eventData) => TryDropStorageItem(draggedItemId, eventData));

            slot.SetSelected(selected);

            // Refresh 도중 PointerExit 이벤트가 끊겨도 이전 Hover 상태가 남지 않도록
            // 현재 실제 마우스 위치를 기준으로 매번 true/false를 모두 동기화합니다.
            slot.SetHovered(slot.HasItem && IsPointerOverSlot(slot));

            slot.RefreshQuantityVisual();
        }

        if (storageContentRoot is RectTransform contentRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
    }

    private void OnStorageSlotFocus(BattleBagItemSlotUI slot)
    {
        if (slot == null || !slot.HasItem)
            return;

        slot.SetHovered(true);
    }

    private void OnStorageSlotExit(BattleBagItemSlotUI slot)
    {
        if (slot == null)
            return;

        slot.SetHovered(false);
    }

    private bool TryDropStorageItem(string itemId, PointerEventData eventData)
    {
        if (string.IsNullOrWhiteSpace(itemId) || eventData == null)
            return false;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || !CanMutate())
            return false;

        string normalizedItemId = itemId.Trim();

        // 같은 재료를 여러 번 사용하는 조합식은 없으므로 배양조 중복 등록을 막습니다.
        if (IsStorageItemSelectedInTank(lobby, normalizedItemId))
            return false;

        for (int i = 0; i < rows.Length; i++)
        {
            TankRow row = rows[i];
            if (row?.Root == null || !row.Root.activeInHierarchy)
                continue;

            RectTransform rowRect = row.Root.transform as RectTransform;
            if (rowRect == null)
                continue;

            Camera uiCamera = ScreenSpaceTransferOrbEffect.ResolveUiCamera(rowRect, Camera.main);
            if (!RectTransformUtility.RectangleContainsScreenPoint(rowRect, eventData.position, uiCamera))
                continue;

            // 이미 재료가 있는 Row는 드롭으로 덮어쓰지 않습니다.
            if (CultureTankResearchService.TryGetTank(lobby, GetSlotId(i), out _))
                return false;

            if (!CultureTankResearchService.TryPlaceIngredient(
                    lobby,
                    GetSlotId(i),
                    normalizedItemId,
                    out string error))
            {
                Debug.LogWarning($"[LobbyCultureTankPanelPresenter] {error}");
                return false;
            }

            PlayIngredientRegisterSound();
            selectedSlotIndex = -1;
            SaveAndPublish();
            RefreshAll();
            return true;
        }

        return false;
    }

    private void OnStorageItemClicked(BattleBagItemSlotUI slot, string itemId)
    {
        if (slot == null || !slot.HasItem || string.IsNullOrWhiteSpace(itemId))
            return;

        LobbyRuntimeData lobby = GetLobby();
        if (lobby == null || !CanMutate())
            return;

        string normalizedItemId = itemId.Trim();

        // 이미 CultureTankRow에 등록된 재료를 다시 클릭하면 해당 Row에서 제거합니다.
        // 제거 후 RefreshAll()에서 Storage 슬롯 선택 효과도 함께 해제됩니다.
        if (TryDeregisterIngredient(lobby, normalizedItemId))
            return;

        if (!HasEmptyTankSlot(lobby))
            return;

        SelectInventoryItem(normalizedItemId);
    }

    private bool TryDeregisterIngredient(LobbyRuntimeData lobby, string itemId)
    {
        if (!TryRemoveStorageItemFromTank(lobby, itemId))
            return false;

        CompleteIngredientRemoval();
        return true;
    }

    private void CompleteIngredientRemoval()
    {
        AudioManager.Instance?.PlaySfx(materialRemoveSoundId);
        selectedSlotIndex = -1;
        SaveAndPublish();
        RefreshAll();
    }

    private static bool TryRemoveStorageItemFromTank(LobbyRuntimeData lobby, string itemId)
    {
        if (lobby?.CultureTankResearches == null || string.IsNullOrWhiteSpace(itemId))
            return false;

        string normalizedItemId = itemId.Trim();
        for (int i = 0; i < lobby.CultureTankResearches.Count; i++)
        {
            CultureTankResearchRuntimeData research = lobby.CultureTankResearches[i];
            if (research == null || string.IsNullOrWhiteSpace(research.ItemId))
                continue;

            if (!string.Equals(research.ItemId.Trim(), normalizedItemId, StringComparison.Ordinal))
                continue;

            if (string.IsNullOrWhiteSpace(research.TankId))
                return false;

            return CultureTankResearchService.TryRemoveIngredient(lobby, research.TankId, out _);
        }

        return false;
    }

    private void ResetStorageSlotVisualStates()
    {
        for (int i = 0; i < storageSlots.Count; i++)
        {
            BattleBagItemSlotUI slot = storageSlots[i];
            if (slot == null)
                continue;

            slot.SetSelected(false);
            slot.SetHovered(false);
        }
    }


    public bool IsRecipeMaterialSelected(string itemId) => IsStorageItemSelectedInTank(GetLobby(), itemId);

    private static bool IsStorageItemSelectedInTank(LobbyRuntimeData lobby, string itemId)
    {
        if (lobby?.CultureTankResearches == null || string.IsNullOrWhiteSpace(itemId))
            return false;

        string normalizedItemId = itemId.Trim();
        for (int i = 0; i < lobby.CultureTankResearches.Count; i++)
        {
            CultureTankResearchRuntimeData research = lobby.CultureTankResearches[i];
            if (research == null || string.IsNullOrWhiteSpace(research.ItemId))
                continue;

            if (string.Equals(research.ItemId.Trim(), normalizedItemId, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsPointerOverSlot(BattleBagItemSlotUI slot)
    {
        RectTransform rect = slot != null ? slot.RectTransform : null;
        if (rect == null || !rect.gameObject.activeInHierarchy)
            return false;

        if (GamepadNavigationRouter.UsingGamepad)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.transform.IsChildOf(rect);
        }

        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;

        return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, eventCamera);
    }

    private void RefreshPanelText()
    {
        MenuPanelTextRefresher refresher = EnsurePanelTextRefresher(panelRoot);
        if (refresher == null)
            return;

        refresher.RefreshNow();
        refresher.RefreshNextFrame();
    }

    private static MenuPanelTextRefresher EnsurePanelTextRefresher(GameObject panel)
    {
        if (panel == null)
            return null;

        MenuPanelTextRefresher refresher = panel.GetComponent<MenuPanelTextRefresher>();
        return refresher != null ? refresher : panel.AddComponent<MenuPanelTextRefresher>();
    }

    private void BindSceneObjects()
    {
#if UNITY_EDITOR
        // An already-open Lobby scene can still hold the legacy prefab during a script reload.
        if (storageEffectTooltipPrefab != null && storageEffectTooltipPrefab.name == "TooltipPanel")
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath("a374b2ba1caf8ee4e9a6d7e8a9b727d9");
            storageEffectTooltipPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
#endif
        if (panelRoot == null) panelRoot = gameObject;
        Transform root = panelRoot.transform;
        if (compoundTransferUiTarget == null)
            compoundTransferUiTarget = FindStorageTransferTarget();

        if (screenSpaceTransferEffectPrefab == null)
            screenSpaceTransferEffectPrefab = FindRelicShopTransferEffectPrefab();
        // 새 하이어라키에서는 CultureTankPanel 바로 아래에 MixButton, completion, CultureTankRow_1~3, Storage가 위치합니다.
        // contentRoot는 구형 하이어라키 호환용으로만 유지하며, 새 구조 바인딩에는 사용하지 않습니다.
        if (contentRoot == null) contentRoot = Find(root, "Content") as RectTransform;
        Transform storage = Find(root, "Storage");
        if (storage != null)
        {
            Transform scrollView = Find(storage, "Scroll View");
            Transform viewport = Find(scrollView, "Viewport");

            if (storageContentRoot == null)
            {
                storageContentRoot = Find(viewport, "Content");
                if (storageContentRoot == null)
                    storageContentRoot = Find(storage, "Content");
            }

            if (storageScrollRect == null && scrollView != null)
                storageScrollRect = scrollView.GetComponent<ScrollRect>();

            if (storageVerticalScrollbar == null && scrollView != null)
                storageVerticalScrollbar = Find(scrollView, "Scrollbar Vertical")?.GetComponent<Scrollbar>();
        }

        BindStorageScrollView();
        if (combineButton == null)
            combineButton = Find(root, "MixButton")?.GetComponent<Button>();
        if (combineButton == null)
            Debug.LogError("[LobbyCultureTankPanelPresenter] MixButton 오브젝트에 Button 컴포넌트가 필요합니다.", this);

        if (completionRoot == null) completionRoot = Find(root, "completion")?.gameObject;
        if (completionRoot != null)
        {
            // completion에는 씬/프리팹에 미리 설정한 Button을 그대로 사용합니다.
            // 런타임에 Button/Image를 추가하면 기존 클릭 영역과 Graphic 설정이 바뀔 수 있습니다.
            completionButton = completionRoot.GetComponent<Button>();
            if (completionButton == null)
            {
                Debug.LogError("[LobbyCultureTankPanelPresenter] completion 오브젝트에 Button 컴포넌트가 필요합니다.", completionRoot);
            }
            else
            {
                Graphic targetGraphic = completionButton.targetGraphic;
                if (targetGraphic == null)
                    targetGraphic = completionRoot.GetComponent<Graphic>();
                if (targetGraphic == null)
                    targetGraphic = completionRoot.GetComponentInChildren<Graphic>(true);

                if (targetGraphic != null)
                {
                    targetGraphic.raycastTarget = true;
                    completionButton.targetGraphic = targetGraphic;
                }
            }
        }
        if (completionIcon == null && completionRoot != null)
            completionIcon = Find(completionRoot.transform, "icon")?.GetComponent<Image>();
        if (completionIcon == null && completionRoot != null)
            completionIcon = Find(completionRoot.transform, "Image")?.GetComponent<Image>();
        if (completionIcon == null && completionButton != null)
            completionIcon = completionButton.GetComponent<Image>();
        if (rows == null || rows.Length != 3) rows = new TankRow[3];
        for (int i = 0; i < 3; i++)
        {
            rows[i] ??= new TankRow();
            if (rows[i].Root == null) rows[i].Root = Find(root, $"CultureTankRow_{i + 1}")?.gameObject;
            rows[i].Bind();
        }
    }

    private void BindStorageScrollView()
    {
        if (storageScrollRect == null)
            return;

        // 씬/프리팹에서 설정한 Viewport/Content RectTransform 값은 절대 변경하지 않습니다.
        // ScrollRect 참조가 비어 있을 때만 연결하고, 스크롤 기능만 활성화합니다.
        if (storageScrollRect.content == null && storageContentRoot is RectTransform contentRect)
            storageScrollRect.content = contentRect;

        if (storageScrollRect.viewport == null)
        {
            Transform viewportTransform = Find(storageScrollRect.transform, "Viewport");
            if (viewportTransform != null)
                storageScrollRect.viewport = viewportTransform as RectTransform;
        }

        storageScrollRect.horizontal = false;
        storageScrollRect.vertical = true;

        if (storageVerticalScrollbar != null)
        {
            storageVerticalScrollbar.gameObject.SetActive(true);
            storageScrollRect.verticalScrollbar = storageVerticalScrollbar;
            storageScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }
    }

    private void BindButtons()
    {
        if (combineButton != null) { combineButton.onClick.RemoveListener(Combine); combineButton.onClick.AddListener(Combine); }
        if (completionButton != null) completionButton.onClick.RemoveListener(ClaimCompletion);
        for (int i = 0; i < rows.Length; i++)
        {
            int index = i;
            if (rows[i]?.Button == null) continue;
            rows[i].Button.onClick.RemoveAllListeners(); rows[i].Button.onClick.AddListener(() => SelectRow(index));
        }
    }

    private void EnsureStorageSlots()
    {
        if (storageContentRoot == null || storageSlotPrefab == null)
            return;

        // Content 아래에 미리 배치한 StorageSlotUI를 우선 재사용합니다.
        // 기본 표시 수는 12칸이며, 실제 재료가 12종류를 초과할 때만 필요한 만큼 추가로 활성화/생성합니다.
        RegisterExistingStorageSlots();
        EnsureStorageSlotCount(StorageMinimumSlotCount);
    }

    private void RegisterExistingStorageSlots()
    {
        if (storageContentRoot == null)
            return;

        storageSlots.RemoveAll(slot => slot == null);
        if (storageSlots.Count > 0)
            return;

        for (int i = 0; i < storageContentRoot.childCount; i++)
        {
            Transform child = storageContentRoot.GetChild(i);
            BattleBagItemSlotUI slot = child.GetComponent<BattleBagItemSlotUI>();
            if (slot == null)
                continue;

            slot.SetFocusBackColor(UIHoverColor.LobbyBackHighlight);
            storageSlots.Add(slot);
        }
    }

    private void EnsureStorageSlotCount(int targetCount)
    {
        if (storageContentRoot == null || storageSlotPrefab == null)
            return;

        storageSlots.RemoveAll(slot => slot == null);

        while (storageSlots.Count < targetCount)
        {
            int index = storageSlots.Count;
            BattleBagItemSlotUI slot = Instantiate(storageSlotPrefab, storageContentRoot, false);
            slot.name = $"{storageSlotPrefab.name}_{index}";
            slot.gameObject.SetActive(true);
            slot.Clear(null, null, null);
            slot.SetFocusBackColor(UIHoverColor.LobbyBackHighlight);
            storageSlots.Add(slot);
        }

        for (int i = 0; i < storageSlots.Count; i++)
            storageSlots[i].gameObject.SetActive(i < targetCount);
    }

    private static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }

    private List<BagItemStack> BuildStorageStacksIncludingReserved(LobbyRuntimeData lobby)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var activeIds = new HashSet<string>(StringComparer.Ordinal);
        var discoveryOrder = new List<string>();

        if (lobby?.BagItemIds != null)
        {
            for (int i = 0; i < lobby.BagItemIds.Count; i++)
            {
                string rawId = lobby.BagItemIds[i];
                if (string.IsNullOrWhiteSpace(rawId))
                    continue;

                string itemId = rawId.Trim();
                if (activeIds.Add(itemId))
                    discoveryOrder.Add(itemId);

                counts.TryGetValue(itemId, out int count);
                counts[itemId] = count + 1;
            }
        }

        if (lobby?.CultureTankResearches != null)
        {
            for (int i = 0; i < lobby.CultureTankResearches.Count; i++)
            {
                CultureTankResearchRuntimeData research = lobby.CultureTankResearches[i];
                if (research == null || string.IsNullOrWhiteSpace(research.ItemId))
                    continue;

                string itemId = research.ItemId.Trim();
                if (activeIds.Add(itemId))
                    discoveryOrder.Add(itemId);

                if (!counts.ContainsKey(itemId))
                    counts[itemId] = 0;
            }
        }

        // 작업대에 임시 등록한 재료는 실제 확정 소비 전까지 Storage의 원래 슬롯 위치를 유지합니다.
        // 취소 시에도 같은 슬롯에서 0 -> 1로 돌아오도록, 현재 존재하는 ID의 표시 순서를 캐시합니다.
        storageItemOrder.RemoveAll(itemId => !activeIds.Contains(itemId));

        var orderedIds = new HashSet<string>(storageItemOrder, StringComparer.Ordinal);
        for (int i = 0; i < discoveryOrder.Count; i++)
        {
            string itemId = discoveryOrder[i];
            if (orderedIds.Add(itemId))
                storageItemOrder.Add(itemId);
        }

        var stacks = new List<BagItemStack>(storageItemOrder.Count);
        for (int i = 0; i < storageItemOrder.Count; i++)
        {
            string itemId = storageItemOrder[i];
            if (!activeIds.Contains(itemId))
                continue;

            counts.TryGetValue(itemId, out int count);
            stacks.Add(new BagItemStack(itemId, count));
        }

        return stacks;
    }

    private static int FindFirstEmptyTankIndex(LobbyRuntimeData lobby)
    {
        if (lobby == null)
            return -1;

        for (int i = 0; i < 3; i++)
        {
            if (!CultureTankResearchService.TryGetTank(lobby, GetSlotId(i), out _))
                return i;
        }

        return -1;
    }

    private static bool HasEmptyTankSlot(LobbyRuntimeData lobby) => FindFirstEmptyTankIndex(lobby) >= 0;

    private static string GetSlotId(int index) => $"CultureTank{index + 1}";
    public static bool ShouldShowCompletionRoot(bool hasCompletedCombination) => true;
    public static bool CanSelectInventoryItem(bool hasSelectedRow, bool canMutate, bool hasCompletedCombination) =>
        hasSelectedRow && canMutate && !hasCompletedCombination;
    private static LobbyRuntimeData GetLobby() => DataManager.Instance?.LobbyRuntimeStore?.GetOrCreate();
    private static bool CanMutate() => SteamLobbySharedStateSynchronizer.Instance == null || SteamLobbySharedStateSynchronizer.Instance.CanLocalPlayerMutateHostOnlyState();
    private static void SaveAndPublish() { SaveSystem.Instance?.SaveCurrentProgress(); BattleBagPanelUI.RefreshAll(); SteamLobbySharedStateSynchronizer.Instance?.PublishHostSnapshotAfterLocalMutation(); }

    [Serializable]
    private sealed class TankRow
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Image background;
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text stateLabel;
        [SerializeField] private Image itemIcon;
        [SerializeField] private GameObject cultureText;

        private Image hoverBackground;
        private Color normalBackgroundColor;
        private LobbyCultureTankRowHoverRelay hoverRelay;
        private bool filled;

        public GameObject Root { get => root; set => root = value; }
        public Image Background => background;
        public Button Button => button;
        public TMP_Text Label => label;
        public TMP_Text StateLabel => stateLabel;

        public void Bind()
        {
            if (root == null) return;

            Image hierarchyBackline = Find(root.transform, "backline")?.GetComponent<Image>() ??
                                      Find(root.transform, "Backline")?.GetComponent<Image>();
            Image backImage = Find(root.transform, "back")?.GetComponent<Image>() ??
                              Find(root.transform, "Back")?.GetComponent<Image>();
            if (hierarchyBackline != null) background = hierarchyBackline;
            if (background == null) background = backImage ?? root.GetComponent<Image>();

            Image hoverTarget = backImage != background ? backImage : null;
            if (hoverBackground != hoverTarget)
            {
                SetHovered(false);
                hoverBackground = hoverTarget;
                if (hoverBackground != null)
                    normalBackgroundColor = hoverBackground.color;
            }

            if (button == null) button = root.GetComponent<Button>() ?? root.AddComponent<Button>();
            Image clickSurface = root.GetComponent<Image>();
            if (clickSurface == null)
            {
                clickSurface = root.AddComponent<Image>();
                clickSurface.color = Color.clear;
            }
            clickSurface.raycastTarget = true;
            button.targetGraphic = clickSurface;

            if (label == null) label = Find(root.transform, "Label")?.GetComponent<TMP_Text>();
            if (stateLabel == null) stateLabel = Find(root.transform, "StateLabel")?.GetComponent<TMP_Text>();

            if (itemIcon == null) itemIcon = Find(root.transform, "Icon")?.GetComponent<Image>();
            if (itemIcon == null) itemIcon = Find(root.transform, "icon")?.GetComponent<Image>();
            if (itemIcon != null) itemIcon.raycastTarget = false;

            GameObject hierarchyCultureText = Find(root.transform, "Culture_Text")?.gameObject;
            if (hierarchyCultureText != null)
                cultureText = hierarchyCultureText;

            hoverRelay = root.GetComponent<LobbyCultureTankRowHoverRelay>() ??
                         root.AddComponent<LobbyCultureTankRowHoverRelay>();
            hoverRelay.Configure(SetHovered);
        }

        public void SetIcon(Sprite icon)
        {
            if (itemIcon == null) return;

            bool hasIcon = icon != null;
            itemIcon.sprite = icon;
            itemIcon.preserveAspect = true;
            itemIcon.enabled = hasIcon;
            itemIcon.gameObject.SetActive(hasIcon);
        }

        public void ApplyVisualState(bool hasIngredient)
        {
            filled = hasIngredient;

            if (cultureText != null)
                cultureText.SetActive(!hasIngredient);

            if (!hasIngredient && hoverRelay != null)
                hoverRelay.ResetHover();

            ApplySlotLine(background, hasIngredient);
            SetHovered(hoverRelay != null && hoverRelay.IsHovered);
        }

        private void SetHovered(bool isHovered)
        {
            if (hoverBackground != null)
                hoverBackground.color = filled && isHovered ? UIHoverColor.LobbyBackHighlight : normalBackgroundColor;
        }


    }

}

[DisallowMultipleComponent]
public sealed class LobbyCultureTankRowHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Action<bool> onHoverChanged;
    private bool hovered;

    public bool IsHovered => hovered;

    public void Configure(Action<bool> callback)
    {
        onHoverChanged = callback;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        onHoverChanged?.Invoke(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        onHoverChanged?.Invoke(false);
    }

    private void OnDisable() => ResetHover();

    public void ResetHover()
    {
        if (!hovered)
            return;

        hovered = false;
        onHoverChanged?.Invoke(false);
    }
}

// 조합 VFX 복제본 전용 수명 관리. 원본 VFX에는 추가하지 않습니다.
[DisallowMultipleComponent]
public sealed class LobbyCompoundCombineVfxLifetime : MonoBehaviour
{
    private ParticleSystem[] particles;
    private bool started;
    private bool destroying;
    private int elapsedFrames;

    public void Begin()
    {
        particles = GetComponentsInChildren<ParticleSystem>(true);
        started = true;
        elapsedFrames = 0;

        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem particle = particles[i];
            if (particle == null || !particle.gameObject.activeInHierarchy)
                continue;

            particle.Clear(true);
            particle.Play(true);
        }

        // 파티클이 없는 프리팹의 경우 완료를 판단할 수 없으므로 경고합니다.
        if (particles.Length == 0)
            Debug.LogWarning("[LobbyCompoundCombineVfxLifetime] 조합 VFX에 ParticleSystem이 없어 자동 종료를 감지할 수 없습니다.", this);
    }

    private void Update()
    {
        if (!started || destroying || ++elapsedFrames < 2 || particles.Length == 0)
            return;

        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i] != null && particles[i].gameObject.activeInHierarchy && particles[i].IsAlive(true))
                return;
        }

        RemoveInstance();
    }

    private void OnDisable()
    {
        // 외부 애니메이션/스크립트가 복제본을 끄거나 부모가 비활성화되어도 제거합니다.
        RemoveInstance();
    }

    private void RemoveInstance()
    {
        if (destroying)
            return;

        destroying = true;
        Destroy(gameObject);
    }
}
