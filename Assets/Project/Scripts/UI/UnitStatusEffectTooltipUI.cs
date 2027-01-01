using Relic.Gameplay.Data;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum UnitStatusEffectTooltipSide
{
    Right,
    Left
}

public enum SkillEffectTooltipPlacement
{
    AboveLeft,
    Right,
    AboveRight,
    BelowCenter,
    AboveLeftBackground,
    AboveCenter
}

/// <summary>
/// 상태효과 아이콘용 단일 툴팁입니다.
/// UnitStatusEffectTooltipUI 오브젝트 자체는 고정하고,
/// EffectRoot 아래의 UnitStatusEffectTooltipItemUI만 마우스를 따라 이동합니다.
/// </summary>
public class UnitStatusEffectTooltipUI : MonoBehaviour
{
    private static UnitStatusEffectTooltipUI instance;

    [Header("References")]
    [SerializeField] private RectTransform panelRect;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform itemRoot;
    [SerializeField] private UnitStatusEffectTooltipItemUI itemView;

    [Header("Status Tooltip Prefab")]
    [Tooltip("Shared prefab for individual status effects and monster effect lists.")]
    [SerializeField] private UnitStatusEffectTooltipItemUI monsterItemPrefab;
    [Tooltip("몬스터 상태효과 툴팁 항목 사이의 세로 간격입니다.")]
    [SerializeField, Min(0f)] private float monsterItemVerticalSpacing = 8f;

    [Header("Skill / Passive Effect Prefab List")]
    [SerializeField] private UnitStatusEffectTooltipItemUI skillEffectItemPrefab;
    [SerializeField, Min(0f)] private float skillEffectVerticalSpacing = 8f;
    private Object skillEffectOwner;
    private readonly List<UnitStatusEffectTooltipItemUI> skillEffectItems = new();
    // Separate fade for linked-effect list items. The shared tooltip canvas is also
    // used by monster hover tooltips, so its CanvasGroup must not be faded here.
    private Coroutine skillEffectListFadeRoutine;
    private readonly List<UnitStatusEffectTooltipItemUI> fadingSkillEffectItems = new();
    private float skillEffectListFadeOutDuration = 0.05f;
    private readonly List<RectTransform> skillEffectRects = new();

    [Header("Status Tooltip Position")]
    [SerializeField] private float statusTooltipCursorOffsetX = 215f;
    [SerializeField] private float statusTooltipCursorOffsetY = 70f;
    [SerializeField, Min(0f)] private float statusTooltipScreenPaddingX = 175f;
    [SerializeField, Min(0f)] private float statusTooltipScreenPaddingY = 30f;
    [SerializeField] private bool followMousePosition = true;

    [Header("Status Tooltip Fade")]
    [SerializeField, Min(0f)] private float fadeInDuration = 0.12f;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.05f;
    [SerializeField] private bool useUnscaledTime = true;

    [Header("Sorting")]
    [SerializeField] private bool forceTooltipToFront = true;
    [SerializeField] private int sortingOrderOffset = 20;

    private Canvas rootCanvas;
    private RectTransform canvasRect;
    private Canvas tooltipCanvas;
    private RectTransform itemRect;
    private RectTransform itemParentRect;
    private Coroutine fadeCoroutine;
    private Object currentOwner;
    private bool isVisible;
    private bool pinnedToOwner;
    private RectTransform pinnedStatusAnchor;
    private bool cursorRightPinned;
    private float cursorRightGapOverride = -1f;
    private float cursorTopOffsetOverride = float.NaN;

    [Header("Monster Info Cursor Tooltip")]
    [Tooltip("몬스터 정보 패널에서 마우스 이미지 오른쪽에 띄우는 간격(Canvas UI 단위).")]
    [SerializeField, Min(0f)] private float monsterInfoCursorRightGap = 48f;
    [Tooltip("툴팁 상단의 커서 기준 높이(Canvas UI 단위).")]
    [SerializeField] private float monsterInfoCursorTopOffset = 8f;
    private UnitStatusEffectTooltipSide currentSide = UnitStatusEffectTooltipSide.Right;
    private Object monsterPrefabOwner;
    private readonly List<UnitStatusEffectTooltipItemUI> monsterItemInstances = new();
    private readonly List<RectTransform> monsterItemRects = new();

    public static UnitStatusEffectTooltipUI GetOrCreate()
    {
        if (instance != null)
        {
            instance.InitializeIfNeeded();
            return instance;
        }

        UnitStatusEffectTooltipUI[] tooltips = FindObjectsByType<UnitStatusEffectTooltipUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        if (tooltips == null || tooltips.Length == 0)
            return null;

        for (int i = 0; i < tooltips.Length; i++)
        {
            if (tooltips[i] == null)
                continue;

            instance = tooltips[i];
            instance.InitializeIfNeeded();
            return instance;
        }

        return null;
    }

    internal UnitStatusEffectTooltipItemUI CreateStatusTooltipCard(Transform parent)
    {
        InitializeIfNeeded();
        var template = StatusItemPrefab != null ? StatusItemPrefab : itemView;
        if (template == null || parent == null)
            return null;

        Vector2 size = template.GetComponent<RectTransform>().rect.size;
        UnitStatusEffectTooltipItemUI card = Instantiate(template, parent, false);
        BattleTooltipSorting.Apply(card.gameObject);
        if (!card.TryGetComponent(out LayoutElement layout))
            layout = card.gameObject.AddComponent<LayoutElement>();
        layout.ignoreLayout = true;

        RectTransform rect = (RectTransform)card.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.identity;
        card.gameObject.SetActive(false);
        return card;
    }

    private void Awake()
    {
        instance = this;
        InitializeIfNeeded();
        HideImmediate();
    }

    private void OnDestroy()
    {
        ClearSkillEffectItemsImmediately();
        DestroyMonsterPrefabImmediate();

        if (instance == this)
            instance = null;
    }

