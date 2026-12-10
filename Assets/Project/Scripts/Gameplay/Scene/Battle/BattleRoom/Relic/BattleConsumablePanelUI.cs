using System;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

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
        [NonSerialized] public Color NormalBack, NormalLine;
        [NonSerialized] public bool FeedbackBound, Hovered, HasConsumable;
        [NonSerialized] public float FlashUntil = -1f;
        [NonSerialized] public EventTrigger Trigger;
        [NonSerialized] public EventTrigger.Entry Enter, Exit;
    }

    [Header("Slot References")]
    [SerializeField] private SlotView[] slots = new SlotView[PartyConsumableRuntime.SlotCount];
    [SerializeField] private Transform slotRoot;
    [SerializeField] private BattleTurnExecutor turnExecutor;

    [Header("Slot Feedback")]
    [SerializeField] private Color hoverBackColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    [SerializeField] private Color availableLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [SerializeField] private Color clickLineColor = new Color32(0x4E, 0x66, 0xDF, 0xFF);
    [SerializeField, Min(0f)] private float clickHighlightDuration = 0.15f;
    private ActiveRelicService effectService;
    private readonly Button[] boundButtons = new Button[PartyConsumableRuntime.SlotCount];
    private readonly UnityEngine.Events.UnityAction[] clickHandlers = new UnityEngine.Events.UnityAction[PartyConsumableRuntime.SlotCount];

    public static BattleConsumablePanelUI EnsureForCanvas(Transform canvas)
    {
        Transform root = canvas != null ? canvas.Find("Consumable") : null;
        if (root == null) return null;
        var panel = root.GetComponent<BattleConsumablePanelUI>();
        if (panel == null) panel = root.gameObject.AddComponent<BattleConsumablePanelUI>();
        if (panel.slotRoot == null) panel.slotRoot = root.Find("Content") ?? root;
        panel.Refresh();
        return panel;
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
            if (slot?.Button != null && GamepadNavigationScope.IsUsable(slot.Button.gameObject))
                targets.Add(slot.Button.gameObject);
    }

    private void OnEnable() => Refresh();
    private void Update()
    {
        Refresh();
    }

    private void LateUpdate()
    {
        foreach (var view in slots)
            if (view != null) ApplyFeedback(view);
    }

    private void OnDisable()
    {
        foreach (var view in slots)
        {
            if (view == null) continue;
            view.Hovered = false;
            view.FlashUntil = -1f;
            ApplyFeedback(view);
        }
    }

    private void ApplyFeedback(SlotView view)
    {
        if (!view.FeedbackBound) return;
        if (view.Back != null) view.Back.color = view.Hovered && view.Button != null && view.Button.IsInteractable() ? hoverBackColor : view.NormalBack;
        if (view.Line != null) view.Line.color = Time.unscaledTime < view.FlashUntil ? clickLineColor : (view.HasConsumable ? availableLineColor : view.NormalLine);
    }

    private void RefreshAfterUse()
    {
        FindFirstObjectByType<BattleRoomLoader>()?.RefreshBattleHUDs();
        Refresh();
    }

    private void Awake()
    {
        turnExecutor ??= FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        AutoBindSlots();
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

    public void Refresh()
    {
        AutoBindSlots();
        BindButtons();
        if (turnExecutor == null) turnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Include);
        BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
        if (battle != null) PartyConsumableRuntime.NormalizeBattle(battle);
        bool reservationPhase = turnExecutor == null || turnExecutor.CanAcceptPlayerInput;
        bool hasPartyMember = BattleConsumableService.GetPartyMembers(DataManager.Instance?.PartyRuntimeStore, DataManager.Instance?.CharacterRuntimeStore).Count > 0;
        for (int i = 0; i < PartyConsumableRuntime.SlotCount; i++)
        {
            SlotView view = slots != null && i < slots.Length ? slots[i] : null;
            if (view == null) continue;
            if (view.Button != null && !view.Button.gameObject.activeSelf)
                view.Button.gameObject.SetActive(true);
            BattleConsumableSlotRuntimeData slot = battle?.ConsumableSlots != null && i < battle.ConsumableSlots.Count
                ? battle.ConsumableSlots[i]
                : null;
            string itemId = slot?.ItemId ?? string.Empty;
            bool used = slot?.IsUsed == true;
            view.HasConsumable = !used && !string.IsNullOrWhiteSpace(itemId);
            Sprite icon = null;
            if (!string.IsNullOrWhiteSpace(itemId))
                DataManager.Instance?.RelicIconDatabase?.TryGetIcon(itemId, out icon);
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
                    view.Icon.canvasRenderer.SetColor(Color.white);
                }
            }
            if (view.UsedOverlay != null && view.UsedOverlay != view.Button?.gameObject)
                view.UsedOverlay.SetActive(used);
            if (view.Button != null)
                view.Button.interactable = reservationPhase &&
                                           hasPartyMember &&
                                           view.HasConsumable;
            ApplyFeedback(view);
        }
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
            Transform legacyKey = root.Find("Key");
            if (legacyKey != null) legacyKey.gameObject.SetActive(false);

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
                    if (view.Back != null) view.NormalBack = view.Back.color;
                    if (view.Line != null) view.NormalLine = view.Line.color;
                    var oldHover = root.GetComponent<BattleCharacterSkillHoverUI>();
                    if (oldHover != null) oldHover.enabled = false;
                    if (view.Back != null) view.Back.color = view.NormalBack;
                    if (view.Line != null) view.Line.color = view.NormalLine;
                    view.Trigger = root.GetComponent<EventTrigger>() ?? root.gameObject.AddComponent<EventTrigger>();
                    view.Enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    view.Exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    view.Enter.callback.AddListener(_ => { view.Hovered = true; ApplyFeedback(view); });
                    view.Exit.callback.AddListener(_ => { view.Hovered = false; ApplyFeedback(view); });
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
            clickHandlers[i] = () => UseSlot(slotIndex);
            if (button != null) button.onClick.AddListener(clickHandlers[i]);
        }
    }

    private void UseSlot(int slotIndex)
    {
        BattleRuntimeData battle = DataManager.Instance?.BattleRuntimeStore?.Get();
        if (battle == null || slotIndex < 0 || slotIndex >= PartyConsumableRuntime.SlotCount || DataManager.Instance?.CompoundDatabase == null) return;
        PartyConsumableRuntime.NormalizeBattle(battle);
        BattleConsumableSlotRuntimeData slot = battle.ConsumableSlots[slotIndex];
        string itemId = slot.ItemId;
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

        UseConsumableResult result = BattleConsumableService.TryUseParty(
            battle, command,
            BattleConsumableService.GetPartyMembers(DataManager.Instance.PartyRuntimeStore, DataManager.Instance.CharacterRuntimeStore),
            reservationPhase, effectService);
        if (!result.Succeeded)
            BattleWarningUI.ShowMessage(GameLocalization.Get("battle.network_command_failed"));
        RefreshAfterUse();
    }
}
