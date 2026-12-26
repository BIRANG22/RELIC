using UnityEngine;

public class TimelineSkillHoverPopupUI : MonoBehaviour
{
    private static TimelineSkillHoverPopupUI instance;

    [Header("References")]
    [SerializeField] private RectTransform panelRect;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform itemRoot;
    [SerializeField] private TimelineSkillHoverPopupView itemPrefab;
    [SerializeField] private GameObject monsterTooltipPrefab;

    [Header("Position")]
    [SerializeField] private Vector2 screenOffset = new Vector2(0f, 70f);
    [SerializeField] private float screenPadding = 12f;
    [SerializeField] private bool moveToHoveredIcon = true;

    [Header("Sorting")]
    [SerializeField] private bool forceTooltipToFront = true;
    [SerializeField] private int sortingOrderOffset = 20;

    [Header("Visibility")]
    [SerializeField] private bool hideOnAwake = true;
    [SerializeField] private bool hideWhenNoSkill = true;

    private TimelineSkillHoverPopupView spawnedItem;
    private readonly Vector3[] popupCorners = new Vector3[4];
    private RectTransform fittedPopup;
    private Vector3 authoredPopupScale;
    private float popupFit = 1f;
    private Canvas rootCanvas;
    private Canvas popupCanvas;
    private RectTransform currentHoveredIconRect;
    private Object currentOwner;
    private bool initialized;
    public static TimelineSkillHoverPopupUI Instance
    {
        get
        {
            if (instance == null)
                instance = FindBestPopupInScene();

            if (instance != null)
                instance.InitializeIfNeeded();

            return instance;
        }
    }

    private void Awake()
    {
        if (instance == null || gameObject.activeInHierarchy)
            instance = this;

        InitializeIfNeeded();

        if (hideOnAwake)
            SetVisible(false);
    }

    private void OnValidate()
    {
        initialized = false;
        InitializeIfNeeded();
    }

    private void LateUpdate()
    {
        if (canvasGroup == null || canvasGroup.alpha <= 0f)
            return;

        if (!IsCurrentOwnerValid())
        {
            Hide();
            return;
        }

        UpdatePosition();
    }

    private void OnDisable()
    {
        ClearActiveOwner();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;

        ClearActiveOwner();
    }

    public void Show(BattleTimelinePreviewEntry entry, RectTransform hoveredIconRect)
    {
        Show(entry, hoveredIconRect, null);
    }

    public void Show(BattleTimelinePreviewEntry entry, RectTransform hoveredIconRect, Object owner)
    {
        if (entry == null)
        {
            if (hideWhenNoSkill)
                Hide(owner);

            return;
        }

        string rangeId = entry.IsMonster ? entry.MonsterSkillData?.RangeId : entry.PlayerSkillData?.RangeId;
        Sprite rangeIcon = null;
        if (!string.IsNullOrWhiteSpace(rangeId))
            DataManager.Instance?.SkillRangeIconDatabase?.TryGetIcon(rangeId.Trim(), out rangeIcon);

        Show(entry.SkillName, entry.SkillEffectDescription.Trim(), rangeIcon, hoveredIconRect, owner);
    }

    public void Show(string skillName, string effectDescription, RectTransform hoveredIconRect)
    {
        Show(skillName, effectDescription, null, hoveredIconRect, null);
    }

    private void Show(
        string skillName,
        string effectDescription,
        Sprite rangeIcon,
        RectTransform hoveredIconRect,
        Object owner)
    {
        InitializeIfNeeded();

        if (string.IsNullOrWhiteSpace(skillName) && hideWhenNoSkill)
        {
            Hide(owner);
            return;
        }

        TimelineSkillHoverPopupView item = GetOrCreateItem();
        if (item == null)
        {
            Debug.LogWarning("[TimelineSkillHoverPopupUI] No item prefab or existing popup view was found.");
            return;
        }

        BattleUiGroups.Show(gameObject);

        BringToFront();

        currentOwner = owner;
        currentHoveredIconRect = hoveredIconRect;

        item.Set(skillName, effectDescription, rangeIcon);
        SetVisible(true);

        UpdatePosition();
    }

