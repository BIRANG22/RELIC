using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

// 전투 및 이벤트에서 획득한 유물을 캐릭터에게 직접 장착하는 패널입니다.
public sealed class BattleRewardRelicPanelUI : MonoBehaviour
{
    [SerializeField] private Image rarityLine;
    [SerializeField] private Image rewardIcon;
    [SerializeField] private TMP_Text rewardName;
    [SerializeField] private TMP_Text rewardRarity;
    [SerializeField] private TMP_Text rewardEffect;
    [SerializeField] private Transform content;
    [SerializeField] private Color commonColor = Color.white;
    [SerializeField] private Color rareColor = new Color32(81, 157, 228, 255);
    [SerializeField] private Color epicColor = new Color32(165, 107, 221, 255);
    [SerializeField] private Color uniqueColor = new Color32(233, 177, 69, 255);

    [Header("Rarity Color Image")]
    [Tooltip("Optional UI Image whose RGB follows the displayed relic rarity. Its original alpha is preserved.")]
    [SerializeField] private Image rarityColorImage;
    private Image cachedRarityColorImage;
    private Color originalRarityImageColor;

    private GameObject activeRarityIndicatorVfx;

    [Header("Rarity Indicator VFX (item/Itemimage - above Icon)")]
    [Tooltip("Additional rarity VFX spawned in item/Itemimage immediately after Icon, rendered above the icon.")]
    [SerializeField] private GameObject itemIconRarityVfxPrefab;
    [SerializeField] private Vector3 itemIconRarityVfxOffset = Vector3.zero;
    [SerializeField] private Vector3 itemIconRarityVfxScale = Vector3.one;
    private GameObject activeItemIconRarityVfx;

    [Header("Reward Relic Effect Tooltip Position")]
    [Tooltip("Gamepad effect cards stack below the bottom center of item/Background.")]
    [SerializeField] private RectTransform rewardEffectTooltipAnchor;
    [Tooltip("Offset from the bottom center of item/Background. X: right (+), Y: up (+).")]
    [SerializeField] private Vector2 rewardEffectTooltipOffset;
    [Tooltip("Vertical spacing between effect tooltip items.")]
    [SerializeField, Min(0f)] private float rewardEffectTooltipSpacing = 8f;

    public RectTransform RewardEffectTooltipAnchor
    {
        get
        {
            if (rewardEffectTooltipAnchor != null)
                return rewardEffectTooltipAnchor;
            Transform itemRoot = transform.Find("item");
            Transform background = itemRoot != null ? itemRoot.Find("Background") : null;
            return background as RectTransform;
        }
    }
    public Vector2 RewardEffectTooltipOffset => rewardEffectTooltipOffset;
    public float RewardEffectTooltipSpacing => rewardEffectTooltipSpacing;

    [Header("Reward Effect Text Cursor Tooltip")]
    [Tooltip("Horizontal distance from the cursor to the underlined effect tooltip.")]
    [SerializeField, Min(0f)] private float rewardEffectCursorRightGap = 12f;
    [Tooltip("Vertical offset of the underlined effect tooltip relative to the cursor.")]
    [SerializeField] private float rewardEffectCursorTopOffset = 8f;
    public float RewardEffectCursorRightGap => rewardEffectCursorRightGap;
    public float RewardEffectCursorTopOffset => rewardEffectCursorTopOffset;

    [Header("Equipped Relic Tooltip")]
    [SerializeField] private GameObject relicTooltipPrefab;
    [SerializeField] private RectTransform tooltipUI;
    [SerializeField, Min(0f)] private float tooltipSlotGap = 10f;
    private RectTransform tooltipFrame;
    [SerializeField, Min(0f)] private float tooltipScreenEdgePadding = 12f;
    [Header("Tooltip Fade")]
    [SerializeField, Min(0f)] private float tooltipFadeInDuration = 0.2f;
    [SerializeField, Min(0f)] private float tooltipFadeOutDuration = 0.12f;
    private RectTransform activeTooltipSlot;
    private CanvasGroup tooltipCanvasGroup;
    private Coroutine tooltipFadeCoroutine;
    private Vector2Int lastTooltipScreenSize;

    [Serializable]
    private sealed class CharacterReferences
    {
        public Transform root;
        public Image characterIcon;
        public TMP_Text characterName;
        public GameObject select;
        public Image relic01Icon;
        public Image relic02Icon;
        public Image relic03Icon;
        public Image relic04Icon;
        public Image relic05Icon;
        public Image relic06Icon;

        public Image GetRelicIcon(int index)
        {
            switch (index)
            {
                case 0: return relic01Icon;
                case 1: return relic02Icon;
                case 2: return relic03Icon;
                case 3: return relic04Icon;
                case 4: return relic05Icon;
                case 5: return relic06Icon;
                default: return null;
            }
        }
    }

    [Header("content / Char1~3 - inspector references")]
    [SerializeField] private CharacterReferences[] characters = new CharacterReferences[3];

    private readonly CharacterEntry[] entries = new CharacterEntry[3];
    internal bool ShowingGamepadEffects { get; private set; }
    private UnitStatusEffectTooltipUI rewardItemEffectTooltip;
    private string displayedRewardEffectDescription;
    private Matrix4x4 rewardEffectAnchorMatrix;
    private Rect rewardEffectAnchorRect;

    internal void ToggleGamepadEffects(GameObject selected)
    {
        ShowingGamepadEffects = !ShowingGamepadEffects;
        if (selected != null && selected.TryGetComponent(out BattleRelicSlotTooltipHover relicSlot))
            relicSlot.RefreshTooltip();
    }

    internal void CollectGamepadTargets(System.Collections.Generic.List<GameObject> targets)
    {
        foreach (CharacterEntry entry in entries)
        {
            if (entry == null || !GamepadNavigationScope.IsUsable(entry.root))
                continue;

            targets.Add(entry.root);
            foreach (BattleRelicSlotTooltipHover slot in entry.tooltipHovers)
                if (slot != null && slot.HasRelic && GamepadNavigationScope.IsUsable(slot.gameObject))
                    targets.Add(slot.gameObject);
        }
    }

    internal GameObject GetAdjacentGamepadTarget(GameObject selected, Vector2Int direction,
        System.Collections.Generic.List<GameObject> targets)
    {
        if (selected == null)
            return null;

        int character = Array.FindIndex(entries, entry => entry?.root != null && selected.transform.IsChildOf(entry.root.transform));
        if (character < 0)
            return null;

        if (direction.y != 0)
        {
            int step = -direction.y;
            for (int i = character + step; i >= 0 && i < entries.Length; i += step)
                if (entries[i]?.root != null && targets.Contains(entries[i].root))
                    return entries[i].root;
            return selected;
        }

        CharacterEntry row = entries[character];
        int slotIndex = Array.FindIndex(row.tooltipHovers, slot => slot != null && slot.gameObject == selected);
        int slotStep = direction.x;
        int first = slotIndex >= 0 ? slotIndex + slotStep : slotStep > 0 ? 0 : row.tooltipHovers.Length - 1;
        for (int i = first; i >= 0 && i < row.tooltipHovers.Length; i += slotStep)
        {
            BattleRelicSlotTooltipHover slot = row.tooltipHovers[i];
            if (slot != null && targets.Contains(slot.gameObject))
                return slot.gameObject;
        }
        return row.root;
    }
    private BattleRewardData current;
    private Action onResolved;
    private bool resolving;
    private bool firstTutorialRelicDialoguePlayed;
    private bool firstTutorialRelicGuideActive;
    private bool firstTutorialRelicEquipStep;
    public bool FirstTutorialHiltEquipCommitted { get; private set; }
    public bool SecondTutorialKayaEquipCommitted { get; private set; }
    private int tutorialRequiredCharacterIndex = -1;

    public void SetFirstTutorialRelicEquipStep(bool canEquipHilt)
    {
        firstTutorialRelicEquipStep = canEquipHilt;
        if (panelCanvasGroup != null && gameObject.activeInHierarchy && current != null)
            panelCanvasGroup.interactable = canEquipHilt;
        RefreshSlotPreviewVfx();
    }


    [Header("Relic Equip VFX")]
    [Tooltip("VFX appears at the center of the relic slot in content/Char1~3/Relic after equip or replacement.")]
    [SerializeField] private GameObject equippedSlotVfxPrefab;
    [SerializeField] private Vector3 equippedSlotVfxOffset = Vector3.zero;
    [SerializeField] private Vector3 equippedSlotVfxScale = Vector3.one;
    [SerializeField, Min(0f)] private float equipVfxDelay = 0f;
    [SerializeField, Min(0f)] private float slotVfxLifetime = 2f;
    private readonly System.Collections.Generic.List<GameObject> spawnedEquipVfx = new System.Collections.Generic.List<GameObject>();

    [Header("Relic Slot Hover Preview VFX")]
    [Tooltip("Separate VFX shown on the content slot displaying Equip or Replace on hover.")]
    [SerializeField] private GameObject slotPreviewVfxPrefab;
    [SerializeField] private Vector3 slotPreviewVfxOffset = Vector3.zero;
    [SerializeField] private Vector3 slotPreviewVfxScale = Vector3.one;
    private GameObject activeSlotPreviewVfx;
    private int previewCharacterIndex = -1;
    private int previewSlotIndex = -1;
    private BattleRelicSlotTooltipHover previewSelect;



    [Header("Item Intro Animation")]
    [Tooltip("Time item stays at the center of the screen before moving to its original position.")]
    [SerializeField, Min(0f)] private float itemCenterHoldDuration = 0.5f;
    [Tooltip("Time item takes to move from the screen center to its original position.")]
    [SerializeField, Min(0f)] private float itemReturnMoveDuration = 0.5f;
    [Header("Item Intro Fade In")]
    [Tooltip("Duration for the complete item (including its intro VFX) to fade in at screen center.")]
    [SerializeField, Min(0f)] private float itemIntroFadeInDuration = 0.35f;
    private CanvasGroup introItemCanvasGroup;
    private float introItemOriginalAlpha = 1f;
    private bool introItemOriginalInteractable = true;
    private bool introItemOriginalBlocksRaycasts = true;
    [Header("Item Image Intro VFX")]
    [Tooltip("VFX spawned when item/Itemimage/Icon appears at screen center.")]
    [SerializeField] private GameObject itemImageIntroVfxPrefab;
    [SerializeField] private Vector3 itemImageIntroVfxOffset = Vector3.zero;
    [SerializeField] private Vector3 itemImageIntroVfxScale = Vector3.one;
    [SerializeField, Min(0f)] private float itemImageIntroVfxLifetime = 2f;
    [Tooltip("Apply the relic rarity color to all ParticleSystems in the intro VFX prefab.")]
    [SerializeField] private bool tintItemIntroParticlesByRarity = true;
    [Header("Other Panels Fade In")]
    [Tooltip("Fade duration for other panels after the item reaches its original position.")]
    [SerializeField, Min(0f)] private float otherPanelsFadeInDuration = 0.35f;
    private readonly System.Collections.Generic.List<CanvasGroup> introOtherCanvasGroups =
        new System.Collections.Generic.List<CanvasGroup>();
    private readonly System.Collections.Generic.List<float> introOtherOriginalAlphas =
        new System.Collections.Generic.List<float>();
    private readonly System.Collections.Generic.List<bool> introOtherOriginalInteractables = new System.Collections.Generic.List<bool>();
    private readonly System.Collections.Generic.List<bool> introOtherOriginalRaycasts = new System.Collections.Generic.List<bool>();
    private GameObject activeItemImageIntroVfx;
    // 인트로 동안 item 안에서 Itemimage를 뺀 나머지(Background, Name, Effect 등)를 숨겼다가 이동 후 페이드인합니다.
    private readonly System.Collections.Generic.List<CanvasGroup> introItemPartGroups = new System.Collections.Generic.List<CanvasGroup>();
    private readonly System.Collections.Generic.List<float> introItemPartAlphas = new System.Collections.Generic.List<float>();
    private Coroutine itemIntroCoroutine;
    private RectTransform introItemRect;
    private Vector3 introItemOriginalWorldPosition;
    private Vector2 introItemOriginalAnchoredPosition;
    private RectTransform introInputBlocker;
    private readonly System.Collections.Generic.List<GameObject> introHiddenObjects =
        new System.Collections.Generic.List<GameObject>();

