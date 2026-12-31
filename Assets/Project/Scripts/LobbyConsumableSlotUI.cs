using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class LobbyConsumableSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private LobbyConsumablePanelUI panel;
    [SerializeField] private Image back;
    [SerializeField] private LobbyReferenceMesh zoneMesh;
    [SerializeField] private Image icon;
    [SerializeField] private Image placeholder;
    [SerializeField] private Image line;
    private string displayedItemId;
    private bool locked;

    [Header("Back Colors")]
    [Tooltip("평소 Back 색입니다. 알파는 패널 페이드가 조절하므로 RGB만 적용됩니다.")]
    [SerializeField] private Color backNormalColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [Tooltip("마우스 호버와 패드 포커스에 사용하는 Back 색입니다. 알파는 패널 페이드가 조절합니다.")]
    [SerializeField] private Color backHoverColor = UIHoverColor.LobbyBackHighlight;
    private bool hovered;
    [Tooltip("패드 커서가 이 칸에 있을 때 켜는 오브젝트입니다. 비어 있으면 자식 이름 'Select'로 자동으로 찾습니다.")]
    [SerializeField] private GameObject gamepadFocusIndicator;
    private bool gamepadFocusIndicatorResolved;
    private bool gamepadFocusApplied;
    private bool lastGamepadFocused;

    public bool GamepadInteractable => panel != null && panel.CanUseSlot(displayedItemId);
    internal bool WillUnequipOnConfirm => GamepadInteractable && !panel.IsSelectingConsumable &&
        !string.IsNullOrWhiteSpace(displayedItemId);

    private void OnEnable()
    {
        displayedItemId = null;
        gamepadFocusApplied = false;
    }

    // 패드 커서가 이 칸으로 들어오거나 나갈 때 Select(gamepadFocusIndicator)를 갱신합니다.
    private void LateUpdate()
    {
        ResolveGamepadFocusIndicator();
        bool focused = GamepadNavigationRouter.IsGamepadFocused(transform);
        if (gamepadFocusApplied && focused == lastGamepadFocused)
            return;

        gamepadFocusApplied = true;
        lastGamepadFocused = focused;
        if (gamepadFocusIndicator != null && gamepadFocusIndicator.activeSelf != focused)
            gamepadFocusIndicator.SetActive(focused);
        RefreshFeedback();
    }

    private void ResolveGamepadFocusIndicator()
    {
        if (gamepadFocusIndicatorResolved)
            return;

        gamepadFocusIndicatorResolved = true;
        if (gamepadFocusIndicator == null)
        {
            Transform select = transform.Find("Select");
            if (select != null)
                gamepadFocusIndicator = select.gameObject;
        }

        // Select가 클릭/드롭을 가로막지 않도록 Raycast를 끕니다.
        if (gamepadFocusIndicator != null)
        {
            Graphic[] graphics = gamepadFocusIndicator.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
                graphics[i].raycastTarget = false;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.Dispatching)
            hovered = true;
        if (!locked && panel != null && !LobbyReadyDragHoverGate.BlockHover(eventData))
            panel.InfoPanel?.ShowEquippedTooltip(transform, displayedItemId, true);
        RefreshFeedback();
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable() => ClearHover();

    private void ClearHover()
    {
        if (panel != null && panel.InfoPanel != null)
            panel.InfoPanel.HideEquippedTooltip(transform);
        hovered = false;
        RefreshFeedback();
    }

    private void RefreshFeedback()
    {
        bool canHighlight = !locked && isActiveAndEnabled &&
            (hovered || GamepadNavigationRouter.IsGamepadFocused(transform));
        if (zoneMesh != null)
            zoneMesh.SetFillHighlight(canHighlight ? backHoverColor : (Color?)null);
        if (back != null)
        {
            Color tint = canHighlight ? backHoverColor : backNormalColor;
            ApplyTint(back, tint);
        }

        bool highlightGuide = !locked && isActiveAndEnabled && panel != null && (LobbyReadyDragHoverGate.IsDragging
            ? LobbyReadyDragHoverGate.AllowsEquipmentTargetHover(isCompound: true)
            : panel.ShowCompoundGuide);
        LobbyEquipPanelUI.ApplyReadySlotLine(line, !string.IsNullOrWhiteSpace(displayedItemId), highlightGuide);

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

    internal void Refresh(string itemId, bool blocked, Sprite lockedIcon)
    {
        string normalized = blocked ? string.Empty : itemId ?? string.Empty;
        if (displayedItemId == normalized && locked == blocked)
        {
            RefreshFeedback();
            return;
        }

        locked = blocked;
        displayedItemId = normalized;
        bool equipped = !string.IsNullOrWhiteSpace(normalized);
        Sprite sprite = locked ? lockedIcon : null;
        if (equipped)
            DataManager.Instance?.RelicIconDatabase?.TryGetIcon(normalized, out sprite);

        if (icon != null)
        {
            icon.sprite = sprite;
            ApplyTint(icon, locked ? new Color32(0x77, 0x77, 0x77, 255) : Color.white);
            icon.enabled = sprite != null;
            icon.gameObject.SetActive(locked || equipped);
        }
        if (placeholder != null)
            placeholder.gameObject.SetActive(!locked && !equipped);

        ClearHover();
    }
}