    public void Hide()
    {
        InitializeIfNeeded();
        SetVisible(false);
        ClearActiveOwner();
    }

    public void Hide(Object owner)
    {
        if (owner != null && currentOwner != null && currentOwner != owner)
            return;

        Hide();
    }

    public static void HideCurrent()
    {
        if (Instance != null)
            Instance.Hide();
    }

    private bool IsCurrentOwnerValid()
    {
        if (currentOwner == null && currentHoveredIconRect == null)
            return true;

        if (currentOwner is Component ownerComponent)
        {
            if (ownerComponent == null || ownerComponent.gameObject == null)
                return false;

            if (!ownerComponent.gameObject.activeInHierarchy)
                return false;
        }
        else if (currentOwner is GameObject ownerObject)
        {
            if (ownerObject == null || !ownerObject.activeInHierarchy)
                return false;
        }

        if (currentHoveredIconRect != null && !currentHoveredIconRect.gameObject.activeInHierarchy)
            return false;

        return true;
    }

    private void ClearActiveOwner()
    {
        currentOwner = null;
        currentHoveredIconRect = null;
    }

    private void InitializeIfNeeded()
    {
        if (initialized)
            return;

        if (panelRect == null)
            panelRect = GetComponent<RectTransform>();

        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        if (itemRoot == null)
            itemRoot = FindChildRectTransform("TimelineRoot");

        if (itemRoot == null)
            itemRoot = FindChildRectTransform("ItemRoot");

        if (itemRoot == null)
            itemRoot = panelRect;

        rootCanvas = GetComponentInParent<Canvas>(true)?.rootCanvas;

        popupCanvas = GetComponent<Canvas>();

        if (spawnedItem == null)
            spawnedItem = GetComponentInChildren<TimelineSkillHoverPopupView>(true);

        if (spawnedItem != null && itemPrefab == null && spawnedItem.transform.parent != null)
            itemPrefab = null;

        initialized = true;
    }

    private TimelineSkillHoverPopupView GetOrCreateItem()
    {
        InitializeIfNeeded();

        if (spawnedItem != null)
            return spawnedItem;

        if (itemRoot != null)
            spawnedItem = itemRoot.GetComponentInChildren<TimelineSkillHoverPopupView>(true);

        if (spawnedItem != null)
            return spawnedItem;

        if (monsterTooltipPrefab != null)
        {
            var view = Instantiate(monsterTooltipPrefab, panelRect, false);
            var rect = (RectTransform)view.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            if (!view.TryGetComponent(out spawnedItem))
                spawnedItem = view.AddComponent<TimelineSkillHoverPopupView>();
            spawnedItem.UsePrefabLayout();
            return spawnedItem;
        }

        if (itemPrefab == null)
            return null;

        RectTransform parent = itemRoot != null ? itemRoot : panelRect;
        spawnedItem = Instantiate(itemPrefab, parent);
        spawnedItem.gameObject.name = itemPrefab.gameObject.name;
        spawnedItem.gameObject.SetActive(true);
        return spawnedItem;
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }

    private Vector2 GetScreenPosition(RectTransform hoveredIconRect)
    {
        if (hoveredIconRect == null)
            return GamepadNavigationRouter.HoverScreenPosition;

        Canvas canvas = hoveredIconRect.GetComponentInParent<Canvas>();
        Camera uiCamera = GetCanvasCamera(canvas);

        Vector3[] corners = new Vector3[4];
        hoveredIconRect.GetWorldCorners(corners);
        Vector3 center = (corners[0] + corners[2]) * 0.5f;
        return RectTransformUtility.WorldToScreenPoint(uiCamera, center);
    }