    [Header("Equip Close Delay")]
    [SerializeField, Min(0f)] private float equipCloseDelay = 1f;
    [Header("Panel Close Fade")]
    [SerializeField, Min(0f)] private float panelFadeOutDuration = 0.25f;
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [Header("Equipped Relic Icon Pop")]
    [SerializeField, Min(1f)] private float equippedIconStartScale = 1.25f;
    [SerializeField, Min(0f)] private float equippedIconScaleDuration = 0.2f;
    private Coroutine equippedIconScaleCoroutine;
    private Image animatedEquippedIcon;
    private Vector3 animatedIconOriginalScale;
    private Coroutine equipCloseCoroutine;
    private int lockedEquipCharacterIndex = -1;

    [Header("Reward Action Buttons")]
    [SerializeField] private Button extractButton;
    [Tooltip("ExtractButton/Value: displays the Red Dustium earned by extracting the selected relic.")]
    [SerializeField] private TMP_Text extractionValueText;
    [SerializeField] private Button skipButton;
    [Header("Relic Extraction - Red Dustium")]
    [SerializeField, Min(0)] private int commonExtraction = 10;
    [SerializeField, Min(0)] private int rareExtraction = 20;
    [SerializeField, Min(0)] private int epicExtraction = 30;
    [SerializeField, Min(0)] private int uniqueExtraction = 50;
    private Coroutine rewardActionCloseCoroutine;

    [Header("Reward Action Button Lock Appearance")]
    [SerializeField] private Color lockedRewardButtonColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    private readonly System.Collections.Generic.Dictionary<Graphic, Color> rewardButtonOriginalColors =
        new System.Collections.Generic.Dictionary<Graphic, Color>();
    private bool? lastRewardButtonsEnabled;

    private bool AreRewardActionButtonsAvailable =>
        gameObject.activeInHierarchy && current != null && !resolving &&
        itemIntroCoroutine == null && !firstTutorialRelicGuideActive;

    private void UpdateRewardActionButtons(bool force = false)
    {
        bool enabled = AreRewardActionButtonsAvailable;
        if (!force && lastRewardButtonsEnabled == enabled) return;
        lastRewardButtonsEnabled = enabled;
        SetRewardActionButtonState(extractButton, enabled);
        SetRewardActionButtonState(skipButton, enabled);
        if (extractButton != null)
        {
            ExtractButtonHoverReveal hover = extractButton.GetComponent<ExtractButtonHoverReveal>();
            if (hover != null) hover.SetInteractionEnabled(enabled);
        }
    }

    private void SetRewardActionButtonState(Button button, bool enabled)
    {
        if (button == null) return;
        button.interactable = enabled;
        string[] parts = { "back (1)", "back (2)", "front", "Text (TMP)" };
        foreach (string part in parts)
        {
            Transform child = button.transform.Find(part);
            Graphic graphic = child != null ? child.GetComponent<Graphic>() : null;
            if (graphic == null) continue;
            if (!rewardButtonOriginalColors.ContainsKey(graphic))
                rewardButtonOriginalColors.Add(graphic, graphic.color);
            graphic.color = enabled ? rewardButtonOriginalColors[graphic] : lockedRewardButtonColor;
        }
        foreach (DBAudioSource audio in button.GetComponentsInChildren<DBAudioSource>(true))
            audio.SetInteractionEnabled(enabled);
        foreach (UIChildHoverTransform hover in button.GetComponentsInChildren<UIChildHoverTransform>(true))
        {
            if (!enabled) hover.ApplyDefaultImmediately();
            hover.enabled = enabled;
        }
    }

