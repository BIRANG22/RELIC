using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LobbyConsumableSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private LobbyConsumablePanelUI panel;
    [SerializeField] private Image back;
    [SerializeField] private Image icon;
    [SerializeField] private Image placeholder;
    [SerializeField] private Image line;
    private string displayedItemId;
    private Color normalBackColor;
    private bool hovered;

    public bool GamepadInteractable => panel != null && panel.CanUseSlot(displayedItemId);

    private void Awake()
    {
        if (back != null)
            normalBackColor = back.color;
    }

    private void OnEnable() => displayedItemId = null;

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        RefreshFeedback();
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable() => ClearHover();

    private void ClearHover()
    {
        hovered = false;
        RefreshFeedback();
    }

    private void RefreshFeedback()
    {
        bool canHighlight = hovered && GamepadInteractable;
        if (back != null)
        {
            Color tint = canHighlight
                ? LobbyInfoEquipmentTargetRelay.EquipHoverColorWithAlpha(back.color.a)
                : normalBackColor;
            ApplyTint(back, tint);
        }

        bool highlightGuide = isActiveAndEnabled && panel != null && (LobbyReadyDragHoverGate.IsDragging
            ? LobbyReadyDragHoverGate.AllowsEquipmentTargetHover(isCompound: true)
            : panel.IsSelectingConsumable);
        if (line != null)
        {
            Color color = highlightGuide
                ? LobbyEquipPanelUI.InfoEquipmentLineHighlightColor
                : LobbyEquipPanelUI.InfoEquipmentLineNormalColor;
            ApplyTint(line, color);
        }

        if (placeholder != null)
        {
            Color color = highlightGuide
                ? LobbyEquipPanelUI.InfoEquipmentLineHighlightColor
                : LobbyEquipPanelUI.InfoEquipmentLineDisabledColor;
            ApplyTint(placeholder, color);
        }
    }

    private static void ApplyTint(Image image, Color tint)
    {
        // The enclosing panel's fade controls the alpha channel.
        tint.a = image.color.a;
        if (image.color != tint)
            image.color = tint;
    }

    public void OnDrop(PointerEventData eventData) => panel?.DropOnSlot(this, eventData);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging) return;
        if (eventData.button == PointerEventData.InputButton.Left || eventData.button == PointerEventData.InputButton.Right)
            panel?.UseSlot(this, eventData.button == PointerEventData.InputButton.Right);
    }

    internal void Refresh(string itemId)
    {
        string normalized = itemId ?? string.Empty;
        if (displayedItemId == normalized)
        {
            RefreshFeedback();
            return;
        }

        displayedItemId = normalized;
        bool equipped = !string.IsNullOrWhiteSpace(normalized);
        Sprite sprite = null;
        if (equipped)
            DataManager.Instance?.RelicIconDatabase?.TryGetIcon(normalized, out sprite);

        if (icon != null)
        {
            icon.sprite = sprite;
            ApplyTint(icon, Color.white);
            icon.enabled = equipped && sprite != null;
            icon.gameObject.SetActive(equipped);
        }
        if (placeholder != null)
            placeholder.gameObject.SetActive(!equipped);

        ClearHover();
    }
}
