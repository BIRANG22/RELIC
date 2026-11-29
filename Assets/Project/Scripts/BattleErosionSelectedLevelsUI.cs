using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Components;

/// <summary>
/// ErosionSelect를 클릭하면 선택된 침식도 난이도를 5개씩 배치하고 순차적으로 표시합니다.
/// 다시 클릭하면 모든 항목을 동시에 아래로 이동시키며 숨깁니다.
/// </summary>
public sealed class BattleErosionSelectedLevelsUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject erosionLevelPrefab;
    [Tooltip("침식도 아이콘 DB입니다. DataManager에 연결되어 있지 않으면 이곳에 직접 지정하세요.")]
    [SerializeField] private ErosionIconDatabase erosionIconDatabase;

    [Header("Sequential Appearance")]
    [Tooltip("Horizontal offset from the left edge of this object. Positive moves the start right, negative moves it left.")]
    [SerializeField] private float appearanceBoundaryOffsetX = 0f;
    [Min(0.01f)][SerializeField] private float appearDuration = 0.15f;
    [Min(0f)][SerializeField] private float nextInterval = 0.06f;
    [Min(0.01f)][SerializeField] private float fadeDuration = 0.125f;
    [SerializeField] private AnimationCurve moveCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Simultaneous Disappearance")]
    [Min(0.01f)][SerializeField] private float hideDuration = 0.15f;

    [Header("Erosion Tooltip")]
    [SerializeField] private RectTransform erosionTooltip;
    [SerializeField] private TMP_Text tooltipName;
    [SerializeField] private TMP_Text tooltipDetail;
    [SerializeField] private Vector2 tooltipOffset = new Vector2(20f, 0f);
    [Min(0.01f)][SerializeField] private float tooltipFadeIn = 0.12f;
    [Min(0.01f)][SerializeField] private float tooltipFadeOut = 0.05f;

    [Header("Lobby Ready Panel (Optional)")]
    [Tooltip("Ready 패널에서 선택한 침식도 아이콘을 항상 표시하고 변경 시 자동 갱신합니다. 배틀씬에서는 비활성 상태로 둡니다.")]
    [SerializeField] private bool alwaysShowInLobby;

    [Header("Lobby Ready - Auto Open")]
    [SerializeField] private bool autoOpenOnReady = true;
    [Tooltip("Optional sprite shown on the single empty slot when no erosion difficulty is selected.")]
    [SerializeField] private Sprite noDifficultyIcon;
    [Tooltip("선택한 침식도 난이도가 없을 때 표시되는 X 아이콘 색상입니다.")]
    [SerializeField] private Color noDifficultyIconColor = Color.white;
    [Tooltip("Optional explicit prefab for the no-difficulty slot. If empty, Erosion Level Prefab is reused.")]
    [SerializeField] private GameObject noDifficultySlotPrefab;

    private string displayedSelectionSignature = string.Empty;
    private LobbyEquipPanelUI lobbyReadyPanel;

    [Header("Battle Erosion Score")]
    [Tooltip("Battle scene ErosionSelect/Erosion_Value. If empty, use the direct child.")]
    [SerializeField] private TMP_Text battleErosionValueText;
    private string battleScoreSignature;
    private int displayedBattleScore = int.MinValue;

    private bool IsLobbySelect => gameObject.scene.name.ToLowerInvariant().Contains("lobby");

    [Header("Lobby Select Hover (Optional)")]
    [SerializeField] private Image selectHoverLine;
    [SerializeField] private Color selectLineNormalColor = new Color32(0x33, 0x33, 0x33, 0xFF);
    [SerializeField] private Color selectLineHoveredColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    private bool lobbyBackHovered;

    internal void HandleLobbyBackPointerEnter()
    {
        SetLobbySelectHover(true);
    }

    internal void HandleLobbyBackPointerExit()
    {
        SetLobbySelectHover(false);
    }

    internal void HandleLobbyBackPointerClick(PointerEventData eventData)
    {
        if (IsLobbySelect && eventData != null && eventData.button == PointerEventData.InputButton.Left)
            Toggle();
    }

    private void SetLobbySelectHover(bool hovered)
    {
        lobbyBackHovered = hovered;
        RefreshLobbySelectLine();
    }

    private void RefreshLobbySelectLine()
    {
        if (selectHoverLine == null)
        {
            Transform line = transform.Find("Line");
            if (line != null) selectHoverLine = line.GetComponent<Image>();
        }
        if (selectHoverLine == null) return;

        // Battle UI uses a fixed palette, independent of previously serialized
        // Inspector color values. Keep the lobby's existing configurable colors.
        bool highlighted = isOpen || lobbyBackHovered || (!IsLobbySelect && IsBattlePointerOverSelect());
        Color normal = IsLobbySelect ? selectLineNormalColor : new Color32(0x33, 0x33, 0x33, 0xFF);
        Color hovered = IsLobbySelect ? selectLineHoveredColor : new Color32(0xA9, 0xB1, 0xBE, 0xFF);
        Color target = highlighted ? hovered : normal;
        if (selectHoverLine.color != target)
            selectHoverLine.color = target;
    }

    private bool IsBattlePointerOverSelect()
    {
        Transform back = transform.Find("Back");
        RectTransform rect = (back != null ? back : transform) as RectTransform;
        if (rect == null || !rect.gameObject.activeInHierarchy) return false;
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, camera);
    }

    private void LateUpdate()
    {
        if (!IsLobbySelect) RefreshLobbySelectLine();
    }

    private void EnsureLobbyClickTarget()
    {
        // The lobby delegates clicks to Back. Battle already has its own click binding.
        if (IsLobbySelect)
        {
            Image selectImage = GetComponent<Image>();
            if (selectImage != null) selectImage.raycastTarget = false;
        }

        Transform back = transform.Find("Back");
        if (back == null) return;
        Image backImage = back.GetComponent<Image>();
        if (backImage == null) return;
        if (IsLobbySelect) backImage.raycastTarget = true;

        ErosionLobbyBackPointerRelay relay = back.GetComponent<ErosionLobbyBackPointerRelay>();
        if (relay == null) relay = back.gameObject.AddComponent<ErosionLobbyBackPointerRelay>();
        relay.Bind(this);
    }
    private CanvasGroup tooltipGroup;
    private Entry hoveredEntry;
    private float tooltipAlpha;
    private bool tooltipVisible;

    private sealed class Entry
    {
        public GameObject gameObject;
        public RectTransform rect;
        public ErosionData data;
        public CanvasGroup group;
        public RectTransform[] visuals;
        public Vector2[] origins;
        public Vector2 appearanceOffset;
    }

    private readonly List<Entry> entries = new List<Entry>();
    private Coroutine animationRoutine;
    private bool isOpen;

    private void Awake() { Bind(); EnsureLobbyClickTarget(); SetLobbySelectHover(false); }

    private void Update()
    {
        UpdateTooltipHover();
        UpdateTooltipFade();
        if (!IsLobbySelect) RefreshBattleErosionScore();
    }

    private void HandleLocaleChanged(Locale locale)
    {
        if (hoveredEntry != null) SetTooltipText(hoveredEntry.data);
    }

    private void OnEnable()
    {
        Bind();
        EnsureLobbyClickTarget();
        SetLobbySelectHover(false);
        ResetList();
        BindLobbyReadyPanel();
        if (!IsLobbySelect) RefreshBattleErosionScore(true);
    }

    private void OnDisable()
    {
        SetLobbySelectHover(false);
        UnbindLobbyReadyPanel();
        StopAnimation();
        ResetList();
    }

    // Keep the battle scene's own ErosionSelect/Erosion_Value current. Avoid
    // scene-wide name searches which can bind a different Erosion_Value object.
    private void RefreshBattleErosionScore(bool force = false)
    {
        if (IsLobbySelect) return;
        if (battleErosionValueText == null)
        {
            Transform value = transform.Find("Erosion_Value");
            if (value != null) battleErosionValueText = value.GetComponent<TMP_Text>();
        }
        if (battleErosionValueText == null) return;

        DataManager manager = DataManager.Instance;
        if (manager == null || manager.ErosionDatabase == null) return;
        List<string> ids = manager.BattleRuntimeStore?.Get()?.SelectedErosionDifficultyIds;
        if (ids == null || ids.Count == 0)
            ids = manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds;

        string signature = ids == null ? string.Empty : string.Join("|", ids);
        if (!force && signature == battleScoreSignature) return;
        int score = 0;
        if (ids != null)
        {
            foreach (string id in ids)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (manager.ErosionDatabase.TryGet(id, out ErosionData data) && data != null)
                    score += data.Score;
            }
        }
        battleScoreSignature = signature;
        if (force || displayedBattleScore != score)
        {
            DisableFixedLocalizer(battleErosionValueText);
            battleErosionValueText.text = score.ToString();
            displayedBattleScore = score;
        }
    }

    private void BindLobbyReadyPanel()
    {
        if (!IsLobbySelect || lobbyReadyPanel != null) return;
        lobbyReadyPanel = GetComponentInParent<LobbyEquipPanelUI>();
        if (lobbyReadyPanel == null)
            lobbyReadyPanel = FindFirstObjectByType<LobbyEquipPanelUI>();
        if (lobbyReadyPanel != null)
        {
            lobbyReadyPanel.OpenStateChanged += HandleLobbyReadyOpenStateChanged;
            lobbyReadyPanel.OpenTransitionCompleted += HandleLobbyReadyOpenCompleted;
        }
    }

    private void UnbindLobbyReadyPanel()
    {
        if (lobbyReadyPanel == null) return;
        lobbyReadyPanel.OpenStateChanged -= HandleLobbyReadyOpenStateChanged;
        lobbyReadyPanel.OpenTransitionCompleted -= HandleLobbyReadyOpenCompleted;
        lobbyReadyPanel = null;
    }

    private void HandleLobbyReadyOpenStateChanged(bool opened)
    {
        // Ready 패널이 닫히기 시작하면 목록과 툴팁을 즉시 닫습니다.
        // Ready 패널이 다시 열리면 전환 완료 시 자동으로 목록을 표시합니다.
        if (!opened) HideImmediate();
    }

    private void HandleLobbyReadyOpenCompleted()
    {
        if (autoOpenOnReady && isActiveAndEnabled && lobbyReadyPanel != null && lobbyReadyPanel.IsOpen && !isOpen)
            Show();
    }

    // Previous external callers may still request a data refresh.
    public void Refresh()
    {
        if (!isActiveAndEnabled) return;
        if (isOpen) Show();
    }

    public void Toggle()
    {
        if (!isActiveAndEnabled) return;
        if (isOpen) Hide();
        else Show();
    }

    public void HideImmediate()
    {
        StopAnimation();
        HideTooltip(true);
        ResetList();
    }

    private void Show()
    {
        Bind();
        StopAnimation();
        ResetList();
        if (content == null || erosionLevelPrefab == null) return;
        if (!IsLobbySelect) RefreshBattleErosionScore(true);

        DataManager manager = DataManager.Instance;
        if (manager == null || manager.ErosionDatabase == null) return;
        List<string> ids = IsLobbySelect
            ? manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds
            : manager.BattleRuntimeStore?.Get()?.SelectedErosionDifficultyIds;
        if ((ids == null || ids.Count == 0) && !IsLobbySelect)
            ids = manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds;
        if (ids == null && !IsLobbySelect) return;
        if (ids == null) ids = new List<string>();

        // Fill one row from right to left, keeping the first slot at the right edge.
        erosionLevelPrefab.SetActive(false);
        GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            grid.startCorner = GridLayoutGroup.Corner.UpperRight;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            if (IsLobbySelect)
            {
                // The Inspector owns the available width, cell size and spacing.
                float available = Mathf.Max(0f, content.rect.width - grid.padding.horizontal);
                float stride = Mathf.Max(1f, grid.cellSize.x + grid.spacing.x);
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((available + grid.spacing.x) / stride));
            }
            else
            {
                grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
                grid.constraintCount = 1;
            }
            // Preserve the configured vertical alignment.
            int verticalAlignment = (int)grid.childAlignment / 3;
            grid.childAlignment = (TextAnchor)(verticalAlignment * 3 + 2);
        }

        foreach (string id in new List<string>(ids))
        {
            if (string.IsNullOrWhiteSpace(id) ||
                !manager.ErosionDatabase.TryGet(id, out ErosionData data) || data == null)
                continue;

            GameObject item = Instantiate(erosionLevelPrefab, content, false);
            item.name = "ErosionLevel_" + data.DifficultyId;
            item.SetActive(true);

            Transform iconTransform = item.transform.Find("Icon");
            Image iconImage = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            if (iconImage != null)
            {
                Sprite icon = ResolveSelectedIcon(data);
                if (iconTransform != null)
                    iconTransform.gameObject.SetActive(true);
                iconImage.sprite = icon;
                iconImage.enabled = icon != null;
                if (icon != null)
                {
                    Color iconColor = iconImage.color;
                    iconColor.a = 1f;
                    iconImage.color = iconColor;
                    iconImage.preserveAspect = true;
                }

            }

            CanvasGroup group = item.GetComponent<CanvasGroup>();
            if (group == null) group = item.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            entries.Add(new Entry { gameObject = item, rect = item.transform as RectTransform, data = data, group = group });
        }

        // 모든 셀을 먼저 배치하여 등장 도중 줄/열이 바뀌지 않도록 합니다.
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        for (int index = 0; index < entries.Count; index++)
        {
            Entry entry = entries[index];
            int count = entry.gameObject.transform.childCount;
            entry.visuals = new RectTransform[count];
            entry.origins = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform visual = entry.gameObject.transform.GetChild(i) as RectTransform;
                entry.visuals[i] = visual;
                if (visual == null) continue;
                entry.origins[i] = visual.anchoredPosition;

            }
            entry.appearanceOffset = GetAppearanceOffset(entry, index > 0 ? entries[index - 1] : null);
            SetEntry(entry, entry.appearanceOffset, 0f);
        }
        isOpen = true;
        RefreshLobbySelectLine();
        animationRoutine = StartCoroutine(AnimateShow());
    }


    private string GetLobbySelectionSignature()
    {
        DataManager manager = DataManager.Instance;
        if (manager == null) return string.Empty;
        List<string> ids = manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds;
        return ids == null ? string.Empty : string.Join("|", ids.ToArray());
    }

    // 배틀 씬에서 실제 표시 중인 침식도 아이콘 조회 경로를 결과 패널과 공유합니다.
    public Sprite GetSelectedIconForResult(ErosionData data)
    {
        return ResolveSelectedIcon(data);
    }

    private Sprite ResolveSelectedIcon(ErosionData data)
    {
        if (data == null) return null;

        // Preserve the icon already displayed in the lobby catalog if available.
        if (ErosionDifficultyCatalogUI.TryGetDisplayedErosionIcon(data.DifficultyId, out Sprite cached) && cached != null)
            return cached;

        // A direct Inspector reference is reliable across scene changes.
        ErosionIconDatabase database = erosionIconDatabase;
        if (database == null && DataManager.Instance != null)
            database = DataManager.Instance.ErosionIconDatabase;

        if (database == null)
        {
            // Only assets placed in a Resources directory can be resolved this way.
            ErosionIconDatabase[] available = Resources.LoadAll<ErosionIconDatabase>(string.Empty);
            if (available != null && available.Length == 1)
                database = available[0];
        }

        if (database != null)
        {
            erosionIconDatabase = database;
            if (database.TryGetIcon(data, out Sprite resolved) && resolved != null)
                return resolved;
            if (database.UnavailableIcon != null)
                return database.UnavailableIcon;
        }

        Debug.LogWarning($"[BattleErosionSelectedLevelsUI] 침식도 아이콘을 찾지 못했습니다. DifficultyId='{data.DifficultyId}', GroupId='{data.GroupId}'. ErosionSelect의 Erosion Icon Database 필드에 DB를 연결하세요.", this);
        return null;
    }

    // First item starts at the configured owner boundary. Subsequent items
    // start at the previous item's left edge, at their own final row height.
    private Vector2 GetAppearanceOffset(Entry entry, Entry previous)
    {
        RectTransform owner = transform as RectTransform;
        if (owner == null || entry.rect == null) return Vector2.zero;
        Vector3 centerWorld = entry.rect.TransformPoint(entry.rect.rect.center);
        Vector3 centerInOwner = owner.InverseTransformPoint(centerWorld);
        if (previous != null && previous.rect != null)
        {
            Vector3[] corners = new Vector3[4];
            previous.rect.GetWorldCorners(corners);
            float left = float.PositiveInfinity;
            for (int i = 0; i < corners.Length; i++)
                left = Mathf.Min(left, owner.InverseTransformPoint(corners[i]).x);
            centerInOwner.x = left;
        }
        else
        {
            centerInOwner.x = owner.rect.xMin + appearanceBoundaryOffsetX;
        }
        Vector3 startWorld = owner.TransformPoint(centerInOwner);
        Vector3 localDelta = entry.rect.InverseTransformVector(startWorld - centerWorld);
        return new Vector2(localDelta.x, localDelta.y);
    }

    private IEnumerator AnimateShow()
    {
        for (int index = 0; index < entries.Count; index++)
        {
            Entry entry = entries[index];
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, appearDuration);
            float fade = Mathf.Clamp(fadeDuration, 0.01f, duration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = moveCurve != null && moveCurve.length > 0 ? moveCurve.Evaluate(t) : t;
                SetEntry(entry, entry.appearanceOffset * (1f - eased), Mathf.Clamp01(elapsed / fade));
                yield return null;
            }
            SetEntry(entry, Vector2.zero, 1f);
            entry.group.blocksRaycasts = true;
            entry.group.interactable = true;
            if (index + 1 < entries.Count && nextInterval > 0f)
                yield return new WaitForSecondsRealtime(nextInterval);
        }
        animationRoutine = null;
    }

    private void Hide()
    {
        StopAnimation();
        isOpen = false;
        RefreshLobbySelectLine();
        animationRoutine = StartCoroutine(AnimateHide());
    }

    private IEnumerator AnimateHide()
    {
        float duration = Mathf.Max(0.01f, hideDuration);
        float[] startingAlpha = new float[entries.Count];
        Vector2[] startingOffset = new Vector2[entries.Count];
        Vector2[] targetOffset = new Vector2[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            Entry entry = entries[i];
            startingAlpha[i] = entry.group.alpha;
            startingOffset[i] = entry.visuals != null && entry.visuals.Length > 0 && entry.visuals[0] != null
                ? entry.visuals[0].anchoredPosition - entry.origins[0] : Vector2.zero;
            // All entries return to the same owner boundary used by the first entry.
            targetOffset[i] = GetAppearanceOffset(entry, null);
            entry.group.blocksRaycasts = false;
            entry.group.interactable = false;
        }
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = moveCurve != null && moveCurve.length > 0 ? moveCurve.Evaluate(t) : t;
            for (int i = 0; i < entries.Count; i++)
                SetEntry(entries[i], Vector2.Lerp(startingOffset[i], targetOffset[i], eased), startingAlpha[i] * (1f - t));
            yield return null;
        }
        for (int i = 0; i < entries.Count; i++)
            SetEntry(entries[i], targetOffset[i], 0f);
        animationRoutine = null;
        ResetList();
    }

    private static void SetEntry(Entry entry, Vector2 offset, float alpha)
    {
        entry.group.alpha = alpha;
        if (entry.visuals == null) return;
        for (int i = 0; i < entry.visuals.Length; i++)
            if (entry.visuals[i] != null)
                entry.visuals[i].anchoredPosition = entry.origins[i] + offset;
    }

    private void StopAnimation()
    {
        if (animationRoutine == null) return;
        StopCoroutine(animationRoutine);
        animationRoutine = null;
    }

    private void ResetList()
    {
        isOpen = false;
        RefreshLobbySelectLine();
        foreach (Entry entry in entries)
            if (entry.gameObject != null)
            {
                entry.gameObject.SetActive(false);
                Destroy(entry.gameObject);
            }
        entries.Clear();
    }

    private void Bind()
    {
        if (content == null)
        {
            Transform found = transform.Find("Content");
            if (found != null) content = found as RectTransform;
        }
        if (erosionLevelPrefab == null && content != null)
        {
            Transform found = content.Find("ErosionLevel");
            if (found != null) erosionLevelPrefab = found.gameObject;
        }
        if (erosionLevelPrefab != null) erosionLevelPrefab.SetActive(false);
        if (erosionTooltip == null)
        {
            Transform root = transform.parent != null ? transform.parent : transform;
            Transform found = root.Find("ErosionTooltip");
            if (found != null) erosionTooltip = found as RectTransform;
        }
        if (erosionTooltip != null)
        {
            if (tooltipName == null)
            {
                Transform name = erosionTooltip.Find("Name");
                if (name != null) tooltipName = name.GetComponent<TMP_Text>();
            }
            if (tooltipDetail == null)
            {
                Transform detail = erosionTooltip.Find("Detail");
                if (detail != null) tooltipDetail = detail.GetComponent<TMP_Text>();
            }
            tooltipGroup = erosionTooltip.GetComponent<CanvasGroup>();
            if (tooltipGroup == null) tooltipGroup = erosionTooltip.gameObject.AddComponent<CanvasGroup>();
            tooltipGroup.blocksRaycasts = false;
            tooltipGroup.interactable = false;
            if (!tooltipVisible)
            {
                tooltipAlpha = 0f;
                tooltipGroup.alpha = 0f;
                erosionTooltip.gameObject.SetActive(false);
            }
            DisableFixedLocalizer(tooltipName);
            DisableFixedLocalizer(tooltipDetail);
        }
    }
    private static void DisableFixedLocalizer(TMP_Text text)
    {
        if (text == null) return;
        if (text.GetComponent<LocalizationIgnore>() == null)
            text.gameObject.AddComponent<LocalizationIgnore>();
        LocalizedTMPText localizer = text.GetComponent<LocalizedTMPText>();
        if (localizer != null) localizer.enabled = false;
        LocalizeStringEvent legacy = text.GetComponent<LocalizeStringEvent>();
        if (legacy != null) legacy.enabled = false;
    }

    private void UpdateTooltipHover()
    {
        if (!isOpen || erosionTooltip == null)
        {
            if (hoveredEntry != null) HideTooltip(false);
            return;
        }

        Canvas canvas = content != null ? content.GetComponentInParent<Canvas>() : null;
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Entry target = null;
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e.data == null || e.rect == null || e.group == null || !e.group.blocksRaycasts || e.group.alpha < 0.99f) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(e.rect, Input.mousePosition, cam))
            {
                target = e;
                break;
            }
        }
        if (target != hoveredEntry)
        {
            hoveredEntry = target;
            if (target == null) HideTooltip(false);
            else
            {
                tooltipVisible = true;
                erosionTooltip.gameObject.SetActive(true);
                // Populate after activation so fixed localizers and enable hooks cannot
                // overwrite the selected difficulty on the first presentation.
                DisableFixedLocalizer(tooltipName);
                DisableFixedLocalizer(tooltipDetail);
                SetTooltipText(target.data);
            }
        }
        if (hoveredEntry != null)
        {
            // Protect dynamically generated tooltip text from late localization
            // initialization while keeping locale changes handled normally.
            SetTooltipText(hoveredEntry.data);
            PositionTooltip(hoveredEntry.rect);
        }
    }

    private void SetTooltipText(ErosionData data)
    {
        if (data == null) return;
        string name = GameDataLocalization.ErosionName(data);
        if (string.IsNullOrWhiteSpace(name)) name = data.ErosionName;
        int tier = 0;
        string[] parts = (data.DifficultyId ?? string.Empty).Split('_');
        if (parts.Length > 1) int.TryParse(parts[1], out tier);
        if (tier < 1 || tier > 3) tier = data.Tier;
        string roman = tier == 1 ? "I" : tier == 2 ? "II" : tier == 3 ? "III" : string.Empty;
        if (tooltipName != null) tooltipName.text = string.IsNullOrEmpty(roman) ? name : name.Trim() + " " + roman;
        if (tooltipDetail != null) tooltipDetail.text = GameDataLocalization.ErosionDescription(data);
    }

    private void PositionTooltip(RectTransform source)
    {
        if (source == null || erosionTooltip == null) return;
        RectTransform parent = erosionTooltip.parent as RectTransform;
        if (parent == null) return;
        Canvas sourceCanvas = source.GetComponentInParent<Canvas>();
        Canvas targetCanvas = erosionTooltip.GetComponentInParent<Canvas>();
        Camera sourceCam = sourceCanvas != null && sourceCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? sourceCanvas.worldCamera : null;
        Camera targetCam = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? targetCanvas.worldCamera : null;
        Vector3[] corners = new Vector3[4];
        source.GetWorldCorners(corners);
        Vector3 rightCenter = (corners[2] + corners[3]) * 0.5f;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(sourceCam, rightCenter);
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, screen, targetCam, out Vector3 world)) return;
        Vector3 localOffset = parent.TransformVector(new Vector3(tooltipOffset.x, tooltipOffset.y, 0f));
        erosionTooltip.position = world + localOffset;
    }

    private void HideTooltip(bool immediate)
    {
        hoveredEntry = null;
        tooltipVisible = false;
        if (immediate)
        {
            tooltipAlpha = 0f;
            if (tooltipGroup != null) tooltipGroup.alpha = 0f;
            if (erosionTooltip != null) erosionTooltip.gameObject.SetActive(false);
        }
    }

    private void UpdateTooltipFade()
    {
        if (tooltipGroup == null || erosionTooltip == null) return;
        float duration = tooltipVisible ? tooltipFadeIn : tooltipFadeOut;
        float target = tooltipVisible ? 1f : 0f;
        tooltipAlpha = Mathf.MoveTowards(tooltipAlpha, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
        tooltipGroup.alpha = tooltipAlpha;
        if (!tooltipVisible && tooltipAlpha <= 0f && erosionTooltip.gameObject.activeSelf)
            erosionTooltip.gameObject.SetActive(false);
    }

}

// Pointer events are routed solely through Select/Back, not the Select root.
public sealed class ErosionLobbyBackPointerRelay : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    private BattleErosionSelectedLevelsUI owner;

    public void Bind(BattleErosionSelectedLevelsUI target) => owner = target;

    public void OnPointerEnter(PointerEventData eventData) => owner?.HandleLobbyBackPointerEnter();
    public void OnPointerExit(PointerEventData eventData) => owner?.HandleLobbyBackPointerExit();
    public void OnPointerClick(PointerEventData eventData) => owner?.HandleLobbyBackPointerClick(eventData);
}