    private void BindRewardActionButtons()
    {
        if (extractButton == null) extractButton = transform.Find("ExtractButton")?.GetComponent<Button>();
        if (skipButton == null) skipButton = transform.Find("SkipButton")?.GetComponent<Button>();
        if (extractionValueText == null)
            extractionValueText = transform.Find("ExtractButton/Value")?.GetComponent<TMP_Text>();
        if (extractButton != null)
        {
            extractButton.onClick.RemoveListener(ExtractReward);
            extractButton.onClick.AddListener(ExtractReward);

            // ExtractButton hover: reveal the two gold icons and the value label.
            ExtractButtonHoverReveal hover = extractButton.GetComponent<ExtractButtonHoverReveal>();
            if (hover == null) hover = extractButton.gameObject.AddComponent<ExtractButtonHoverReveal>();
            hover.Configure();
        }
        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(SkipReward);
            skipButton.onClick.AddListener(SkipReward);
        }
        UpdateRewardActionButtons(true);
    }

    public void SkipReward()
    {
        if (current == null || resolving || itemIntroCoroutine != null || firstTutorialRelicGuideActive) return;
        resolving = true;
        UpdateRewardActionButtons();
        ClearRarityIndicatorVfx();
        rewardActionCloseCoroutine = StartCoroutine(CloseWithoutEquip());
    }

    public void ExtractReward()
    {
        BattleRewardData reward = current;
        if (reward == null || resolving || itemIntroCoroutine != null || firstTutorialRelicGuideActive) return;

        UIManager ui = UIManager.Instance;
        RelicDatabase relics = DataManager.Instance?.RelicDatabase;
        if (ui == null || ui.IsConfirmDialogOpen || relics == null ||
            !relics.TryGet(reward.RewardId, out RelicData relic) || relic == null)
            return;

        int amount = BattleRelicExtractionService.GetExtractionAmount(
            relic, commonExtraction, rareExtraction, epicExtraction, uniqueExtraction);
        ui.ShowConfirmDialog(
            GameLocalization.Get("battle.confirm_extract_relic", "유물을 추출하시겠습니까?"),
            () =>
            {
                ui.HideConfirmDialog();
                ConfirmExtraction(reward);
            },
            ui.HideConfirmDialog,
            dustiumAmount: amount);
    }

    private void ConfirmExtraction(BattleRewardData reward)
    {
        if (!isActiveAndEnabled || !ReferenceEquals(current, reward) || resolving ||
            itemIntroCoroutine != null || firstTutorialRelicGuideActive)
            return;

        DataManager dataManager = DataManager.Instance;
        if (dataManager == null ||
            !BattleRelicExtractionService.TryExtract(
                dataManager.BattleRuntimeStore,
                dataManager.RelicDatabase,
                current.RewardId,
                commonExtraction,
                rareExtraction,
                epicExtraction,
                uniqueExtraction,
                out int amount))
        {
            Debug.LogError($"[BattleRewardRelicPanelUI] Relic extraction failed. RelicId:{current.RewardId}", this);
            return;
        }

        resolving = true;
        UpdateRewardActionButtons();
        ClearRarityIndicatorVfx();
        BattleGoldHudUI.RefreshAll();
        Debug.Log($"[BattleRewardRelicPanelUI] Extracted relic. RelicId:{current.RewardId} Remnant:{amount}", this);
        rewardActionCloseCoroutine = StartCoroutine(CloseWithoutEquip());
    }

    private IEnumerator CloseWithoutEquip()
    {
        HideEquippedRelicTooltip();
        ClearSlotPreviewVfx();
        EnsurePanelCanvasGroup();
        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = false;
        yield return FadeOutPanel();
        rewardActionCloseCoroutine = null;
        Action callback = onResolved;
        onResolved = null;
        current = null;
        gameObject.SetActive(false);
        callback?.Invoke();
    }


    private sealed class CharacterEntry
    {
        public GameObject root;
        public string id;
        public Image icon;
        public TMP_Text name;
        public GameObject select;
        public Button button;
        public Image[] relics = new Image[6];
        public Image[] relicLines = new Image[6];
        public BattleRelicSlotTooltipHover[] tooltipHovers = new BattleRelicSlotTooltipHover[6];
        public int hoveredSlot = -1;
        public bool characterHovered;
    }

    private void Awake()
    {
        Bind();
        BindRewardActionButtons();
        EnsurePanelCanvasGroup();
    }

    private void EnsurePanelCanvasGroup()
    {
        if (panelCanvasGroup == null)
            panelCanvasGroup = GetComponent<CanvasGroup>();
        if (panelCanvasGroup == null)
            panelCanvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private IEnumerator FadeOutPanel()
    {
        EnsurePanelCanvasGroup();
        float initialAlpha = panelCanvasGroup.alpha;
        float duration = Mathf.Max(0f, panelFadeOutDuration);
        if (duration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = t * t * (3f - 2f * t);
                panelCanvasGroup.alpha = Mathf.Lerp(initialAlpha, 0f, t);
                yield return null;
            }
        }
        panelCanvasGroup.alpha = 0f;
    }

    private void Start()
    {
        if (current == null && gameObject.activeSelf) gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        ShowingGamepadEffects = false;
        HideRewardItemEffectTooltips();
        ResetItemIntro();
        RestoreRarityColorImage();
        ClearRarityIndicatorVfx();
        if (rewardActionCloseCoroutine != null)
        {
            StopCoroutine(rewardActionCloseCoroutine);
            rewardActionCloseCoroutine = null;
        }
        if (equipCloseCoroutine != null)
        {
            StopCoroutine(equipCloseCoroutine);
            equipCloseCoroutine = null;
        }
        lockedEquipCharacterIndex = -1;
        ClearEquipVfx();
        ClearSlotPreviewVfx();
        RestoreEquippedIconScale();
        lastRewardButtonsEnabled = null;
        if (panelCanvasGroup != null)
        {
            panelCanvasGroup.alpha = 1f;
            panelCanvasGroup.interactable = true;
            panelCanvasGroup.blocksRaycasts = true;
        }
    }

    internal bool IsShowingReward => isActiveAndEnabled && current != null;

    public static bool TryOpenRelicReward(string relicId, Action callback = null)
    {
        if (string.IsNullOrWhiteSpace(relicId) || DataManager.Instance?.RelicDatabase == null) return false;
        if (!DataManager.Instance.RelicDatabase.TryGet(relicId.Trim(), out RelicData relic) || relic == null) return false;
        BattleRewardRelicPanelUI panel = FindFirstObjectByType<BattleRewardRelicPanelUI>(FindObjectsInactive.Include);
        if (panel == null || panel.current != null) return false;
        Sprite icon = null;
        DataManager.Instance.RelicIconDatabase?.TryGetIcon(relicId.Trim(), out icon);
        panel.Open(new BattleRewardData { Type = BattleRewardType.Relic, RewardId = relicId.Trim(), Icon = icon }, callback);
        return true;
    }

    public void Open(BattleRewardData reward, Action callback)
    {
        if (reward == null || reward.Type != BattleRewardType.Relic || current != null) return;
        Bind();
        current = reward;
        onResolved = callback;
        resolving = false;
        lockedEquipCharacterIndex = -1;
        firstTutorialRelicGuideActive = false;
        firstTutorialRelicEquipStep = false;
        FirstTutorialHiltEquipCommitted = false;
        SecondTutorialKayaEquipCommitted = false;
        tutorialRequiredCharacterIndex = -1;
        if (equipCloseCoroutine != null)
        {
            StopCoroutine(equipCloseCoroutine);
            equipCloseCoroutine = null;
        }
        ResetItemIntro();
        ClearRarityIndicatorVfx();
        ClearEquipVfx();
        ClearSlotPreviewVfx();
        EnsurePanelCanvasGroup();
        panelCanvasGroup.alpha = 1f;
        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        BattleUIBlurRootCollector.ConfigureForPanel(gameObject);
        BattleUiGroups.Show(gameObject);
        // 활성화 후에도 새 하이어라키의 텍스트를 다시 연결하여 갱신합니다.
        Bind();
        BindRewardActionButtons();
        Refresh();
        SpawnRarityIndicatorVfx();
        transform.SetAsLastSibling();
        BeginItemIntro();
        UpdateRewardActionButtons();
    }

    // Preserve the original active state of the other direct children.
    // Their active states are restored after the item reaches its original position.
    private void BeginItemIntro()
    {
        introItemRect = transform.Find("item") as RectTransform;
        if (introItemRect == null)
        {
            Debug.LogWarning("[BattleRewardRelicPanelUI] item RectTransform not found; intro skipped.", this);
            return;
        }

        SetIntroInputBlocked(true);
        Canvas.ForceUpdateCanvases();
        introItemOriginalWorldPosition = introItemRect.position;
        introItemOriginalAnchoredPosition = introItemRect.anchoredPosition;

        RectTransform parentRect = introItemRect.parent as RectTransform;
        Canvas canvas = GetComponentInParent<Canvas>();
        Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
        Camera camera = rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : rootCanvas.worldCamera;
        Vector3 centerWorld;
        if (parentRect == null || !RectTransformUtility.ScreenPointToWorldPointInRectangle(
                parentRect, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), camera, out centerWorld))
        {
            centerWorld = introItemOriginalWorldPosition;
        }

        introHiddenObjects.Clear();
        for (int i = 0; i < transform.childCount; i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child == introItemRect.gameObject || child == introInputBlocker.gameObject || !child.activeSelf) continue;
            introHiddenObjects.Add(child);
            child.SetActive(false);
        }

        // Display the complete item hierarchy from the start of the intro.
        // Keep every other panel hidden until the item finishes returning.
        introItemRect.gameObject.SetActive(true);
        introItemCanvasGroup = introItemRect.GetComponent<CanvasGroup>();
        if (introItemCanvasGroup == null)
            introItemCanvasGroup = introItemRect.gameObject.AddComponent<CanvasGroup>();
        introItemOriginalAlpha = introItemCanvasGroup.alpha;
        introItemOriginalInteractable = introItemCanvasGroup.interactable;
        introItemOriginalBlocksRaycasts = introItemCanvasGroup.blocksRaycasts;
        introItemCanvasGroup.alpha = 0f;
        introItemCanvasGroup.interactable = false;
        introItemCanvasGroup.blocksRaycasts = false;
        introItemRect.position = centerWorld;
        HideIntroItemParts();
        SpawnItemImageIntroVfx();
        panelCanvasGroup.interactable = false;
        // Keep the opening reward panel as an input shield. Disabling raycast
        // blocking here lets hover/click events pass through to the shop UI.
        panelCanvasGroup.blocksRaycasts = true;
        itemIntroCoroutine = StartCoroutine(AnimateItemIntro(centerWorld));
        UpdateRewardActionButtons();
    }

    private IEnumerator AnimateItemIntro(Vector3 centerWorld)
    {
        // Fade in the whole item while it rests at screen center. If the configured
        // hold is shorter than the fade, finish the fade before moving.
        float fadeDuration = Mathf.Max(0f, itemIntroFadeInDuration);
        float centerDuration = Mathf.Max(0f, itemCenterHoldDuration, fadeDuration);
        float centerElapsed = 0f;
        while (centerElapsed < centerDuration)
        {
            centerElapsed += Time.unscaledDeltaTime;
            float progress = fadeDuration <= 0f ? 1f : Mathf.Clamp01(centerElapsed / fadeDuration);
            progress = progress * progress * (3f - 2f * progress);
            if (introItemCanvasGroup != null)
                introItemCanvasGroup.alpha = introItemOriginalAlpha * progress;
            yield return null;
        }
        if (introItemCanvasGroup != null)
            introItemCanvasGroup.alpha = introItemOriginalAlpha;

        // Keep the rest of the panel hidden throughout the movement.
        float duration = Mathf.Max(0f, itemReturnMoveDuration);
        if (introItemRect != null && duration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = t * t * (3f - 2f * t);
                introItemRect.position = Vector3.LerpUnclamped(centerWorld, introItemOriginalWorldPosition, t);
                yield return null;
            }
        }
        if (introItemRect != null)
            introItemRect.anchoredPosition = introItemOriginalAnchoredPosition;
        // Reveal other UI only when the item has reached its final position.
        yield return FadeInOtherIntroObjects();
        // The content hierarchy has just been re-enabled by the intro.
        // Refresh names after its localization/OnEnable callbacks have run.
        RefreshCharacterNames();
        SetIntroInputBlocked(false);
        RestoreIntroItemCanvasGroup();
        introItemRect = null;
        RefreshSlotPreviewVfx();

        // Both "Gain" and direct relic selection arrive here. Wait until the
        // entire panel entrance animation finishes, then play the dialogue once.
        // Keep the relic panel non-interactive while dialogue is on screen.
        MapRuntimeData map = DataManager.Instance?.MapRuntimeStore?.Get();
        bool isFirstTutorialRelic =
            !firstTutorialRelicDialoguePlayed &&
            string.Equals(map?.CurrentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.OpeningBattle), StringComparison.OrdinalIgnoreCase) &&
            TutorialBattleSequence.HasTutorialRewardSteps(TutorialMapRoute.GetMapId(TutorialRoomProfile.OpeningBattle), "Tutorial_01", 16, 17);
        bool isSecondTutorialRelic =
            string.Equals(map?.CurrentMapId, TutorialMapRoute.GetMapId(TutorialRoomProfile.KayaEvent), StringComparison.OrdinalIgnoreCase) &&
            TutorialBattleSequence.HasTutorialRewardSteps(TutorialMapRoute.GetMapId(TutorialRoomProfile.KayaEvent), "Tutorial_02", 3, 4);
        if (isFirstTutorialRelic || isSecondTutorialRelic)
        {
            if (isFirstTutorialRelic) firstTutorialRelicDialoguePlayed = true;
            firstTutorialRelicGuideActive = true;
            tutorialRequiredCharacterIndex = isSecondTutorialRelic ? 1 : 0;
            TutorialBattleSequence tutorial = TutorialBattleSequence.FindOrCreateForReward(this);
            if (tutorial != null)
            {
                if (isSecondTutorialRelic)
                    yield return tutorial.PlaySecondTutorialRelicRewardDialogue();
                else
                    yield return tutorial.PlayFirstRelicRewardDialogue();
            }
            TutorialFocusGuideRunner rewardGuide = FindFirstObjectByType<TutorialFocusGuideRunner>(FindObjectsInactive.Include);
            if (rewardGuide == null)
            {
                // Index01 normally creates the runner. Starting from the reward
                // phase skips that entry point, so initialize it on demand.
                BattleSceneController sceneController = FindFirstObjectByType<BattleSceneController>(FindObjectsInactive.Include);
                if (sceneController != null)
                    rewardGuide = sceneController.gameObject.AddComponent<TutorialFocusGuideRunner>();
            }
            if (rewardGuide != null)
            {
                if (isSecondTutorialRelic)
                    yield return rewardGuide.PlaySecondTutorialRelicRewardGuide(this);
                else
                    yield return rewardGuide.PlayFirstRelicRewardGuide(this);
            }
            else
                Debug.LogWarning("[BattleRewardRelicPanelUI] BattleSceneController unavailable: reward tutorial skipped.", this);
            firstTutorialRelicGuideActive = false;
            tutorialRequiredCharacterIndex = -1;
        }

        panelCanvasGroup.interactable = true;
        panelCanvasGroup.blocksRaycasts = true;
        itemIntroCoroutine = null;
        UpdateRewardActionButtons();
    }

    private IEnumerator FadeInOtherIntroObjects()
    {
        RestoreOtherIntroAlpha();
        for (int i = 0; i < introHiddenObjects.Count; i++)
        {
            GameObject child = introHiddenObjects[i];
            if (child == null) continue;
            CanvasGroup group = child.GetComponent<CanvasGroup>();
            if (group == null) group = child.AddComponent<CanvasGroup>();
            introOtherCanvasGroups.Add(group);
            introOtherOriginalAlphas.Add(group.alpha);
            introOtherOriginalInteractables.Add(group.interactable);
            introOtherOriginalRaycasts.Add(group.blocksRaycasts);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            child.SetActive(true);
        }
        introHiddenObjects.Clear();
        // Names must be correct before the content fade makes them visible.
        RefreshCharacterNames();

        float duration = Mathf.Max(0f, otherPanelsFadeInDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            for (int i = 0; i < introOtherCanvasGroups.Count; i++)
                if (introOtherCanvasGroups[i] != null)
                    introOtherCanvasGroups[i].alpha = introOtherOriginalAlphas[i] * t;
            for (int i = 0; i < introItemPartGroups.Count; i++)
                if (introItemPartGroups[i] != null)
                    introItemPartGroups[i].alpha = introItemPartAlphas[i] * t;
            yield return null;
        }
        RestoreOtherIntroAlpha();
        RestoreIntroItemParts();
    }

    // 가운데 등장과 이동 중에는 item 안에서 Itemimage만 보이도록 나머지 자식을 투명하게 둡니다.
    private void HideIntroItemParts()
    {
        RestoreIntroItemParts();
        if (introItemRect == null) return;
        for (int i = 0; i < introItemRect.childCount; i++)
        {
            Transform part = introItemRect.GetChild(i);
            if (part.name == "Itemimage" || !part.gameObject.activeSelf) continue;
            CanvasGroup group = part.GetComponent<CanvasGroup>();
            if (group == null) group = part.gameObject.AddComponent<CanvasGroup>();
            introItemPartGroups.Add(group);
            introItemPartAlphas.Add(group.alpha);
            group.alpha = 0f;
        }
    }

    private void RestoreIntroItemParts()
    {
        for (int i = 0; i < introItemPartGroups.Count; i++)
            if (introItemPartGroups[i] != null)
                introItemPartGroups[i].alpha = introItemPartAlphas[i];
        introItemPartGroups.Clear();
        introItemPartAlphas.Clear();
    }

    private void RestoreOtherIntroAlpha()
    {
        for (int i = 0; i < introOtherCanvasGroups.Count; i++)
        {
            CanvasGroup group = introOtherCanvasGroups[i];
            if (group == null) continue;
            group.alpha = introOtherOriginalAlphas[i];
            group.interactable = introOtherOriginalInteractables[i];
            group.blocksRaycasts = introOtherOriginalRaycasts[i];
        }
        introOtherCanvasGroups.Clear();
        introOtherOriginalAlphas.Clear();
        introOtherOriginalInteractables.Clear();
        introOtherOriginalRaycasts.Clear();
    }

    private void RestoreOtherIntroObjects()
    {
        RestoreOtherIntroAlpha();
        foreach (GameObject child in introHiddenObjects)
            if (child != null) child.SetActive(true);
        introHiddenObjects.Clear();
    }

    private void ApplyRarityColorImage(RelicData relic)
    {
        if (rarityColorImage == null || relic == null)
            return;

        if (cachedRarityColorImage != rarityColorImage)
        {
            cachedRarityColorImage = rarityColorImage;
            originalRarityImageColor = rarityColorImage.color;
        }

        Color rarityColor = GetCurrentRelicRarityColor();
        rarityColorImage.color = new Color(
            rarityColor.r, rarityColor.g, rarityColor.b, originalRarityImageColor.a);
    }

    private void RestoreRarityColorImage()
    {
        if (cachedRarityColorImage != null)
            cachedRarityColorImage.color = originalRarityImageColor;
    }

    private void SpawnRarityIndicatorVfx()
    {
        ClearRarityIndicatorVfx();
        if (current == null) return;

        Color color = GetCurrentRelicRarityColor();
        if (itemIconRarityVfxPrefab != null)
        {
            Transform itemImage = transform.Find("item/Itemimage");
            Transform icon = itemImage != null ? itemImage.Find("Icon") : null;
            if (itemImage != null && icon != null)
            {
                activeItemIconRarityVfx = CreateRarityIndicatorVfx(
                    itemIconRarityVfxPrefab, itemImage, itemIconRarityVfxOffset,
                    itemIconRarityVfxScale, "_ItemIconRarityVFX", color);
                // Direct sibling of Icon, drawn immediately above it within Itemimage.
                activeItemIconRarityVfx.transform.SetSiblingIndex(icon.GetSiblingIndex() + 1);
            }
            else
                Debug.LogWarning("[BattleRewardRelicPanelUI] item/Itemimage/Icon not found for icon rarity VFX.", this);
        }
    }

    private static GameObject CreateRarityIndicatorVfx(GameObject prefab, Transform parent,
        Vector3 offset, Vector3 scale, string suffix, Color color)
    {
        GameObject instance = Instantiate(prefab, parent, false);
        instance.name = prefab.name + suffix;
        instance.transform.localPosition = offset;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = scale;

        foreach (ParticleSystem particle in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color);
        }
        foreach (Graphic graphic in instance.GetComponentsInChildren<Graphic>(true))
        {
            Color original = graphic.color;
            graphic.color = new Color(color.r, color.g, color.b, original.a);
            graphic.raycastTarget = false;
        }
        foreach (SpriteRenderer renderer in instance.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Color original = renderer.color;
            renderer.color = new Color(color.r, color.g, color.b, original.a);
        }
        CanvasGroup group = instance.GetComponent<CanvasGroup>();
        if (group == null) group = instance.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        instance.SetActive(true);
        return instance;
    }

    private Color GetCurrentRelicRarityColor()
    {
        if (current == null || DataManager.Instance?.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(current.RewardId, out RelicData relic) || relic == null)
            return commonColor;
        switch (RelicRarityUtility.GetRevealRank(ParseRarity(relic.Rarity)))
        {
            case 2: return rareColor;
            case 3: return epicColor;
            case 4: return uniqueColor;
            default: return commonColor;
        }
    }

    private void ClearRarityIndicatorVfx()
    {
        if (activeRarityIndicatorVfx != null)
        {
            activeRarityIndicatorVfx.SetActive(false);
            Destroy(activeRarityIndicatorVfx);
            activeRarityIndicatorVfx = null;
        }
        if (activeItemIconRarityVfx != null)
        {
            activeItemIconRarityVfx.SetActive(false);
            Destroy(activeItemIconRarityVfx);
            activeItemIconRarityVfx = null;
        }
    }

    private void SpawnItemImageIntroVfx()
    {
        if (itemImageIntroVfxPrefab == null || introItemRect == null) return;
        // Spawn at the complete item's visual center, outside any child Mask.
        Vector3 center = introItemRect.TransformPoint(introItemRect.rect.center);
        activeItemImageIntroVfx = Instantiate(itemImageIntroVfxPrefab, introItemRect, false);
        activeItemImageIntroVfx.name = itemImageIntroVfxPrefab.name + "_ItemIntroVFX";
        activeItemImageIntroVfx.transform.position = center + introItemRect.TransformVector(itemImageIntroVfxOffset);
        activeItemImageIntroVfx.transform.localRotation = Quaternion.identity;
        activeItemImageIntroVfx.transform.localScale = itemImageIntroVfxScale;
        activeItemImageIntroVfx.transform.SetAsLastSibling();
        if (tintItemIntroParticlesByRarity)
            ApplyIntroParticleRarityColor(activeItemImageIntroVfx);
        activeItemImageIntroVfx.SetActive(true);
        if (itemImageIntroVfxLifetime > 0f)
            Destroy(activeItemImageIntroVfx, itemImageIntroVfxLifetime);
    }

    private void ApplyIntroParticleRarityColor(GameObject vfx)
    {
        if (vfx == null || current == null || DataManager.Instance?.RelicDatabase == null)
            return;

        if (!DataManager.Instance.RelicDatabase.TryGet(current.RewardId, out RelicData relic) || relic == null)
            return;

        Color rarityColor;
        switch (RelicRarityUtility.GetRevealRank(ParseRarity(relic.Rarity)))
        {
            case 2: rarityColor = rareColor; break;
            case 3: rarityColor = epicColor; break;
            case 4: rarityColor = uniqueColor; break;
            default: rarityColor = commonColor; break;
        }

        // Change only the instantiated VFX. Keep the prefab asset unchanged.
        foreach (ParticleSystem particles in vfx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(rarityColor);
        }
    }

    private void RestoreIntroItemCanvasGroup()
    {
        RestoreIntroItemParts();
        if (introItemCanvasGroup == null) return;
        introItemCanvasGroup.alpha = introItemOriginalAlpha;
        introItemCanvasGroup.interactable = introItemOriginalInteractable;
        introItemCanvasGroup.blocksRaycasts = introItemOriginalBlocksRaycasts;
        introItemCanvasGroup = null;
    }

    private void ResetItemIntro()
    {
        SetIntroInputBlocked(false);
        if (activeItemImageIntroVfx != null)
        {
            Destroy(activeItemImageIntroVfx);
            activeItemImageIntroVfx = null;
        }
        if (itemIntroCoroutine != null)
        {
            StopCoroutine(itemIntroCoroutine);
            itemIntroCoroutine = null;
        }
        RestoreIntroItemCanvasGroup();
        if (introItemRect != null)
        {
            introItemRect.anchoredPosition = introItemOriginalAnchoredPosition;
            introItemRect = null;
        }
        RestoreOtherIntroObjects();
    }

    private void SetIntroInputBlocked(bool blocked)
    {
        if (introInputBlocker == null)
        {
            if (!blocked)
                return;

            GameObject blocker = new GameObject(
                "__IntroInputBlocker",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            introInputBlocker = blocker.GetComponent<RectTransform>();
            introInputBlocker.SetParent(transform, false);
            introInputBlocker.anchorMin = Vector2.zero;
            introInputBlocker.anchorMax = Vector2.one;
            introInputBlocker.offsetMin = Vector2.zero;
            introInputBlocker.offsetMax = Vector2.zero;

            Image blockerImage = blocker.GetComponent<Image>();
            blockerImage.color = Color.clear;
            blockerImage.raycastTarget = true;
        }

        // Keep the shield behind the animated item while still covering the
        // full panel area for EventSystem raycasts.
        if (blocked)
            introInputBlocker.SetAsFirstSibling();
        introInputBlocker.gameObject.SetActive(blocked);
    }

    private static TMP_Text FindText(Transform target)
    {
        if (target == null) return null;
        TMP_Text text = target.GetComponent<TMP_Text>();
        // TMP SubMeshUI is not a primary text label. Do not bind a submesh as Name.
        return text != null ? text : target.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    private void Bind()
    {
        Transform item = transform.Find("item");
        rarityLine = rarityLine != null ? rarityLine : item?.Find("Background/Line2")?.GetComponent<Image>();
        rewardIcon = rewardIcon != null ? rewardIcon : item?.Find("Itemimage/Icon")?.GetComponent<Image>();
        rewardName = rewardName != null ? rewardName : FindText(item?.Find("Name"));
        rewardRarity = rewardRarity != null ? rewardRarity : FindText(item?.Find("Rarity"));
        rewardEffect = rewardEffect != null ? rewardEffect : FindText(item?.Find("Effect"));
        // Support both the old Contant hierarchy and the renamed content hierarchy.
        // 이전 프리팹에서 직렬화된 참조가 남아 있을 수 있어 현재 하이어라키를 우선합니다.
        Transform currentContent = transform.Find("content") ?? transform.Find("Contant") ?? transform.Find("Content");
        if (currentContent != null) content = currentContent;
        if (tooltipUI == null && relicTooltipPrefab != null && Application.isPlaying)
        {
            var view = Instantiate(relicTooltipPrefab, transform, false);
            tooltipUI = (RectTransform)view.transform;
            tooltipUI.pivot = new Vector2(0.5f, 0.5f);
            view.SetActive(false);
        }
        if (tooltipUI == null)
            tooltipUI = transform.Find("TooltipUI") as RectTransform;
        if (tooltipUI != null)
        {
            tooltipCanvasGroup = tooltipUI.GetComponent<CanvasGroup>();
            if (tooltipCanvasGroup == null)
                tooltipCanvasGroup = tooltipUI.gameObject.AddComponent<CanvasGroup>();
            tooltipCanvasGroup.interactable = false;
            tooltipCanvasGroup.blocksRaycasts = false;
            if (!tooltipUI.gameObject.activeSelf)
                tooltipCanvasGroup.alpha = 0f;
            foreach (Graphic graphic in tooltipUI.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            tooltipUI.gameObject.SetActive(false);
        }
        if (content == null) return;
        for (int i = 0; i < 3; i++)
        {
            CharacterReferences refs = characters != null && i < characters.Length ? characters[i] : null;
            Transform root = refs?.root != null ? refs.root : content.Find("Char" + (i + 1));
            if (root == null) continue;
            CharacterEntry e = entries[i] ?? new CharacterEntry();
            entries[i] = e;
            e.root = root.gameObject;
            e.icon = refs?.characterIcon != null ? refs.characterIcon : root.Find("Icon/Mask/Image")?.GetComponent<Image>();
            e.name = refs?.characterName != null ? refs.characterName : FindText(root.Find("Name"));
            e.select = refs?.select != null ? refs.select : root.Find("Select")?.gameObject;
            e.button = root.GetComponent<Button>();
            if (e.button == null) e.button = root.gameObject.AddComponent<Button>();
            e.button.transition = Selectable.Transition.None;
            int index = i;
            e.button.onClick.RemoveAllListeners();
            e.button.onClick.AddListener(() => EquipTo(index));
            RelicHoverRelay relay = root.GetComponent<RelicHoverRelay>();
            if (relay == null) relay = root.gameObject.AddComponent<RelicHoverRelay>();
            relay.Configure(e.select);
            relay.SetSelectionLocked(lockedEquipCharacterIndex >= 0, lockedEquipCharacterIndex == index);
            relay.SetHoverCallback(hovering => SetCharacterHover(index, hovering));
            if (e.select != null)
                foreach (Graphic graphic in e.select.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            Transform relicRoot = root.Find("Relic");
            for (int j = 0; j < 6; j++)
            {
                Transform relicSlot = relicRoot?.Find("Relic" + (j + 1).ToString("00"));
                e.relics[j] = refs?.GetRelicIcon(j) != null ? refs.GetRelicIcon(j) : relicSlot?.Find("Icon")?.GetComponent<Image>();
                e.relicLines[j] = relicSlot?.Find("Line")?.GetComponent<Image>();
                if (relicSlot != null)
                {
                    BattleRelicSlotTooltipHover hover = relicSlot.GetComponent<BattleRelicSlotTooltipHover>();
                    if (hover == null) hover = relicSlot.gameObject.AddComponent<BattleRelicSlotTooltipHover>();
                    hover.Configure(this, relicSlot as RectTransform, index, j);
                    Transform hoverRoot = relicSlot.Find("Hover");
                    // Hover label is no longer used; preview VFX is the only equip hint.
                    if (hoverRoot != null)
                    {
                        foreach (TMP_Text text in hoverRoot.GetComponentsInChildren<TMP_Text>(true))
                        {
                            text.text = string.Empty;
                            text.enabled = false;
                        }
                    }
                    if (hoverRoot != null)
                    {
                        hoverRoot.gameObject.SetActive(true);
                        CanvasGroup hoverCanvas = hoverRoot.GetComponent<CanvasGroup>();
                        if (hoverCanvas == null) hoverCanvas = hoverRoot.gameObject.AddComponent<CanvasGroup>();
                        hoverCanvas.interactable = false;
                        hoverCanvas.blocksRaycasts = false;
                        foreach (Graphic graphic in hoverRoot.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                    }
                    e.tooltipHovers[j] = hover;
                    Image hitImage = relicSlot.GetComponent<Image>();
                    if (hitImage == null)
                    {
                        hitImage = relicSlot.gameObject.AddComponent<Image>();
                        hitImage.color = new Color(1f, 1f, 1f, 0f);
                    }
                    hitImage.raycastTarget = true;
                }
            }
        }
    }

    private void Refresh()
    {
        if (current == null || DataManager.Instance == null) return;
        RelicData relic = null;
        DataManager.Instance.RelicDatabase?.TryGet(current.RewardId, out relic);
        if (extractionValueText == null)
            extractionValueText = transform.Find("ExtractButton/Value")?.GetComponent<TMP_Text>();
        if (extractionValueText != null)
        {
            int extractionAmount = BattleRelicExtractionService.GetExtractionAmount(
                relic, commonExtraction, rareExtraction, epicExtraction, uniqueExtraction);
            extractionValueText.text = $"+{extractionAmount}";
        }
        Sprite icon = current.Icon;
        if (DataManager.Instance.RelicIconDatabase != null) DataManager.Instance.RelicIconDatabase.TryGetIcon(current.RewardId, out icon);
        SetIcon(rewardIcon, icon);
        if (rewardName != null) rewardName.text = relic != null ? GameDataLocalization.RelicName(relic) : current.RewardId;
        if (rewardRarity != null) rewardRarity.text = relic != null ? GameDataLocalization.RelicRarity(relic) : string.Empty;
        RelicDescriptionPresenter.Set(rewardEffect, relic != null ? GameDataLocalization.RelicEffectDescription(relic) : string.Empty);
        ApplyRarityColorImage(relic);
        RefreshCharacterNames();
        for (int i = 0; i < entries.Length; i++)
        {
            CharacterEntry e = entries[i];
            if (e == null) continue;
            e.id = DataManager.Instance.PartyRuntimeStore?.GetCharacterId(i);
            bool present = !string.IsNullOrWhiteSpace(e.id);
            e.root.SetActive(present);
            if (!present) continue;
            if (e.select != null) e.select.SetActive(true);
            Sprite portrait = null;
            DataManager.Instance.CharacterIconDatabase?.TryGetIcon(e.id, out portrait);
            SetIcon(e.icon, portrait);
            DataManager.Instance.CharacterRuntimeStore.TryGet(e.id, out CharacterRuntimeData runtime);
            int visible = 0;
            if (runtime != null)
            {
                ActiveRelicRuntimeUtility.EnsureRelicSlots(runtime);
                // 0번은 활성 유물 슬롯이므로 일반 유물 표시에서는 제외합니다.
                for (int j = 1; j < runtime.EquippedRelicIds.Length && visible < 6; j++)
                {
                    string id = runtime.EquippedRelicIds[j];
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    Sprite equippedIcon = null;
                    DataManager.Instance.RelicIconDatabase?.TryGetIcon(id, out equippedIcon);
                    SetIcon(e.relics[visible], equippedIcon);
                    e.tooltipHovers[visible]?.SetRelicId(id);
                    visible++;
                }
            }
            while (visible < 6)
            {
                SetIcon(e.relics[visible], null);
                e.tooltipHovers[visible]?.SetRelicId(null);
                visible++;
            }
            RefreshSlotHoverLabels(i);
        }
    }

    // Refresh the actual reward-panel character labels independently of relic equip.
    // The intro temporarily disables and re-enables content, which may retrigger
    // prefab localization components and overwrite names assigned during Open().
    private void RefreshCharacterNames()
    {
        DataManager data = DataManager.Instance;
        if (data == null || content == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            Transform nameRoot = content.Find("Char" + (i + 1) + "/Name");
            TMP_Text label = FindText(nameRoot);
            if (label == null)
                continue;

            CharacterEntry entry = entries[i];
            if (entry != null)
                entry.name = label;

            // This label is runtime-owned. Disable prefab/static localizers so
            // OnEnable cannot restore the placeholder text during the intro.
            if (label.GetComponent<LocalizationAutoBindingIgnore>() == null)
                label.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
            LocalizedTMPText staticLocalizer = label.GetComponent<LocalizedTMPText>();
            if (staticLocalizer != null) staticLocalizer.enabled = false;
            DynamicLocalizedTMPText dynamicLocalizer = label.GetComponent<DynamicLocalizedTMPText>();
            if (dynamicLocalizer != null) dynamicLocalizer.enabled = false;
            LocalizeStringEvent stringEvent = label.GetComponent<LocalizeStringEvent>();
            if (stringEvent != null) stringEvent.enabled = false;

            string characterId = data.PartyRuntimeStore?.GetCharacterId(i);
            string displayName = string.Empty;
            if (!string.IsNullOrWhiteSpace(characterId))
            {
                CharacterMasterData master = data.CharacterDatabase?.Get(characterId);
                displayName = master != null ? GameDataLocalization.CharacterName(master) : null;
                if (string.IsNullOrWhiteSpace(displayName))
                    displayName = master != null ? master.Name : null;
                if (string.IsNullOrWhiteSpace(displayName))
                    displayName = characterId;
            }

            if (label.text != displayName)
            {
                label.text = displayName;
                label.SetAllDirty();
            }
        }
    }

    private void SetCharacterHover(int characterIndex, bool hovering)
    {
        if (lockedEquipCharacterIndex >= 0) return;
        if (characterIndex < 0 || characterIndex >= entries.Length) return;
        CharacterEntry e = entries[characterIndex];
        if (e == null) return;
        e.characterHovered = hovering;
        if (!hovering) e.hoveredSlot = -1;
        RefreshSlotHoverLabels(characterIndex);
    }

    internal void SetRelicSlotHover(int characterIndex, int slotIndex, bool hovering)
    {
        if (lockedEquipCharacterIndex >= 0) return;
        if (characterIndex < 0 || characterIndex >= entries.Length) return;
        CharacterEntry e = entries[characterIndex];
        if (e == null) return;
        e.hoveredSlot = hovering ? slotIndex : -1;
        RefreshSlotHoverLabels(characterIndex);
    }

    private int FindFirstEmptyRelicSlot(CharacterEntry e)
    {
        if (e == null || string.IsNullOrWhiteSpace(e.id) || DataManager.Instance == null) return -1;
        if (!DataManager.Instance.CharacterRuntimeStore.TryGet(e.id, out CharacterRuntimeData runtime) || runtime == null) return -1;
        ActiveRelicRuntimeUtility.EnsureRelicSlots(runtime);
        for (int i = 1; i < runtime.EquippedRelicIds.Length && i <= 6; i++)
            if (string.IsNullOrWhiteSpace(runtime.EquippedRelicIds[i])) return i - 1;
        return -1;
    }

    private void RefreshSlotHoverLabels(int characterIndex)
    {
        // Keep the preview VFX behavior; no Equip/Replace text is displayed.
        RefreshSlotPreviewVfx();
    }

    // Mirror the same slot that currently displays the Equip/Replace hover label.
    private void RefreshSlotPreviewVfx()
    {
        int selectedCharacter = -1;
        int selectedSlot = -1;
        if (current != null && !resolving && lockedEquipCharacterIndex < 0 &&
            (itemIntroCoroutine == null || (firstTutorialRelicGuideActive && firstTutorialRelicEquipStep)))
        {
            for (int i = 0; i < entries.Length; i++)
            {
                CharacterEntry entry = entries[i];
                if (entry == null || entry.root == null || !entry.root.activeInHierarchy)
                    continue;
                int firstEmpty = FindFirstEmptyRelicSlot(entry);
                int highlighted = -1;
                // The preview is a hover effect, including during the tutorial.
                // Tutorial step 19 only limits the eligible character to Hilt.
                if ((!firstTutorialRelicGuideActive || (firstTutorialRelicEquipStep && i == tutorialRequiredCharacterIndex)) &&
                    (entry.characterHovered || entry.hoveredSlot >= 0))
                {
                    bool hoveringOccupiedSlot = entry.hoveredSlot >= 0 &&
                        entry.hoveredSlot < entry.tooltipHovers.Length &&
                        entry.tooltipHovers[entry.hoveredSlot] != null &&
                        entry.tooltipHovers[entry.hoveredSlot].HasRelic;

                    if (!hoveringOccupiedSlot)
                        highlighted = firstEmpty;
                }
                if (highlighted < 0) continue;
                selectedCharacter = i;
                selectedSlot = highlighted;
                // An explicitly hovered slot takes priority over character hover.
                if (entry.hoveredSlot >= 0) break;
            }
        }

        bool sameSlot = selectedCharacter == previewCharacterIndex && selectedSlot == previewSlotIndex;
        if (!sameSlot) ClearSlotPreviewVfx();
        if (selectedCharacter < 0 || selectedSlot < 0) return;

        previewCharacterIndex = selectedCharacter;
        previewSlotIndex = selectedSlot;
        CharacterEntry target = entries[selectedCharacter];
        previewSelect = target.tooltipHovers[selectedSlot];
        if (previewSelect != null)
            previewSelect.SetEquipPreview(GamepadNavigationRouter.IsGamepadFocused(target.root.transform));

        if (slotPreviewVfxPrefab == null || activeSlotPreviewVfx != null) return;
        Transform slot = FindEquippedContentSlot(selectedCharacter, selectedSlot);
        if (slot == null) return;
        Canvas.ForceUpdateCanvases();
        RectTransform rect = slot as RectTransform;
        Vector3 center = rect != null ? rect.TransformPoint(rect.rect.center) : slot.position;
        activeSlotPreviewVfx = Instantiate(slotPreviewVfxPrefab, transform, false);
        activeSlotPreviewVfx.name = slotPreviewVfxPrefab.name + "_RelicSlotPreviewVFX";
        activeSlotPreviewVfx.transform.position = center + slot.TransformVector(slotPreviewVfxOffset);
        activeSlotPreviewVfx.transform.localRotation = Quaternion.identity;
        activeSlotPreviewVfx.transform.localScale = slotPreviewVfxScale;
        activeSlotPreviewVfx.transform.SetAsLastSibling();
        activeSlotPreviewVfx.SetActive(true);
    }

    private void ClearSlotPreviewVfx()
    {
        if (previewSelect != null) previewSelect.SetEquipPreview(false);
        previewSelect = null;
        if (activeSlotPreviewVfx != null)
        {
            activeSlotPreviewVfx.SetActive(false);
            Destroy(activeSlotPreviewVfx);
            activeSlotPreviewVfx = null;
        }
        previewCharacterIndex = -1;
        previewSlotIndex = -1;
    }

    internal void EquipRelicSlot(int characterIndex, int slotIndex)
    {
        if (characterIndex < 0 || characterIndex >= entries.Length ||
            slotIndex < 0 || slotIndex >= 6)
            return;

        CharacterEntry entry = entries[characterIndex];
        if (entry?.tooltipHovers[slotIndex] != null && entry.tooltipHovers[slotIndex].HasRelic)
            return;

        EquipTo(characterIndex);
    }

    private Image focusedRelicLine;
    private Color originalRelicLineColor;

    internal void SetGamepadRelicSlotHighlight(int characterIndex, int slotIndex, bool focused)
    {
        if (characterIndex < 0 || characterIndex >= entries.Length) return;
        var entry = entries[characterIndex];
        if (entry == null || slotIndex < 0 || slotIndex >= entry.relicLines.Length) return;
        Image line = entry.relicLines[slotIndex];
        if (line == null) return;
        if (focused ? focusedRelicLine == line : focusedRelicLine != line) return;
        if (focusedRelicLine != null) focusedRelicLine.color = originalRelicLineColor;
        focusedRelicLine = focused ? line : null;
        if (!focused) return;
        originalRelicLineColor = line.color;
        line.color = new Color(1f, 1f, 1f, originalRelicLineColor.a);
    }

    internal void ShowEquippedRelicTooltip(RectTransform slot, string relicId)
    {
        if (tooltipUI == null || slot == null || string.IsNullOrWhiteSpace(relicId) ||
            DataManager.Instance?.RelicDatabase == null ||
            !DataManager.Instance.RelicDatabase.TryGet(relicId, out RelicData relic) || relic == null)
            return;

        string relicName = RecordDisplayNameResolver.RelicName(relic);
        string relicEffect = GameDataLocalization.RelicEffectDescription(relic);
        if (string.IsNullOrWhiteSpace(relicEffect))
            relicEffect = relic.EffectDesc ?? string.Empty;

        SetTooltipText("NameText", relicName);
        SetTooltipText("Name", relicName);
        SetTooltipText("Rarity", GameDataLocalization.RelicRarity(relic));
        SetTooltipText("DescriptionText", relicEffect);
        SetTooltipText("Detail", relicEffect);
        SetTooltipText("Effect", relicEffect);
        Sprite sprite = null;
        DataManager.Instance.RelicIconDatabase?.TryGetIcon(relicId, out sprite);
        Transform iconRoot = FindTooltipChild(tooltipUI, "Icon");
        if (iconRoot != null)
        {
            Image icon = iconRoot.GetComponent<Image>();
            if (icon != null && sprite != null) icon.sprite = sprite;
        }

        if (tooltipCanvasGroup == null)
            tooltipCanvasGroup = tooltipUI.GetComponent<CanvasGroup>();
        if (tooltipCanvasGroup == null)
            tooltipCanvasGroup = tooltipUI.gameObject.AddComponent<CanvasGroup>();

        if (tooltipFadeCoroutine != null)
        {
            StopCoroutine(tooltipFadeCoroutine);
            tooltipFadeCoroutine = null;
        }

        // Place the tooltip while invisible; do not animate its X/Y position.
        bool wasVisible = tooltipUI.gameObject.activeSelf;
        activeTooltipSlot = slot;
        tooltipCanvasGroup.alpha = wasVisible ? tooltipCanvasGroup.alpha : 0f;
        tooltipUI.gameObject.SetActive(true);
        tooltipUI.SetAsLastSibling();
        Canvas.ForceUpdateCanvases();
        UpdateTooltipPosition();
        lastTooltipScreenSize = new Vector2Int(Screen.width, Screen.height);
        BeginTooltipFade(1f, tooltipFadeInDuration);
    }

    private void LateUpdate()
    {
        // Keep reward buttons locked during intro, guide, and equip sequences.
        UpdateRewardActionButtons();
        RefreshRewardItemEffectTooltips();

        // Recalculate only on resolution changes. Following the animated slot
        // scale every frame makes the tooltip visibly slide on hover.
        if (tooltipUI != null && tooltipUI.gameObject.activeInHierarchy && activeTooltipSlot != null &&
            (Screen.width != lastTooltipScreenSize.x || Screen.height != lastTooltipScreenSize.y))
        {
            Canvas.ForceUpdateCanvases();
            UpdateTooltipPosition();
            lastTooltipScreenSize = new Vector2Int(Screen.width, Screen.height);
        }
    }

    private void RefreshRewardItemEffectTooltips()
    {
        if (!ShowingGamepadEffects || !GamepadNavigationRouter.UsingGamepad ||
            GamepadNavigationRouter.UsingGamepadPointer || current == null || resolving ||
            itemIntroCoroutine != null || rewardEffect == null || !rewardEffect.isActiveAndEnabled ||
            UIPanelButton.IsMenuPanelOpen || UIManager.Instance?.IsConfirmDialogOpen == true ||
            UIManager.Instance?.IsOptionPanelOpen == true || UIManager.Instance?.IsRecordPanelOpen == true)
        {
            HideRewardItemEffectTooltips();
            return;
        }

        RectTransform anchor = RewardEffectTooltipAnchor;
        if (anchor == null || !anchor.gameObject.activeInHierarchy)
        {
            HideRewardItemEffectTooltips();
            return;
        }

        string description = rewardEffect.text ?? string.Empty;
        if (!string.Equals(displayedRewardEffectDescription, description, StringComparison.Ordinal))
        {
            HideRewardItemEffectTooltips();
            displayedRewardEffectDescription = description;
            List<string> effectIds = RelicDescriptionFormatter.ExtractEffectIds(description);
            if (effectIds.Count == 0)
                return;

            rewardItemEffectTooltip = UnitStatusEffectTooltipUI.GetOrCreate();
            if (rewardItemEffectTooltip == null)
                return;

            var effects = new List<StatusEffectRuntimeData>(effectIds.Count);
            foreach (string id in effectIds)
                effects.Add(new StatusEffectRuntimeData(id, 1));

            rewardEffectAnchorMatrix = anchor.localToWorldMatrix;
            rewardEffectAnchorRect = anchor.rect;
            rewardItemEffectTooltip.ShowSkillEffectList(this, effects, anchor, null, RewardEffectTooltipOffset,
                RewardEffectTooltipSpacing, placement: SkillEffectTooltipPlacement.BelowCenter);
            return;
        }

        if (rewardItemEffectTooltip == null ||
            (rewardEffectAnchorMatrix == anchor.localToWorldMatrix && rewardEffectAnchorRect == anchor.rect))
            return;

        rewardEffectAnchorMatrix = anchor.localToWorldMatrix;
        rewardEffectAnchorRect = anchor.rect;
        rewardItemEffectTooltip.UpdateSkillEffectListPosition(this, anchor, null, RewardEffectTooltipOffset,
            RewardEffectTooltipSpacing, SkillEffectTooltipPlacement.BelowCenter);
    }

    private void HideRewardItemEffectTooltips()
    {
        displayedRewardEffectDescription = null;
        if (rewardItemEffectTooltip != null)
            rewardItemEffectTooltip.HideSkillEffectList(this);
        rewardItemEffectTooltip = null;
    }

    private void UpdateTooltipPosition()
    {
        if (tooltipUI == null || activeTooltipSlot == null)
            return;

        RectTransform parentRect = tooltipUI.parent as RectTransform;
        Canvas canvas = tooltipUI.GetComponentInParent<Canvas>();
        RectTransform canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : parentRect;
        if (parentRect == null || canvasRect == null)
            return;

        Vector3[] corners = new Vector3[4];
        activeTooltipSlot.GetWorldCorners(corners);
        Vector2 slotTop = parentRect.InverseTransformPoint((corners[1] + corners[2]) * 0.5f);
        if (tooltipFrame == null)
            tooltipFrame = (tooltipUI.Find("Background/Back") as RectTransform) ?? tooltipUI;
        tooltipFrame.GetWorldCorners(corners);
        Vector2 frameBottom = parentRect.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
        tooltipUI.localPosition += (Vector3)(slotTop + Vector2.up * tooltipSlotGap - frameBottom);

        tooltipFrame.GetWorldCorners(corners);
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 point = canvasRect.InverseTransformPoint(corners[i]);
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxY = Mathf.Max(maxY, point.y);
        }

        Rect bounds = canvasRect.rect;
        float padding = Mathf.Max(0f, tooltipScreenEdgePadding);
        float left = bounds.xMin + padding, right = bounds.xMax - padding;
        float bottom = bounds.yMin + padding, top = bounds.yMax - padding;
        float deltaX = minX < left ? left - minX : maxX > right ? right - maxX : 0f;
        float deltaY = minY < bottom ? bottom - minY : maxY > top ? top - maxY : 0f;
        // If the tooltip is larger than the available area, anchor its top-left.
        if (maxX - minX > right - left) deltaX = left - minX;
        if (maxY - minY > top - bottom) deltaY = top - maxY;

        Vector3 worldDelta = canvasRect.TransformVector(new Vector3(deltaX, deltaY, 0f));
        Vector3 parentDelta = parentRect.InverseTransformVector(worldDelta);
        tooltipUI.anchoredPosition += new Vector2(parentDelta.x, parentDelta.y);
    }

    internal void HideEquippedRelicTooltip()
    {
        activeTooltipSlot = null;
        if (tooltipUI == null || !tooltipUI.gameObject.activeSelf)
            return;
        BeginTooltipFade(0f, tooltipFadeOutDuration);
    }

    private void BeginTooltipFade(float targetAlpha, float duration)
    {
        if (tooltipCanvasGroup == null || tooltipUI == null)
            return;

        if (tooltipFadeCoroutine != null)
        {
            StopCoroutine(tooltipFadeCoroutine);
            tooltipFadeCoroutine = null;
        }

        if (!isActiveAndEnabled || !gameObject.activeInHierarchy || !tooltipUI.gameObject.activeInHierarchy || duration <= 0f)
        {
            tooltipCanvasGroup.alpha = targetAlpha;
            if (targetAlpha <= 0f)
                tooltipUI.gameObject.SetActive(false);
            return;
        }

        tooltipFadeCoroutine = StartCoroutine(AnimateTooltipAlpha(targetAlpha, duration));
    }

    private IEnumerator AnimateTooltipAlpha(float targetAlpha, float duration)
    {
        float startingAlpha = tooltipCanvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            tooltipCanvasGroup.alpha = Mathf.Lerp(startingAlpha, targetAlpha, t);
            yield return null;
        }

        tooltipCanvasGroup.alpha = targetAlpha;
        if (targetAlpha <= 0f && tooltipUI != null)
            tooltipUI.gameObject.SetActive(false);
        tooltipFadeCoroutine = null;
    }

    private void SetTooltipText(string childName, string value)
    {
        Transform child = FindTooltipChild(tooltipUI, childName);
        TMP_Text label = child != null ? FindText(child) : null;
        if (label == null) return;

        // Tooltip values are already localized from the relic database.
        // Prevent static localization writers from restoring prefab text.
        if (label.GetComponent<LocalizationAutoBindingIgnore>() == null)
            label.gameObject.AddComponent<LocalizationAutoBindingIgnore>();
        LocalizedTMPText staticLocalizer = label.GetComponent<LocalizedTMPText>();
        if (staticLocalizer != null) staticLocalizer.enabled = false;
        DynamicLocalizedTMPText dynamicLocalizer = label.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicLocalizer != null) dynamicLocalizer.enabled = false;
        LocalizeStringEvent stringEvent = label.GetComponent<LocalizeStringEvent>();
        if (stringEvent != null) stringEvent.enabled = false;

        if (childName == "DescriptionText" || (value ?? string.Empty).Contains("effecticon:"))
            RelicDescriptionPresenter.Set(label, value);
        else
            label.text = value ?? string.Empty;
        label.SetAllDirty();
    }

    private static Transform FindTooltipChild(Transform root, string name)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, name, StringComparison.OrdinalIgnoreCase)) return child;
            Transform nested = FindTooltipChild(child, name);
            if (nested != null) return nested;
        }
        return null;
    }

    private void EquipTo(int index)
    {
        if (resolving || current == null || index < 0 || index >= entries.Length) return;
        if (firstTutorialRelicGuideActive && (!firstTutorialRelicEquipStep || index != tutorialRequiredCharacterIndex)) return;
        CharacterEntry e = entries[index];
        if (e == null || string.IsNullOrWhiteSpace(e.id) || DataManager.Instance == null) return;
        if (firstTutorialRelicGuideActive && index != tutorialRequiredCharacterIndex) return;
        if (!DataManager.Instance.CharacterRuntimeStore.TryGet(e.id, out CharacterRuntimeData runtime) || runtime == null) return;
        if (!DataManager.Instance.RelicDatabase.TryGet(current.RewardId, out RelicData relic) || relic == null) return;
        ActiveRelicRuntimeUtility.EnsureRelicSlots(runtime);
        bool active = ActiveRelicEffectResolver.IsActiveRelic(relic);
        int destination = BattleRewardRelicEquipPolicy.FindFirstEmptySlot(
            runtime.EquippedRelicIds,
            active);
        if (destination < 0) return;
        resolving = true;
        UpdateRewardActionButtons();
        // Keep the rarity indicator visible throughout relic equip/replace feedback.
        // It is cleaned up when the reward panel closes (OnDisable).
        LockEquippingCharacter(index);
        equipCloseCoroutine = StartCoroutine(PlayEquipVfxAndCommit(runtime, relic, destination, index, active));
    }

    private void LockEquippingCharacter(int selectedIndex)
    {
        lockedEquipCharacterIndex = selectedIndex;
        ClearSlotPreviewVfx();
        for (int i = 0; i < entries.Length; i++)
        {
            CharacterEntry entry = entries[i];
            if (entry == null) continue;
            entry.characterHovered = false;
            entry.hoveredSlot = -1;
            RelicHoverRelay relay = entry.root != null ? entry.root.GetComponent<RelicHoverRelay>() : null;
            if (relay != null) relay.SetSelectionLocked(true, i == selectedIndex);
            RefreshSlotHoverLabels(i);
        }
    }

    private IEnumerator PlayEquipVfxAndCommit(CharacterRuntimeData runtime, RelicData relic,
        int destination, int characterIndex, bool active)
    {
        HideEquippedRelicTooltip();

        if (equipVfxDelay > 0f)
            yield return new WaitForSecondsRealtime(equipVfxDelay);

        if (current == null || DataManager.Instance == null)
        {
            equipCloseCoroutine = null;
            yield break;
        }

        // Update the actual equipped slot before playing its VFX.
        runtime.EquippedRelicIds[destination] = current.RewardId.Trim();
        RelicEquipService.FillEmptySlotsOnEquip(runtime, current.RewardId.Trim(),
            DataManager.Instance.RelicDatabase, DataManager.Instance.MapRuntimeStore?.Get());
        if (firstTutorialRelicGuideActive && characterIndex == tutorialRequiredCharacterIndex)
        {
            // Restore normal canvas ordering before the original equipped-slot
            // effect is spawned at content/Char1/Relic/Relic01~06.
            TutorialFocusGuideRunner focus = FindFirstObjectByType<TutorialFocusGuideRunner>(FindObjectsInactive.Include);
            if (focus != null) focus.CloseFirstRelicEquipFocus();
            if (characterIndex == 0) FirstTutorialHiltEquipCommitted = true;
            if (characterIndex == 1) SecondTutorialKayaEquipCommitted = true;
        }
        if (active) ActiveRelicRuntimeUtility.ResetUses(runtime, relic);
        DataManager.Instance.CharacterRuntimeStore.AddOrUpdate(runtime);
        Refresh();

        // Animate only the newly equipped icon, not its slot or other content.
        int animatedVisualSlot = active ? 0 : destination - 1;
        CharacterEntry animatedEntry = entries[characterIndex];
        if (animatedEntry != null && animatedVisualSlot >= 0 && animatedVisualSlot < animatedEntry.relics.Length)
            PlayEquippedIconScale(animatedEntry.relics[animatedVisualSlot]);

        // Find the actual displayed slot after Refresh() has updated its icons.
        // Keep the original six-slot visual order for both equip and replacement.
        int visualSlot = active ? 0 : destination - 1;
        Transform slot = FindEquippedContentSlot(characterIndex, visualSlot);
        if (slot != null)
            SpawnEquipVfx(equippedSlotVfxPrefab, slot, equippedSlotVfxOffset,
                equippedSlotVfxScale, slotVfxLifetime);
        else if (equippedSlotVfxPrefab != null)
            Debug.LogWarning("[BattleRewardRelicPanelUI] Equipped VFX slot not found: Char" +
                (characterIndex + 1) + "/Relic/Relic" + (visualSlot + 1).ToString("00"), this);

        if (equipCloseDelay > 0f)
            yield return new WaitForSecondsRealtime(equipCloseDelay);
        EnsurePanelCanvasGroup();
        panelCanvasGroup.interactable = false;
        panelCanvasGroup.blocksRaycasts = false;
        yield return FadeOutPanel();
        equipCloseCoroutine = null;
        ClearEquipVfx();
        Action callback = onResolved;
        onResolved = null;
        current = null;
        gameObject.SetActive(false);
        callback?.Invoke();
    }

    private void PlayEquippedIconScale(Image icon)
    {
        RestoreEquippedIconScale();
        if (icon == null || icon.sprite == null || !icon.enabled) return;
        animatedEquippedIcon = icon;
        animatedIconOriginalScale = icon.rectTransform.localScale;
        if (equippedIconScaleDuration <= 0f || equippedIconStartScale <= 1f) return;
        icon.rectTransform.localScale = animatedIconOriginalScale * equippedIconStartScale;
        equippedIconScaleCoroutine = StartCoroutine(AnimateEquippedIconScale(icon.rectTransform));
    }

    private IEnumerator AnimateEquippedIconScale(RectTransform icon)
    {
        Vector3 start = animatedIconOriginalScale * equippedIconStartScale;
        float elapsed = 0f;
        while (elapsed < equippedIconScaleDuration && icon != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / equippedIconScaleDuration);
            t = t * t * (3f - 2f * t);
            icon.localScale = Vector3.LerpUnclamped(start, animatedIconOriginalScale, t);
            yield return null;
        }
        if (icon != null) icon.localScale = animatedIconOriginalScale;
        equippedIconScaleCoroutine = null;
        animatedEquippedIcon = null;
    }

    private void RestoreEquippedIconScale()
    {
        if (equippedIconScaleCoroutine != null)
        {
            StopCoroutine(equippedIconScaleCoroutine);
            equippedIconScaleCoroutine = null;
        }
        if (animatedEquippedIcon != null)
            animatedEquippedIcon.rectTransform.localScale = animatedIconOriginalScale;
        animatedEquippedIcon = null;
    }

    private Transform FindEquippedContentSlot(int characterIndex, int slotIndex)
    {
        if (characterIndex < 0 || characterIndex >= entries.Length || slotIndex < 0 || slotIndex >= 6)
            return null;

        // Resolve the current hierarchy first, not potentially stale inspector references.
        Transform root = content != null ? content.Find("Char" + (characterIndex + 1)) : null;
        Transform slot = root != null ? root.Find("Relic/Relic" + (slotIndex + 1).ToString("00")) : null;
        if (slot != null) return slot;

        CharacterEntry entry = entries[characterIndex];
        Image icon = entry != null ? entry.relics[slotIndex] : null;
        return icon != null ? icon.transform.parent : null;
    }

    private void SpawnEquipVfx(GameObject prefab, Transform anchor, Vector3 offset,
        Vector3 size, float lifetime)
    {
        if (prefab == null || anchor == null) return;
        // Rebuild UI before sampling the equipped slot's final center.
        Canvas.ForceUpdateCanvases();
        // Spawn outside slot masks without moving the slot or changing LayoutGroup order.
        RectTransform anchorRect = anchor as RectTransform;
        Vector3 center = anchorRect != null ? anchorRect.TransformPoint(anchorRect.rect.center) : anchor.position;
        GameObject vfx = Instantiate(prefab, transform, false);
        vfx.name = prefab.name + "_RelicEquipVFX";
        vfx.transform.position = center + anchor.TransformVector(offset);
        vfx.transform.localRotation = Quaternion.identity;
        vfx.transform.localScale = size;
        vfx.transform.SetAsLastSibling();
        vfx.SetActive(true);
        spawnedEquipVfx.Add(vfx);
        if (lifetime > 0f)
            Destroy(vfx, lifetime);
    }

    private void ClearEquipVfx()
    {
        for (int i = 0; i < spawnedEquipVfx.Count; i++)
            if (spawnedEquipVfx[i] != null) Destroy(spawnedEquipVfx[i]);
        spawnedEquipVfx.Clear();
    }

    private static RelicRarity ParseRarity(string raw)
    {
        return RelicRarityUtility.TryParseChestRarity(raw, out RelicRarity value) ? value : RelicRarity.Common;
    }

    private static void SetIcon(Image target, Sprite sprite)
    {
        if (target == null) return;
        target.sprite = sprite;
        target.enabled = sprite != null;
    }
}

