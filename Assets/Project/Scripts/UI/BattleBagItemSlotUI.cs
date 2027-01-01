using System;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BattleBagItemSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler
{
    private static readonly Color NormalIconColor = Color.white;
    [Header("Border Colors")]
    [Tooltip("패드 포커스일 때 테두리 색입니다. 호버보다 우선합니다. (코드에서 SetFocusBackColor를 호출하면 덮어씁니다)")]
    [SerializeField] private Color gamepadFocusBorderColor = new Color32(0x3C, 0x44, 0x76, 0xFF);
    [Tooltip("아이템이 있는 슬롯에 마우스를 올렸을 때 테두리 색입니다. (코드에서 SetFocusBackColor를 호출하면 덮어씁니다)")]
    [SerializeField] private Color hoverBorderColor = new Color32(0x3C, 0x44, 0x76, 0xFF);

    [SerializeField] private GameObject gamepadFocusIndicator;

    [Header("UI")]
    [SerializeField] private Image borderImage;
    [Tooltip("선택된 슬롯에 표시할 Select_Line 오브젝트입니다. 비워두면 자식 이름 Select_Line으로 자동 연결합니다.")]
    [SerializeField] private GameObject selectLine;
    [SerializeField] private Image iconImage;
    internal RectTransform TooltipAnchor => iconImage != null ? iconImage.rectTransform : transform as RectTransform;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private GameObject emptyRoot;
    [SerializeField] private GameObject filledRoot;
    [SerializeField] private Button button;

    private int lastClickHandledFrame = -1;

    private string itemId;
    private int quantity;
    private Action<BattleBagItemSlotUI> onFocus;
    private Action<BattleBagItemSlotUI> onExit;
    private Action<BattleBagItemSlotUI> onClick;

    private bool isSelected;
    private bool isHovered;
    private bool showQuantity = true;
    private bool displayOnly;
    private string displayLabel = string.Empty;
    private Color normalBorderColor = Color.white;
    private bool hasCachedNormalBorderColor;
    private bool lastGamepadFocused;

    public string ItemId => itemId;
    public bool HasItem => !string.IsNullOrWhiteSpace(itemId);
    internal bool AllowEmptyInteraction { get; set; }
    internal bool InteractionLocked { get; private set; }
    internal bool CanReceiveFocus => !InteractionLocked && (HasItem || (AllowEmptyInteraction && !displayOnly));

    internal void ConfigureReadyInventory(bool locked)
    {
        AllowEmptyInteraction = true;
        InteractionLocked = locked;
        if (locked) isHovered = false;
        if (button != null) button.interactable = CanReceiveFocus;
        SetFocusBackColor(UIHoverColor.LobbyBackHighlight);
    }
    public int Quantity => quantity;
    public RectTransform RectTransform => transform as RectTransform;

    private void Awake()
    {
        AutoBind();

        if (button != null)
        {
            button.onClick.RemoveListener(HandleButtonClick);
            button.onClick.AddListener(HandleButtonClick);
        }
    }

    private void OnEnable()
    {
        AutoBind();
        RefreshQuantityVisual();
    }

    public void Setup(
        string newItemId,
        Action<BattleBagItemSlotUI> focusCallback,
        Action<BattleBagItemSlotUI> exitCallback,
        Action<BattleBagItemSlotUI> clickCallback)
    {
        Setup(newItemId, 1, focusCallback, exitCallback, clickCallback);
    }

    public void Setup(
        string newItemId,
        int quantity,
        Action<BattleBagItemSlotUI> focusCallback,
        Action<BattleBagItemSlotUI> exitCallback,
        Action<BattleBagItemSlotUI> clickCallback)
    {
        AutoBind();

        itemId = string.IsNullOrWhiteSpace(newItemId) ? "" : newItemId.Trim();
        displayOnly = false;
        displayLabel = string.Empty;
        this.quantity = HasItem ? Mathf.Max(1, quantity) : 0;
        onFocus = focusCallback;
        onExit = exitCallback;
        onClick = clickCallback;
        isSelected = false;
        isHovered = false;

        Refresh();
    }

    public void SetupAllowZeroQuantity(
        string newItemId,
        int quantity,
        Action<BattleBagItemSlotUI> focusCallback,
        Action<BattleBagItemSlotUI> exitCallback,
        Action<BattleBagItemSlotUI> clickCallback)
    {
        AutoBind();

        itemId = string.IsNullOrWhiteSpace(newItemId) ? "" : newItemId.Trim();
        displayOnly = false;
        displayLabel = string.Empty;
        this.quantity = HasItem ? Mathf.Max(0, quantity) : 0;
        onFocus = focusCallback;
        onExit = exitCallback;
        onClick = clickCallback;
        isSelected = false;
        isHovered = false;

        Refresh();
    }

    public void SetupDisplayIcon(Sprite icon, string label = "")
    {
        AutoBind();

        itemId = "";
        quantity = 0;
        displayOnly = true;
        displayLabel = label ?? string.Empty;
        onFocus = null;
        onExit = null;
        onClick = null;
        isSelected = false;
        isHovered = false;
        showQuantity = !string.IsNullOrWhiteSpace(displayLabel);

        bool hasIcon = icon != null;
        if (emptyRoot != null)
            emptyRoot.SetActive(!hasIcon);
        if (filledRoot != null)
            filledRoot.SetActive(hasIcon);
        if (button != null)
            button.interactable = false;

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = hasIcon;
            iconImage.preserveAspect = true;
            iconImage.color = NormalIconColor;
        }

        if (nameText != null && nameText != quantityText)
            nameText.text = "";
        if (quantityText != null)
            quantityText.text = displayLabel;

        RefreshQuantityVisual();
        RefreshHighlight();
    }

    public void Clear(
        Action<BattleBagItemSlotUI> focusCallback,
        Action<BattleBagItemSlotUI> exitCallback,
        Action<BattleBagItemSlotUI> clickCallback)
    {
        Setup("", 0, focusCallback, exitCallback, clickCallback);
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected && HasItem;
        RefreshHighlight();
    }

    internal void SetFocusBackColor(Color32 color)
    {
        gamepadFocusBorderColor = color;
        hoverBorderColor = color;
        RefreshHighlight();
    }

    public void SetHovered(bool hovered)
    {
        bool next = hovered && CanReceiveFocus;
        if (isHovered == next) return;
        isHovered = next;
        RefreshHighlight();
    }

    public void SetQuantityVisible(bool visible)
    {
        showQuantity = visible;
        RefreshQuantityVisual();
    }

    public void ResetVisualState()
    {
        isSelected = false;
        isHovered = false;

        if (iconImage != null)
            iconImage.color = NormalIconColor;

        RefreshHighlight();
    }

    private void Refresh()
    {
        bool hasItem = HasItem;

        if (emptyRoot != null)
            emptyRoot.SetActive(!hasItem);

        if (filledRoot != null)
            filledRoot.SetActive(hasItem);

        if (button != null)
            button.interactable = CanReceiveFocus;

        if (!hasItem)
        {
            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
                iconImage.color = NormalIconColor;
            }

            if (nameText != null)
                nameText.text = "";

            if (quantityText != null)
            {
                if (AllowEmptyInteraction)
                    quantityText.gameObject.SetActive(false);
                quantityText.text = "";
                LocaleTMPFontGuard.Prepare(quantityText);
                quantityText.ForceMeshUpdate();
            }

            isSelected = false;
            isHovered = false;
            RefreshHighlight();
            return;
        }

        ItemData item = null;
        CompoundData compound = null;
        RelicData relic = null;
        Sprite icon = null;

        if (DataManager.Instance != null)
        {
            bool isCompound = DataManager.Instance.CompoundDatabase != null &&
                              DataManager.Instance.CompoundDatabase.TryGet(itemId, out compound);
            bool isRelic = !isCompound &&
                           DataManager.Instance.RelicDatabase != null &&
                           DataManager.Instance.RelicDatabase.TryGet(itemId, out relic);

            if (isCompound || isRelic)
            {
                if (DataManager.Instance.RelicIconDatabase != null)
                    DataManager.Instance.RelicIconDatabase.TryGetIcon(itemId, out icon);
            }
            else
            {
                item = DataManager.Instance.ItemDatabase.Get(itemId);

                if (DataManager.Instance.ItemIconDatabase != null)
                    DataManager.Instance.ItemIconDatabase.TryGetIcon(itemId, out icon);
            }
        }

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
            iconImage.color = NormalIconColor;
        }

        if (nameText != null && nameText != quantityText)
        {
            if (item != null && !string.IsNullOrWhiteSpace(item.Name))
                nameText.text = GameDataLocalization.ItemName(item);
            else if (compound != null && !string.IsNullOrWhiteSpace(compound.Name))
                nameText.text = GameDataLocalization.CompoundName(compound);
            else if (relic != null && !string.IsNullOrWhiteSpace(relic.Name))
                nameText.text = GameDataLocalization.RelicName(relic);
            else
                nameText.text = itemId;
        }

        RefreshQuantityVisual();

        RefreshHighlight();
    }

    /// <summary>
    /// 슬롯이 다시 활성화되거나 항목이 다시 채워졌을 때 수량 표시를 정확하게 복구합니다.
    /// 프리팹의 Value/ValueText 오브젝트가 꺼져 있더라도 실제 아이템 슬롯이면 다시 활성화합니다.
    /// </summary>
    public void RefreshQuantityVisual()
    {
        AutoBind();

        if (quantityText == null)
            return;

        Transform valueRoot = quantityText.transform.parent;

        if (displayOnly)
        {
            bool visible = showQuantity && !string.IsNullOrWhiteSpace(displayLabel);
            if (valueRoot != null && string.Equals(valueRoot.name, "Value", StringComparison.OrdinalIgnoreCase))
                valueRoot.gameObject.SetActive(visible);
            else
                quantityText.gameObject.SetActive(visible);

            quantityText.text = visible ? displayLabel : string.Empty;
            LocaleTMPFontGuard.Prepare(quantityText);
            quantityText.ForceMeshUpdate();
            return;
        }

        if (!showQuantity)
        {
            if (valueRoot != null && string.Equals(valueRoot.name, "Value", StringComparison.OrdinalIgnoreCase))
                valueRoot.gameObject.SetActive(false);
            else
                quantityText.gameObject.SetActive(false);

            return;
        }

        if (!HasItem)
        {
            quantityText.text = "";
            LocaleTMPFontGuard.Prepare(quantityText);
            quantityText.ForceMeshUpdate();
            return;
        }

        if (valueRoot != null && string.Equals(valueRoot.name, "Value", StringComparison.OrdinalIgnoreCase))
            valueRoot.gameObject.SetActive(true);

        quantityText.gameObject.SetActive(true);
        quantityText.enabled = true;
        quantityText.text = quantity.ToString();
        LocaleTMPFontGuard.Prepare(quantityText);
        quantityText.ForceMeshUpdate();
    }

    // 패드 커서가 이 슬롯으로 들어오거나 나갈 때 Select(gamepadFocusIndicator)를 바로 갱신합니다.
    private void LateUpdate()
    {
        if (gamepadFocusIndicator == null)
            return;

        bool focused = GamepadNavigationRouter.IsGamepadFocused(transform);
        if (focused == lastGamepadFocused)
            return;

        lastGamepadFocused = focused;
        RefreshHighlight();
    }

    private void RefreshHighlight(bool ignoreGamepadFocus = false)
    {
        if (iconImage != null)
            iconImage.color = NormalIconColor;

        if (selectLine != null)
            selectLine.SetActive(HasItem && isSelected);

        bool showGamepadFocus = !InteractionLocked && !ignoreGamepadFocus && gamepadFocusIndicator != null &&
            GamepadNavigationRouter.IsGamepadFocused(transform);
        if (gamepadFocusIndicator != null)
            gamepadFocusIndicator.SetActive(showGamepadFocus);

        if (borderImage == null)
            return;

        borderImage.color = showGamepadFocus
            ? gamepadFocusBorderColor
            : isHovered ? hoverBorderColor : normalBorderColor;
    }

    private void AutoBind()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (borderImage == null)
            borderImage = GetComponent<Image>();

        if (borderImage == null)
            borderImage = FindChildImageByName("Back", "Border", "Frame", "BackGround", "Background");

        if (borderImage != null && !hasCachedNormalBorderColor)
        {
            normalBorderColor = borderImage.color;
            hasCachedNormalBorderColor = true;
        }

        if (selectLine == null)
        {
            Transform selectLineTransform = FindDeepChild(transform, "Select_Line");
            if (selectLineTransform != null)
                selectLine = selectLineTransform.gameObject;
        }

        if (iconImage == null)
            iconImage = FindChildImageByName("Icon", "ItemIcon", "ItemImage", "Image");

        if (iconImage == borderImage)
            iconImage = FindChildImageExcept(borderImage, "Icon", "ItemIcon", "ItemImage", "Image");

        if (quantityText == null)
            quantityText = FindChildTextByName("ValueText", "CountText", "QuantityText", "Count", "Value");

        if (nameText == null)
            nameText = FindChildTextByName("Name", "ItemName", "Text", "Text (TMP)");

        if (nameText == quantityText)
            nameText = null;
    }

    private Image FindChildImageByName(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Transform child = FindDeepChild(transform, names[i]);

            if (child == null || child == transform)
                continue;

            Image image = child.GetComponent<Image>();

            if (image != null)
                return image;
        }

        Image[] images = GetComponentsInChildren<Image>(true);

        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i].transform != transform)
                return images[i];
        }

        return null;
    }


    private Image FindChildImageExcept(Image exceptImage, params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Transform child = FindDeepChild(transform, names[i]);

            if (child == null || child == transform)
                continue;

            Image image = child.GetComponent<Image>();

            if (image != null && image != exceptImage)
                return image;
        }

        Image[] images = GetComponentsInChildren<Image>(true);

        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] != null && images[i] != exceptImage && images[i].transform != transform)
                return images[i];
        }

        return null;
    }

    private TMP_Text FindChildTextByName(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Transform child = FindDeepChild(transform, names[i]);

            if (child == null)
                continue;

            TMP_Text text = child.GetComponent<TMP_Text>();

            if (text != null)
                return text;
        }

        return null;
    }

    private Transform FindDeepChild(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        if (root.name == childName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeepChild(root.GetChild(i), childName);

            if (found != null)
                return found;
        }

        return null;
    }

    private void InvokeItemClickOnce()
    {
        // Button.onClick and IPointerClickHandler may both fire for one press.
        if (lastClickHandledFrame == Time.frameCount)
            return;
        lastClickHandledFrame = Time.frameCount;
        onClick?.Invoke(this);
    }

    private void HandleButtonClick()
    {
        if (UIPanelButton.IsMenuPanelOpen)
            return;

        if (!HasItem)
            return;

        InvokeItemClickOnce();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (InteractionLocked) return;
        if (LobbyReadyDragHoverGate.BlockHover(eventData)) return;
        if (UIPanelButton.IsMenuPanelOpen)
            return;

        SetHovered(true);
        if (HasItem)
            onFocus?.Invoke(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHovered(false);
        if (HasItem)
            onExit?.Invoke(this);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (gamepadFocusIndicator != null)
            RefreshHighlight();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (gamepadFocusIndicator != null)
            RefreshHighlight(ignoreGamepadFocus: true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (InteractionLocked || UIPanelButton.IsMenuPanelOpen)
            return;

        // Empty slots still report a click so the bag can clear its selection.
        InvokeItemClickOnce();
    }
}
