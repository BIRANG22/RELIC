using System.Collections;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

public class RuneIconButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("UI")]
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image backImage;
    [SerializeField] private Image lineImage;
    [SerializeField] private GameObject valueObject;
    [SerializeField] private TMP_Text valueText;

    [Header("Hover Scale Effect")]
    [SerializeField] private Transform scaleTarget;
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float scaleInDuration = 0.08f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Equipped UI")]
    [SerializeField] private GameObject equippedObject;

    [Header("Locked UI")]
    [SerializeField] private GameObject lockedObject;
    [SerializeField] private TMP_Text requiredLevelText;

    [Header("Purchase Selection UI")]
    [SerializeField] private GameObject selectedObject;

    private RuneSettingPanel owner;
    private RuneData currentRuneData;

    private bool isLocked;
    private bool isEquipped;
    private bool isCommonRune;
    private bool isPurchased = true;
    private bool isPurchaseSelected;
    private int requiredLevel;

    private Vector3 originalScale = Vector3.one;
    private bool isScaleCached;
    private Coroutine hoverScaleCoroutine;
    private int shownInfoVersion = -1;
    private bool isPointerInside;
    private Color originalIconColor = Color.white;
    private bool isIconColorCached;
    private Color originalBackColor = Color.white;
    private bool isBackColorCached;
    private Color originalLineColor = Color.white;
    private bool isLineColorCached;
    private bool suppressClickOnce;

    public RuneData CurrentRuneData => currentRuneData;

    private void Awake()
    {
        ResolveEquippedUIReferences();
        ResolveLockedUIReferences();
        ResolvePurchaseSelectionUI();
        ResolveHoverVisualReferences();
        CacheOriginalScale();
        CacheOriginalIconColor();
        CacheOriginalBackColor();
        CacheOriginalLineColor();
    }

    private void OnEnable()
    {
        ResolveEquippedUIReferences();
        ResolveLockedUIReferences();
        ResolvePurchaseSelectionUI();
        ResolveHoverVisualReferences();
        CacheOriginalScale();
        CacheOriginalIconColor();
        CacheOriginalBackColor();
        CacheOriginalLineColor();
        SetBackHoverState(false);
        RefreshValueHoverState();
    }

    private void OnDisable()
    {
        if (isPointerInside)
        {
            LobbyInfoHoverState.EndRuneHover();
            isPointerInside = false;
        }

        RefreshUnlockHoverState();
        SetBackHoverState(false);
        RefreshValueHoverState();
        StopHoverScaleEffect(true);
        owner?.HideRuneTooltip();
    }

    public void Init(RuneSettingPanel panel)
    {
        owner = panel;

        if (button != null)
        {
            button.onClick.RemoveListener(Execute);
            button.onClick.AddListener(Execute);
        }
    }

    public void SetRuneData(RuneData runeData)
    {
        SetRuneData(runeData, false, 0);
    }

    public void SetRuneData(RuneData runeData, bool locked, int requiredLevel)
    {
        StopHoverScaleEffect(true);
        SetBackHoverState(false);

        currentRuneData = runeData;
        isLocked = locked;
        this.requiredLevel = requiredLevel;
        isEquipped = false;

        bool hasRune = currentRuneData != null;
        gameObject.SetActive(hasRune);

        if (!hasRune)
        {
            SetEquippedState(false);
            SetLockedState(false, 0);
            RefreshValueHoverState();
            return;
        }

        if (nameText != null)
            nameText.text = GameDataLocalization.RuneName(currentRuneData);

        if (iconImage != null)
        {
            Sprite icon = GetRuneIcon(currentRuneData);
            iconImage.enabled = icon != null;
            iconImage.sprite = icon;
        }

        SetLockedState(isLocked, this.requiredLevel);
        ApplyLineVisualState();
        RefreshPurchaseSelectionVisual();
        ApplyIconVisualState();
        RefreshValueHoverState();
    }

    public void SetEquippedState(bool equipped)
    {
        isEquipped = equipped;

        ResolveEquippedUIReferences();

        if (equippedObject != null)
            equippedObject.SetActive(equipped);

        ApplyIconVisualState();
    }

    public void SetPurchaseState(bool commonRune, bool purchased, bool selectedForPurchase)
    {
        isCommonRune = commonRune;
        isPurchased = purchased;
        isPurchaseSelected = selectedForPurchase;
        RefreshPurchaseSelectionVisual();
        RefreshUnlockHoverState();
        RefreshValueHoverState();
        ApplyIconVisualState();
        ApplyLineVisualState();
    }

    public void SetPurchaseSelected(bool selected)
    {
        isPurchaseSelected = selected;
        RefreshPurchaseSelectionVisual();
        ApplyIconVisualState();
    }


    private void ResolveHoverVisualReferences()
    {
        if (backImage == null)
        {
            Transform backTransform = transform.Find("Back") ?? FindDeepChild(transform, "Back");
            if (backTransform != null)
                backImage = backTransform.GetComponent<Image>();
        }

        if (lineImage == null)
        {
            Transform lineTransform = transform.Find("Line") ?? FindDeepChild(transform, "Line");
            if (lineTransform != null)
                lineImage = lineTransform.GetComponent<Image>();
        }

        if (valueObject == null)
        {
            Transform valueTransform = transform.Find("Value") ?? FindDeepChild(transform, "Value");
            if (valueTransform != null)
            {
                valueObject = valueTransform.gameObject;
                valueText = valueTransform.GetComponent<TMP_Text>();
                if (valueText == null)
                    valueText = valueTransform.GetComponentInChildren<TMP_Text>(true);
            }
        }
        else if (valueText == null)
        {
            valueText = valueObject.GetComponent<TMP_Text>();
            if (valueText == null)
                valueText = valueObject.GetComponentInChildren<TMP_Text>(true);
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

    private void CacheOriginalLineColor()
    {
        ResolveHoverVisualReferences();
        if (isLineColorCached || lineImage == null)
            return;

        originalLineColor = lineImage.color;
        isLineColorCached = true;
    }

    private void ApplyLineVisualState()
    {
        ResolveHoverVisualReferences();
        CacheOriginalLineColor();

        if (lineImage == null)
            return;

        bool isUnavailable = isLocked || (isCommonRune && !isPurchased);
        Color target = isUnavailable ? ParseColorOrWhite("#777777") : originalLineColor;
        Color current = lineImage.color;
        current.r = target.r;
        current.g = target.g;
        current.b = target.b;
        lineImage.color = current;
    }

    private void SetBackHoverState(bool hovered)
    {
        ResolveHoverVisualReferences();
        CacheOriginalBackColor();

        if (backImage == null)
            return;

        Color color = backImage.color;
        // 전용 파편은 해금된 경우에만, 공용 파편은 구매한 경우에만 Back 호버 색상을 사용합니다.
        // 잠금/미구매 상태에서도 스케일 호버는 별도로 정상 동작합니다.
        bool canChangeBackColor = hovered && !isLocked && (!isCommonRune || isPurchased);
        Color target = canChangeBackColor ? (Color)UIHoverColor.LobbyBackHighlight : originalBackColor;
        color.r = target.r;
        color.g = target.g;
        color.b = target.b;
        backImage.color = color;
    }

    private void RefreshValueHoverState()
    {
        ResolveHoverVisualReferences();

        if (valueObject == null)
            return;

        bool canShowPrice = isCommonRune && !isPurchased && currentRuneData != null;

        // Value는 공용 파편의 미구매 가격 표시 전용입니다.
        // 프리팹에 남아 있는 LocalizedTMPText / LocalizeStringEvent가 예전 문구(예: "장착 중")를
        // 다시 덮어쓰지 못하도록 이 TMP는 런타임 가격 텍스트가 직접 소유합니다.
        EnsureValueTextRuntimeOwnership();

        if (valueText != null)
            valueText.text = canShowPrice
                ? Mathf.Max(0, currentRuneData.BlueDustiumCost).ToString()
                : string.Empty;

        valueObject.SetActive(isPointerInside && canShowPrice);
    }

    private void EnsureValueTextRuntimeOwnership()
    {
        if (valueText == null)
            return;

        GameObject target = valueText.gameObject;

        if (target.GetComponent<LocalizationIgnore>() == null)
            target.AddComponent<LocalizationIgnore>();

        LocalizedTMPText localizedTmp = target.GetComponent<LocalizedTMPText>();
        if (localizedTmp != null)
            localizedTmp.enabled = false;

        LocalizeStringEvent legacyLocalizer = target.GetComponent<LocalizeStringEvent>();
        if (legacyLocalizer != null)
            legacyLocalizer.enabled = false;
    }

    private void ResolveEquippedUIReferences()
    {
        if (equippedObject != null)
            return;

        Transform installationTransform = transform.Find("Installation");
        if (installationTransform == null)
            installationTransform = FindDeepChild(transform, "Installation");

        if (installationTransform != null)
            equippedObject = installationTransform.gameObject;
    }

    private void ResolvePurchaseSelectionUI()
    {
        if (selectedObject != null)
            return;

        Transform selectedTransform = transform.Find("Selected");
        if (selectedTransform == null)
            selectedTransform = FindDeepChild(transform, "Selected");

        if (selectedTransform != null)
            selectedObject = selectedTransform.gameObject;
    }

    private void RefreshPurchaseSelectionVisual()
    {
        ResolvePurchaseSelectionUI();

        if (selectedObject != null)
            selectedObject.SetActive(isCommonRune && !isPurchased && isPurchaseSelected);
    }

    private void ResolveLockedUIReferences()
    {
        if (lockedObject == null)
        {
            Transform unlockTransform = transform.Find("unlock");
            if (unlockTransform == null)
                unlockTransform = FindDeepChild(transform, "unlock");

            if (unlockTransform != null)
                lockedObject = unlockTransform.gameObject;
        }

        if (requiredLevelText == null && lockedObject != null)
            requiredLevelText = lockedObject.GetComponentInChildren<TMP_Text>(true);
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null)
            return null;

        foreach (Transform child in parent)
        {
            if (string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindDeepChild(child, targetName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private void SetLockedState(bool locked, int level)
    {
        ResolveLockedUIReferences();

        if (requiredLevelText != null)
        {
            requiredLevelText.gameObject.SetActive(locked);
            requiredLevelText.text = locked ? "LV. " + level : "";
        }

        if (button != null)
            button.interactable = currentRuneData != null;

        RefreshUnlockHoverState();
        ApplyLineVisualState();
    }

    private void RefreshUnlockHoverState()
    {
        ResolveLockedUIReferences();

        if (lockedObject == null)
            return;

        // 공용룬 구매 UI에서는 unlock 오브젝트를 사용하지 않습니다.
        // 전용룬의 레벨 잠금 표시만 기존 방식으로 유지합니다.
        if (isCommonRune)
        {
            lockedObject.SetActive(false);
            return;
        }

        lockedObject.SetActive(isLocked);
    }

    private void ApplyIconVisualState()
    {
        if (iconImage == null)
            return;

        if (isLocked)
        {
            Color lockedColor = iconImage.color;
            lockedColor.r = 0.35f;
            lockedColor.g = 0.35f;
            lockedColor.b = 0.35f;
            iconImage.color = lockedColor;
            return;
        }

        if (isCommonRune && !isPurchased)
        {
            // 구매 대상으로 선택되어도 아이콘 밝기는 바꾸지 않습니다.
            Color baseColor = GetRuneDisplayColor(currentRuneData);
            baseColor.r *= 0.35f;
            baseColor.g *= 0.35f;
            baseColor.b *= 0.35f;
            iconImage.color = baseColor;
            return;
        }

        iconImage.color = GetRuneDisplayColor(currentRuneData);
    }

    public void Execute()
    {
        if (suppressClickOnce)
        {
            suppressClickOnce = false;
            return;
        }

        if (owner == null)
        {
            Debug.LogWarning("[RuneIconButton] owner is null.");
            return;
        }

        if (currentRuneData == null)
            return;

        owner.ShowRuneInfo(currentRuneData);
        owner.TrySelectRuneIcon(currentRuneData, isLocked, requiredLevel);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isPointerInside)
        {
            LobbyInfoHoverState.BeginRuneHover();
            isPointerInside = true;
        }
        RefreshUnlockHoverState();
        SetBackHoverState(true);
        ShowCurrentRuneInfo();
        owner?.ShowRuneTooltip(currentRuneData, transform as RectTransform);
        shownInfoVersion = LobbyInfoHoverState.CurrentVersion;
        StartHoverScaleEffect();

        // 호버 과정의 다른 UI 갱신이 끝난 뒤 마지막으로 가격을 확정합니다.
        RefreshValueHoverState();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (isPointerInside)
        {
            LobbyInfoHoverState.EndRuneHover();
            isPointerInside = false;
        }
        RefreshUnlockHoverState();
        SetBackHoverState(false);
        RefreshValueHoverState();
        StopHoverScaleEffect(true);
        owner?.HideRuneTooltip();

        // 프리뷰에서는 호버가 끝나면 기본 안내 정보로 돌아갑니다.
        // 룬 세팅에서는 마지막으로 확인한 정보를 유지합니다.
        if (owner != null && owner.ShouldClearInfoOnHoverExit && shownInfoVersion >= 0)
            owner.ClearRuneInfoFromHover(shownInfoVersion);

        shownInfoVersion = -1;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner == null || currentRuneData == null)
            return;

        if (owner.TryBeginRuneDrag(currentRuneData, null, iconImage, eventData))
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

    public void OnSelect(BaseEventData eventData)
    {
        ShowCurrentRuneInfo();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        owner?.HandleRuneIconDeselected(this);
    }

    private void ShowCurrentRuneInfo()
    {
        if (owner == null || currentRuneData == null)
            return;

        owner.ShowRuneInfo(currentRuneData);
    }

    private void CacheOriginalScale()
    {
        if (scaleTarget == null)
            scaleTarget = transform;

        if (scaleTarget == null)
            return;

        if (isScaleCached)
            return;

        originalScale = scaleTarget.localScale;
        isScaleCached = true;
    }

    private void StartHoverScaleEffect()
    {
        if (!isActiveAndEnabled)
            return;

        if (currentRuneData == null)
            return;

        CacheOriginalScale();

        if (scaleTarget == null)
            return;

        StopHoverScaleEffect(false);
        hoverScaleCoroutine = StartCoroutine(HoverScaleRoutine());
    }

    private void StopHoverScaleEffect(bool resetScale)
    {
        if (hoverScaleCoroutine != null)
        {
            StopCoroutine(hoverScaleCoroutine);
            hoverScaleCoroutine = null;
        }

        if (resetScale && scaleTarget != null && isScaleCached)
            scaleTarget.localScale = originalScale;
    }

    private IEnumerator HoverScaleRoutine()
    {
        float safeScaleInDuration = Mathf.Max(0.01f, scaleInDuration);
        float elapsed = 0f;

        Vector3 startScale = scaleTarget.localScale;
        Vector3 firstTargetScale = originalScale * hoverScale;

        while (elapsed < safeScaleInDuration)
        {
            elapsed += GetDeltaTime();
            float t = Mathf.Clamp01(elapsed / safeScaleInDuration);
            t = Mathf.SmoothStep(0f, 1f, t);

            scaleTarget.localScale = Vector3.LerpUnclamped(startScale, firstTargetScale, t);
            yield return null;
        }

        scaleTarget.localScale = firstTargetScale;
        hoverScaleCoroutine = null;
    }

    private float GetDeltaTime()
    {
        return useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
    }

    private Color GetRuneDisplayColor(RuneData runeData)
    {
        CacheOriginalIconColor();
        return originalIconColor;
    }

    private void CacheOriginalIconColor()
    {
        if (isIconColorCached || iconImage == null)
            return;

        originalIconColor = iconImage.color;
        isIconColorCached = true;
    }

    private bool IsRuneNumberInRange(string runeId, int min, int max)
    {
        int runeNumber = GetTrailingNumber(runeId);
        return runeNumber >= min && runeNumber <= max;
    }

    private int GetTrailingNumber(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return -1;

        int end = value.Length - 1;

        while (end >= 0 && char.IsWhiteSpace(value[end]))
            end--;

        if (end < 0 || !char.IsDigit(value[end]))
            return -1;

        int start = end;

        while (start >= 0 && char.IsDigit(value[start]))
            start--;

        string numberText = value.Substring(start + 1, end - start);

        if (int.TryParse(numberText, out int number))
            return number;

        return -1;
    }

    private Color ParseColorOrWhite(string hex)
    {
        if (ColorUtility.TryParseHtmlString(hex, out Color color))
            return color;

        return Color.white;
    }

    private Sprite GetRuneIcon(RuneData runeData)
    {
        if (runeData == null)
        {
            Debug.LogWarning("[RuneIconButton] RuneData is null.");
            return null;
        }

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("[RuneIconButton] DataManager is null.");
            return null;
        }

        if (DataManager.Instance.RuneIconDatabase == null)
        {
            Debug.LogWarning("[RuneIconButton] RuneIconDatabase is null.");
            return null;
        }

        if (DataManager.Instance.RuneIconDatabase.TryGetIcon(runeData.RuneId, out var icon))
            return icon;

        Debug.LogWarning($"[RuneIconButton] Icon Missing: {runeData.RuneId}");
        return null;
    }
}