// 호버 효과는 장착 입력과 분리합니다.
public sealed class RelicHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Select Slide / Fade")]
    [SerializeField, Min(0f)] private float slideDistance = 24f;
    [SerializeField, Min(0f)] private float fadeInDuration = 0.2f;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.12f;
    [SerializeField, Range(0f, 1f)] private float idleAlpha = 0f;
    [SerializeField, Range(0f, 1f)] private float hoverAlpha = 1f;

    private GameObject selection;
    private RectTransform selectionRect;
    private CanvasGroup selectionCanvasGroup;
    private Vector2 originalPosition;
    private Coroutine selectionAnimationCoroutine;
    private bool hovered;
    private Action<bool> hoverCallback;
    private bool selectionLocked;

    public void SetHoverCallback(Action<bool> callback) => hoverCallback = callback;

    public void Configure(GameObject target)
    {
        if (selection != target)
        {
            StopAnimation();
            selection = target;
            selectionRect = selection != null ? selection.GetComponent<RectTransform>() : null;
            selectionCanvasGroup = selection != null ? selection.GetComponent<CanvasGroup>() : null;
            if (selection != null && selectionCanvasGroup == null)
                selectionCanvasGroup = selection.AddComponent<CanvasGroup>();
            if (selectionRect != null)
                originalPosition = selectionRect.anchoredPosition;
        }

        if (selection == null)
            return;

        selection.SetActive(true);
        selectionCanvasGroup.interactable = false;
        selectionCanvasGroup.blocksRaycasts = false;
        hovered = false;
        StopAnimation();
        Apply(0f);
    }

    public void SetSelectionLocked(bool locked, bool selected)
    {
        selectionLocked = locked;
        StopAnimation();
        if (locked) Apply(selected ? 1f : 0f);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectionLocked) return;
        hovered = true;
        hoverCallback?.Invoke(true);
        Animate(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (selectionLocked) return;
        hovered = false;
        hoverCallback?.Invoke(false);
        Animate(false);
    }

    private void Animate(bool show)
    {
        if (selection == null)
            return;

        StopAnimation();
        if (!isActiveAndEnabled)
        {
            Apply(show ? 1f : 0f);
            return;
        }

        selectionAnimationCoroutine = StartCoroutine(AnimateRoutine(show));
    }

    private IEnumerator AnimateRoutine(bool show)
    {
        float duration = show ? fadeInDuration : fadeOutDuration;
        float from = CurrentProgress();
        float to = show ? 1f : 0f;
        if (duration <= 0f)
        {
            Apply(to);
            selectionAnimationCoroutine = null;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            Apply(Mathf.Lerp(from, to, t));
            yield return null;
        }

        Apply(to);
        selectionAnimationCoroutine = null;
    }

    private float CurrentProgress()
    {
        if (selectionCanvasGroup == null)
            return 0f;
        float difference = hoverAlpha - idleAlpha;
        return Mathf.Abs(difference) < 0.0001f
            ? (hovered ? 1f : 0f)
            : Mathf.Clamp01((selectionCanvasGroup.alpha - idleAlpha) / difference);
    }

    private void Apply(float progress)
    {
        if (selection == null)
            return;

        if (!selection.activeSelf)
            selection.SetActive(true);

        if (selectionCanvasGroup != null)
            selectionCanvasGroup.alpha = Mathf.Lerp(idleAlpha, hoverAlpha, progress);
        if (selectionRect != null)
            selectionRect.anchoredPosition = originalPosition + Vector2.left * (slideDistance * (1f - progress));
    }

    private void StopAnimation()
    {
        if (selectionAnimationCoroutine == null)
            return;
        StopCoroutine(selectionAnimationCoroutine);
        selectionAnimationCoroutine = null;
    }

    private void OnDisable()
    {
        StopAnimation();
        hovered = false;
        Apply(0f);
    }
}

