using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Components;

/// <summary>
/// ErosionSelect�� Ŭ���ϸ� ���õ� ħ�ĵ� ���̵��� 5���� ��ġ�ϰ� ���������� ǥ���մϴ�.
/// �ٽ� Ŭ���ϸ� ��� �׸��� ���ÿ� �Ʒ��� �̵���Ű�� ����ϴ�.
/// </summary>
public sealed class BattleErosionSelectedLevelsUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform content;
    [SerializeField] private GameObject erosionLevelPrefab;
    [Tooltip("ħ�ĵ� ������ DB�Դϴ�. DataManager�� ����Ǿ� ���� ������ �̰��� ���� �����ϼ���.")]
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
    [Tooltip("Ready �гο��� ������ ħ�ĵ� �������� �׻� ǥ���ϰ� ���� �� �ڵ� �����մϴ�. ��Ʋ�������� ��Ȱ�� ���·� �Ӵϴ�.")]
    [SerializeField] private bool alwaysShowInLobby;

    [Header("Lobby Ready - Auto Open")]
    [SerializeField] private bool autoOpenOnReady = true;
    [Tooltip("Optional sprite shown on the single empty slot when no erosion difficulty is selected.")]
    [SerializeField] private Sprite noDifficultyIcon;
    [Tooltip("������ ħ�ĵ� ���̵��� ���� �� ǥ�õǴ� X ������ �����Դϴ�.")]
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

    [Header("Battle Select Hover")]
    [SerializeField] private Image selectHoverLine;

    private void RefreshBattleSelectLine()
    {
        if (IsLobbySelect || HasMapTabs)
            return;

        if (selectHoverLine == null)
            selectHoverLine = transform.Find("Line")?.GetComponent<Image>();
        if (selectHoverLine == null)
            return;

        Color target = isOpen || IsBattlePointerOverSelect()
            ? new Color32(0xA9, 0xB1, 0xBE, 0xFF)
            : new Color32(0x33, 0x33, 0x33, 0xFF);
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
        if (!HasMapTabs && !IsLobbySelect) RefreshBattleSelectLine();
    }

    private CanvasGroup tooltipGroup;
    [SerializeField] private GameObject mapTooltipPrefab;
    private RectTransform mapTooltipFrame;
    private Image hoveredLine;
    private Color originalLineColor;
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
    internal bool IsErosionOpen => isOpen;
    internal bool HasGamepadSlots => entries.Count > 0;
    internal bool ShowingGamepadEffects { get; private set; } = true;
    private int focusedIndex;
    private Entry gamepadFocus;

    internal void UpdateGamepadFocus(Vector2Int step, bool toggleEffects)
    {
        if (!isOpen || entries.Count == 0) return;
        if (toggleEffects) ShowingGamepadEffects = !ShowingGamepadEffects;
        if (step != Vector2Int.zero)
        {
            Vector2 origin = entries[focusedIndex].rect.anchoredPosition;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < entries.Count; i++)
            {
                Vector2 delta = entries[i].rect.anchoredPosition - origin;
                float forward = Vector2.Dot(delta, step);
                float side = Mathf.Abs(delta.x * step.y - delta.y * step.x);
                if (forward <= 0f || side > 1f || forward >= nearest) continue;
                nearest = forward;
                focusedIndex = i;
            }
        }
        SetGamepadFocus(entries[focusedIndex]);
    }

    internal void ClearGamepadFocus() => SetGamepadFocus(null);

    private void SetGamepadFocus(Entry next)
    {
        if (gamepadFocus == next) return;
        if (gamepadFocus?.rect != null)
            gamepadFocus.rect.Find("Select")?.gameObject.SetActive(false);
        gamepadFocus = next;
        if (next != null)
            next.rect.Find("Select")?.gameObject.SetActive(true);
    }

    [Header("Map Tabs")]
    [SerializeField] private GameObject mapArea;
    [SerializeField] private Button mapButton;
    [SerializeField] private Button erosionButton;
    [SerializeField] private GameObject emptyText;
    [SerializeField] private Color selectedTabColor = new Color32(0x91, 0x86, 0x60, 0xFF);
    [SerializeField, SoundId(SoundCategory.Sfx)] private string tabClickSfxId = AudioIds.Sfx.NormalButtonClick;
    private bool tabsLocked;
    internal bool HasMapTabs => mapArea != null && mapButton != null && erosionButton != null;

    private sealed class TabVisual
    {
        internal readonly Transform root;
        private readonly Image line;
        private readonly Color normalLine;
        private readonly CanvasGroup panel, handle;

        private static CanvasGroup Group(Transform target)
        {
            return target.TryGetComponent(out CanvasGroup group)
                ? group : target.gameObject.AddComponent<CanvasGroup>();
        }

        internal TabVisual(Button button)
        {
            root = button.transform.parent;
            panel = Group(root);
            handle = Group(button.transform);
            handle.ignoreParentGroups = true;
            line = button.transform.Find("Line")?.GetComponent<Image>();
            if (line != null) normalLine = line.color;

            // Nested canvases register their graphics separately from the main canvas.
            if (root.TryGetComponent(out Canvas canvas) && !canvas.TryGetComponent<GraphicRaycaster>(out _))
                canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        internal void Apply(bool selected, bool locked, Color selectedLine)
        {
            panel.blocksRaycasts = panel.interactable = selected;
            handle.blocksRaycasts = handle.interactable = !locked;
            if (line != null) line.color = selected ? selectedLine : normalLine;
        }
    }

    private TabVisual mapVisual, erosionVisual;

    internal void ResetMapTab(bool lockForTravel = false)
    {
        if (!HasMapTabs) return;
        tabsLocked = lockForTravel;
        HideImmediate();
    }

    private void SelectMap()
    {
        if (tabsLocked) return;
        AudioManager.Instance?.PlaySfx(tabClickSfxId);
        if (isOpen) HideImmediate();
    }

    private void SelectErosion()
    {
        if (tabsLocked || !isActiveAndEnabled) return;
        AudioManager.Instance?.PlaySfx(tabClickSfxId);
        if (!isOpen) Show();
    }

    private void ApplyMapTab()
    {
        if (!HasMapTabs) return;
        if (mapVisual == null || erosionVisual == null) return;
        Transform front = isOpen ? erosionVisual.root : mapVisual.root;
        Transform back = isOpen ? mapVisual.root : erosionVisual.root;
        if (front.GetSiblingIndex() < back.GetSiblingIndex())
            front.SetSiblingIndex(back.GetSiblingIndex());
        mapVisual.Apply(!isOpen, tabsLocked, selectedTabColor);
        erosionVisual.Apply(isOpen, tabsLocked, selectedTabColor);
        if (emptyText != null) emptyText.SetActive(isOpen && entries.Count == 0);
        if (content != null) content.gameObject.SetActive(isOpen && entries.Count > 0);
    }

    private void Awake()
    {
        Bind();
        if (!HasMapTabs) return;
        mapVisual = new TabVisual(mapButton);
        erosionVisual = new TabVisual(erosionButton);
        mapButton.onClick.AddListener(SelectMap);
        erosionButton.onClick.AddListener(SelectErosion);
    }

    private void OnDestroy()
    {
        if (mapButton != null) mapButton.onClick.RemoveListener(SelectMap);
        if (erosionButton != null) erosionButton.onClick.RemoveListener(SelectErosion);
    }

    private void Update()
    {
        UpdateTooltipHover();
        UpdateTooltipFade();
        if (!HasMapTabs && !IsLobbySelect) RefreshBattleErosionScore();
    }

    private void HandleLocaleChanged(Locale locale)
    {
        if (hoveredEntry != null) SetTooltipText(hoveredEntry.data);
    }

    private void OnEnable()
    {
        Bind();
        ResetList();
        ApplyMapTab();
        BindLobbyReadyPanel();
        if (!IsLobbySelect) RefreshBattleErosionScore(true);
    }

    private void OnDisable()
    {
        UnbindLobbyReadyPanel();
        HideTooltip(true);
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
        if (ids == null || (!HasMapTabs && ids.Count == 0))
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
        // Ready �г��� ������ �����ϸ� ��ϰ� ������ ��� �ݽ��ϴ�.
        // Ready �г��� �ٽ� ������ ��ȯ �Ϸ� �� �ڵ����� ����� ǥ���մϴ�.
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
        if (IsLobbySelect || !isActiveAndEnabled) return;
        if (HasMapTabs)
        {
            if (isOpen) SelectMap(); else SelectErosion();
            return;
        }
        if (isOpen) Hide();
        else Show();
    }

    public void HideImmediate()
    {
        StopAnimation();
        HideTooltip(true);
        ResetList();
        ApplyMapTab();
    }

    internal static void BindTierLabel(Transform slot, ErosionData data)
    {
        TMP_Text label = slot.Find("Text")?.GetComponent<TMP_Text>();
        if (label == null) return;
        LocalizedTMPText.ProtectDynamicOwnership(label);
        label.text = ErosionDifficultyCatalogUI.ToRomanTier(data?.Tier ?? 0);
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
        if ((ids == null || (!HasMapTabs && ids.Count == 0)) && !IsLobbySelect)
            ids = manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds;
        if (ids == null && !IsLobbySelect && !HasMapTabs) return;
        if (HasMapTabs && (ids == null || ids.Count == 0))
        {
            isOpen = true;
            ApplyMapTab();
            return;
        }
        if (ids == null) ids = new List<string>();

        foreach (string id in new List<string>(ids))
        {
            if (string.IsNullOrWhiteSpace(id) ||
                !manager.ErosionDatabase.TryGet(id, out ErosionData data) || data == null)
                continue;

            GameObject item = Instantiate(erosionLevelPrefab, content, false);
            item.name = "ErosionLevel_" + data.DifficultyId;
            if (IsLobbySelect) BindTierLabel(item.transform, data);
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

        // ��� ���� ���� ��ġ�Ͽ� ���� ���� ��/���� �ٲ��� �ʵ��� �մϴ�.
        if (HasMapTabs)
        {
            isOpen = true;
            ApplyMapTab();
            if (entries.Count == 0) return;
        }
        else Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        if (IsLobbySelect)
        {
            entries.Sort((left, right) =>
            {
                Vector2 leftPosition = left.rect.anchoredPosition;
                Vector2 rightPosition = right.rect.anchoredPosition;
                return Mathf.Approximately(leftPosition.y, rightPosition.y)
                    ? leftPosition.x.CompareTo(rightPosition.x)
                    : rightPosition.y.CompareTo(leftPosition.y);
            });
        }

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
            if (HasMapTabs)
            {
                SetEntry(entry, Vector2.zero, 1f);
                entry.group.blocksRaycasts = true;
                entry.group.interactable = true;
                continue;
            }
            Entry previous = index > 0 ? entries[index - 1] : null;
            entry.appearanceOffset = IsLobbySelect
                ? GetReadyAppearanceOffset(entry, previous)
                : GetAppearanceOffset(entry, previous);
            SetEntry(entry, entry.appearanceOffset, 0f);
        }
        isOpen = true;
        RefreshBattleSelectLine();
        if (!HasMapTabs)
            animationRoutine = StartCoroutine(AnimateShow());
    }


    private string GetLobbySelectionSignature()
    {
        DataManager manager = DataManager.Instance;
        if (manager == null) return string.Empty;
        List<string> ids = manager.LobbyRuntimeStore?.GetOrCreate()?.SelectedErosionDifficultyIds;
        return ids == null ? string.Empty : string.Join("|", ids.ToArray());
    }

    // ��Ʋ ������ ���� ǥ�� ���� ħ�ĵ� ������ ��ȸ ��θ� ��� �гΰ� �����մϴ�.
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

        Debug.LogWarning($"[BattleErosionSelectedLevelsUI] ħ�ĵ� �������� ã�� ���߽��ϴ�. DifficultyId='{data.DifficultyId}', GroupId='{data.GroupId}'. ErosionSelect�� Erosion Icon Database �ʵ忡 DB�� �����ϼ���.", this);
        return null;
    }

    private Vector2 GetReadyAppearanceOffset(Entry entry, Entry previous)
    {
        Vector3 center = content.InverseTransformPoint(entry.rect.TransformPoint(entry.rect.rect.center));
        float startX = content.rect.xMin + appearanceBoundaryOffsetX;
        if (previous != null && Mathf.Approximately(previous.rect.anchoredPosition.y, entry.rect.anchoredPosition.y))
        {
            Vector2 previousRight = new Vector2(previous.rect.rect.xMax, previous.rect.rect.center.y);
            startX = content.InverseTransformPoint(previous.rect.TransformPoint(previousRight)).x;
        }

        Vector3 worldOffset = content.TransformVector(Vector3.right * Mathf.Min(0f, startX - center.x));
        return entry.rect.InverseTransformVector(worldOffset);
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
        RefreshBattleSelectLine();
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
        ClearGamepadFocus();
        focusedIndex = 0;
        ShowingGamepadEffects = true;
        HideTooltip(true);
        isOpen = false;
        RefreshBattleSelectLine();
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
            content = (transform.Find("Content") ?? transform.Find("Cantent")) as RectTransform;
        }
        if (erosionLevelPrefab == null && content != null)
        {
            Transform found = content.Find("ErosionLevel");
            if (found != null) erosionLevelPrefab = found.gameObject;
        }
        if (erosionLevelPrefab != null && erosionLevelPrefab.scene.IsValid())
            erosionLevelPrefab.SetActive(false);
        if (HasMapTabs && erosionTooltip == null && mapTooltipPrefab != null)
        {
            var view = Instantiate(mapTooltipPrefab, transform, false);
            erosionTooltip = (RectTransform)view.transform;
            mapTooltipFrame = view.transform.Find("Background/Back") as RectTransform ?? erosionTooltip;
            tooltipName = view.transform.Find("NameText")?.GetComponent<TMP_Text>();
            tooltipDetail = view.transform.Find("DescriptionText")?.GetComponent<TMP_Text>();
            LocalizedTMPText.ProtectDynamicOwnership(tooltipName);
            LocalizedTMPText.ProtectDynamicOwnership(tooltipDetail);
        }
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
        bool hasPointer = !GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.UsingGamepadPointer;
        if (hasPointer && gamepadFocus != null) ClearGamepadFocus();
        if (!isOpen || erosionTooltip == null || (!hasPointer && (!ShowingGamepadEffects || gamepadFocus == null)))
        {
            if (hoveredEntry != null) HideTooltip(false);
            return;
        }

        Entry target = gamepadFocus;
        if (hasPointer)
        {
            Canvas canvas = content != null ? content.GetComponentInParent<Canvas>() : null;
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 pointerPosition = GamepadNavigationRouter.HoverScreenPosition;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                if (e.data == null || e.rect == null || e.group == null || !e.group.blocksRaycasts || e.group.alpha < 0.99f) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(e.rect, pointerPosition, cam))
                {
                    target = e;
                    break;
                }
            }
        }
        if (target != hoveredEntry)
        {
            HideTooltip(false);
            hoveredEntry = target;
            if (target != null)
            {
                if (mapTooltipFrame != null)
                {
                    erosionTooltip.SetAsLastSibling();
                    hoveredLine = target.rect.Find("Line")?.GetComponent<Image>();
                    if (hoveredLine != null)
                    {
                        originalLineColor = hoveredLine.color;
                        hoveredLine.color = new Color32(0x4E, 0x66, 0xDF, 0xFF);
                    }
                }
                tooltipVisible = true;
                erosionTooltip.gameObject.SetActive(true);
                if (mapTooltipFrame == null)
                    BattleTooltipSorting.Apply(erosionTooltip.gameObject);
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
            if (mapTooltipFrame == null) SetTooltipText(hoveredEntry.data);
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
        if (tooltipDetail != null)
        {
            string description = GameDataLocalization.ErosionDescription(data);
            tooltipDetail.text = mapTooltipFrame != null
                ? SkillDescriptionFormatter.FormatDisplayNumbers(description) : description;
        }
    }

    private void PositionTooltip(RectTransform source)
    {
        if (source == null || erosionTooltip == null) return;
        if (mapTooltipFrame != null)
        {
            BattleBagPanelUI.PlaceAboveSlot(source, erosionTooltip, mapTooltipFrame);
            return;
        }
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
        if (hoveredLine != null) hoveredLine.color = originalLineColor;
        hoveredLine = null;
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
