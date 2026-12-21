using System.Collections;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SkillIconButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("UI")]
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text lockText;
    [SerializeField] private GameObject lockObject;
    [Tooltip("기억 버튼의 Line 이미지입니다. 비어 있으면 자식 이름 'Line'으로 자동으로 찾습니다.")]
    [SerializeField] private Image lineImage;
    [Tooltip("현재 선택된 기억에 표시할 SelectLine 오브젝트입니다. 비어 있으면 자식 이름 SelectLine으로 자동으로 찾습니다.")]
    [SerializeField] private GameObject selectLine;
    [Tooltip("마우스 오버 상태를 표시할 Back 이미지입니다. 비어 있으면 자식 이름 'Back'으로 자동으로 찾습니다.")]
    [SerializeField] private Image buttonImage;

    [Header("Colors")]
    [Tooltip("잠긴 기억의 아이콘 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color lockedIconColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    [Tooltip("잠긴 기억의 Line 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color lockedLineColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    [Tooltip("해제된 기억의 Line 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color defaultLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    [Tooltip("마우스를 올렸을 때 Back 색입니다. 잠긴 기억에는 적용되지 않습니다.")]
    [SerializeField] private Color hoverBackColor = UIHoverColor.LobbyBackHighlight;

    private Color originalIconColor = Color.white;
    private Color originalButtonColor = Color.white;
    private bool visualColorsCached;
    private bool isEquippedSelected;
    private bool isPointerInside;


    [Header("Hover Scale Effect")]
    [SerializeField] private Transform scaleTarget;
    [SerializeField] private float hoverScale = 1.1f;
    [SerializeField] private float scaleInDuration = 0.08f;
    [SerializeField] private bool useUnscaledTime = true;

    private SkillSettingPanel owner;
    private SkillMasterData currentSkillData;
    private int directSlotIndex = -1;

    private bool isLocked;
    private int requiredLevel;

    private Vector3 originalScale = Vector3.one;
    private bool isScaleCached;
    private Coroutine hoverScaleCoroutine;

    public SkillMasterData CurrentSkillData => currentSkillData;
    public bool IsPointerInside => isPointerInside;

    private void Awake()
    {
        EnsureUiReferences();
        CacheOriginalScale();
        ResolveLineImage();
        ResolveSelectLine();
        CacheVisualColors();
    }

    private void OnEnable()
    {
        EnsureUiReferences();
        CacheOriginalScale();
        ResolveLineImage();
        ResolveSelectLine();
        CacheVisualColors();
        ApplyLineVisualState();
        SetHoverSelected(false);
    }

    private void OnDisable()
    {
        StopHoverScaleEffect(true);
        SetHoverSelected(false);

        if (owner != null)
            owner.HideSkillTooltip(this);
    }

    public void Init(SkillSettingPanel panel)
    {
        Init(panel, -1);
    }

    public void Init(SkillSettingPanel panel, int slotIndex)
    {
        EnsureUiReferences();
        owner = panel;
        directSlotIndex = slotIndex;

        if (button != null)
        {
            button.onClick.RemoveListener(Execute);
            button.onClick.AddListener(Execute);
        }
    }

    public void SetSkillData(
        SkillMasterData skillData,
        bool locked,
        int requiredLv
    )
    {
        EnsureUiReferences();
        // 데이터 갱신 중에는 현재 스케일을 강제로 1.0으로 되돌리지 않습니다.
        // 선택된 스킬은 갱신이 들어와도 1.1 배율을 그대로 유지해야 합니다.
        StopHoverScaleEffect(false);

        currentSkillData = skillData;
        bool lockedPreview = skillData != null && owner != null && owner.IsLockedPreview;
        isLocked = locked || lockedPreview;
        requiredLevel = requiredLv;

        bool hasSkill = currentSkillData != null;

        // 새 CharacterSettingPanel에서는 버튼 0/1이 고정 UI이므로
        // 데이터가 없더라도 버튼 오브젝트 자체를 비활성화하지 않습니다.
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (!hasSkill)
        {
            if (nameText != null)
                nameText.text = string.Empty;

            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
                SetRgbPreserveAlpha(iconImage, originalIconColor);
            }

            if (lockObject != null)
                lockObject.SetActive(false);

            if (lockText != null)
                lockText.text = string.Empty;

            ApplyLineVisualState();
            SetEquippedSelected(false);
            return;
        }

        if (nameText != null)
            nameText.text = GameDataLocalization.SkillName(currentSkillData);

        if (iconImage != null)
        {
            Sprite icon = SkillIconUtility.GetSkillIcon(currentSkillData.SkillId);

            iconImage.enabled = icon != null;
            iconImage.sprite = icon;
            if (icon != null && !iconImage.gameObject.activeSelf)
                iconImage.gameObject.SetActive(true);

            // 알파값은 변경하지 않고 RGB만 잠금 색으로 바꿉니다.
            if (isLocked)
            {
                SetRgbPreserveAlpha(iconImage, lockedIconColor);
            }
            else
            {
                SetRgbPreserveAlpha(iconImage, originalIconColor);
                SkillUpgradeMarkStyle.ApplyShared(iconImage, currentSkillData.SkillId);
            }
        }

        if (lockedPreview)
            EnsurePreviewLock();
        if (lockObject != null)
            lockObject.SetActive(isLocked);
        if (lockText != null)
            lockText.gameObject.SetActive(isLocked && !lockedPreview);

        if (lockText != null)
            lockText.text = isLocked && !lockedPreview
                ? $"LV.{requiredLevel}"
                : "";

        ApplyLineVisualState();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerInside = true;
        SetHoverSelected(true);
        StartHoverScaleEffect();

        if (owner != null && currentSkillData != null)
            owner.ShowSkillTooltip(this, currentSkillData);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        CacheOriginalScale();
        if (scaleTarget != null && isScaleCached)
        {
            Vector3 targetScale = isEquippedSelected
                ? originalScale * hoverScale
                : originalScale;
            StartScaleTransition(targetScale);
        }

        SetHoverSelected(false);

        if (owner != null)
            owner.HideSkillTooltip(this);
    }

    public void Execute()
    {
        if (owner == null)
            return;

        if (currentSkillData == null)
            return;

        if (isLocked)
        {
            owner.ShowWarning(
                SettingWarningUI.GetSkillMemoryUnlockLevelMessage(requiredLevel));
            return;
        }

        if (directSlotIndex >= 0)
            owner.SelectSkillDirect(directSlotIndex, currentSkillData);
        else
            owner.SelectSkill(currentSkillData);
    }



    public void SetEquippedSelected(bool selected)
    {
        EnsureUiReferences();
        CacheOriginalScale();
        ResolveSelectLine();

        isEquippedSelected = selected;

        // SelectLine은 현재 선택된 스킬을 나타냅니다.
        if (selectLine != null)
            selectLine.SetActive(selected);

        // 선택된 스킬은 마우스가 빠져도 1.1 배율을 유지합니다.
        if (scaleTarget != null && isScaleCached && isActiveAndEnabled)
        {
            Vector3 targetScale = (selected || isPointerInside)
                ? originalScale * hoverScale
                : originalScale;
            StartScaleTransition(targetScale);
        }
    }

    private void SetHoverSelected(bool hovered)
    {
        EnsureUiReferences();
        CacheVisualColors();

        // Back은 마우스 오버 상태만 표시합니다. 잠긴 기억은 색상을 바꾸지 않습니다.
        // 알파값은 그대로 유지합니다.
        if (buttonImage != null)
        {
            Color target = (hovered && !isLocked)
                ? hoverBackColor
                : originalButtonColor;
            SetRgbPreserveAlpha(buttonImage, target);
        }
    }

    private void ResolveSelectLine()
    {
        if (selectLine != null)
            return;

        Transform selectedTransform = transform.Find("SelectLine");
        if (selectedTransform == null)
            selectedTransform = FindChildByName(transform, "SelectLine");

        if (selectedTransform != null)
            selectLine = selectedTransform.gameObject;
    }

    private void ResolveLineImage()
    {
        if (lineImage != null)
            return;

        Transform lineTransform = transform.Find("Line");
        if (lineTransform == null)
            lineTransform = FindChildByName(transform, "Line");

        if (lineTransform != null)
            lineImage = lineTransform.GetComponent<Image>();
    }

    internal Color LockedLineColor => lockedLineColor;

    private void ApplyLineVisualState()
    {
        ResolveLineImage();

        if (lineImage == null)
            return;

        Color rgb = isLocked || (owner != null && owner.IsLockedPreview) ? LockedLineColor : defaultLineColor;
        SetRgbPreserveAlpha(lineImage, rgb);
    }


    private static void SetRgbPreserveAlpha(Image image, Color rgbSource)
    {
        if (image == null)
            return;

        Color color = image.color;
        color.r = rgbSource.r;
        color.g = rgbSource.g;
        color.b = rgbSource.b;
        image.color = color;
    }

    private void EnsureUiReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
            button.transition = Selectable.Transition.None;

        // 호버 상태 색상은 SkillIconButton 본체가 아니라 자식 Back 이미지에 적용합니다.
        Transform backTransform = transform.Find("Back");
        if (backTransform == null)
            backTransform = FindChildByName(transform, "Back");

        if (backTransform != null)
            buttonImage = backTransform.GetComponent<Image>();
        else if (buttonImage == null)
            buttonImage = GetComponent<Image>();

        Transform iconTransform = transform.Find("IconImg");
        if (iconTransform == null)
            iconTransform = FindChildByName(transform, "IconImg");
        if (iconTransform != null)
        {
            Image currentIcon = iconTransform.GetComponent<Image>();
            if (currentIcon != null && iconImage != currentIcon)
            {
                iconImage = currentIcon;
                visualColorsCached = false;
            }
        }

        if (lockObject == null)
        {
            // 잠금 표시 그룹(lock: lock_back / lock_icon / unlock)을 우선 사용하고,
            // 없으면 예전 구조처럼 unlock 텍스트만 켜고 끕니다.
            Transform lockTransform = transform.Find("lock");
            if (lockTransform == null)
                lockTransform = FindChildByName(transform, "lock");
            if (lockTransform == null)
                lockTransform = transform.Find("unlock");
            if (lockTransform == null)
                lockTransform = FindChildByName(transform, "unlock");

            if (lockTransform != null)
                lockObject = lockTransform.gameObject;
        }

        if (lockText == null && lockObject != null)
        {
            // LV 텍스트는 lock 그룹 안의 unlock 텍스트에 표시합니다.
            Transform unlockTransform = lockObject.name == "unlock"
                ? lockObject.transform
                : FindChildByName(lockObject.transform, "unlock");

            if (unlockTransform != null)
                lockText = unlockTransform.GetComponent<TMP_Text>();
        }

        DisableLockRaycastBlocking();
    }

    private void EnsurePreviewLock()
    {
        if (lockObject != null || transform.parent == null)
            return;

        // Always-available candidates have no authored level lock.
        foreach (Transform sibling in transform.parent)
        {
            Transform template = sibling.Find("lock");
            if (template == null || template.Find("lock_back") == null)
                continue;

            lockObject = Instantiate(template.gameObject, transform, false);
            lockObject.name = "lock";
            if (lineImage != null && lineImage.transform.parent == transform)
                lockObject.transform.SetSiblingIndex(lineImage.transform.GetSiblingIndex() + 1);
            lockText = lockObject.GetComponentInChildren<TMP_Text>(true);
            DisableLockRaycastBlocking();
            break;
        }
    }

    private void DisableLockRaycastBlocking()
    {
        if (lockObject == null)
            return;

        Graphic[] graphics = lockObject.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                graphics[i].raycastTarget = false;
        }

        CanvasGroup[] canvasGroups = lockObject.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < canvasGroups.Length; i++)
        {
            if (canvasGroups[i] != null)
                canvasGroups[i].blocksRaycasts = false;
        }
    }

    private void CacheVisualColors()
    {
        if (visualColorsCached)
            return;

        EnsureUiReferences();

        if (iconImage != null)
            originalIconColor = iconImage.color;

        if (buttonImage != null)
            originalButtonColor = buttonImage.color;

        visualColorsCached = true;
    }

    private static Transform FindChildByName(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        foreach (Transform child in root)
        {
            if (child.name == childName)
                return child;

            Transform nested = FindChildByName(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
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
        if (!isActiveAndEnabled || currentSkillData == null)
            return;

        CacheOriginalScale();
        if (scaleTarget == null)
            return;

        StartScaleTransition(originalScale * hoverScale);
    }

    private void StartScaleTransition(Vector3 targetScale)
    {
        if (!isActiveAndEnabled || scaleTarget == null)
            return;

        StopHoverScaleEffect(false);
        hoverScaleCoroutine = StartCoroutine(ScaleTransitionRoutine(targetScale));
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

    private IEnumerator ScaleTransitionRoutine(Vector3 targetScale)
    {
        float duration = Mathf.Max(0.01f, scaleInDuration);
        float elapsed = 0f;
        Vector3 startScale = scaleTarget.localScale;

        while (elapsed < duration)
        {
            elapsed += GetDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            t = Mathf.SmoothStep(0f, 1f, t);

            scaleTarget.localScale = Vector3.LerpUnclamped(startScale, targetScale, t);
            yield return null;
        }

        scaleTarget.localScale = targetScale;
        hoverScaleCoroutine = null;
    }

    private float GetDeltaTime()
    {
        return useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
    }
}