// Only occupied relic slots display their details on hover.
public sealed class BattleRelicSlotTooltipHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private BattleRewardRelicPanelUI panel;
    private RectTransform slot;
    private string relicId;
    private bool isHovered;
    private bool hasGamepadFocus;
    private GameObject slotSelect;
    private int characterIndex;
    private int slotIndex;
    public bool HasRelic => !string.IsNullOrWhiteSpace(relicId);

    public void Configure(BattleRewardRelicPanelUI tooltipPanel, RectTransform targetSlot, int character, int index)
    {
        panel = tooltipPanel;
        characterIndex = character;
        slotIndex = index;
        slot = targetSlot;
        slotSelect = slot.Find("Select")?.gameObject;
        RefreshSlotSelect();
    }

    private bool equipPreview;

    internal void SetEquipPreview(bool visible)
    {
        equipPreview = visible;
        RefreshSlotSelect();
    }

    private void RefreshSlotSelect()
    {
        bool visible = HasRelic ? hasGamepadFocus : equipPreview;
        if (slotSelect != null && slotSelect.activeSelf != visible)
            slotSelect.SetActive(visible);
    }

    public void SetRelicId(string value)
    {
        if (string.Equals(relicId, value, StringComparison.Ordinal)) return;
        relicId = value;
        RefreshSlotSelect();
        RefreshTooltip();
    }

    internal void RefreshTooltip()
    {
        if (!isHovered || panel == null)
            return;

        if (HasRelic && (!hasGamepadFocus || panel.ShowingGamepadEffects))
            panel.ShowEquippedRelicTooltip(slot, relicId);
        else
            panel.HideEquippedRelicTooltip();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        hasGamepadFocus = GamepadNavigationRouter.Dispatching && GamepadNavigationRouter.IsGamepadFocused(transform);
        RefreshSlotSelect();
        if (hasGamepadFocus)
            panel?.SetGamepadRelicSlotHighlight(characterIndex, slotIndex, true);
        panel?.SetRelicSlotHover(characterIndex, slotIndex, true);
        RefreshTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ClearHover();
    }

    private void ClearHover()
    {
        if (!isHovered)
            return;

        isHovered = false;
        if (hasGamepadFocus)
            panel?.SetGamepadRelicSlotHighlight(characterIndex, slotIndex, false);
        panel?.SetRelicSlotHover(characterIndex, slotIndex, false);
        hasGamepadFocus = false;
        RefreshSlotSelect();
        panel?.HideEquippedRelicTooltip();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            panel?.EquipRelicSlot(characterIndex, slotIndex);
    }

    private void OnDisable() => ClearHover();
}


