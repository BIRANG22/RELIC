using System;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BattleRewardSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("UI")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Button button;
    [SerializeField] private Image back;
    [SerializeField] private GameObject select;
    [Header("Character Memory Mark")]
    [SerializeField] private GameObject markRoot;
    [SerializeField] private Image markIconImage;


    private BattleRewardData reward;
    private Sprite remnantIcon;
    private Sprite relicRewardIcon;
    private Sprite memoryRewardIcon;
    private Color remnantIconColor = Color.white;
    private Action<BattleRewardSlotUI> onClick;
    private Action<BattleRewardSlotUI> onFocus;
    private Action<BattleRewardSlotUI> onExit;
    private bool pointerDownOnSlot;
    private bool mouseHovered;
    private Color backNormalColor;
    private Color backHoverColor;
    private int validClickFrame = -1;

    public BattleRewardData Reward => reward;
    public RectTransform IconRectTransform => iconImage != null ? iconImage.rectTransform : null;
    public Color CurrentIconColor => iconImage != null ? iconImage.color : Color.white;

    private void Awake()
    {
        if (back != null)
        {
            backNormalColor = back.color;
            backHoverColor = UIHoverColor.LobbyBackHighlight;
            backHoverColor.a = backNormalColor.a;
        }

        // Prefab hierarchy: RewardSlot / Icon, Text.
        if (iconImage == null)
        {
            Transform icon = transform.Find("Icon");
            if (icon != null) iconImage = icon.GetComponent<Image>();
        }
        if (nameText == null)
        {
            Transform text = transform.Find("Text");
            if (text != null) nameText = text.GetComponent<TMP_Text>();
        }
        if (markRoot == null)
        {
            Transform foundMark = transform.Find("Mark");
            if (foundMark != null)
                markRoot = foundMark.gameObject;
        }
        if (markIconImage == null && markRoot != null)
        {
            Transform foundIcon = markRoot.transform.Find("Icon");
            if (foundIcon != null)
                markIconImage = foundIcon.GetComponent<Image>();
        }
        if (markRoot != null)
            markRoot.SetActive(false);

        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
        {
            // Discard old prefab OnClick assignments that can call reward logic on hover exit.
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(HandleClick);
        }
    }

    private void LateUpdate()
    {
        bool canHighlight = reward != null && button != null && button.IsInteractable();
        bool focused = canHighlight && GamepadNavigationRouter.IsGamepadFocused(transform);
        GameObject pointerTarget = GamepadNavigationRouter.GamepadPointerTarget;
        bool hovered = GamepadNavigationRouter.UsingGamepadPointer
            ? pointerTarget != null && pointerTarget.transform.IsChildOf(transform)
            : !GamepadNavigationRouter.UsingGamepad && mouseHovered;
        UpdateHighlight(canHighlight && (focused || hovered), focused);
    }

    private void OnDisable()
    {
        mouseHovered = false;
        UpdateHighlight(false, false);
    }

    private void UpdateHighlight(bool highlightBack, bool showSelect)
    {
        Color color = highlightBack ? backHoverColor : backNormalColor;
        if (back != null && back.color != color)
            back.color = color;
        if (select != null && select.activeSelf != showSelect)
            select.SetActive(showSelect);
    }

    public void Setup(
        BattleRewardData rewardData,
        Sprite fallbackRemnantIcon,
        Color fallbackRemnantIconColor,
        Sprite fallbackRelicRewardIcon,
        Sprite fallbackMemoryRewardIcon,
        Action<BattleRewardSlotUI> clickCallback,
        Action<BattleRewardSlotUI> focusCallback,
        Action<BattleRewardSlotUI> exitCallback)
    {
        reward = rewardData;
        remnantIcon = fallbackRemnantIcon;
        remnantIconColor = fallbackRemnantIconColor;
        relicRewardIcon = fallbackRelicRewardIcon;
        memoryRewardIcon = fallbackMemoryRewardIcon;
        onClick = clickCallback;
        onFocus = focusCallback;
        onExit = exitCallback;
        ProtectDynamicNameText();

        if (reward == null)
        {
            if (markRoot != null) markRoot.SetActive(false);
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        Refresh();
    }

    public void RefreshLocalization()
    {
        if (isActiveAndEnabled && reward != null)
            Refresh();
    }

    private void ProtectDynamicNameText()
    {
        if (nameText == null)
            return;

        if (nameText.GetComponent<LocalizationIgnore>() == null)
            nameText.gameObject.AddComponent<LocalizationIgnore>();
        if (nameText.GetComponent<LocalizationAutoBindingIgnore>() == null)
            nameText.gameObject.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText staticWriter = nameText.GetComponent<LocalizedTMPText>();
        if (staticWriter != null)
            staticWriter.enabled = false;
        DynamicLocalizedTMPText dynamicWriter = nameText.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicWriter != null)
            dynamicWriter.enabled = false;
    }

    public void SetClaimed()
    {
        gameObject.SetActive(false);
    }

    private void Refresh()
    {
        Sprite icon = reward.Icon;
        Color iconColor = Color.white;
        string displayText;

        switch (reward.Type)
        {
            case BattleRewardType.Remnant:
                icon = remnantIcon != null ? remnantIcon : reward.Icon;
                iconColor = remnantIconColor;
                displayText = $"{GameLocalization.Get("battle.reward.red_dustium", "레드 더스티움")}\n{Mathf.Max(0, reward.Amount)}";
                break;
            case BattleRewardType.Item:
                // Item icon and localized item name are populated by BattleRewardPanelUI.
                displayText = string.IsNullOrWhiteSpace(reward.Name) ? reward.RewardId : reward.Name;
                break;
            case BattleRewardType.Relic:
                icon = relicRewardIcon;
                displayText = GameLocalization.Get("battle.reward.relic_acquired", "유물 획득");
                break;
            case BattleRewardType.Skill:
                icon = memoryRewardIcon;
                displayText = GameLocalization.Get("battle.reward.skill_acquired", "기억 획득");
                break;
            default:
                displayText = reward.GetDisplayName();
                break;
        }

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.color = iconColor;
            iconImage.enabled = icon != null;
            // Reward icons represent reward categories, not the hidden skill identity.
            SkillUpgradeMarkStyle.ApplyShared(iconImage, (string)null);
        }

        if (nameText != null)
            nameText.text = displayText;

        RefreshMemoryMark();
    }

    private void RefreshMemoryMark()
    {
        if (markRoot == null)
            return;

        markRoot.SetActive(false);
        if (markIconImage != null)
            markIconImage.sprite = null;

        if (reward == null || reward.Type != BattleRewardType.Skill ||
            string.IsNullOrWhiteSpace(reward.RewardId))
            return;

        string sourceKey = reward.SourceKey ?? string.Empty;
        int ownerMarker = sourceKey.IndexOf("|BattleOwner=", StringComparison.OrdinalIgnoreCase);
        if (ownerMarker >= 0)
        {
            int start = ownerMarker + "|BattleOwner=".Length;
            int end = sourceKey.IndexOf('|', start);
            string assignedOwner = (end < 0 ? sourceKey.Substring(start) :
                sourceKey.Substring(start, end - start)).Trim();
            DataManager manager = DataManager.Instance;
            if (markIconImage != null && manager?.CharacterIconDatabase != null &&
                !string.IsNullOrEmpty(assignedOwner) &&
                !string.Equals(assignedOwner, "ALL", StringComparison.OrdinalIgnoreCase) &&
                manager.CharacterIconDatabase.TryGetMark(assignedOwner, out Sprite assignedSprite) && assignedSprite != null)
            {
                markIconImage.sprite = assignedSprite;
                markIconImage.enabled = true;
                markRoot.SetActive(true);
            }
            return;
        }

        // Battle memory rewards use a placeholder SkillId. The actual character
        // is chosen later by BattleRewardSkillPanelUI.BuildOffers(). Never show
        // the placeholder owner's mark for a random-character reward.
        if (sourceKey.StartsWith("Skill|", StringComparison.OrdinalIgnoreCase) ||
            sourceKey.IndexOf("|RestOffers=", StringComparison.OrdinalIgnoreCase) >= 0)
            return;

        DataManager data = DataManager.Instance;
        if (data?.SkillDatabase == null || data.CharacterIconDatabase == null ||
            markIconImage == null)
            return;

        string characterId = null;
        int offersIndex = sourceKey.IndexOf("|EventOffers=", StringComparison.OrdinalIgnoreCase);
        if (offersIndex >= 0)
        {
            int start = offersIndex + "|EventOffers=".Length;
            int end = sourceKey.IndexOf('|', start);
            string ids = end >= 0 ? sourceKey.Substring(start, end - start) : sourceKey.Substring(start);
            foreach (string offeredId in ids.Split(','))
            {
                SkillMasterData offered = data.SkillDatabase.Get(offeredId.Trim());
                string owner = offered?.CharacterId?.Trim();
                if (string.IsNullOrWhiteSpace(owner) ||
                    string.Equals(owner, "ALL", StringComparison.OrdinalIgnoreCase) ||
                    (characterId != null && !string.Equals(characterId, owner, StringComparison.OrdinalIgnoreCase)))
                    return;
                characterId = owner;
            }
        }
        else
        {
            SkillMasterData skill = data.SkillDatabase.Get(reward.RewardId.Trim());
            characterId = skill?.CharacterId?.Trim();
        }

        if (string.IsNullOrWhiteSpace(characterId) ||
            string.Equals(characterId, "ALL", StringComparison.OrdinalIgnoreCase) ||
            !data.CharacterIconDatabase.TryGetMark(characterId, out Sprite markSprite) ||
            markSprite == null)
            return;

        markIconImage.sprite = markSprite;
        markIconImage.enabled = true;
        markRoot.SetActive(true);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pointerDownOnSlot = eventData != null &&
            eventData.button == PointerEventData.InputButton.Left;
        validClickFrame = -1;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pointerDownOnSlot && eventData != null &&
            eventData.button == PointerEventData.InputButton.Left &&
            eventData.pointerCurrentRaycast.gameObject != null &&
            (eventData.pointerCurrentRaycast.gameObject == gameObject ||
             eventData.pointerCurrentRaycast.gameObject.transform.IsChildOf(transform)))
            validClickFrame = Time.frameCount;
        pointerDownOnSlot = false;
    }

    private void HandleClick()
    {
        if (reward == null || validClickFrame != Time.frameCount)
            return;
        validClickFrame = -1;
        onClick?.Invoke(this);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (reward == null)
            return;

        if (!GamepadNavigationRouter.Dispatching && !GamepadNavigationRouter.UsingGamepadPointer)
            mouseHovered = true;
        onFocus?.Invoke(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!GamepadNavigationRouter.Dispatching && !GamepadNavigationRouter.UsingGamepadPointer)
            mouseHovered = false;
        pointerDownOnSlot = false;
        validClickFrame = -1;
        if (reward == null)
            return;

        onExit?.Invoke(this);
    }
}