    private void UpdatePosition()
    {
        if (panelRect == null || panelRect.parent is not RectTransform parent ||
            spawnedItem == null || spawnedItem.transform is not RectTransform popup)
            return;

        Camera camera = GetCanvasCamera(rootCanvas);
        if (moveToHoveredIcon && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, GetScreenPosition(currentHoveredIconRect), camera, out Vector2 anchor))
        {
            Vector2 position = anchor + screenOffset;
            panelRect.localPosition = new Vector3(position.x, position.y, panelRect.localPosition.z);
        }

        Rect viewport = rootCanvas != null ? rootCanvas.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
        float padding = Mathf.Max(0f, screenPadding);
        viewport = Rect.MinMaxRect(viewport.xMin + padding, viewport.yMin + padding,
            viewport.xMax - padding, viewport.yMax - padding);
        if (viewport.width <= 0f || viewport.height <= 0f)
            return;

        if (fittedPopup != popup)
        {
            fittedPopup = popup;
            authoredPopupScale = popup.localScale;
            popupFit = 1f;
        }

        Rect bounds = GetPopupScreenBounds(popup, camera);
        if (bounds.width <= 0f || bounds.height <= 0f)
            return;

        float fit = Mathf.Min(1f, popupFit * Mathf.Min(viewport.width / bounds.width, viewport.height / bounds.height));
        if (!Mathf.Approximately(fit, popupFit))
        {
            popupFit = fit;
            popup.localScale = authoredPopupScale * popupFit;
            bounds = GetPopupScreenBounds(popup, camera);
        }

        float x = Mathf.Clamp(bounds.center.x, viewport.xMin + bounds.width * 0.5f,
            viewport.xMax - bounds.width * 0.5f);
        float y = Mathf.Clamp(bounds.center.y, viewport.yMin + bounds.height * 0.5f,
            viewport.yMax - bounds.height * 0.5f);
        Vector2 correctedCenter = new Vector2(x, y);
        if (correctedCenter != bounds.center &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, bounds.center, camera, out Vector2 current) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, correctedCenter, camera, out Vector2 corrected))
        {
            panelRect.localPosition += (Vector3)(corrected - current);
        }
    }

    private Rect GetPopupScreenBounds(RectTransform popup, Camera camera)
    {
        popup.GetWorldCorners(popupCorners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, popupCorners[0]);
        Vector2 max = min;
        for (int i = 1; i < popupCorners.Length; i++)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, popupCorners[i]);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Camera GetCanvasCamera(Canvas canvas)
    {
        if (canvas == null)
            return null;

        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        if (canvas.worldCamera != null)
            return canvas.worldCamera;

        return Camera.main;
    }

    private void BringToFront()
    {
        if (forceTooltipToFront)
            transform.SetAsLastSibling();

        if (!forceTooltipToFront)
            return;

        if (popupCanvas == null)
            popupCanvas = GetComponent<Canvas>();

        if (popupCanvas == null)
            popupCanvas = gameObject.AddComponent<Canvas>();

        popupCanvas.overrideSorting = true;

        Canvas parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;
        int baseOrder = parentCanvas != null ? parentCanvas.sortingOrder : 0;
        popupCanvas.sortingOrder = baseOrder + sortingOrderOffset;
    }

    private RectTransform FindChildRectTransform(string objectName)
    {
        Transform found = FindChildRecursive(transform, objectName);
        return found != null ? found as RectTransform : null;
    }

    private Transform FindChildRecursive(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrWhiteSpace(objectName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);

            if (child.name == objectName)
                return child;

            Transform found = FindChildRecursive(child, objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static TimelineSkillHoverPopupUI FindBestPopupInScene()
    {
        TimelineSkillHoverPopupUI[] popups = FindObjectsByType<TimelineSkillHoverPopupUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (popups == null || popups.Length <= 0)
            return null;

        TimelineSkillHoverPopupUI best = null;
        for (int i = 0; i < popups.Length; i++)
        {
            TimelineSkillHoverPopupUI popup = popups[i];
            if (popup == null)
                continue;

            if (popup.gameObject.activeInHierarchy)
                return popup;

            if (best == null)
                best = popup;
        }

        return best;
    }
}
