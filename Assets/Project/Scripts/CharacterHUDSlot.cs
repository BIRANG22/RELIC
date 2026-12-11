using Relic.Gameplay.Data;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CharacterHUDSlot : MonoBehaviour
{
    [Header("Basic")]
    [SerializeField] private TMP_Text nameText;

    [Header("HP")]
    [SerializeField] private Image hpFill;
    [SerializeField] private TMP_Text hpValueText;

    [Header("Shield")]
    [SerializeField] private Image shieldFill;
    [SerializeField] private TMP_Text shieldValueText;

    [Header("Value Animation")]
    [SerializeField, Min(0f)] private float hpValueChangeDuration = 0.35f;
    [SerializeField, Min(0f)] private float shieldValueChangeDuration = 0.35f;

    [Header("Status Effects")]
    [SerializeField] private Transform statusIconRoot;
    [SerializeField] private StatusEffectIcon statusIconPrefab;
    [SerializeField] private float statusEffectIconSpacing = 4f;

    [Header("Follow")]
    [SerializeField] private bool useFollowPosition = true;
    [SerializeField] private Transform followTarget;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.8f, 0f);
    [SerializeField] private float colliderTopScreenPadding = 4f;
    [SerializeField] private CanvasGroup canvasGroup;

    private RectTransform rectTransform;
    private CharacterRuntimeData boundRuntime;
    private CharacterMasterData boundMaster;
    private Collider2D followCollider2D;
    // Store the HUD anchor once. Animated/disabled colliders can change bounds during movement and death.
    private Vector3 stableColliderWorldOffset;
    private bool hasStableColliderWorldOffset;
    private readonly List<StatusEffectIcon> spawnedStatusIcons = new();

    private Coroutine hpValueRoutine;
    private Coroutine shieldValueRoutine;
    private float displayedHP;
    private float displayedShield;
    private int displayedMaxHP = 1;
    private int targetHP;
    private int targetShield;
    private bool hasDisplayedValues;
    private bool isVisible;

    public CharacterRuntimeData BoundRuntime => boundRuntime;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.ignoreParentGroups = true;
        ApplyCanvasVisibility(false);

        ApplyStatusEffectParentLayout();
    }

    private void OnDisable()
    {
        StopValueAnimations();
        isVisible = false;
        hasDisplayedValues = false;
        ApplyCanvasVisibility(false);
    }

    private void LateUpdate()
    {
        if (!useFollowPosition)
            return;

        bool positioned = TryUpdateFollowPosition();
        if (isVisible && positioned && canvasGroup.alpha <= 0f)
            RevealAtResolvedPosition();
    }

    public void SetUseFollowPosition(bool value)
    {
        useFollowPosition = value;
    }

    public void SetFollowTarget(Transform target)
    {
        SetFollowTarget(target, null);
    }

    public void SetFollowTarget(Transform target, Collider2D collider2D)
    {
        bool targetChanged = followTarget != target || followCollider2D != collider2D;
        followTarget = target;
        followCollider2D = collider2D;

        if (targetChanged)
        {
            hasStableColliderWorldOffset = false;
            if (followTarget != null && followCollider2D != null &&
                followCollider2D.enabled && followCollider2D.gameObject.activeInHierarchy)
            {
                Bounds bounds = followCollider2D.bounds;
                stableColliderWorldOffset = new Vector3(
                    bounds.center.x - followTarget.position.x,
                    bounds.max.y - followTarget.position.y,
                    0f);
                hasStableColliderWorldOffset = true;
            }
        }

        if (useFollowPosition)
        {
            bool positioned = TryUpdateFollowPosition();
            if (isVisible && positioned && canvasGroup.alpha <= 0f)
                RevealAtResolvedPosition();
        }
    }

    private bool TryUpdateFollowPosition()
    {
        if (!useFollowPosition || followTarget == null || rectTransform == null ||
            !followTarget.gameObject.activeInHierarchy)
            return false;

        Camera cam = Camera.main;
        if (cam == null)
            return false;

        Vector3 followWorldPosition = GetFollowWorldPosition();
        Vector3 screenPos = cam.WorldToScreenPoint(followWorldPosition);
        if (screenPos.z <= 0f)
            return false;

        if (hasStableColliderWorldOffset)
        {
            float pivotOffset = rectTransform.rect.height * rectTransform.lossyScale.y * rectTransform.pivot.y;
            screenPos.y += pivotOffset + colliderTopScreenPadding;
        }

        rectTransform.position = screenPos;
        return true;
    }

    private Vector3 GetFollowWorldPosition()
    {
        if (hasStableColliderWorldOffset)
            return followTarget.position + stableColliderWorldOffset;

        return followTarget.position + worldOffset;
    }

    public void Bind(CharacterRuntimeData runtimeData)
    {
        bool runtimeChanged = !ReferenceEquals(boundRuntime, runtimeData);
        boundRuntime = runtimeData;
        boundMaster = null;
        ApplyStatusEffectParentLayout();

        if (boundRuntime == null)
        {
            Clear();
            return;
        }

        if (DataManager.Instance != null && DataManager.Instance.CharacterDatabase != null)
        {
            DataManager.Instance.CharacterDatabase.TryGet(
                boundRuntime.CharacterId,
                out boundMaster
            );
        }

        if (runtimeChanged)
        {
            StopValueAnimations();
            hasDisplayedValues = false;
        }

        Refresh();
    }

    public void Show()
    {
        isVisible = true;

        if (useFollowPosition && !TryUpdateFollowPosition())
        {
            ApplyCanvasVisibility(false);
            return;
        }

        RevealAtResolvedPosition();
    }

    private void RevealAtResolvedPosition()
    {
        ApplyCanvasVisibility(true);

        Refresh();
        StartPendingValueAnimations();
    }

    public void Hide()
    {
        isVisible = false;
        StopValueAnimations();
        ApplyCanvasVisibility(false);
    }

    private void ApplyCanvasVisibility(bool visible)
    {
        if (canvasGroup == null)
            return;

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;
    }

    public void Refresh()
    {
        if (boundRuntime == null)
        {
            Clear();
            return;
        }

        if (nameText != null)
            LocaleTMPFontGuard.SetText(nameText, GetDisplayName());

        int maxHP = boundRuntime.MaxHP > 0
            ? boundRuntime.MaxHP
            : boundMaster != null
                ? boundMaster.MaxHP
                : Mathf.Max(1, boundRuntime.CurrentHP);

        maxHP = Mathf.Max(1, maxHP);
        int newTargetHP = Mathf.Clamp(boundRuntime.CurrentHP, 0, maxHP);
        int newTargetShield = Mathf.Max(0, boundRuntime.CurrentShield);

        if (!hasDisplayedValues)
        {
            InitializeDisplayedValues(newTargetHP, newTargetShield, maxHP);
        }
        else
        {
            displayedMaxHP = maxHP;

            if (targetHP != newTargetHP)
            {
                targetHP = newTargetHP;
                if (isVisible)
                    StartHPAnimation();
            }
            else
            {
                ApplyHPDisplay(displayedHP, displayedMaxHP);
            }

            if (targetShield != newTargetShield)
            {
                targetShield = newTargetShield;
                if (isVisible)
                    StartShieldAnimation();
            }
            else
            {
                ApplyShieldDisplay(displayedShield, displayedMaxHP);
            }
        }

        RefreshStatusEffects(boundRuntime.StatusEffects);
    }

    public void AlignLeft()
    {
        AlignSelf(0f);
    }

    public void AlignRight()
    {
        AlignSelf(1f);
    }

    private void AlignSelf(float x)
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        rectTransform.anchorMin = new Vector2(x, rectTransform.anchorMin.y);
        rectTransform.anchorMax = new Vector2(x, rectTransform.anchorMax.y);
        rectTransform.pivot = new Vector2(x, rectTransform.pivot.y);
        rectTransform.anchoredPosition = new Vector2(0f, rectTransform.anchoredPosition.y);
    }

    private string GetDisplayName()
    {
        if (boundMaster != null && !string.IsNullOrWhiteSpace(boundMaster.Name))
            return boundMaster.Name;

        return boundRuntime != null ? boundRuntime.CharacterId : string.Empty;
    }

    private void InitializeDisplayedValues(int hp, int shield, int maxHP)
    {
        displayedMaxHP = Mathf.Max(1, maxHP);
        targetHP = hp;
        targetShield = shield;
        displayedHP = hp;
        displayedShield = shield;
        hasDisplayedValues = true;

        ApplyHPDisplay(displayedHP, displayedMaxHP);
        ApplyShieldDisplay(displayedShield, displayedMaxHP);
    }

    private void StartPendingValueAnimations()
    {
        if (!hasDisplayedValues)
            return;

        if (Mathf.RoundToInt(displayedHP) != targetHP)
            StartHPAnimation();

        if (Mathf.RoundToInt(displayedShield) != targetShield)
            StartShieldAnimation();
    }

    private void StartHPAnimation()
    {
        if (hpValueRoutine != null)
            StopCoroutine(hpValueRoutine);

        if (hpValueChangeDuration <= 0f || Mathf.Approximately(displayedHP, targetHP))
        {
            displayedHP = targetHP;
            ApplyHPDisplay(displayedHP, displayedMaxHP);
            hpValueRoutine = null;
            return;
        }

        hpValueRoutine = StartCoroutine(AnimateHPValue(displayedHP, targetHP));
    }

    private IEnumerator AnimateHPValue(float startValue, int endValue)
    {
        float duration = Mathf.Max(0.0001f, hpValueChangeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            displayedHP = Mathf.Lerp(startValue, endValue, t);
            ApplyHPDisplay(displayedHP, displayedMaxHP);
            yield return null;
        }

        displayedHP = endValue;
        ApplyHPDisplay(displayedHP, displayedMaxHP);
        hpValueRoutine = null;
    }

    private void StartShieldAnimation()
    {
        if (shieldValueRoutine != null)
            StopCoroutine(shieldValueRoutine);

        if (shieldValueChangeDuration <= 0f || Mathf.Approximately(displayedShield, targetShield))
        {
            displayedShield = targetShield;
            ApplyShieldDisplay(displayedShield, displayedMaxHP);
            shieldValueRoutine = null;
            return;
        }

        shieldValueRoutine = StartCoroutine(AnimateShieldValue(displayedShield, targetShield));
    }

    private IEnumerator AnimateShieldValue(float startValue, int endValue)
    {
        float duration = Mathf.Max(0.0001f, shieldValueChangeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            displayedShield = Mathf.Lerp(startValue, endValue, t);
            ApplyShieldDisplay(displayedShield, displayedMaxHP);
            yield return null;
        }

        displayedShield = endValue;
        ApplyShieldDisplay(displayedShield, displayedMaxHP);
        shieldValueRoutine = null;
    }

    private void StopValueAnimations()
    {
        if (hpValueRoutine != null)
        {
            StopCoroutine(hpValueRoutine);
            hpValueRoutine = null;
        }

        if (shieldValueRoutine != null)
        {
            StopCoroutine(shieldValueRoutine);
            shieldValueRoutine = null;
        }
    }

    private void ApplyHPDisplay(float value, int max)
    {
        max = Mathf.Max(1, max);
        int rounded = Mathf.Clamp(Mathf.RoundToInt(value), 0, max);

        if (hpFill != null)
            hpFill.fillAmount = Mathf.Clamp01(value / max);

        if (hpValueText != null)
            LocaleTMPFontGuard.SetText(hpValueText, rounded.ToString());
    }

    private void ApplyShieldDisplay(float value, int maxHP)
    {
        maxHP = Mathf.Max(1, maxHP);
        int rounded = Mathf.Max(0, Mathf.RoundToInt(value));
        bool shouldShow = rounded > 0 || targetShield > 0 || shieldValueRoutine != null;

        if (shieldFill != null)
        {
            shieldFill.gameObject.SetActive(shouldShow);
            shieldFill.fillAmount = Mathf.Max(0f, value) / maxHP;
        }

        if (shieldValueText != null)
        {
            shieldValueText.gameObject.SetActive(shouldShow);
            LocaleTMPFontGuard.SetText(shieldValueText, "+" + rounded);
        }
    }

    private void RefreshStatusEffects(List<StatusEffectRuntimeData> statusEffects)
    {
        ClearStatusEffectIcons();
        ApplyStatusEffectParentLayout();

        if (statusIconRoot == null || statusIconPrefab == null || statusEffects == null)
            return;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            if (statusEffects[i] == null)
                continue;

            StatusEffectIcon icon = Instantiate(statusIconPrefab, statusIconRoot);
            icon.SetTooltipEnabled(false);
            icon.Set(statusEffects[i]);
            spawnedStatusIcons.Add(icon);
        }
    }

    private void ClearStatusEffectIcons()
    {
        for (int i = spawnedStatusIcons.Count - 1; i >= 0; i--)
        {
            if (spawnedStatusIcons[i] != null)
                Destroy(spawnedStatusIcons[i].gameObject);
        }

        spawnedStatusIcons.Clear();

        if (statusIconRoot == null)
            return;

        for (int i = statusIconRoot.childCount - 1; i >= 0; i--)
            Destroy(statusIconRoot.GetChild(i).gameObject);
    }

    private void ApplyStatusEffectParentLayout()
    {
        if (statusIconRoot == null)
            return;

        HorizontalLayoutGroup layout = statusIconRoot.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
            layout.spacing = statusEffectIconSpacing;
    }

    private void Clear()
    {
        StopValueAnimations();
        hasDisplayedValues = false;
        targetHP = 0;
        targetShield = 0;
        displayedHP = 0f;
        displayedShield = 0f;
        displayedMaxHP = 1;

        if (nameText != null)
            LocaleTMPFontGuard.SetText(nameText, string.Empty);

        ApplyHPDisplay(0f, 1);
        ApplyShieldDisplay(0f, 1);
        ClearStatusEffectIcons();
    }
}
