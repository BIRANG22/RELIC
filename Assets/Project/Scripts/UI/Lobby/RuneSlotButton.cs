using System.Collections;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Serialization;

public class RuneSlotButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [Header("UI")]
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image borderImage;
    [Tooltip("RuneSlotButton 루트 Image입니다. 룬 장착 여부와 관계없이 원래 색상을 유지합니다.")]
    [SerializeField] private Image rootImage;
    [Tooltip("호버 시 색상이 변경되는 Back 이미지입니다. 비어 있으면 자식 이름 'Back'으로 자동 연결합니다.")]
    [SerializeField] private Image backImage;

    [Tooltip("잠긴 슬롯에 표시할 unlock 텍스트 오브젝트입니다. 비어 있으면 자식 이름 'unlock'으로 자동으로 찾습니다.")]
    [SerializeField] private GameObject unlockObject;
    [Tooltip("잠긴 슬롯에 표시할 lock_back 오브젝트입니다. 비어 있으면 자식 이름 'lock_back'으로 자동으로 찾습니다.")]
    [SerializeField] private GameObject lockBackObject;

    [Header("Rune Slot Lock Visual")]
    [Tooltip("슬롯의 Line 이미지입니다. 비어 있으면 자식 이름 'Line'으로 자동으로 찾습니다.")]
    [SerializeField] private Image lineImage;
    [Tooltip("잠긴 슬롯의 Line 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color lockedLineColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    [Tooltip("잠기지 않은 슬롯에 룬이 장착되어 있을 때 Line 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color equippedLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("잠기지 않은 빈 슬롯의 Line 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [FormerlySerializedAs("unlockedLineColor")]
    [SerializeField] private Color unequippedLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);

    [Header("Hover Color")]
    [Tooltip("마우스를 올렸을 때 Back 색입니다. 잠긴 슬롯에는 적용되지 않습니다.")]
    [SerializeField] private Color hoverBackColor = UIHoverColor.LobbyBackHighlight;

    [Header("Border Color")]
    [SerializeField] private string equippedBorderColorHex = "#4E66DF";

    private RuneSettingPanel owner;
    private int slotIndex;
    private RuneData equippedRune;
    private bool isLocked;

    private Color normalBorderColor = Color.white;
    private Color rootImageOriginalColor = Color.black;
    private bool isRootImageColorCached;
    private bool isNormalBorderColorCached;
    private int shownInfoVersion = -1;
    private bool isPointerInside;
    private Color originalBackColor = Color.white;
    private bool isBackColorCached;
    private bool suppressClickOnce;

    public int SlotIndex => slotIndex;
    public RuneData EquippedRune => equippedRune;
    public bool IsLocked => isLocked;

    private void Awake()
    {
        ResolveUnlockObject();
        ResolveLineImage();
        ResolveHoverVisualReferences();
        CacheOriginalBackColor();
        CacheRootImage();
        CacheBorderImage();
        CacheNormalBorderColor();
        ApplyLockVisualState();
        ApplyBorderVisualState();
        ApplyRootImageVisualState();
    }

    private void OnEnable()
    {
        ResolveUnlockObject();
        ResolveLineImage();
        ResolveHoverVisualReferences();
        CacheOriginalBackColor();
        SetBackHoverState(false);
        CacheRootImage();
        CacheBorderImage();
        CacheNormalBorderColor();
        ApplyLockVisualState();
        ApplyBorderVisualState();
        ApplyRootImageVisualState();
    }

    private void OnDisable()
    {
        SetBackHoverState(false);

        if (isPointerInside)
        {
            LobbyInfoHoverState.EndRuneHover();
            isPointerInside = false;
        }

        owner?.HideRuneTooltip(transform as RectTransform);
    }

    public void Init(RuneSettingPanel panel, int index)
    {
        owner = panel;
        slotIndex = index;

        ResolveUnlockObject();
        ResolveLineImage();
        ResolveHoverVisualReferences();
        CacheOriginalBackColor();
        SetBackHoverState(false);
        CacheRootImage();
        CacheBorderImage();
        CacheNormalBorderColor();
        ApplyLockVisualState();
        ApplyBorderVisualState();
        ApplyRootImageVisualState();

        if (button != null)
        {
            button.onClick.RemoveListener(Execute);
            button.onClick.AddListener(Execute);
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetBackHoverState(true);

        if (!isPointerInside)
        {
            LobbyInfoHoverState.BeginRuneHover();
            isPointerInside = true;
        }

        if (owner != null)
        {
            owner.ShowRuneSlotInfo(slotIndex, equippedRune, isLocked);
            owner.ShowRuneTooltip(equippedRune, transform as RectTransform);
            shownInfoVersion = LobbyInfoHoverState.CurrentVersion;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetBackHoverState(false);

        if (isPointerInside)
        {
            LobbyInfoHoverState.EndRuneHover();
            isPointerInside = false;
        }

        // 프리뷰에서는 기본 안내 정보로 돌아가고,
        // 룬 세팅에서는 마지막으로 확인한 정보를 유지합니다.
        owner?.HideRuneTooltip(transform as RectTransform);

        if (owner != null && owner.ShouldClearInfoOnHoverExit && shownInfoVersion >= 0)
            owner.ClearRuneInfoFromHover(shownInfoVersion);

        shownInfoVersion = -1;
    }

    public void Execute()
    {
        if (suppressClickOnce)
        {
            suppressClickOnce = false;
            return;
        }

        if (owner == null)
            return;

        owner.HandleRuneSlotClick(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner == null || equippedRune == null || isLocked)
            return;

        if (owner.TryBeginRuneDrag(equippedRune, this, iconImage, eventData))
            suppressClickOnce = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        owner?.UpdateRuneDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        owner?.EndRuneDrag(eventData);
        StartCoroutine(ClearDragClickSuppressionNextFrame());
    }

    private IEnumerator ClearDragClickSuppressionNextFrame()
    {
        yield return null;
        suppressClickOnce = false;
    }

    public void OnDrop(PointerEventData eventData)
    {
        owner?.DropDraggedRuneOnSlot(this);
    }

    public void SetRune(RuneData runeData)
    {
        equippedRune = runeData;
        owner?.RefreshRuneTooltip(transform as RectTransform, runeData, isPointerInside);

        if (nameText != null)
            nameText.text = equippedRune != null ? GameDataLocalization.RuneName(equippedRune) : "";

        if (iconImage != null)
        {
            Sprite icon = GetRuneIcon(equippedRune);

            iconImage.enabled = icon != null && !(owner != null && owner.IsLockedPreview);
            iconImage.sprite = icon;
            iconImage.color = GetRuneDisplayColor(equippedRune);
        }

        ApplyBorderVisualState();
        ApplyRootImageVisualState();
        ApplyLineColorState();
    }

    public void SetLocked(bool locked, int requiredLevel = 0)
    {
        isLocked = locked;

        ResolveUnlockObject();
        if (requiredLevel > 1 && unlockObject != null && unlockObject.TryGetComponent(out TMP_Text label))
            label.text = $"LV.{requiredLevel}";
        ResolveLineImage();
        ApplyLockVisualState();
        SetBackHoverState(isPointerInside);

        // 잠긴 슬롯도 클릭을 받아 SettingWarningUI를 표시해야 하므로 버튼은 비활성화하지 않습니다.
        if (button != null)
            button.interactable = true;

        ApplyBorderVisualState();
        ApplyRootImageVisualState();
    }

    private void ResolveHoverVisualReferences()
    {
        if (backImage == null)
        {
            Transform backTransform = FindDeepChild(transform, "Back");
            if (backTransform != null)
                backImage = backTransform.GetComponent<Image>();
        }

    }

    private void CacheOriginalBackColor()
    {
        ResolveHoverVisualReferences();

        if (isBackColorCached || backImage == null)
            return;

        originalBackColor = backImage.color;
        isBackColorCached = true;
    }

    private void SetBackHoverState(bool hovered)
    {
        ResolveHoverVisualReferences();
        CacheOriginalBackColor();

        if (backImage == null)
            return;

        Color target = originalBackColor;
        // 잠긴 슬롯은 호버 시 스케일만 반응하고 Back 색상은 변경하지 않습니다.
        if (hovered && !isLocked)
            target = hoverBackColor;

        Color color = backImage.color;
        color.r = target.r;
        color.g = target.g;
        color.b = target.b;
        backImage.color = color;
    }

    private void ResolveUnlockObject()
    {
        if (unlockObject == null)
        {
            Transform unlockTransform = FindDeepChild(transform, "unlock");
            if (unlockTransform != null)
                unlockObject = unlockTransform.gameObject;
        }
        if (lockBackObject == null)
        {
            Transform lockBackTransform = FindDeepChild(transform, "lock_back");
            if (lockBackTransform != null)
            {
                lockBackObject = lockBackTransform.gameObject;

                // lock_back이 클릭을 가로막지 않도록 Raycast를 끕니다. (잠긴 슬롯도 클릭 시 경고를 표시해야 함)
                Graphic[] lockBackGraphics = lockBackObject.GetComponentsInChildren<Graphic>(true);
                for (int i = 0; i < lockBackGraphics.Length; i++)
                {
                    if (lockBackGraphics[i] != null)
                        lockBackGraphics[i].raycastTarget = false;
                }
            }
        }


        DisableUnlockRaycastBlocking();
    }

    private void DisableUnlockRaycastBlocking()
    {
        if (unlockObject == null)
            return;

        Graphic[] graphics = unlockObject.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].raycastTarget = false;
        }

        CanvasGroup[] canvasGroups = unlockObject.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < canvasGroups.Length; i++)
        {
            if (canvasGroups[i] != null)
                canvasGroups[i].blocksRaycasts = false;
        }
    }


    private void ResolveLineImage()
    {
        if (lineImage != null)
            return;

        Transform lineTransform = FindDeepChild(transform, "Line");
        if (lineTransform != null)
            lineImage = lineTransform.GetComponent<Image>();
    }

    private void ApplyLockVisualState()
    {
        bool unknown = isLocked && owner != null && owner.IsLockedPreview;
        var marker = FindDeepChild(transform, "Unknown");
        if (marker != null)
        {
            marker.gameObject.SetActive(unknown);
            if (unknown && marker.TryGetComponent(out Image unknownImage))
            {
                unknownImage.enabled = true;
                unknownImage.raycastTarget = false;
            }
        }
        if (unlockObject != null)
            unlockObject.SetActive(isLocked && !unknown);
        if (lockBackObject != null)
            lockBackObject.SetActive(isLocked && !unknown);

        ApplyLineColorState();
    }

    /// <summary>
    /// Line 색: 잠김 > 장착 중 > 미장착 순서로 결정합니다. 알파는 유지합니다.
    /// </summary>
    private void ApplyLineColorState()
    {
        ResolveLineImage();

        if (lineImage == null)
            return;

        Color rgb = isLocked
            ? lockedLineColor
            : (equippedRune != null ? equippedLineColor : unequippedLineColor);
        Color color = lineImage.color;
        color.r = rgb.r;
        color.g = rgb.g;
        color.b = rgb.b;
        lineImage.color = color;
    }

    private void CacheRootImage()
    {
        if (rootImage == null)
            rootImage = GetComponent<Image>();

        if (rootImage == null || isRootImageColorCached)
            return;

        rootImageOriginalColor = rootImage.color;
        isRootImageColorCached = true;
    }

    private void ApplyRootImageVisualState()
    {
        CacheRootImage();

        if (rootImage == null)
            return;

        // 룬 장착/해제 시에도 RuneSlotButton 자체의 배경색은 변경하지 않습니다.
        rootImage.color = rootImageOriginalColor;

        // Button Color Tint가 Target Graphic에 흰색을 덮어쓰지 않도록
        // 루트 Image가 Target Graphic인 경우 모든 상태의 Tint를 흰색으로 고정합니다.
        // 실제 표시색은 rootImage.color(#000000 등)가 그대로 유지됩니다.
        if (button != null && button.targetGraphic == rootImage)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            button.colors = colors;

            rootImage.CrossFadeColor(Color.white, 0f, true, true);
        }
    }

    private void CacheBorderImage()
    {
        if (borderImage != null)
            return;

        Transform borderTransform = FindDeepChild(transform, "Border");

        if (borderTransform == null)
            borderTransform = FindDeepChild(transform, "Frame");

        if (borderTransform == null)
            borderTransform = FindDeepChild(transform, "Outline");

        if (borderTransform != null)
            borderImage = borderTransform.GetComponent<Image>();

    }

    private void CacheNormalBorderColor()
    {
        if (borderImage == null)
            return;

        if (isNormalBorderColorCached)
            return;

        normalBorderColor = borderImage.color;
        isNormalBorderColorCached = true;
    }

    private void ApplyBorderVisualState()
    {
        if (borderImage == null)
            return;

        CacheNormalBorderColor();

        if (equippedRune != null)
        {
            borderImage.color = GetEquippedBorderColor();
            return;
        }

        borderImage.color = normalBorderColor;
    }

    private Color GetEquippedBorderColor()
    {
        if (ColorUtility.TryParseHtmlString(equippedBorderColorHex, out Color color))
            return color;

        if (ColorUtility.TryParseHtmlString("#4E66DF", out color))
            return color;

        return normalBorderColor;
    }

    private Color GetRuneDisplayColor(RuneData runeData)
    {
        // 룬을 장착 슬롯에 표시할 때도 아이콘 스프라이트의 원본 색상을 유지합니다.
        // 장착 여부는 테두리와 별도 장착 표시로만 구분합니다.
        return Color.white;
    }

    private Transform FindDeepChild(Transform parent, string childName)
    {
        if (parent == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child == null)
                continue;

            if (child.name == childName)
                return child;

            Transform result = FindDeepChild(child, childName);

            if (result != null)
                return result;
        }

        return null;
    }

    private Sprite GetRuneIcon(RuneData runeData)
    {
        if (runeData == null)
            return null;

        if (DataManager.Instance == null)
            return null;

        if (DataManager.Instance.RuneIconDatabase == null)
            return null;

        if (DataManager.Instance.RuneIconDatabase.TryGetIcon(runeData.RuneId, out var icon))
            return icon;

        return null;
    }
}
