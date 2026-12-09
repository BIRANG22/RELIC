using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ??? ???? ?? ??? ?????.
/// ??? ???? ??, ??? ??, ?? ??? ?? ???? ?????.
/// </summary>
public class RecordIconSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("UI References")]
    [SerializeField] private Image borderImage;
    [SerializeField] private Image backImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private GameObject selectObject;
    [SerializeField] private GameObject unconfirmedObject;

    [Header("Select Object Colors")]
    [SerializeField] private Color selectHoverColor = Color.white;
    [SerializeField] private Color selectSelectedColor = Color.white;
    private Image selectImage;

    [Header("Border Colors")]
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hoverColor = Color.gray;
    [SerializeField] private Color selectedColor = new Color(0.2f, 0.55f, 1f, 1f);

    private string displayName;
    private bool isSelected;
    private bool isPointerInside;
    private bool mouseHoverVisible;
    private Action<RecordIconSlotUI, string> clickedCallback;
    private Action<RecordIconSlotUI, bool> hoverCallback;

    public string DisplayName => displayName;
    public bool IsSelected => isSelected;
    public bool IsDiscovered { get; private set; }

    private void Awake()
    {
        EnsureReferences();
        SetSelectVisible(false);
    }

    public void Initialize(Sprite icon, string itemName, Action<RecordIconSlotUI, string> onClicked, bool showIcon = true, Action<RecordIconSlotUI, bool> onHover = null)
    {
        EnsureReferences();

        displayName = itemName ?? string.Empty;
        IsDiscovered = showIcon;
        clickedCallback = onClicked;
        hoverCallback = onHover;
        isSelected = false;
        isPointerInside = false;
        mouseHoverVisible = false;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.enabled = showIcon && icon != null;

            if (iconImage.gameObject != null)
                iconImage.gameObject.SetActive(showIcon && icon != null);
        }

        if (unconfirmedObject != null)
            unconfirmedObject.SetActive(!showIcon);

        SetSelectVisible(false);
        RefreshBorderColor();
    }

    public void SetBackColor(Color rarityColor)
    {
        EnsureReferences();
        if (backImage == null)
            return;

        // Preserve the original opacity set on the Back image.
        rarityColor.a = backImage.color.a;
        backImage.color = rarityColor;
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        RefreshSelectionVisual();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (GamepadNavigationRouter.Dispatching) return;
        isPointerInside = true;
        RefreshSelectionVisual();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (GamepadNavigationRouter.Dispatching) return;
        isPointerInside = false;
        RefreshSelectionVisual();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        clickedCallback?.Invoke(this, displayName);
    }

    private void OnEnable()
    {
        RefreshSelectionVisual();
    }

    private void OnDisable()
    {
        isPointerInside = false;
        RefreshSelectionVisual();
    }

    private void LateUpdate()
    {
        if (isPointerInside && mouseHoverVisible != PointerHoverEnabled())
            RefreshSelectionVisual();
    }

    private static bool PointerHoverEnabled() =>
        !GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.UsingGamepadPointer;

    private void RefreshSelectionVisual()
    {
        bool wasHovered = mouseHoverVisible;
        mouseHoverVisible = isPointerInside && PointerHoverEnabled();
        SetSelectVisible(isActiveAndEnabled && (isSelected || mouseHoverVisible));
        RefreshBorderColor();
        if (wasHovered != mouseHoverVisible)
            hoverCallback?.Invoke(this, mouseHoverVisible);
    }

    private void EnsureReferences()
    {
        if (backImage == null)
        {
            Transform backTransform = transform.Find("Back");
            if (backTransform != null)
                backImage = backTransform.GetComponent<Image>();
        }
        if (borderImage == null)
            borderImage = GetComponentInChildren<Image>(true);

        if (iconImage == null)
        {
            Transform iconTransform = transform.Find("Icon");
            if (iconTransform != null)
                iconImage = iconTransform.GetComponent<Image>();
        }

        if (selectObject == null)
        {
            Transform selectTransform = transform.Find("Select");
            if (selectTransform != null)
                selectObject = selectTransform.gameObject;
        }

        if (selectImage == null && selectObject != null)
            selectImage = selectObject.GetComponentInChildren<Image>(true);

        if (unconfirmedObject == null)
        {
            Transform unconfirmedTransform = transform.Find("Unconfirmed");
            if (unconfirmedTransform != null)
                unconfirmedObject = unconfirmedTransform.gameObject;
        }
    }

    private void SetSelectVisible(bool visible)
    {
        if (visible && selectImage != null)
        {
            selectImage.color = isSelected ? selectSelectedColor : selectHoverColor;
        }

        if (selectObject != null && selectObject.activeSelf != visible)
            selectObject.SetActive(visible);
    }

    private void RefreshBorderColor()
    {
        if (borderImage == null)
            return;

        if (isSelected)
        {
            borderImage.color = selectedColor;
            return;
        }

        borderImage.color = mouseHoverVisible ? hoverColor : normalColor;
    }
}
