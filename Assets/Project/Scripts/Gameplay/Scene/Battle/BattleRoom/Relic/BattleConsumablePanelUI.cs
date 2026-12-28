using System;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(-100)]
public sealed class BattleConsumablePanelUI : MonoBehaviour
{
    [Serializable]
    private sealed class SlotView
    {
        public Button Button;
        public Image Icon;
        public GameObject UsedOverlay;
        public Image Back;
        public Image Line;
        public GameObject Select;
        [NonSerialized] public Color NormalLine;
        [NonSerialized] public bool FeedbackBound, Hovered, GamepadFocused, HasConsumable;
        [NonSerialized] public float FlashUntil = -1f;
        [NonSerialized] public EventTrigger Trigger;
        [NonSerialized] public GameObject KeyHint;
        [NonSerialized] public string TooltipItemId;
        [NonSerialized] public EventTrigger.Entry Enter, Exit;
    }

    [Header("Slot References")]
    [SerializeField] private SlotView[] slots = new SlotView[PartyConsumableRuntime.SlotCount];
    [SerializeField] private Transform slotRoot;
    [SerializeField] private BattleTurnExecutor turnExecutor;
    [SerializeField] private TMP_Text gamepadHint;

    [Header("Slot Feedback")]
    [SerializeField] private Color hoverLineColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    [SerializeField] private Color availableLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [SerializeField] private Color clickLineColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    [SerializeField, Min(0f)] private float clickHighlightDuration = 0.15f;

    [Header("Gamepad Select Highlight")]
    [Tooltip("패드에서 LT를 눌러 소모품 선택이 켜졌을 때 색을 바꿀 Image입니다. 비어 있으면 Back/Bacground (1)을 찾습니다.")]
    [SerializeField] private Image gamepadSelectHighlightImage;
    [Tooltip("소모품 선택이 켜졌을 때의 색입니다. 꺼지면 원래 색으로 돌아갑니다.")]
    [SerializeField] private Color gamepadSelectHighlightColor = new Color32(0x91, 0x86, 0x60, 0xFF);
    private Color gamepadSelectHighlightNormalColor;
    private bool gamepadSelectHighlightCaptured;
    private bool gamepadSelectionActive;
    private ActiveRelicService effectService;
    private BattleCharacterPanelUI tooltipOwner;
    private SlotView hoveredSlot;
    private bool suppressHoveredTooltip;
    private RectTransform tooltipAnchor;
    private string shownTooltipItemId;
    private readonly Button[] boundButtons = new Button[PartyConsumableRuntime.SlotCount];
    private readonly UnityEngine.Events.UnityAction[] clickHandlers = new UnityEngine.Events.UnityAction[PartyConsumableRuntime.SlotCount];

    public static BattleConsumablePanelUI EnsureForCanvas(
        Transform canvas, BattleCharacterPanelUI tooltipOwner)
    {
        Transform root = FindConsumableRoot(canvas);
        if (root == null) return null;
        var panel = root.GetComponent<BattleConsumablePanelUI>();
        if (panel == null) panel = root.gameObject.AddComponent<BattleConsumablePanelUI>();
        if (panel.slotRoot == null) panel.slotRoot = root.Find("Content") ?? root;
        if (panel.tooltipOwner != tooltipOwner)
        {
            panel.HideSlotTooltip();
            panel.tooltipOwner = tooltipOwner;
        }
        panel.Refresh();
        return panel;
    }

