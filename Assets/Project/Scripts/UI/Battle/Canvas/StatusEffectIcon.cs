using Relic.Gameplay.Data;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 상태효과 아이콘 표시와 툴팁 호버를 처리합니다.
/// 툴팁은 PointerEnter에서 한 번 표시하고 PointerMove에서는 위치만 갱신합니다.
/// </summary>
public class StatusEffectIcon : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerMoveHandler
{
    [Header("References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private Image typeIconImage;
    [SerializeField] private TMP_Text valueText;

    [Header("Tooltip")]
    [SerializeField] private bool showTooltipOnHover = true;
    [SerializeField] private UnitStatusEffectTooltipUI statusTooltipUI;

    private readonly List<StatusEffectRuntimeData> tooltipStatusEffects = new(1);
    private StatusEffectRuntimeData currentData;
    private bool pointerInside;
    private RectTransform tooltipAnchor;
    private Vector3 normalScale;
    private float hoverScale;
    private bool hovered;

    internal void EnableHoverScale(float factor)
    {
        normalScale = transform.localScale;
        hoverScale = factor;
    }

    private void Update()
    {
        if (hoverScale <= 1f) return;
        Vector3 target = hovered ? normalScale * hoverScale : normalScale;
        if (transform.localScale.Equals(target)) return;
        float t = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        Vector3 next = Vector3.Lerp(transform.localScale, target, t);
        transform.localScale = next == target ? target : next;
    }

    private bool tooltipAboveCenter;

    public void SetTooltipAnchor(RectTransform anchor, bool aboveCenter = false)
    {
        tooltipAnchor = anchor;
        tooltipAboveCenter = aboveCenter;
    }

    public void SetTooltipEnabled(bool enabled)
    {
        showTooltipOnHover = enabled;

        if (!enabled)
        {
            pointerInside = false;
            HideTooltip();
        }
    }

    internal static bool CanDisplay(StatusEffectRuntimeData data)
    {
        return data != null && (data.IsValid() ||
            (data.IsMonsterInnateTrait && data.EffectId == "E_Wild" && data.Stack == 0 && data.TurnCount > 0));
    }

    public void Set(StatusEffectRuntimeData data)
    {
        currentData = data;

        if (data == null)
        {
            pointerInside = false;
            HideTooltip();
            gameObject.SetActive(false);
            return;
        }

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (iconImage != null)
        {
            ApplyImage(iconImage, GetIcon(data.EffectId));
            // 아이콘 색상은 상태효과 DB에서 관리합니다.
            var iconDatabase = DataManager.Instance != null
                ? DataManager.Instance.StatusEffectIconDatabase
                : null;
            iconImage.color = iconDatabase != null
                ? iconDatabase.GetIconColor(data.EffectId,
                    DataManager.Instance.EffectDatabase,
                    data.IsMonsterInnateTrait)
                : Color.white;
        }

        // Buff/debuff is indicated by icon color; disable the legacy Arrow.
        if (typeIconImage != null && typeIconImage.gameObject.activeSelf)
            typeIconImage.gameObject.SetActive(false);

        if (valueText != null)
        {
            string value = data.EffectId == "E_Wild"
                ? Mathf.Max(0, data.Stack).ToString()
                : (data.IsMonsterInnateTrait && data.IsPassive) ? "∞" : data.Stack > 0 ? data.Stack.ToString() : string.Empty;
            LocaleTMPFontGuard.SetText(valueText, value);
        }

        // 이미 마우스가 올라가 있는 상태에서 스택/턴만 갱신되면 내용만 새로 반영합니다.
        if (pointerInside)
            ShowTooltip();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        pointerInside = !GamepadNavigationRouter.SuppressBattleFocusTooltip;
        if (pointerInside) ShowTooltip();
    }

    public void OnPointerMove(PointerEventData eventData)
    {
        if (!pointerInside || statusTooltipUI == null || tooltipAnchor != null)
            return;

        Vector2 position = eventData != null
            ? eventData.position
            : GamepadNavigationRouter.HoverScreenPosition;

        if (GetComponentInParent<BattleMonsterInfoPanelUI>() != null)
            statusTooltipUI.UpdateCursorRightPosition(this, position);
        else
            statusTooltipUI.UpdatePosition(position);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pointerInside = false;
        HideTooltip();
    }

    private void OnDisable()
    {
        hovered = false;
        if (hoverScale > 1f) transform.localScale = normalScale;
        pointerInside = false;
        HideTooltip();
    }

    private void OnDestroy()
    {
        HideTooltip();
    }

    private void ShowTooltip()
    {
        if (!showTooltipOnHover || !CanDisplay(currentData))
            return;

        if (statusTooltipUI == null)
            statusTooltipUI = UnitStatusEffectTooltipUI.GetOrCreate();

        if (statusTooltipUI == null)
            return;

        tooltipStatusEffects.Clear();
        tooltipStatusEffects.Add(currentData);

        if (tooltipAnchor != null)
        {
            statusTooltipUI.ShowAtAnchor(this, tooltipStatusEffects, tooltipAnchor, tooltipAboveCenter);
            return;
        }

        Vector2 mousePosition = GamepadNavigationRouter.HoverScreenPosition;
        UnitStatusEffectTooltipSide side = mousePosition.x >= Screen.width * 0.5f
            ? UnitStatusEffectTooltipSide.Left
            : UnitStatusEffectTooltipSide.Right;

        if (GetComponentInParent<BattleMonsterInfoPanelUI>() != null)
            statusTooltipUI.ShowCursorRight(this, tooltipStatusEffects, mousePosition);
        else
            statusTooltipUI.Show(this, tooltipStatusEffects, mousePosition, side);
    }

    private void HideTooltip()
    {
        if (statusTooltipUI != null)
            statusTooltipUI.Hide(this);
    }

    private Sprite GetIcon(string effectId)
    {
        if (DataManager.Instance == null || DataManager.Instance.StatusEffectIconDatabase == null)
            return null;

        return DataManager.Instance.StatusEffectIconDatabase.TryGetIcon(effectId, out Sprite icon)
            ? icon
            : null;
    }

    private Sprite GetTypeIcon(string effectId)
    {
        if (DataManager.Instance == null || DataManager.Instance.StatusEffectIconDatabase == null)
            return null;

        if (DataManager.Instance.StatusEffectIconDatabase.TryGetTypeIcon(
                effectId,
                DataManager.Instance.EffectDatabase,
                out Sprite icon))
        {
            return icon;
        }

        return null;
    }

    private static void ApplyImage(Image image, Sprite sprite)
    {
        if (image == null)
            return;

        image.sprite = sprite;
        image.enabled = sprite != null;
    }
}