    private void LateUpdate()
    {
        if (isVisible && currentOwner != null && pinnedStatusAnchor != null)
        {
            UpdateStatusAnchorPosition();
            return;
        }

        if (isVisible && cursorRightPinned && currentOwner != null)
        {
            UpdateCursorRightPosition(currentOwner, GamepadNavigationRouter.HoverScreenPosition);
            return;
        }

        if (!isVisible || !followMousePosition || pinnedToOwner)
            return;

        Vector2 mousePosition = GamepadNavigationRouter.HoverScreenPosition;
        UnitStatusEffectTooltipSide side = GetSideForScreenPosition(mousePosition);
        UpdatePosition(mousePosition, side);
    }

    public void Show(
        Object owner,
        IReadOnlyList<StatusEffectRuntimeData> statusEffects,
        Vector2 screenPosition)
    {
        Show(owner, statusEffects, screenPosition, GetSideForScreenPosition(screenPosition));
    }

    // 몬스터 정보 패널 전용. 툴팁의 왼쪽 위 모서리를 커서 이미지 오른쪽에 고정합니다.
    // 기존 일반 효과 및 기억 보상 툴팁 위치에는 영향을 주지 않습니다.
    public void ShowCursorRight(Object owner, IReadOnlyList<StatusEffectRuntimeData> statusEffects, Vector2 cursorScreenPosition, float rightGapOverride = -1f, float topOffsetOverride = float.NaN)
    {
        Show(owner, statusEffects, cursorScreenPosition, UnitStatusEffectTooltipSide.Right);
        if (currentOwner != owner || itemRect == null) return;
        pinnedToOwner = true;
        cursorRightPinned = true;
        cursorRightGapOverride = rightGapOverride;
        cursorTopOffsetOverride = topOffsetOverride;
        UpdateCursorRightPosition(owner, cursorScreenPosition);
    }

    // MonsterStatus Detail links can refer to grid effects (e.g. slime), not just status effects.
    public void ShowGridCursorRight(Object owner, GridEffectData gridEffect, Vector2 cursorScreenPosition)
    {
        InitializeIfNeeded();
        if (owner == null || gridEffect == null || itemView == null)
        {
            Hide(owner);
            return;
        }

        pinnedToOwner = false;
        pinnedStatusAnchor = null;
        cursorRightPinned = false;
        currentOwner = owner;
        currentSide = UnitStatusEffectTooltipSide.Right;
        cursorRightGapOverride = -1f;
        cursorTopOffsetOverride = float.NaN;
        ClearLinkedStatusItems();
        itemView.SetGridEffect(gridEffect);
        if (!itemView.gameObject.activeSelf)
            itemView.gameObject.SetActive(true);
        BringToFront();
        UpdatePosition(cursorScreenPosition, UnitStatusEffectTooltipSide.Right);
        ShowWithFade();
        pinnedToOwner = true;
        cursorRightPinned = true;
        UpdateCursorRightPosition(owner, cursorScreenPosition);
    }

    public void UpdateCursorRightPosition(Object owner, Vector2 cursorScreenPosition)
    {
        if (!cursorRightPinned || currentOwner != owner || itemRect == null || itemParentRect == null)
            return;

        // Cursor offsets are SCREEN PIXELS, not Canvas Scaler units.
        // Multiplying by canvas.scaleFactor changes their visible distance
        // when the Game view resolution or Canvas Scaler scale changes.
        Vector2 topLeftScreenPosition = cursorScreenPosition +
            new Vector2(cursorRightGapOverride >= 0f ? cursorRightGapOverride : monsterInfoCursorRightGap,
                float.IsNaN(cursorTopOffsetOverride) ? monsterInfoCursorTopOffset : cursorTopOffsetOverride);
        PlaceItemTopLeft(topLeftScreenPosition);
    }

    private void PlaceItemTopLeft(Vector2 topLeftScreenPosition)
    {
        if (itemRect == null || itemParentRect == null)
            return;

        Camera camera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (rootCanvas.worldCamera != null ? rootCanvas.worldCamera : Camera.main) : null;
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(
                itemParentRect, topLeftScreenPosition, camera, out Vector3 requestedTopLeft))
            return;