    // Consumable은 캔버스 바로 아래가 아니라 BattleCharacterPanel 등 하위에 있을 수도 있으므로,
    // 바로 아래 자식을 먼저 찾고, 없으면 하위 전체에서 이름(또는 이미 붙은 컴포넌트)으로 찾습니다.
    private static Transform FindConsumableRoot(Transform canvas)
    {
        if (canvas == null) return null;
        Transform direct = canvas.Find("Consumable");
        if (direct != null) return direct;
        BattleConsumablePanelUI existing = canvas.GetComponentInChildren<BattleConsumablePanelUI>(true);
        if (existing != null) return existing.transform;
        foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true))
            if (child.name == "Consumable") return child;
        return null;
    }

    // 패드 LT로 소모품 선택이 켜지거나 꺼질 때 GamepadBattleNavigation이 호출합니다.
    public void SetGamepadSelectionActive(bool active)
    {
        if (gamepadSelectHighlightImage == null)
        {
            Transform target = transform.Find("Back/Bacground (1)");
            if (target != null) gamepadSelectHighlightImage = target.GetComponent<Image>();
        }
        if (gamepadSelectHighlightImage == null)
        {
            gamepadSelectionActive = active;
            return;
        }
        if (!gamepadSelectHighlightCaptured)
        {
            gamepadSelectHighlightNormalColor = gamepadSelectHighlightImage.color;
            gamepadSelectHighlightCaptured = true;
        }
        if (gamepadSelectionActive == active) return;
        gamepadSelectionActive = active;
        gamepadSelectHighlightImage.color = active ? gamepadSelectHighlightColor : gamepadSelectHighlightNormalColor;
    }

    public bool IsGamepadSlot(GameObject target)
    {
        if (target == null || slots == null) return false;
        foreach (var slot in slots)
            if (slot?.Button != null && slot.Button.gameObject == target) return true;
        return false;
    }

    public void CollectGamepadTargets(System.Collections.Generic.List<GameObject> targets)
    {
        targets.Clear();
        if (!isActiveAndEnabled || slots == null) return;
        foreach (var slot in slots)
            if (slot?.Button != null && slot.Button.gameObject.activeInHierarchy)
                targets.Add(slot.Button.gameObject);
    }

    internal void RequestGamepadUse(GameObject target)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i]?.Button == null || slots[i].Button.gameObject != target) continue;
            RequestUseSlot(i);
            return;
        }
    }

    private readonly KeyCode[] slotKeys = new KeyCode[PartyConsumableRuntime.SlotCount];

    internal static KeyCode GetSlotShortcut(int index) =>
        BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Consumable01 + index);

    private void OnEnable()
    {
        BattleKeyboardShortcutBindings.Changed += OnShortcutChanged;
        Refresh();
    }

    private void OnShortcutChanged(BattleShortcutAction action)
    {
        int index = (int)action - (int)BattleShortcutAction.Consumable01;
        if (index >= 0 && index < slotKeys.Length)
            RefreshSlotShortcut(index);
    }

    private void RefreshSlotShortcut(int index)
    {
        slotKeys[index] = GetSlotShortcut(index);
        GameObject hint = slots[index]?.KeyHint;
        if (hint == null) return;
        TMP_Text label = hint.transform.Find("KeyText")?.GetComponent<TMP_Text>();
        if (label == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(label);
        label.text = BattleKeyboardShortcutBindings.FormatKey(slotKeys[index]);
    }

    private void Update()
    {
        Refresh(rebindSlots: false);

        GameObject focusedObject = EventSystem.current?.currentSelectedGameObject;
        if (focusedObject != null &&
            (focusedObject.GetComponentInParent<TMP_InputField>() != null ||
             focusedObject.GetComponentInParent<InputField>() != null))
            return;

        for (int i = 0; i < PartyConsumableRuntime.SlotCount; i++)
        {
            if (slotKeys[i] == KeyCode.None || !Input.GetKeyDown(slotKeys[i]))
                continue;

            RequestUseSlot(i);
            break;
        }
    }

    private void LateUpdate()
    {
        // LT 홀드 소모품 선택이 없어져 LT 힌트는 표시하지 않습니다. (가방 탭에서 십자패드로 선택)
        RefreshGamepadHint(false);
        foreach (var view in slots)
            if (view != null) ApplyFeedback(view);
    }

    private void OnDisable()
    {
        BattleKeyboardShortcutBindings.Changed -= OnShortcutChanged;
        SetGamepadSelectionActive(false);
        hoveredSlot = null;
        HideSlotTooltip();
        if (gamepadHint != null) gamepadHint.gameObject.SetActive(false);
        foreach (var view in slots)
        {
            if (view == null) continue;
            view.Hovered = false;
            view.GamepadFocused = false;
            view.FlashUntil = -1f;
            ApplyFeedback(view);
        }
    }

    private void ApplyFeedback(SlotView view)
    {
        if (!view.FeedbackBound) return;
        bool focused = isActiveAndEnabled && view.GamepadFocused &&
            GamepadNavigationRouter.UsingGamepad && !GamepadNavigationRouter.UsingGamepadPointer;
        bool hovered = view.Hovered && view.Button != null && view.Button.IsInteractable();
        if (view.Select != null && view.Select.activeSelf != focused) view.Select.SetActive(focused);
        if (view.Line != null)
            view.Line.color = Time.unscaledTime < view.FlashUntil ? clickLineColor
                : focused || hovered ? hoverLineColor
                : view.HasConsumable ? availableLineColor : view.NormalLine;
    }

    private void SetSlotHovered(SlotView view, bool hovered)
    {
        if (GamepadNavigationRouter.Dispatching)
            view.GamepadFocused = hovered;
        else
            view.Hovered = hovered;

        if (hovered)
        {
            hoveredSlot = view;
            suppressHoveredTooltip = GamepadNavigationRouter.SuppressBattleFocusTooltip;
        }
        else if (hoveredSlot == view)
            hoveredSlot = null;

        ApplyFeedback(view);
        RefreshSlotTooltip();
    }

    internal void SetGamepadTooltipVisible(bool visible)
    {
        suppressHoveredTooltip = !visible;
        RefreshSlotTooltip();
    }

    private void RefreshSlotTooltip()
    {
        string itemId = hoveredSlot?.TooltipItemId;
        UIManager ui = UIManager.Instance;
        if (suppressHoveredTooltip || tooltipOwner == null || string.IsNullOrWhiteSpace(itemId) ||
            UIPanelButton.IsMenuPanelOpen || TutorialGuideController.IsModalOpen ||
            (ui != null && (ui.IsConfirmDialogOpen || ui.IsOptionPanelOpen || ui.IsRecordPanelOpen)))
        {
            HideSlotTooltip();
            return;
        }

        RectTransform anchor = hoveredSlot.Button?.transform as RectTransform;
        if (tooltipAnchor == anchor && string.Equals(shownTooltipItemId, itemId, StringComparison.Ordinal))
            return;

        HideSlotTooltip();
        if (anchor == null || DataManager.Instance?.CompoundDatabase == null ||
            !DataManager.Instance.CompoundDatabase.TryGet(itemId, out CompoundData compound) ||
            !tooltipOwner.TryShowConsumableTooltip(anchor, compound))
            return;

        tooltipAnchor = anchor;
        shownTooltipItemId = itemId;
    }

    private void HideSlotTooltip()
    {
        if (tooltipOwner != null && tooltipAnchor != null)
            tooltipOwner.HideConsumableTooltip(tooltipAnchor);

        tooltipAnchor = null;
        shownTooltipItemId = null;
    }

    private void RefreshAfterUse()
    {
        FindFirstObjectByType<BattleRoomLoader>()?.RefreshBattleHUDs();
        Refresh();
    }

    private void Awake()
    {
        Refresh();
    }

    private void OnDestroy()
    {
        foreach (var view in slots)
        {
            if (view?.Trigger == null) continue;
            view.Trigger.triggers.Remove(view.Enter);
            view.Trigger.triggers.Remove(view.Exit);
        }
        for (int i = 0; i < boundButtons.Length; i++)
            if (boundButtons[i] != null) boundButtons[i].onClick.RemoveListener(clickHandlers[i]);
    }

    public void Refresh() => Refresh(rebindSlots: true);

    private void Refresh(bool rebindSlots)
    {
        if (rebindSlots || !HasBoundSlots())
        {
            AutoBindSlots();
            BindButtons();
        }
        if (turnExecutor == null) turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        DataManager data = DataManager.Instance;
        BattleRuntimeData battle = data?.BattleRuntimeStore?.Get();
        if (battle != null) PartyConsumableRuntime.NormalizeBattle(battle);
        bool reservationPhase = turnExecutor == null || turnExecutor.CanAcceptPlayerInput;
        bool usingGamepad = GamepadNavigationRouter.UsingGamepad;
        bool showKeyboardHints = !usingGamepad && reservationPhase;
        if (rebindSlots)
            RefreshGamepadHint(usingGamepad && reservationPhase);
        bool hasPartyMember = reservationPhase &&
            BattleConsumableService.HasPartyMember(data?.PartyRuntimeStore, data?.CharacterRuntimeStore);
        for (int i = 0; i < PartyConsumableRuntime.SlotCount; i++)
        {
            SlotView view = slots != null && i < slots.Length ? slots[i] : null;
            if (view == null) continue;
            if (view.KeyHint != null && view.KeyHint.activeSelf != showKeyboardHints)
                view.KeyHint.SetActive(showKeyboardHints);
            if (view.Button != null && !view.Button.gameObject.activeSelf)
                view.Button.gameObject.SetActive(true);
            BattleConsumableSlotRuntimeData slot = battle?.ConsumableSlots != null && i < battle.ConsumableSlots.Count
                ? battle.ConsumableSlots[i]
                : null;
            string itemId = slot?.ItemId ?? string.Empty;
            bool used = slot?.IsUsed == true;
            view.HasConsumable = !used && !string.IsNullOrWhiteSpace(itemId);
            view.TooltipItemId = view.HasConsumable ? itemId : null;
            Sprite icon = null;
            if (!string.IsNullOrWhiteSpace(itemId))
                data?.RelicIconDatabase?.TryGetIcon(itemId, out icon);
            if (view.Icon != null)
            {
                view.Icon.sprite = icon;
                bool visible = icon != null && !used;
                view.Icon.enabled = visible;
                if (view.Icon.gameObject != view.Button?.gameObject &&
                    view.Icon.gameObject.activeSelf != visible)
                    view.Icon.gameObject.SetActive(visible);
                if (view.Icon != view.Back && view.Icon != view.Line)
                {
                    view.Icon.color = Color.white;
                    if (view.Icon.canvasRenderer.GetColor() != Color.white)
                        view.Icon.canvasRenderer.SetColor(Color.white);
                }
            }
            if (view.UsedOverlay != null && view.UsedOverlay != view.Button?.gameObject)
                view.UsedOverlay.SetActive(used);
            if (view.Button != null)
                view.Button.interactable = reservationPhase &&
                                           hasPartyMember &&
                                           view.HasConsumable;
            if (rebindSlots)
                ApplyFeedback(view);
        }

        RefreshSlotTooltip();
    }

    private bool HasBoundSlots()
    {
        if (slots == null || slots.Length != PartyConsumableRuntime.SlotCount) return false;

        for (int i = 0; i < slots.Length; i++)
        {
            SlotView view = slots[i];
            if (view == null || view.Button == null || view.Icon == null ||
                !view.FeedbackBound || boundButtons[i] != view.Button)
                return false;
        }

        return true;
    }

    private void RefreshGamepadHint(bool visible)
    {
        if (gamepadHint == null) return;
        visible &= !GamepadNavigationRouter.AreControlHintsSuppressed;
        if (gamepadHint.gameObject.activeSelf != visible) gamepadHint.gameObject.SetActive(visible);
        if (!visible || GamepadNavigationRouter.ActiveProfile == null) return;

        GamepadControlProfile profile = GamepadNavigationRouter.ActiveProfile;
        Gamepad pad = Gamepad.current;
        if (gamepadHint.spriteAsset != profile.Icons(pad)) profile.ApplyIcons(gamepadHint, pad);
        string icon = profile.Icon(GamepadButton.LeftTrigger, pad);
        if (gamepadHint.text != icon) gamepadHint.text = icon;
    }

    [ContextMenu("Find Slot References")]
    private void FindSlotReferences()
    {
        if (slotRoot == null) slotRoot = transform.Find("Content") ?? transform;
        if (slots == null || slots.Length != PartyConsumableRuntime.SlotCount)
            Array.Resize(ref slots, PartyConsumableRuntime.SlotCount);
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] ??= new SlotView();
            var view = slots[i];
            var root = view.Button != null ? view.Button.transform : slotRoot.Find($"ConsumableSlot{i + 1:00}");
            if (root == null) continue;
            if (view.Button == null) view.Button = root.GetComponent<Button>();
            if (view.Icon == null) view.Icon = root.Find("Icon")?.GetComponent<Image>();
            if (view.Back == null) view.Back = root.Find("Back")?.GetComponent<Image>();
            if (view.Line == null) view.Line = root.Find("Line")?.GetComponent<Image>();
            if (view.Select == null) view.Select = root.Find("Select")?.gameObject;
            if (view.UsedOverlay == null) view.UsedOverlay = root.Find("UsedOverlay")?.gameObject;
        }
    }

    private void AutoBindSlots()
    {
        slotRoot ??= transform.Find("Content") ?? transform;
        if (slots == null || slots.Length != PartyConsumableRuntime.SlotCount)
            Array.Resize(ref slots, PartyConsumableRuntime.SlotCount);

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] ??= new SlotView();
            Transform root = slots[i].Button != null ? slots[i].Button.transform : slotRoot.Find($"ConsumableSlot{i + 1:00}");
            if (root == null) continue;
            Transform legacyLabel = root.Find("Compound");
            if (legacyLabel != null) legacyLabel.gameObject.SetActive(false);
            SlotView slot = slots[i];
            if (slot.KeyHint == null)
                slot.KeyHint = root.Find("Key")?.gameObject;
            RefreshSlotShortcut(i);

            Transform icon = root.Find("Icon");
            if (slots[i].Icon == null) slots[i].Icon = icon != null ? icon.GetComponent<Image>() : null;
            Button button = slots[i].Button != null ? slots[i].Button : root.GetComponent<Button>();
            if (button == null && slots[i].Icon != null)
            {
                button = root.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
            }
            slots[i].Button = button;
            if (button != null && slots[i].Icon != null)
            {
                button.transition = Selectable.Transition.None;
                button.targetGraphic = slots[i].Icon;
                var view = slots[i];
                if (!view.FeedbackBound)
                {
                    if (view.Back == null) view.Back = root.Find("Back")?.GetComponent<Image>();
                    if (view.Line == null) view.Line = root.Find("Line")?.GetComponent<Image>();
                    if (view.Line != null) view.NormalLine = view.Line.color;
                    var oldHover = root.GetComponent<BattleCharacterSkillHoverUI>();
                    if (oldHover != null) oldHover.enabled = false;
                    if (view.Line != null) view.Line.color = view.NormalLine;
                    view.Trigger = root.GetComponent<EventTrigger>() ?? root.gameObject.AddComponent<EventTrigger>();
                    view.Enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    view.Exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    view.Enter.callback.AddListener(_ => SetSlotHovered(view, true));
                    view.Exit.callback.AddListener(_ => SetSlotHovered(view, false));
                    view.Trigger.triggers.Add(view.Enter);
                    view.Trigger.triggers.Add(view.Exit);
                    view.FeedbackBound = true;
                }
                slots[i].Icon.raycastTarget = true;
            }
            Transform used = root.Find("UsedOverlay");
            slots[i].UsedOverlay ??= used != null ? used.gameObject : null;
        }
    }

    private void BindButtons()
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            int slotIndex = i;
            Button button = slots[i]?.Button;
            if (boundButtons[i] == button) continue;
            if (boundButtons[i] != null) boundButtons[i].onClick.RemoveListener(clickHandlers[i]);
            boundButtons[i] = button;
            clickHandlers[i] = () => RequestUseSlot(slotIndex);
            if (button != null) button.onClick.AddListener(clickHandlers[i]);
        }
    }

    private void RequestUseSlot(int slotIndex)
    {
        UIManager ui = UIManager.Instance;
        if (ui == null || ui.IsConfirmDialogOpen || ui.IsOptionPanelOpen || ui.IsRecordPanelOpen ||
            UIPanelButton.IsMenuPanelOpen || TutorialGuideController.IsModalOpen ||
            TutorialBattleSequence.IsPresentationRunning || BattleBossCinematicInputGate.IsBlocked)
            return;

        BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
        Button button = slots[slotIndex]?.Button;
        if (battle == null || button == null || !button.isActiveAndEnabled || !button.IsInteractable())
            return;

        string itemId = battle.ConsumableSlots[slotIndex].ItemId;
        ui.ShowConfirmDialog(GameLocalization.Get("battle.confirm_use_consumable", "이 소모품을 사용하시겠습니까?"),
            () =>
            {
                ui.HideConfirmDialog();
                if (isActiveAndEnabled && ReferenceEquals(DataManager.Instance?.BattleRuntimeStore?.Get(), battle))
                    UseSlot(slotIndex, itemId);
            },
            ui.HideConfirmDialog);
    }

    private void UseSlot(int slotIndex, string confirmedItemId)
    {
        BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
        if (battle == null || slotIndex < 0 || slotIndex >= PartyConsumableRuntime.SlotCount || DataManager.Instance?.CompoundDatabase == null) return;
        PartyConsumableRuntime.NormalizeBattle(battle);
        BattleConsumableSlotRuntimeData slot = battle.ConsumableSlots[slotIndex];
        string itemId = slot.ItemId;
        if (!string.Equals(itemId, confirmedItemId, StringComparison.Ordinal))
            return;

        effectService ??= new ActiveRelicService(DataManager.Instance.CompoundDatabase);
        ActiveRelicAvailability availability = effectService.GetConsumableAvailability(itemId);
        bool reservationPhase = turnExecutor == null || turnExecutor.CanAcceptPlayerInput;
        UseConsumableCommand command = new()
        {
            RequestId = Guid.NewGuid().ToString("N"),
            SlotIndex = slotIndex,
            ItemId = itemId
        };

        if (!availability.CanUse || !reservationPhase || slot.IsUsed) return;
        var view = slots[slotIndex];
        if (view != null)
        {
            view.FlashUntil = Time.unscaledTime + clickHighlightDuration;
            ApplyFeedback(view);
        }
        if (SteamBattleStateSynchronizer.TryHandleConsumableUse(command, out bool networkAccepted))
        {
            if (!networkAccepted)
                BattleWarningUI.ShowMessage(GameLocalization.Get("battle.network_command_failed"));
            Refresh();
            return;
        }

        var usage = ConsumableLog.Capture(itemId);
        UseConsumableResult result = BattleConsumableService.TryUseParty(
            battle, command,
            BattleConsumableService.GetPartyMembers(DataManager.Instance.PartyRuntimeStore, DataManager.Instance.CharacterRuntimeStore),
            reservationPhase, effectService);
        if (result.Succeeded) usage?.Commit();
        else BattleWarningUI.ShowMessage(GameLocalization.Get("battle.network_command_failed"));
        RefreshAfterUse();
    }
}