// The extraction amount hint is independent of the button's click/selection behavior.
// The three children may be disabled in the prefab: they are enabled for the fade-in
// and disabled again after the fade-out. All positions are local UI anchored positions.
public sealed class ExtractButtonHoverReveal : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Extract Button Hover Hint")]
    [SerializeField] private RectTransform goldIconImage1;
    [SerializeField] private RectTransform goldIconImage2;
    [SerializeField] private RectTransform value;
    [SerializeField, Min(0f)] private float hoverMoveY = 15f;
    [SerializeField, Min(0f)] private float fadeInDuration = 0.2f;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.2f;

    private readonly RectTransform[] targets = new RectTransform[3];
    private readonly Vector2[] idlePositions = new Vector2[3];
    private readonly CanvasGroup[] canvasGroups = new CanvasGroup[3];
    private Coroutine hoverAnimationCoroutine;
    private float progress;
    private bool initialized;
    private bool interactionEnabled;

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (!enabled)
        {
            if (hoverAnimationCoroutine != null)
            {
                StopCoroutine(hoverAnimationCoroutine);
                hoverAnimationCoroutine = null;
            }
            if (initialized)
            {
                Apply(0f);
                HideTargets();
            }
        }
    }

    public void Configure()
    {
        if (initialized) return;
        if (goldIconImage1 == null) goldIconImage1 = transform.Find("GoldIconImage (1)") as RectTransform;
        if (goldIconImage2 == null) goldIconImage2 = transform.Find("GoldIconImage (2)") as RectTransform;
        if (value == null) value = transform.Find("Value") as RectTransform;

        targets[0] = goldIconImage1;
        targets[1] = goldIconImage2;
        targets[2] = value;
        for (int i = 0; i < targets.Length; i++)
        {
            RectTransform rect = targets[i];
            if (rect == null) continue;
            idlePositions[i] = rect.anchoredPosition;
            CanvasGroup group = rect.GetComponent<CanvasGroup>();
            if (group == null) group = rect.gameObject.AddComponent<CanvasGroup>();
            canvasGroups[i] = group;
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            // The revealed graphics should never steal the button's pointer events.
            foreach (Graphic graphic in rect.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            rect.gameObject.SetActive(false);
        }
        initialized = true;
        progress = 0f;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || !interactionEnabled) return;
        Configure();
        BeginAnimation(1f, fadeInDuration);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!initialized) return;
        BeginAnimation(0f, fadeOutDuration);
    }

    private void BeginAnimation(float destination, float duration)
    {
        if (hoverAnimationCoroutine != null)
        {
            StopCoroutine(hoverAnimationCoroutine);
            hoverAnimationCoroutine = null;
        }
        if (destination > 0f)
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] != null) targets[i].gameObject.SetActive(true);

        if (duration <= 0f)
        {
            Apply(destination);
            if (destination <= 0f) HideTargets();
        }
        else
        {
            hoverAnimationCoroutine = StartCoroutine(Animate(destination, duration));
        }
    }

    private IEnumerator Animate(float destination, float duration)
    {
        float start = progress;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            Apply(Mathf.Lerp(start, destination, t));
            yield return null;
        }
        Apply(destination);
        if (destination <= 0f) HideTargets();
        hoverAnimationCoroutine = null;
    }

    private void Apply(float value01)
    {
        progress = Mathf.Clamp01(value01);
        for (int i = 0; i < targets.Length; i++)
        {
            if (targets[i] == null) continue;
            targets[i].anchoredPosition = idlePositions[i] + Vector2.up * (hoverMoveY * progress);
            if (canvasGroups[i] != null) canvasGroups[i].alpha = progress;
        }
    }

    private void HideTargets()
    {
        for (int i = 0; i < targets.Length; i++)
            if (targets[i] != null) targets[i].gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (hoverAnimationCoroutine != null)
        {
            StopCoroutine(hoverAnimationCoroutine);
            hoverAnimationCoroutine = null;
        }
        if (!initialized) return;
        Apply(0f);
        HideTargets();
    }
}