        // Pivot값에 무관하게 툴팁의 실제 왼쪽 위 모서리를 이동합니다.
        itemRect.GetWorldCorners(cursorTooltipCorners);
        itemRect.position += requestedTopLeft - cursorTooltipCorners[1];
        ClampItemInsideCanvas();
    }

    private readonly Vector3[] cursorTooltipCorners = new Vector3[4];

    private bool pinnedStatusAboveCenter;
    private readonly List<UnitStatusEffectTooltipItemUI> linkedStatusItems = new();

    private void ClearLinkedStatusItems()
    {
        foreach (var item in linkedStatusItems)
            if (item != null && item.gameObject.activeSelf)
                item.gameObject.SetActive(false);
    }


    internal void ShowAtAnchor(
        Object owner, IReadOnlyList<StatusEffectRuntimeData> statusEffects, RectTransform anchor, bool aboveCenter)
    {
        ShowSingle(owner, statusEffects, Vector2.zero, UnitStatusEffectTooltipSide.Right, showLinkedEffects: aboveCenter);
        if (currentOwner != owner || anchor == null)
            return;

        pinnedToOwner = true;
        pinnedStatusAnchor = anchor;
        pinnedStatusAboveCenter = aboveCenter;
        UpdateStatusAnchorPosition();
        if (aboveCenter && itemView != null)
            LobbySlotTooltipPosition.ShowLinkedEffects(itemRect, itemView.BackgroundRect,
                itemView.DescriptionText, StatusItemPrefab, linkedStatusItems);
    }

    private void UpdateStatusAnchorPosition()
    {
        Canvas anchorCanvas = pinnedStatusAnchor.GetComponentInParent<Canvas>();
        Camera camera = anchorCanvas != null && anchorCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? anchorCanvas.worldCamera ?? Camera.main
            : null;
        Rect bounds = pinnedStatusAnchor.rect;
        if (itemView == null || itemRect == null || itemParentRect == null)
            return;

        Vector2 slotEdge = pinnedStatusAboveCenter
            ? new Vector2(bounds.center.x, bounds.yMax)
            : new Vector2(bounds.xMax, bounds.center.y);
        Vector3 worldAnchor = pinnedStatusAnchor.TransformPoint(slotEdge);
        Camera uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera ?? Camera.main : null;
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(itemParentRect,
            RectTransformUtility.WorldToScreenPoint(camera, worldAnchor), uiCamera, out Vector3 target))
            return;

        RectTransform back = itemView.BackgroundRect;
        Vector2 tooltipEdge = pinnedStatusAboveCenter
            ? new Vector2(back.rect.center.x, back.rect.yMin)
            : new Vector2(back.rect.xMin, back.rect.center.y);
        if (pinnedStatusAboveCenter)
            target += itemParentRect.TransformVector(Vector3.up * 10f);
        itemRect.position += target - back.TransformPoint(tooltipEdge);
        ClampItemInsideCanvas();
    }

    // Only this owner's tooltip uses a fixed location; other status tooltips still follow the mouse.
    public void ShowPinned(Object owner, IReadOnlyList<StatusEffectRuntimeData> statusEffects, Vector2 screenPosition)
    {
        Show(owner, statusEffects, screenPosition);
        if (currentOwner != owner)
            return;
        pinnedToOwner = true;
        UpdatePinnedPosition(owner, screenPosition);
    }

    // Convert an offset expressed in this tooltip canvas's UI units to screen pixels.
    // The caller first computes the effect's screen position, then adds this offset.
    public Vector2 GetPinnedOffsetInScreenPixels(Vector2 uiOffset)
    {
        InitializeIfNeeded();
        float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        return uiOffset * Mathf.Max(0.0001f, scale);
    }

    public void UpdatePinnedPosition(Object owner, Vector2 screenPosition)
    {
        if (!pinnedToOwner || currentOwner != owner || !isVisible)
            return;
        // 고정 효과 툴팁은 실제 화면 좌표를 EffectRoot 평면으로 변환합니다.
        // anchoredPosition에 로컬 좌표를 직접 넣으면 부모 Anchor 기준에 따라
        // 해상도별 간격이 달라질 수 있으므로 월드 위치로 피벗을 맞춥니다.
        InitializeIfNeeded();
        if (itemRect == null || itemParentRect == null)
            return;

        Camera uiCamera = null;
        if (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = rootCanvas.worldCamera != null ? rootCanvas.worldCamera : Camera.main;

        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(
                itemParentRect, screenPosition, uiCamera, out Vector3 worldPoint))
            return;

        itemRect.position = worldPoint;
        Canvas.ForceUpdateCanvases();
        ClampItemInsideCanvas();
    }

    public void Show(
        Object owner,
        IReadOnlyList<StatusEffectRuntimeData> statusEffects,
        Vector2 screenPosition,
        UnitStatusEffectTooltipSide side)
        => ShowSingle(owner, statusEffects, screenPosition, side, showLinkedEffects: false);

    private void ShowSingle(Object owner, IReadOnlyList<StatusEffectRuntimeData> statusEffects,
        Vector2 screenPosition, UnitStatusEffectTooltipSide side, bool showLinkedEffects)
    {
        InitializeIfNeeded();

        StatusEffectRuntimeData data = GetFirstValidStatusEffect(statusEffects);
        if (data == null || itemView == null)
        {
            Hide(owner);
            return;
        }

        pinnedToOwner = false;
        pinnedStatusAnchor = null;
        cursorRightPinned = false;
        currentOwner = owner;
        currentSide = side;

        ClearLinkedStatusItems();
        if (showLinkedEffects)
            itemView.Set(data);
        else
            itemView.SetTooltip(data);
        if (!itemView.gameObject.activeSelf)
            itemView.gameObject.SetActive(true);

        BringToFront();

        Vector2 position = followMousePosition
            ? GamepadNavigationRouter.HoverScreenPosition
            : screenPosition;
        UnitStatusEffectTooltipSide positionSide = followMousePosition
            ? GetSideForScreenPosition(position)
            : side;

        UpdatePosition(position, positionSide);
        ShowWithFade();
    }


    /// <summary>
    /// 월드 몬스터 호버 전용 표시입니다.
    /// 씬에 미리 배치된 itemView는 사용하지 않고,
    /// 유효한 상태효과 개수만큼 monsterItemPrefab을 EffectRoot 아래에 생성합니다.
    /// </summary>
    // Skill and passive tooltips use independent prefab instances, stacked vertically.
    // The existing scene ItemUI stays available for other single-effect tooltips.
    /// <summary>
    /// 스킬/패시브 TooltipPanel 위에 모든 효과를 세로로 배치합니다.
    /// 마지막 효과가 패널 바로 위, 첫 번째 효과가 가장 위에 옵니다.
    /// </summary>
    public void ShowSkillEffectList(Object owner, IReadOnlyList<StatusEffectRuntimeData> effects,
        RectTransform tooltipPanel, RectTransform customAnchor, Vector2 offset, float verticalSpacing = -1f,
        float listFadeInDuration = 0.12f, float listFadeOutDuration = 0.05f,
        SkillEffectTooltipPlacement placement = SkillEffectTooltipPlacement.AboveLeft)
    {
        InitializeIfNeeded();
        List<StatusEffectRuntimeData> valid = GetValidStatusEffects(effects);
        UnitStatusEffectTooltipItemUI prefab = skillEffectItemPrefab != null
            ? skillEffectItemPrefab : monsterItemPrefab;
        if (prefab == null || itemRoot == null || tooltipPanel == null || valid.Count == 0)
        {
            HideSkillEffectList(owner);
            return;
        }

        ClearSkillEffectItemsImmediately();
        skillEffectOwner = owner;
        skillEffectListFadeOutDuration = Mathf.Max(0f, listFadeOutDuration);
        if (itemView != null)
            itemView.gameObject.SetActive(false);
        foreach (StatusEffectRuntimeData effect in valid)
        {
            UnitStatusEffectTooltipItemUI item = Instantiate(prefab, itemRoot, false);
            item.SetTooltip(effect);
            item.transform.SetAsLastSibling();
            CanvasGroup itemFadeGroup = item.GetComponent<CanvasGroup>();
            if (itemFadeGroup == null) itemFadeGroup = item.gameObject.AddComponent<CanvasGroup>();
            itemFadeGroup.alpha = listFadeInDuration <= 0f ? 1f : 0f;
            itemFadeGroup.interactable = false;
            itemFadeGroup.blocksRaycasts = false;
            skillEffectItems.Add(item);
            skillEffectRects.Add(item.transform as RectTransform);
        }
        BringToFront();
        gameObject.SetActive(true);
        if (canvasGroup != null)
            canvasGroup.alpha = 1f;
        UpdateSkillEffectListPosition(owner, tooltipPanel, customAnchor, offset, verticalSpacing, placement);
        if (listFadeInDuration > 0f)
            skillEffectListFadeRoutine = StartCoroutine(FadeSkillEffectItems(
                new List<UnitStatusEffectTooltipItemUI>(skillEffectItems), 1f,
                listFadeInDuration, false));
    }

    public void UpdateSkillEffectListPosition(Object owner, RectTransform tooltipPanel, RectTransform customAnchor, Vector2 offset,
        float verticalSpacing = -1f, SkillEffectTooltipPlacement placement = SkillEffectTooltipPlacement.AboveLeft)
    {
        if (skillEffectOwner != owner || skillEffectRects.Count == 0 ||
            itemRoot == null || tooltipPanel == null)
            return;

        InitializeIfNeeded();
        Canvas.ForceUpdateCanvases();
        // Inspector의 별도 Anchor가 없으면 스킬 TooltipPanel의 상단 모서리를 사용합니다.
        // 오프셋은 기준 RectTransform의 로컬 UI 단위로 적용하여 해상도에 따라 함께 이동합니다.
        RectTransform anchor = customAnchor != null ? customAnchor : tooltipPanel;
        Canvas anchorCanvas = anchor.GetComponentInParent<Canvas>();
        Camera anchorCamera = anchorCanvas != null && anchorCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? anchorCanvas.worldCamera : null;
        Camera effectCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? rootCanvas.worldCamera : null;
        Vector3[] anchorCorners = new Vector3[4];
        anchor.GetWorldCorners(anchorCorners);
        bool below = placement == SkillEffectTooltipPlacement.BelowCenter;
        bool aboveCenter = placement == SkillEffectTooltipPlacement.AboveCenter;
        Vector3 anchorPoint = below ? (anchorCorners[0] + anchorCorners[3]) * 0.5f :
            aboveCenter ? (anchorCorners[1] + anchorCorners[2]) * 0.5f :
            anchorCorners[placement == SkillEffectTooltipPlacement.AboveLeft || placement == SkillEffectTooltipPlacement.AboveLeftBackground ? 1 : 2];
        Vector3 targetWorld = anchorPoint + anchor.TransformVector(new Vector3(offset.x, offset.y, 0f));
        Vector2 anchorScreen = RectTransformUtility.WorldToScreenPoint(anchorCamera, targetWorld);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                itemRoot, anchorScreen, effectCamera, out Vector2 anchorLocal))
            return;

        float spacing = verticalSpacing >= 0f ? verticalSpacing : skillEffectVerticalSpacing;
        if (below || placement == SkillEffectTooltipPlacement.Right)
        {
            float nextTopY = below ? anchorLocal.y - spacing : anchorLocal.y;
            Vector3[] downwardCorners = new Vector3[4];
            for (int i = 0; i < skillEffectRects.Count; i++)
            {
                RectTransform rect = skillEffectRects[i];
                if (rect == null)
                    continue;
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                RectTransform bounds = below ? skillEffectItems[i].BackgroundRect : rect;
                bounds.GetWorldCorners(downwardCorners);
                Vector3 topLeft = itemRoot.InverseTransformPoint(downwardCorners[1]);
                Vector3 bottomLeft = itemRoot.InverseTransformPoint(downwardCorners[0]);
                float height = topLeft.y - bottomLeft.y;
                float itemX = below
                    ? itemRoot.InverseTransformPoint((downwardCorners[1] + downwardCorners[2]) * 0.5f).x
                    : topLeft.x;
                Vector3 delta = itemRoot.TransformVector(new Vector3(
                    anchorLocal.x - itemX, nextTopY - topLeft.y, 0f));
                rect.position += delta;
                nextTopY -= height + spacing;
            }
            return;
        }
        bool alignRight = placement == SkillEffectTooltipPlacement.AboveRight;
        float bottomY = anchorLocal.y + spacing;
        float anchorX = anchorLocal.x;
        Vector3[] itemCorners = new Vector3[4];
        // 역순 배치: 마지막 효과(3번)가 TooltipPanel과 가장 가깝고, 1번이 맨 위입니다.
        for (int i = skillEffectRects.Count - 1; i >= 0; i--)
        {
            RectTransform rect = skillEffectRects[i];
            if (rect == null)
                continue;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            RectTransform bounds = aboveCenter || alignRight || placement == SkillEffectTooltipPlacement.AboveLeftBackground
                ? skillEffectItems[i].BackgroundRect : rect;
            bounds.GetWorldCorners(itemCorners);
            Vector3 bottomCorner = itemRoot.InverseTransformPoint(aboveCenter
                ? (itemCorners[0] + itemCorners[3]) * 0.5f : itemCorners[alignRight ? 3 : 0]);
            Vector3 topCorner = itemRoot.InverseTransformPoint(aboveCenter
                ? (itemCorners[1] + itemCorners[2]) * 0.5f : itemCorners[alignRight ? 2 : 1]);
            float height = topCorner.y - bottomCorner.y;
            Vector3 delta = itemRoot.TransformVector(new Vector3(
                anchorX - bottomCorner.x, bottomY - bottomCorner.y, 0f));
            rect.position += delta;
            bottomY += height + spacing;
        }
    }

    public void HideSkillEffectList(Object owner)
    {
        if (owner != null && skillEffectOwner != owner)
            return;
        skillEffectOwner = null;
        if (skillEffectItems.Count == 0)
            return;

        if (skillEffectListFadeRoutine != null)
        {
            StopCoroutine(skillEffectListFadeRoutine);
            skillEffectListFadeRoutine = null;
        }
        // Remove items from layout tracking immediately, but keep their visuals
        // alive for the same fade-out time as the owner tooltip.
        fadingSkillEffectItems.AddRange(skillEffectItems);
        skillEffectItems.Clear();
        skillEffectRects.Clear();
        if (skillEffectListFadeOutDuration <= 0f)
            ClearSkillEffectItemsImmediately();
        else
            skillEffectListFadeRoutine = StartCoroutine(FadeSkillEffectItems(
                new List<UnitStatusEffectTooltipItemUI>(fadingSkillEffectItems), 0f,
                skillEffectListFadeOutDuration, true));
    }

    private IEnumerator FadeSkillEffectItems(
        List<UnitStatusEffectTooltipItemUI> items, float target, float duration, bool destroyOnFinish)
    {
        float[] initialAlpha = new float[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            CanvasGroup group = items[i] != null ? items[i].GetComponent<CanvasGroup>() : null;
            initialAlpha[i] = group != null ? group.alpha : 0f;
        }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, duration));
            for (int i = 0; i < items.Count; i++)
            {
                CanvasGroup group = items[i] != null ? items[i].GetComponent<CanvasGroup>() : null;
                if (group != null) group.alpha = Mathf.Lerp(initialAlpha[i], target, progress);
            }
            yield return null;
        }
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == null) continue;
            CanvasGroup group = items[i].GetComponent<CanvasGroup>();
            if (group != null) group.alpha = target;
            if (destroyOnFinish)
            {
                items[i].gameObject.SetActive(false);
                Destroy(items[i].gameObject);
                fadingSkillEffectItems.Remove(items[i]);
            }
        }
        skillEffectListFadeRoutine = null;
        if (destroyOnFinish && !isVisible && monsterItemInstances.Count == 0 &&
            skillEffectItems.Count == 0 && canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    private void ClearSkillEffectItemsImmediately()
    {
        if (skillEffectListFadeRoutine != null)
        {
            StopCoroutine(skillEffectListFadeRoutine);
            skillEffectListFadeRoutine = null;
        }
        foreach (UnitStatusEffectTooltipItemUI item in skillEffectItems)
        {
            if (item == null) continue;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }
        foreach (UnitStatusEffectTooltipItemUI item in fadingSkillEffectItems)
        {
            if (item == null) continue;
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }
        skillEffectItems.Clear();
        skillEffectRects.Clear();
        fadingSkillEffectItems.Clear();
    }

    public void ShowMonsterPrefab(
        Object owner,
        IReadOnlyList<StatusEffectRuntimeData> statusEffects,
        Vector2 rightScreenPosition,
        Vector2 leftScreenPosition)
    {
        InitializeIfNeeded();

        if (monsterItemPrefab == null || itemRoot == null)
        {
            HideMonsterPrefab(owner);
            return;
        }

        List<StatusEffectRuntimeData> validEffects = GetValidStatusEffects(statusEffects);
        if (validEffects.Count <= 0)
        {
            HideMonsterPrefab(owner);
            return;
        }

        if (monsterPrefabOwner != owner)
            DestroyMonsterPrefabImmediate();

        monsterPrefabOwner = owner;

        // 상태효과 수나 내용이 달라졌을 수 있으므로 몬스터 호버 시작 시 목록을 다시 구성합니다.
        RebuildMonsterPrefabItems(validEffects);

        BringToFront();
        gameObject.SetActive(true);

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        UpdateMonsterPrefabPosition(owner, rightScreenPosition, leftScreenPosition);
    }

    private void RebuildMonsterPrefabItems(IReadOnlyList<StatusEffectRuntimeData> validEffects)
    {
        DestroyMonsterPrefabItems();

        if (validEffects == null || monsterItemPrefab == null || itemRoot == null)
            return;

        for (int i = 0; i < validEffects.Count; i++)
        {
            StatusEffectRuntimeData data = validEffects[i];
            if (data == null)
                continue;

            UnitStatusEffectTooltipItemUI item = Instantiate(monsterItemPrefab, itemRoot, false);
            RectTransform rect = item.transform as RectTransform;

            item.Set(data);
            item.gameObject.SetActive(true);
            item.transform.SetAsLastSibling();

            monsterItemInstances.Add(item);
            monsterItemRects.Add(rect);
        }
    }

    /// <summary>
    /// 생성된 몬스터 툴팁 프리팹 목록만 이동합니다.
    /// UnitStatusEffectTooltipUI와 EffectRoot의 좌표는 변경하지 않습니다.
    /// </summary>
    public void UpdateMonsterPrefabPosition(
        Object owner,
        Vector2 rightScreenPosition,
        Vector2 leftScreenPosition)
    {
        InitializeIfNeeded();

        if (monsterItemRects.Count <= 0 || itemRoot == null)
            return;

        if (monsterPrefabOwner != null && owner != null && monsterPrefabOwner != owner)
            return;

        // 기본적으로 Collider2D의 오른쪽을 기준으로 배치합니다.
        LayoutMonsterPrefabList(rightScreenPosition, UnitStatusEffectTooltipSide.Right);
        Canvas.ForceUpdateCanvases();

        // 오른쪽 배치 시 목록이 화면 오른쪽 경계를 넘으려 하면
        // Clamp로 밀어 넣지 않고 Collider2D의 왼쪽 기준으로 배치를 전환합니다.
        if (IsMonsterPrefabListOverflowingRight())
        {
            LayoutMonsterPrefabList(leftScreenPosition, UnitStatusEffectTooltipSide.Left);
            Canvas.ForceUpdateCanvases();
        }

        // 세로 방향과, 아주 좁은 해상도에서 왼쪽마저 벗어나는 예외만 최종 보정합니다.
        ClampMonsterPrefabListInsideCanvas();
    }

    private void LayoutMonsterPrefabList(
        Vector2 screenPosition,
        UnitStatusEffectTooltipSide side)
    {
        Camera uiCamera = null;
        if (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = rootCanvas.worldCamera != null ? rootCanvas.worldCamera : Camera.main;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                itemRoot,
                screenPosition,
                uiCamera,
                out Vector2 localPoint))
        {
            return;
        }

        float horizontalOffset = Mathf.Abs(statusTooltipCursorOffsetX);
        Vector2 firstItemPosition = localPoint;
        firstItemPosition.x += side == UnitStatusEffectTooltipSide.Left
            ? -horizontalOffset
            : horizontalOffset;
        firstItemPosition.y += statusTooltipCursorOffsetY;

        float accumulatedY = 0f;
        for (int i = 0; i < monsterItemRects.Count; i++)
        {
            RectTransform rect = monsterItemRects[i];
            if (rect == null)
                continue;

            if (i > 0)
            {
                RectTransform previousRect = monsterItemRects[i - 1];
                float previousHeight = previousRect != null
                    ? Mathf.Abs(previousRect.rect.height)
                    : 0f;
                float currentHeight = Mathf.Abs(rect.rect.height);

                accumulatedY += (previousHeight * 0.5f) +
                                (currentHeight * 0.5f) +
                                monsterItemVerticalSpacing;
            }

            rect.anchoredPosition = firstItemPosition + Vector2.down * accumulatedY;
        }
    }

    private bool IsMonsterPrefabListOverflowingRight()
    {
        if (!TryGetMonsterPrefabCanvasBounds(out _, out float maxX, out _, out _))
            return false;

        Rect canvasBounds = canvasRect.rect;
        float allowedMaxX = canvasBounds.xMax - statusTooltipScreenPaddingX;
        return maxX > allowedMaxX;
    }

    private bool TryGetMonsterPrefabCanvasBounds(
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        minX = float.PositiveInfinity;
        maxX = float.NegativeInfinity;
        minY = float.PositiveInfinity;
        maxY = float.NegativeInfinity;

        if (monsterItemRects.Count <= 0 || canvasRect == null)
            return false;

        bool foundAnyCorner = false;
        Vector3[] worldCorners = new Vector3[4];

        for (int rectIndex = 0; rectIndex < monsterItemRects.Count; rectIndex++)
        {
            RectTransform rect = monsterItemRects[rectIndex];
            if (rect == null)
                continue;

            rect.GetWorldCorners(worldCorners);
            for (int i = 0; i < worldCorners.Length; i++)
            {
                Vector3 canvasLocal = canvasRect.InverseTransformPoint(worldCorners[i]);
                minX = Mathf.Min(minX, canvasLocal.x);
                maxX = Mathf.Max(maxX, canvasLocal.x);
                minY = Mathf.Min(minY, canvasLocal.y);
                maxY = Mathf.Max(maxY, canvasLocal.y);
                foundAnyCorner = true;
            }
        }

        return foundAnyCorner;
    }

    /// <summary>
    /// 몬스터 상태효과 목록 전체의 실제 외곽을 Root Canvas 기준으로 검사하여
    /// 화면 밖으로 나간 경우 모든 항목을 같은 거리만큼 안쪽으로 이동합니다.
    /// </summary>
    private void ClampMonsterPrefabListInsideCanvas()
    {
        if (monsterItemRects.Count <= 0 || itemRoot == null || canvasRect == null)
            return;

        if (!TryGetMonsterPrefabCanvasBounds(
                out float minX,
                out float maxX,
                out float minY,
                out float maxY))
        {
            return;
        }

        Rect canvasBounds = canvasRect.rect;
        float edgePaddingX = statusTooltipScreenPaddingX;
        float edgePaddingY = statusTooltipScreenPaddingY;
        float allowedMinX = canvasBounds.xMin + edgePaddingX;
        float allowedMaxX = canvasBounds.xMax - edgePaddingX;
        float allowedMinY = canvasBounds.yMin + edgePaddingY;
        float allowedMaxY = canvasBounds.yMax - edgePaddingY;

        Vector2 canvasLocalCorrection = Vector2.zero;

        if (minX < allowedMinX)
            canvasLocalCorrection.x += allowedMinX - minX;
        else if (maxX > allowedMaxX)
            canvasLocalCorrection.x -= maxX - allowedMaxX;

        if (minY < allowedMinY)
            canvasLocalCorrection.y += allowedMinY - minY;
        else if (maxY > allowedMaxY)
            canvasLocalCorrection.y -= maxY - allowedMaxY;

        if (canvasLocalCorrection.sqrMagnitude <= 0.0001f)
            return;

        Vector3 worldCorrection = canvasRect.TransformVector(
            new Vector3(canvasLocalCorrection.x, canvasLocalCorrection.y, 0f));
        Vector3 parentLocalCorrection = itemRoot.InverseTransformVector(worldCorrection);
        Vector2 anchoredCorrection = new Vector2(parentLocalCorrection.x, parentLocalCorrection.y);

        for (int i = 0; i < monsterItemRects.Count; i++)
        {
            RectTransform rect = monsterItemRects[i];
            if (rect != null)
                rect.anchoredPosition += anchoredCorrection;
        }
    }

    public void HideMonsterPrefab(Object owner)
    {
        if (monsterPrefabOwner != null && owner != null && monsterPrefabOwner != owner)
            return;

        DestroyMonsterPrefabImmediate();

        if (!isVisible && canvasGroup != null)
            canvasGroup.alpha = 0f;
    }

    private void DestroyMonsterPrefabImmediate()
    {
        monsterPrefabOwner = null;
        DestroyMonsterPrefabItems();
    }

    private void DestroyMonsterPrefabItems()
    {
        for (int i = 0; i < monsterItemInstances.Count; i++)
        {
            UnitStatusEffectTooltipItemUI item = monsterItemInstances[i];
            if (item != null)
                Destroy(item.gameObject);
        }

        monsterItemInstances.Clear();
        monsterItemRects.Clear();
    }

    public void Hide(Object owner)
    {
        if (currentOwner != null && owner != null && currentOwner != owner)
            return;

        currentOwner = null;
        pinnedToOwner = false;
        pinnedStatusAnchor = null;
        cursorRightPinned = false;
        if (owner is RelicEffectTooltipText && UIPanelButton.IsMenuOrGuideOpen)
            HideImmediate();
        else
            HideWithFade();
    }

    public void UpdatePosition(Vector2 screenPosition)
    {
        UpdatePosition(screenPosition, GetSideForScreenPosition(screenPosition));
    }

    public void UpdatePosition(Vector2 screenPosition, UnitStatusEffectTooltipSide side)
    {
        InitializeIfNeeded();

        if (itemRect == null || itemParentRect == null || canvasRect == null)
            return;

        currentSide = side;

        Camera uiCamera = null;
        if (rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = rootCanvas.worldCamera != null ? rootCanvas.worldCamera : Camera.main;

        // 마우스 화면 좌표를 ItemUI의 실제 부모(EffectRoot) 로컬 좌표로 변환합니다.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                itemParentRect,
                screenPosition,
                uiCamera,
                out Vector2 localPoint))
        {
            return;
        }

        float horizontalOffset = Mathf.Abs(statusTooltipCursorOffsetX);
        Vector2 target = localPoint;
        target.x += side == UnitStatusEffectTooltipSide.Left
            ? -horizontalOffset
            : horizontalOffset;
        target.y += statusTooltipCursorOffsetY;

        // 중요: UnitStatusEffectTooltipUI(panelRect)는 움직이지 않습니다.
        // 실제로 마우스를 따라가는 것은 UnitStatusEffectTooltipItemUI뿐입니다.
        itemRect.anchoredPosition = target;

        // 레이아웃 변경이 같은 프레임에 있었다면 실제 외곽 좌표를 갱신합니다.
        Canvas.ForceUpdateCanvases();
        ClampItemInsideCanvas();
    }

    /// <summary>
    /// ItemUI의 실제 네 모서리를 Root Canvas 기준으로 검사하여
    /// 화면 밖으로 나간 만큼 ItemUI만 안쪽으로 이동시킵니다.
    /// </summary>
    private void ClampItemInsideCanvas()
    {
        ClampRectInsideCanvas(itemRect, itemParentRect);
    }

    private void ClampRectInsideCanvas(RectTransform targetRect, RectTransform targetParentRect)
    {
        if (targetRect == null || targetParentRect == null || canvasRect == null)
            return;

        Vector3[] worldCorners = new Vector3[4];
        targetRect.GetWorldCorners(worldCorners);

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity;
        float maxY = float.NegativeInfinity;

        for (int i = 0; i < worldCorners.Length; i++)
        {
            Vector3 canvasLocal = canvasRect.InverseTransformPoint(worldCorners[i]);
            minX = Mathf.Min(minX, canvasLocal.x);
            maxX = Mathf.Max(maxX, canvasLocal.x);
            minY = Mathf.Min(minY, canvasLocal.y);
            maxY = Mathf.Max(maxY, canvasLocal.y);
        }

        Rect canvasBounds = canvasRect.rect;
        // Cursor-follow tooltips use a small edge padding in screen pixels.
        // Other status tooltips retain their inspector-configured padding.
        float edgePaddingX = statusTooltipScreenPaddingX;
        float edgePaddingY = statusTooltipScreenPaddingY;
        if (cursorRightPinned && targetRect == itemRect)
        {
            float pixelsToCanvasUnits = rootCanvas != null
                ? 1f / Mathf.Max(0.0001f, rootCanvas.scaleFactor) : 1f;
            edgePaddingX = 12f * pixelsToCanvasUnits;
            edgePaddingY = 12f * pixelsToCanvasUnits;
        }
        float allowedMinX = canvasBounds.xMin + edgePaddingX;
        float allowedMaxX = canvasBounds.xMax - edgePaddingX;
        float allowedMinY = canvasBounds.yMin + edgePaddingY;
        float allowedMaxY = canvasBounds.yMax - edgePaddingY;

        Vector2 canvasLocalCorrection = Vector2.zero;

        if (minX < allowedMinX)
            canvasLocalCorrection.x += allowedMinX - minX;
        else if (maxX > allowedMaxX)
            canvasLocalCorrection.x -= maxX - allowedMaxX;

        if (minY < allowedMinY)
            canvasLocalCorrection.y += allowedMinY - minY;
        else if (maxY > allowedMaxY)
            canvasLocalCorrection.y -= maxY - allowedMaxY;

        if (canvasLocalCorrection.sqrMagnitude <= 0.0001f)
            return;

        Vector3 worldCorrection = canvasRect.TransformVector(
            new Vector3(canvasLocalCorrection.x, canvasLocalCorrection.y, 0f));
        Vector3 parentLocalCorrection = targetParentRect.InverseTransformVector(worldCorrection);

        targetRect.anchoredPosition += new Vector2(parentLocalCorrection.x, parentLocalCorrection.y);
    }

    internal UnitStatusEffectTooltipItemUI StatusItemPrefab =>
        monsterItemPrefab != null ? monsterItemPrefab : skillEffectItemPrefab;

    private void InitializeIfNeeded()
    {
        if (panelRect == null)
            panelRect = transform as RectTransform;

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        if (itemRoot == null && panelRect != null)
        {
            Transform effectRoot = panelRect.Find("EffectRoot");
            if (effectRoot != null)
                itemRoot = effectRoot as RectTransform;
        }

        if (itemView == null && itemRoot != null && StatusItemPrefab != null)
        {
            itemView = Instantiate(StatusItemPrefab, itemRoot, false);
            itemView.gameObject.SetActive(false);
        }

        itemRect = itemView != null ? itemView.transform as RectTransform : null;
        itemParentRect = itemRect != null ? itemRect.parent as RectTransform : itemRoot;

        rootCanvas = FindRootCanvasForPosition();
        canvasRect = rootCanvas != null
            ? rootCanvas.transform as RectTransform
            : transform.parent as RectTransform;

        EnsureTooltipCanvas();
    }

    private Canvas FindRootCanvasForPosition()
    {
        Canvas[] parents = GetComponentsInParent<Canvas>(true);
        if (parents == null || parents.Length == 0)
            return GetComponent<Canvas>();

        for (int i = parents.Length - 1; i >= 0; i--)
        {
            Canvas canvas = parents[i];
            if (canvas != null && canvas != tooltipCanvas)
                return canvas;
        }

        return parents[parents.Length - 1];
    }

    private void EnsureTooltipCanvas()
    {
        if (!forceTooltipToFront)
            return;

        tooltipCanvas = GetComponent<Canvas>();
        if (tooltipCanvas == null)
            tooltipCanvas = gameObject.AddComponent<Canvas>();

        tooltipCanvas.overrideSorting = true;
    }

    private void BringToFront()
    {
        transform.SetAsLastSibling();

        if (!forceTooltipToFront)
            return;

        EnsureTooltipCanvas();
        if (tooltipCanvas == null)
            return;

        // Sorting Layer takes precedence over sortingOrder. Follow the highest
        // active UI layer, then put this tooltip ahead of its canvases.
        int highestLayer = tooltipCanvas.sortingLayerID;
        int highestLayerValue = SortingLayer.GetLayerValueFromID(highestLayer);
        int highestOrder = 0;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas == tooltipCanvas ||
                canvas.transform.IsChildOf(transform))
                continue;

            int layerValue = SortingLayer.GetLayerValueFromID(canvas.sortingLayerID);
            if (layerValue > highestLayerValue)
            {
                highestLayerValue = layerValue;
                highestLayer = canvas.sortingLayerID;
                highestOrder = canvas.sortingOrder;
            }
            else if (layerValue == highestLayerValue)
            {
                highestOrder = Mathf.Max(highestOrder, canvas.sortingOrder);
            }
        }

        tooltipCanvas.overrideSorting = true;
        bool layerChanged = tooltipCanvas.sortingLayerID != highestLayer;
        tooltipCanvas.sortingLayerID = highestLayer;
        // Avoid a sorting-order feedback loop by updating only when needed.
        int targetOrder = Mathf.Min(32767, highestOrder + Mathf.Max(1, sortingOrderOffset));
        if (layerChanged || tooltipCanvas.sortingOrder != targetOrder)
            tooltipCanvas.sortingOrder = targetOrder;
    }

    private void ShowWithFade()
    {
        isVisible = true;

        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        gameObject.SetActive(true);

        if (fadeInDuration <= 0f)
        {
            canvasGroup.alpha = 1f;
            fadeCoroutine = null;
            return;
        }

        fadeCoroutine = StartCoroutine(FadeRoutine(1f, fadeInDuration, false));
    }

    private void HideWithFade()
    {
        isVisible = false;

        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        if (canvasGroup == null || canvasGroup.alpha <= 0f || fadeOutDuration <= 0f)
        {
            HideImmediate();
            return;
        }

        fadeCoroutine = StartCoroutine(FadeRoutine(0f, fadeOutDuration, true));
    }

    private IEnumerator FadeRoutine(float targetAlpha, float duration, bool hideItemAfter)
    {
        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);

            yield return null;
        }

        if (canvasGroup != null)
            canvasGroup.alpha = targetAlpha;

        if (hideItemAfter && itemView != null)
            itemView.gameObject.SetActive(false);

        fadeCoroutine = null;
    }

    private void HideImmediate()
    {
        isVisible = false;
        currentOwner = null;
        pinnedToOwner = false;
        pinnedStatusAnchor = null;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (itemView != null)
            itemView.gameObject.SetActive(false);
    }

    // 기본 피해(E_Strike)는 효과 설명 항목만 생략합니다.
    // 스킬 피해 수치와 실제 전투 효과에는 영향을 주지 않습니다.
    private static bool IsBasicStrikeTooltipEffect(StatusEffectRuntimeData data)
    {
        return data != null &&
               string.Equals(data.EffectId, "E_Strike", System.StringComparison.OrdinalIgnoreCase);
    }

    private static List<StatusEffectRuntimeData> GetValidStatusEffects(
        IReadOnlyList<StatusEffectRuntimeData> statusEffects)
    {
        List<StatusEffectRuntimeData> result = new();
        if (statusEffects == null)
            return result;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            StatusEffectRuntimeData data = statusEffects[i];
            if (StatusEffectIcon.CanDisplay(data) && !IsBasicStrikeTooltipEffect(data))
                result.Add(data);
        }

        return result;
    }

    private static StatusEffectRuntimeData GetFirstValidStatusEffect(
        IReadOnlyList<StatusEffectRuntimeData> statusEffects)
    {
        if (statusEffects == null)
            return null;

        for (int i = 0; i < statusEffects.Count; i++)
        {
            StatusEffectRuntimeData data = statusEffects[i];
            if (StatusEffectIcon.CanDisplay(data) && !IsBasicStrikeTooltipEffect(data))
                return data;
        }

        return null;
    }

    private static UnitStatusEffectTooltipSide GetSideForScreenPosition(Vector2 screenPosition)
    {
        return screenPosition.x >= Screen.width * 0.5f
            ? UnitStatusEffectTooltipSide.Left
            : UnitStatusEffectTooltipSide.Right;
    }
}
