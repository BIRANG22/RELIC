using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LobbyConsumableSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private LobbyConsumablePanelUI panel;
    [SerializeField, Range(0, 3)] private int slotIndex;
    [SerializeField] private Image icon;
    [SerializeField] private GameObject placeholder;
    [SerializeField] private GameObject selection;
    private string displayedItemId;
    public bool GamepadInteractable => selectingItem || !string.IsNullOrWhiteSpace(displayedItemId);
    private bool hovered;
    private bool selectingItem;
    public void OnPointerEnter(PointerEventData eventData) { hovered = true; RefreshSelection(); }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; RefreshSelection(); }
    private void OnDisable() { hovered = false; selectingItem = false; RefreshSelection(); }
    private void RefreshSelection()
    {
        bool active = selectingItem && (!GamepadNavigationRouter.UsingGamepad || hovered);
        if (selection != null && selection.activeSelf != active) selection.SetActive(active);
    }

    private void OnEnable() => displayedItemId = null;

    public void OnDrop(PointerEventData eventData) => panel?.DropOnSlot(slotIndex, eventData);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging) return;
        if (eventData.button == PointerEventData.InputButton.Left || eventData.button == PointerEventData.InputButton.Right)
            panel?.UseSlot(slotIndex, eventData.button == PointerEventData.InputButton.Right);
    }

    public void Refresh(string itemId, bool selecting)
    {
        selectingItem = selecting;
        RefreshSelection();
        string normalized = itemId ?? string.Empty;
        if (displayedItemId == normalized) return;
        displayedItemId = normalized;
        Sprite sprite = null;
        if (!string.IsNullOrWhiteSpace(normalized)) DataManager.Instance?.RelicIconDatabase?.TryGetIcon(normalized, out sprite);
        if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            icon.gameObject.SetActive(true);
        }
        if (placeholder != null) placeholder.SetActive(string.IsNullOrWhiteSpace(normalized));
    }
}
