using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Components;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>Builds the lobby erosion catalog from the GameData Erosion sheet.</summary>
public sealed class ErosionDifficultyCatalogUI : MonoBehaviour
{
    // 로비 Erosion_Catalog에 실제로 표시된 최종 아이콘을 씬 전환 후에도 재사용합니다.
    // 배틀 ErosionSlot은 DB를 다시 추측하지 않고 이 최종 표시 결과를 우선 사용합니다.
    private static readonly Dictionary<string, Sprite> displayedErosionIcons =
        new(StringComparer.OrdinalIgnoreCase);

    [Header("Auto Bind")]
    [SerializeField] private Transform catalogGroup;
    [SerializeField] private RectTransform levelPrefab;
    [SerializeField] private TMP_Text[] catalogHeaders;
    [SerializeField, Min(1)] private int finalHeaderColumnSpan = 1;
    [SerializeField, Min(0f)] private float columnSpacing = 50f;
    [SerializeField, Min(1f)] private float rowHeight = 140f;
    [SerializeField, Min(0f)] private float catalogSidePadding = 15f;
    [Tooltip("ErosionSelectPanel/Erosion_Value입니다. 총 난이도 점수 1점당 재화/경험치 획득량이 1%씩 증가합니다.")]
    [SerializeField] private TMP_Text erosionValueText;
    [Tooltip("ErosionSelectPanel/Select/Erosion_Value입니다. 현재 선택한 난이도 점수의 합계를 표시합니다.")]
    [SerializeField] private TMP_Text selectedScoreValueText;
    [SerializeField] private bool autoBindOnAwake = true;

    [Header("Region Focus")]
    [SerializeField] private Graphic catalogRegionLine;
    [SerializeField] private Graphic selectedRegionLine;
    private static readonly Color InactiveRegionLineColor = new Color32(0xA3, 0xA9, 0xB3, 0xFF);

    [Header("Colors")]
    [FormerlySerializedAs("selectedBaskColor")]
    [SerializeField] private Color selectedBackColor = new Color32(0x76, 0x00, 0x00, 0xFF);
    [SerializeField] private Color groupDimmedColor = new Color32(0x77, 0x77, 0x77, 0xFF);

    [FormerlySerializedAs("hoverBaskColor")]
    [SerializeField] private Color hoverBackColor = new Color32(0x19, 0x2B, 0x46, 0xFF);
    internal Color HoverBackColor => hoverBackColor;

    [Header("Selected Erosion Slots")]
    [SerializeField] private GameObject erosionSlotPrefab;
    [SerializeField] private Transform erosionSlotContent;
    [SerializeField] private ScrollRect erosionSlotScrollRect;
    [SerializeField] private Button clearErosionButton;
    [SerializeField] private TMP_Text clearErosionLabel;
    [SerializeField] private TMP_Text clearErosionHint;

    [Header("Erosion Tooltip")]
    [Tooltip("각 침식도 Level에 마우스를 올렸을 때 표시할 TooltipPanel입니다. 비워두면 씬에서 자동으로 찾습니다.")]
    [SerializeField] private GameObject tooltipPanel;
    [Tooltip("TooltipPanel 아래에서 침식 효과 문구를 표시할 ErosionText입니다. 비워두면 자동으로 찾습니다.")]
    [SerializeField] private TMP_Text tooltipErosionText;
    [Tooltip("호버한 침식도 아이콘 기준 툴팁 X 오프셋입니다.")]
    [SerializeField] private float tooltipOffsetX = 120f;
    [Tooltip("호버한 침식도 아이콘 기준 툴팁 Y 오프셋입니다.")]
    [SerializeField] private float tooltipOffsetY = 0f;
    [Tooltip("툴팁이 나타나는 페이드 시간입니다.")]
    [Min(0f)]
    [SerializeField] private float tooltipFadeInDuration = 0.12f;
    [Tooltip("툴팁이 사라지는 페이드 시간입니다.")]
    [Min(0f)]
    [SerializeField] private float tooltipFadeOutDuration = 0.10f;

    [Header("Hover")]
    [Min(1f)]
    [SerializeField] private float hoverIconScale = 1.1f;
    [Min(0f)]
    [SerializeField] private float hoverScaleDuration = 0.12f;

    [Header("Score Animation")]
    [Tooltip("점수가 1씩 증가/감소하는 간격입니다.")]
    [Min(0.01f)]
    [SerializeField] private float scoreStepInterval = 0.06f;
    [SerializeField] private bool useUnscaledTime = true;

    private const int ScoreRowCount = 3;
    private readonly List<ErosionDifficultyLevelItemUI> levelItems = new();
    private readonly List<RectTransform> generatedRows = new();
    private readonly List<(TMP_Text Label, ErosionData Data)> generatedHeaders = new();
    private readonly Dictionary<string, GameObject> erosionSlotInstances = new(StringComparer.OrdinalIgnoreCase);

    private int targetScore;
    private int displayedScore;
    private Coroutine scoreRoutine;
    private ErosionDifficultyLevelItemUI tooltipOwnerItem;
    private CanvasGroup tooltipCanvasGroup;
    private Coroutine tooltipFadeRoutine;

    public int CurrentScore => targetScore;
    internal bool HasSelectedErosionSlots => erosionSlotInstances.Count > 0;
    internal TMP_Text ClearErosionHint => clearErosionHint;
    internal Button ClearErosionButton => clearErosionButton;

    private void Awake()
    {
        // Inspector에 적힌 기본 문구가 런타임 초기화 전에 노출되지 않도록
        // 가장 먼저 Erosion_Value의 소유권을 확보하고 0% 상태로 초기화합니다.
        ResolveErosionValueText();
        EnsureDynamicErosionValueTextOwnership();
        ApplyDisplayedScoreImmediately(0);

        AutoBindTooltipIfNeeded();
        HideErosionTooltipImmediate();
        ProtectDynamicErosionText(clearErosionLabel);
        ProtectDynamicErosionText(clearErosionHint);

        if (autoBindOnAwake)
            AutoBind();
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        if (clearErosionButton != null)
            clearErosionButton.onClick.AddListener(RequestClearSelectedErosions);
        RefreshClearErosionLabel();
        UpdateClearErosionAvailability();
        ResolveErosionValueText();
        EnsureDynamicErosionValueTextOwnership();
        // 패널이 다시 켜질 때 Inspector 기본 텍스트가 잠깐 보이지 않도록 먼저 0%로 덮습니다.
        ApplyDisplayedScoreImmediately(0);

        AutoBindTooltipIfNeeded();
        HideErosionTooltipImmediate();
        RefreshAllVisuals();

        // AutoBind/런타임 복원 전이라면 0, 이미 복원된 상태라면 현재 선택 점수를 표시합니다.
        ApplyDisplayedScoreImmediately(targetScore);
    }

    private void LateUpdate()
    {
        SetRegionLineFocused(catalogRegionLine, GamepadNavigationRouter.IsGamepadFocused(catalogGroup));
        SetRegionLineFocused(selectedRegionLine, GamepadNavigationRouter.IsGamepadFocused(erosionSlotContent));
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
        if (clearErosionButton != null)
            clearErosionButton.onClick.RemoveListener(RequestClearSelectedErosions);
        if (clearErosionHint != null)
            clearErosionHint.gameObject.SetActive(false);
        HideErosionTooltipImmediate();
        SetRegionLineFocused(catalogRegionLine, false);
        SetRegionLineFocused(selectedRegionLine, false);
    }

    private static void SetRegionLineFocused(Graphic line, bool focused)
    {
        if (line == null)
            return;

        Color color = focused ? Color.white : InactiveRegionLineColor;
        color.a = line.color.a;
        if (line.color != color)
            line.color = color;
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
    }

    private void OnSelectedLocaleChanged(Locale locale)
    {
        if (!isActiveAndEnabled || locale == null ||
            locale != LocalizationSettings.SelectedLocale)
            return;

        // Keep the current animated value: language changes must not reset the score.
        ResolveErosionValueText();
        ApplyErosionValueTexts(displayedScore);
        RefreshClearErosionLabel();
        foreach (var (label, data) in generatedHeaders)
            label.text = GameDataLocalization.ErosionName(data);
    }

    [ContextMenu("Auto Bind Erosion Difficulty UI")]
    public void AutoBind()
    {
        if (!Application.isPlaying)
            return;

        if (catalogGroup == null)
            catalogGroup = FindTransformRecursive(transform, "CatalogGroup");

        ResolveErosionValueText();
        EnsureDynamicErosionValueTextOwnership();

        AutoBindSelectedSlotScroll();

        if (catalogGroup == null || levelPrefab == null)
        {
            Debug.LogWarning("[ErosionDifficultyCatalogUI] Catalog Group or Level Prefab is missing.", this);
            return;
        }

        if (DataManager.Instance == null || DataManager.Instance.ErosionDatabase == null)
        {
            Debug.LogWarning("[ErosionDifficultyCatalogUI] ErosionDatabase가 준비되지 않았습니다.", this);
            return;
        }

        BuildCatalog(DataManager.Instance.ErosionDatabase.GetAll());

        RestoreSelectedErosionsFromRuntime();
        UpdateAllGroupDimStates();
        RecalculateTargetScore(false);
        RefreshAllVisuals();
        RefreshErosionSlotInstances();
        ApplyDisplayedScoreImmediately(targetScore);
    }

    internal void RequestClearSelectedErosions()
    {
        UIManager manager = UIManager.Instance;
        if (manager != null && manager.IsConfirmDialogOpen)
            return;

        if (!HasSelectedErosionSlots)
        {
            SettingWarningUI.ShowMessage(GetResetText("warning.erosion.no_conditions_to_reset",
                "\uCD08\uAE30\uD654\uD560 \uCE68\uC2DD \uC870\uAC74\uC774 \uC5C6\uC2B5\uB2C8\uB2E4.",
                "There are no erosion conditions to reset."));
            return;
        }

        if (manager == null)
            return;

        string message = GetResetText("ui.erosion.confirm_reset",
            "\uC120\uD0DD\uD55C \uCE68\uC2DD \uC870\uAC74\uC744 \uCD08\uAE30\uD654\uD560\uAE4C\uC694?",
            "Reset the selected erosion conditions?");
        manager.ShowConfirmDialog(message,
            () =>
            {
                manager.HideConfirmDialog();
                if (isActiveAndEnabled)
                    ClearSelectedErosions();
            },
            manager.HideConfirmDialog);
    }

    private void ClearSelectedErosions()
    {
        foreach (ErosionDifficultyLevelItemUI item in levelItems)
            if (item.IsSelected)
                item.SetSelected(false);

        UpdateAllGroupDimStates();
        RecalculateTargetScore(false);
        SaveSelectedErosionsToRuntime();
        RefreshErosionSlotInstances();
    }

    private void RefreshClearErosionLabel()
    {
        if (clearErosionLabel == null)
            return;

        LocaleTMPFontGuard.PrepareLocalized(clearErosionLabel, LocalizationSettings.SelectedLocale);
        clearErosionLabel.text = GetResetText("ui.erosion.reset", "\uCD08\uAE30\uD654", "Reset");
    }

    private static string GetResetText(string key, string korean, string english)
    {
        Locale locale = LocalizationSettings.SelectedLocale;
        string localized = GameLocalization.GetForLocale(key, string.Empty, locale);
        if (!string.IsNullOrEmpty(localized))
            return localized;

        return locale == null || locale.Identifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase)
            ? korean
            : english;
    }

    private void UpdateClearErosionAvailability()
    {
        bool available = HasSelectedErosionSlots;
        if (clearErosionButton != null)
            clearErosionButton.interactable = available;
        if (clearErosionLabel != null)
            clearErosionLabel.color = available ? Color.white : InactiveRegionLineColor;
        if (clearErosionHint != null)
            clearErosionHint.color = available ? Color.white : InactiveRegionLineColor;
    }

    public void OnLevelClicked(ErosionDifficultyLevelItemUI item)
    {
        if (item == null || !item.IsSelectable || item.DifficultyData == null)
            return;

        if (item.IsExclusive)
        {
            if (item.IsSelected)
            {
                item.SetSelected(false);
            }
            else
            {
                List<ErosionDifficultyLevelItemUI> peers = FindGroupPeers(item.GroupId);
                for (int i = 0; i < peers.Count; i++)
                {
                    ErosionDifficultyLevelItemUI peer = peers[i];
                    if (peer != null && peer != item && peer.IsSelected)
                        peer.SetSelected(false);
                }

                item.SetSelected(true);
            }

            UpdateGroupDimStates(item.GroupId);
        }
        else
        {
            item.SetSelected(!item.IsSelected);
        }

        RecalculateTargetScore(true);
        SaveSelectedErosionsToRuntime();
        RefreshErosionSlotInstances();
    }

    internal void ShowErosionTooltip(ErosionDifficultyLevelItemUI item)
    {
        if (item == null || item.DifficultyData == null)
            return;

        AutoBindTooltipIfNeeded();
        if (tooltipPanel == null || tooltipErosionText == null)
            return;

        // TooltipPanel의 ErosionText는 동적으로 갱신되는 텍스트입니다.
        // 고정 LocalizedTMPText가 아니라 현재 호버한 ErosionData의 로컬라이징 결과를 직접 사용합니다.
        string effectText = GameDataLocalization.ErosionDescription(item.DifficultyData);
        if (string.IsNullOrWhiteSpace(effectText))
        {
            HideErosionTooltip(item);
            return;
        }

        tooltipOwnerItem = item;
        tooltipErosionText.text = effectText;
        UpdateTooltipPosition(item);
        FadeTooltipToVisible();
    }

    private void UpdateTooltipPosition(ErosionDifficultyLevelItemUI item)
    {
        if (tooltipPanel == null || item == null)
            return;

        RectTransform tooltipRect = tooltipPanel.transform as RectTransform;
        RectTransform parentRect = tooltipRect != null ? tooltipRect.parent as RectTransform : null;
        if (tooltipRect == null || parentRect == null)
            return;

        // Level01_1~8 / Level02_1~8 / Level03_1~8 안의 실제 Icon을 기준점으로 사용합니다.
        // Screen 좌표를 거치지 않고 같은 Canvas 계층의 World -> Parent Local 좌표로 직접 변환하여
        // 해상도 및 CanvasScaler 설정이 달라져도 아이콘과 툴팁 사이의 UI 간격을 일정하게 유지합니다.
        Transform iconTransform = FindTransformRecursive(item.transform, "Icon");
        RectTransform anchorRect = iconTransform as RectTransform ?? item.transform as RectTransform;
        if (anchorRect == null)
            return;

        Vector3[] corners = new Vector3[4];
        anchorRect.GetWorldCorners(corners);

        // Icon의 오른쪽 중앙을 툴팁 기준점으로 사용합니다.
        Vector3 anchorWorldPosition = (corners[2] + corners[3]) * 0.5f;
        Vector3 anchorLocalPosition = parentRect.InverseTransformPoint(anchorWorldPosition);
        anchorLocalPosition.x += tooltipOffsetX;
        anchorLocalPosition.y += tooltipOffsetY;
        anchorLocalPosition.z = tooltipRect.localPosition.z;

        tooltipRect.localPosition = anchorLocalPosition;
    }

    internal void HideErosionTooltip(ErosionDifficultyLevelItemUI item)
    {
        if (tooltipOwnerItem != null && tooltipOwnerItem != item)
            return;

        HideErosionTooltip();
    }

    private void HideErosionTooltip()
    {
        tooltipOwnerItem = null;

        // Erosion_Catalog 자체가 닫히는 중에는 이 MonoBehaviour가 이미
        // 비활성 상태이므로 코루틴을 시작할 수 없습니다. 이 경우에는
        // 페이드아웃 대신 즉시 숨겨 Coroutine couldn't be started 오류를 막습니다.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            HideErosionTooltipImmediate();
            return;
        }

        FadeTooltipToHidden();
    }

    private void FadeTooltipToVisible()
    {
        AutoBindTooltipIfNeeded();
        if (tooltipPanel == null || tooltipCanvasGroup == null)
            return;

        if (tooltipFadeRoutine != null)
        {
            StopCoroutine(tooltipFadeRoutine);
            tooltipFadeRoutine = null;
        }

        if (!tooltipPanel.activeSelf)
        {
            tooltipPanel.SetActive(true);
            tooltipCanvasGroup.alpha = 0f;
        }

        tooltipCanvasGroup.interactable = false;
        tooltipCanvasGroup.blocksRaycasts = false;

        if (tooltipFadeInDuration <= 0f)
        {
            tooltipCanvasGroup.alpha = 1f;
            return;
        }

        if (tooltipCanvasGroup.alpha >= 0.999f)
        {
            tooltipCanvasGroup.alpha = 1f;
            return;
        }

        tooltipFadeRoutine = StartCoroutine(FadeTooltipRoutine(1f, tooltipFadeInDuration, false));
    }

    private void FadeTooltipToHidden()
    {
        AutoBindTooltipIfNeeded();
        if (tooltipPanel == null || tooltipCanvasGroup == null)
            return;

        if (tooltipFadeRoutine != null)
        {
            StopCoroutine(tooltipFadeRoutine);
            tooltipFadeRoutine = null;
        }

        if (!tooltipPanel.activeSelf)
        {
            tooltipCanvasGroup.alpha = 0f;
            return;
        }

        if (tooltipFadeOutDuration <= 0f)
        {
            tooltipCanvasGroup.alpha = 0f;
            tooltipPanel.SetActive(false);
            return;
        }

        tooltipFadeRoutine = StartCoroutine(FadeTooltipRoutine(0f, tooltipFadeOutDuration, true));
    }

    private IEnumerator FadeTooltipRoutine(float targetAlpha, float duration, bool deactivateWhenDone)
    {
        float startAlpha = tooltipCanvasGroup != null ? tooltipCanvasGroup.alpha : 0f;
        float elapsed = 0f;

        while (tooltipCanvasGroup != null && elapsed < duration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float t = duration <= 0f ? 1f : Mathf.Clamp01(elapsed / duration);
            tooltipCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        if (tooltipCanvasGroup != null)
            tooltipCanvasGroup.alpha = targetAlpha;

        if (deactivateWhenDone && tooltipPanel != null && tooltipOwnerItem == null)
            tooltipPanel.SetActive(false);

        tooltipFadeRoutine = null;
    }

    private void HideErosionTooltipImmediate()
    {
        tooltipOwnerItem = null;

        if (tooltipFadeRoutine != null)
        {
            StopCoroutine(tooltipFadeRoutine);
            tooltipFadeRoutine = null;
        }

        AutoBindTooltipIfNeeded();

        if (tooltipCanvasGroup != null)
        {
            tooltipCanvasGroup.alpha = 0f;
            tooltipCanvasGroup.interactable = false;
            tooltipCanvasGroup.blocksRaycasts = false;
        }

        if (tooltipPanel != null && tooltipPanel.activeSelf)
            tooltipPanel.SetActive(false);
    }

    private void AutoBindTooltipIfNeeded()
    {
        if (tooltipPanel == null)
        {
            Transform root = transform.root;
            Transform found = FindTransformRecursive(root, "TooltipPanel");
            if (found != null)
                tooltipPanel = found.gameObject;
        }

        if (tooltipErosionText == null && tooltipPanel != null)
        {
            Transform erosionText = FindTransformRecursive(tooltipPanel.transform, "ErosionText");
            if (erosionText != null)
                tooltipErosionText = erosionText.GetComponent<TMP_Text>() ?? erosionText.GetComponentInChildren<TMP_Text>(true);
        }

        if (tooltipPanel != null && tooltipCanvasGroup == null)
        {
            tooltipCanvasGroup = tooltipPanel.GetComponent<CanvasGroup>();
            if (tooltipCanvasGroup == null)
                tooltipCanvasGroup = tooltipPanel.AddComponent<CanvasGroup>();

            tooltipCanvasGroup.interactable = false;
            tooltipCanvasGroup.blocksRaycasts = false;
        }

        EnsureDynamicTooltipTextOwnership();
    }

    /// <summary>
    /// ErosionText는 현재 호버한 침식도에 따라 내용이 바뀌는 동적 텍스트입니다.
    /// Inspector에 남아 있는 고정 LocalizedTMPText가 내용을 다시 덮어쓰지 않도록 정리합니다.
    /// </summary>
    private void EnsureDynamicTooltipTextOwnership()
    {
        if (tooltipErosionText == null)
            return;

        GameObject target = tooltipErosionText.gameObject;
        if (target.GetComponent<LocalizationIgnore>() == null)
            target.AddComponent<LocalizationIgnore>();
        if (target.GetComponent<LocalizationAutoBindingIgnore>() == null)
            target.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText fixedLocalizer = target.GetComponent<LocalizedTMPText>();
        if (fixedLocalizer != null)
        {
            fixedLocalizer.enabled = false;
            Destroy(fixedLocalizer);
        }

        DynamicLocalizedTMPText dynamicLocalizer = target.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicLocalizer != null)
        {
            dynamicLocalizer.enabled = false;
            Destroy(dynamicLocalizer);
        }

        LocalizeStringEvent legacyLocalizer = target.GetComponent<LocalizeStringEvent>();
        if (legacyLocalizer != null)
        {
            legacyLocalizer.enabled = false;
            Destroy(legacyLocalizer);
        }
    }

    private void BuildCatalog(IReadOnlyList<ErosionData> entries)
    {
        HideErosionTooltipImmediate();
        levelItems.Clear();
        ClearAllErosionSlotInstances();
        foreach (RectTransform row in generatedRows)
            RetireGeneratedObject(row);
        generatedRows.Clear();
        foreach (var (label, _) in generatedHeaders)
            RetireGeneratedObject(label.transform);
        generatedHeaders.Clear();

        int headerCount = catalogHeaders != null ? catalogHeaders.Length : 0;
        int namedColumns = headerCount > 0 ? headerCount - 1 + finalHeaderColumnSpan : 0;
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int column = 1; column <= namedColumns; column++)
            columns.Add(GetLegacyCatalogId(column), column);

        var slots = new Dictionary<Vector2Int, ErosionData>();
        foreach (ErosionData data in entries)
        {
            if (data == null || string.IsNullOrWhiteSpace(data.DifficultyId) ||
                data.Tier < 1 || data.Tier > ScoreRowCount)
                continue;

            string catalogId = GetCatalogId(data);
            if (!columns.TryGetValue(catalogId, out int column))
            {
                column = columns.Count + 1;
                columns.Add(catalogId, column);
            }

            var position = new Vector2Int(column, -data.Tier);
            if (!slots.TryAdd(position, data))
                Debug.LogWarning($"[ErosionDifficultyCatalogUI] Duplicate cell for {catalogId}, tier {data.Tier}: {data.DifficultyId}.", this);
        }

        float cellWidth = levelPrefab.rect.width;
        float columnPitch = cellWidth + columnSpacing;
        float rowWidth = Mathf.Max(0f, columns.Count * columnPitch - columnSpacing);
        var group = (RectTransform)catalogGroup;
        var layout = group.GetComponent<VerticalLayoutGroup>();
        float leftPadding = layout != null ? layout.padding.left : 0f;
        float rightPadding = layout != null ? layout.padding.right : 0f;
        float groupWidth = leftPadding + rowWidth + rightPadding;
        group.anchorMin = new Vector2(0f, group.anchorMin.y);
        group.anchorMax = new Vector2(0f, group.anchorMax.y);
        group.anchoredPosition = new Vector2(catalogSidePadding + groupWidth * group.pivot.x, group.anchoredPosition.y);
        group.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, groupWidth);
        var content = (RectTransform)group.parent;
        ScrollRect scroll = content.GetComponentInParent<ScrollRect>();
        float viewportWidth = scroll != null && scroll.viewport != null
            ? scroll.viewport.rect.width
            : content.rect.width;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            Mathf.Max(viewportWidth, groupWidth + catalogSidePadding * 2f));

        var columnTitles = new ErosionData[columns.Count];
        for (int tier = 1; tier <= ScoreRowCount; tier++)
        {
            var row = new GameObject($"Tier{tier:00}", typeof(RectTransform)).GetComponent<RectTransform>();
            row.gameObject.layer = catalogGroup.gameObject.layer;
            row.SetParent(catalogGroup, false);
            row.sizeDelta = new Vector2(rowWidth, rowHeight);
            generatedRows.Add(row);

            for (int column = 1; column <= columns.Count; column++)
            {
                var position = new Vector2Int(column, -tier);
                if (!slots.TryGetValue(position, out ErosionData data))
                    continue;

                ErosionData title = columnTitles[column - 1];
                if (title == null || (!title.Selectable && data.Selectable))
                    columnTitles[column - 1] = data;

                RectTransform cell = Instantiate(levelPrefab, row, false);
                cell.name = data.DifficultyId;
                cell.anchorMin = cell.anchorMax = new Vector2(0f, 1f);
                cell.anchoredPosition = new Vector2(cellWidth * 0.5f + (column - 1) * columnPitch, -rowHeight * 0.5f);

                if (!cell.TryGetComponent(out ErosionDifficultyLevelItemUI item))
                    item = cell.gameObject.AddComponent<ErosionDifficultyLevelItemUI>();

                Sprite icon = ResolveErosionIcon(data);
                item.Initialize(this, data, icon, selectedBackColor, groupDimmedColor,
                    hoverIconScale, hoverScaleDuration, position);
                CacheDisplayedErosionIcon(data, item.IconSprite);
                levelItems.Add(item);
            }
        }

        if (headerCount > 0 && catalogHeaders[0] != null)
        {
            TMP_Text template = catalogHeaders[0];
            var headerRoot = (RectTransform)template.transform.parent;
            for (int column = namedColumns + 1; column <= columns.Count; column++)
            {
                ErosionData data = columnTitles[column - 1];
                if (data == null)
                    continue;

                TMP_Text label = Instantiate(template, headerRoot, false);
                label.name = GetCatalogId(data);
                if (label.TryGetComponent(out LocalizedTMPText localizer))
                    localizer.enabled = false;
                Vector2 position = label.rectTransform.anchoredPosition;
                position.x = catalogSidePadding + leftPadding + cellWidth * 0.5f +
                             (column - 1) * columnPitch - headerRoot.anchoredPosition.x;
                label.rectTransform.anchoredPosition = position;
                label.text = GameDataLocalization.ErosionName(data);
                generatedHeaders.Add((label, data));
            }

            for (int index = 0; index < headerCount; index++)
            {
                TMP_Text label = catalogHeaders[index];
                if (label == null)
                    continue;

                int lastColumn = index == headerCount - 1 ? namedColumns : index + 1;
                bool hasEntries = false;
                for (int column = index + 1; column <= lastColumn; column++)
                    hasEntries |= columnTitles[column - 1] != null;
                label.gameObject.SetActive(hasEntries);
            }

            foreach (var (label, _) in generatedHeaders)
                label.gameObject.SetActive(true);
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(group);
    }

    private static string GetCatalogId(ErosionData data)
    {
        if (!string.IsNullOrWhiteSpace(data.CatalogId))
            return data.CatalogId.Trim();

        // Existing workbook rows use LevelXX_N to identify their display column.
        // SelectionMode and GroupId still control which entries can be combined.
        if (!string.IsNullOrEmpty(data.SlotName))
        {
            int separator = data.SlotName.LastIndexOf('_');
            if (separator >= 0 && int.TryParse(data.SlotName.Substring(separator + 1), out int column) && column > 0)
                return GetLegacyCatalogId(column);
        }

        return string.IsNullOrWhiteSpace(data.GroupId) ? data.DifficultyId.Trim() : data.GroupId.Trim();
    }

    private static string GetLegacyCatalogId(int column) => $"Catalog{column:00}";

    private static void RetireGeneratedObject(Transform target)
    {
        target.gameObject.SetActive(false);
        target.SetParent(null, false);
        Destroy(target.gameObject);
    }

    private static void CacheDisplayedErosionIcon(ErosionData data, Sprite icon)
    {
        if (data == null || icon == null || string.IsNullOrWhiteSpace(data.DifficultyId))
            return;

        displayedErosionIcons[data.DifficultyId.Trim()] = icon;
    }

    /// <summary>
    /// 로비 Erosion_Catalog에 실제로 표시된 최종 Sprite를 반환합니다.
    /// 씬 전환 뒤 배틀 ErosionSlot에서 동일한 아이콘을 그대로 사용하기 위한 캐시입니다.
    /// </summary>
    public static bool TryGetDisplayedErosionIcon(string difficultyId, out Sprite icon)
    {
        icon = null;
        if (string.IsNullOrWhiteSpace(difficultyId))
            return false;

        return displayedErosionIcons.TryGetValue(difficultyId.Trim(), out icon) && icon != null;
    }

    /// <summary>
    /// 로비 패널을 한 번도 열지 않았더라도 전투 진입 직전에 로드된 카탈로그의
    /// 실제 Icon Sprite를 캐시에 저장합니다. 비활성 오브젝트도 포함합니다.
    /// </summary>
    public static void PrepareLoadedCatalogIconCacheForBattleStart()
    {
        ErosionDifficultyCatalogUI[] catalogs = UnityEngine.Object.FindObjectsByType<ErosionDifficultyCatalogUI>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < catalogs.Length; i++)
        {
            ErosionDifficultyCatalogUI catalog = catalogs[i];
            if (catalog != null)
                catalog.PrepareIconCacheForBattleStart();
        }
    }

    private void PrepareIconCacheForBattleStart()
    {
        ErosionDatabase database = DataManager.Instance != null ? DataManager.Instance.ErosionDatabase : null;
        if (database == null)
            return;

        foreach (ErosionData data in database.GetAll())
        {
            if (data != null && data.Selectable &&
                !TryGetDisplayedErosionIcon(data.DifficultyId, out _) &&
                TryResolveErosionIcon(data, out Sprite icon))
                CacheDisplayedErosionIcon(data, icon);
        }
    }

    /// <summary>
    /// 로비 카탈로그에 표시된 Sprite를 사용할 수 없는 특수 진입 경로에서만
    /// DataManager에 연결된 ErosionIconDatabase를 보조 fallback으로 조회합니다.
    /// </summary>
    public static bool TryResolveErosionIcon(ErosionData data, out Sprite icon)
    {
        icon = null;

        ErosionIconDatabase iconDatabase = DataManager.Instance != null
            ? DataManager.Instance.ErosionIconDatabase
            : null;

        if (data == null || !data.Selectable)
        {
            icon = iconDatabase != null ? iconDatabase.UnavailableIcon : null;
            return icon != null;
        }

        return iconDatabase != null && iconDatabase.TryGetIcon(data, out icon) && icon != null;
    }

    public static Sprite ResolveErosionIcon(ErosionData data, Sprite fallback = null)
    {
        if (fallback != null)
            return fallback;

        if (TryResolveErosionIcon(data, out Sprite icon))
            return icon;

        ErosionIconDatabase iconDatabase = DataManager.Instance != null
            ? DataManager.Instance.ErosionIconDatabase
            : null;

        if (data != null)
        {
            string databaseInfo = iconDatabase != null
                ? $"'{iconDatabase.name}' (Entries={iconDatabase.EntryCount})"
                : "null";

            Debug.LogWarning(
                $"[ErosionDifficultyCatalogUI] ErosionIconDatabase에서 침식도 아이콘을 찾지 못했습니다. " +
                $"Database={databaseInfo}, IconKey='{data.IconKey}', DifficultyId='{data.DifficultyId}', " +
                $"GroupId='{data.GroupId}', CatalogId='{data.CatalogId}'.");
        }

        return iconDatabase != null ? iconDatabase.UnavailableIcon : null;
    }

    private void RefreshErosionSlotInstances()
    {
        if (erosionSlotPrefab == null || erosionSlotContent == null)
            return;

        Dictionary<string, ErosionDifficultyLevelItemUI> desiredSlots =
            new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item == null || !item.IsSelectable || !item.IsSelected)
                continue;

            string slotKey = GetErosionSlotKey(item);
            if (!string.IsNullOrEmpty(slotKey))
                desiredSlots[slotKey] = item;
        }

        List<string> staleKeys = new();
        foreach (KeyValuePair<string, GameObject> pair in erosionSlotInstances)
        {
            if (!desiredSlots.ContainsKey(pair.Key))
                staleKeys.Add(pair.Key);
        }

        for (int i = 0; i < staleKeys.Count; i++)
        {
            string key = staleKeys[i];
            if (!erosionSlotInstances.TryGetValue(key, out GameObject slot))
                continue;

            if (slot != null)
            {
                slot.SetActive(false);
                Destroy(slot);
            }

            erosionSlotInstances.Remove(key);
        }

        bool createdNewSlot = false;

        foreach (KeyValuePair<string, ErosionDifficultyLevelItemUI> pair in desiredSlots)
        {
            string slotKey = pair.Key;
            ErosionDifficultyLevelItemUI item = pair.Value;

            if (erosionSlotInstances.TryGetValue(slotKey, out GameObject existingSlot) && existingSlot != null)
            {
                existingSlot.name = $"ErosionSlot_{item.DifficultyId}";
                existingSlot.SetActive(true);
                BindErosionSlot(existingSlot.transform, item);
                continue;
            }

            GameObject slotInstance = Instantiate(erosionSlotPrefab, erosionSlotContent);
            slotInstance.name = $"ErosionSlot_{item.DifficultyId}";
            // ErosionSlot 원본 프리팹/템플릿이 비활성 상태여도
            // 로비의 선택 목록에 생성되는 실제 슬롯은 항상 표시합니다.
            slotInstance.SetActive(true);
            BindErosionSlot(slotInstance.transform, item);
            erosionSlotInstances[slotKey] = slotInstance;
            StartCoroutine(RebindErosionSlotNextFrame(slotKey, slotInstance));
            createdNewSlot = true;
        }

        UpdateClearErosionAvailability();
        if (createdNewSlot)
            ScrollErosionSlotsToBottom();
    }


    private IEnumerator RebindErosionSlotNextFrame(string slotKey, GameObject slotInstance)
    {
        // 프리팹이 처음 활성화되는 프레임에는 Localization/TMP 초기화가
        // Inspector 기본 텍스트를 다시 적용할 수 있어 다음 프레임에 최종 데이터를 재적용합니다.
        yield return null;

        if (slotInstance == null || !erosionSlotInstances.TryGetValue(slotKey, out GameObject currentSlot) ||
            currentSlot != slotInstance)
        {
            yield break;
        }

        slotInstance.SetActive(true);

        ErosionDifficultyLevelItemUI selectedItem = null;
        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI candidate = levelItems[i];
            if (candidate == null || !candidate.IsSelectable || !candidate.IsSelected)
                continue;

            if (string.Equals(GetErosionSlotKey(candidate), slotKey, StringComparison.OrdinalIgnoreCase))
            {
                selectedItem = candidate;
                break;
            }
        }

        if (selectedItem != null)
            BindErosionSlot(slotInstance.transform, selectedItem);
    }

    private static string GetErosionSlotKey(ErosionDifficultyLevelItemUI item)
    {
        if (item == null)
            return null;

        if (item.IsExclusive && !string.IsNullOrWhiteSpace(item.GroupId))
            return item.GroupId;

        return !string.IsNullOrWhiteSpace(item.DifficultyId)
            ? item.DifficultyId
            : item.name;
    }

    private void BindErosionSlot(Transform slotRoot, ErosionDifficultyLevelItemUI item)
    {
        if (slotRoot == null || item == null || item.DifficultyData == null)
            return;

        // 로비와 전투씬의 ErosionSlot이 동일한 데이터 표시 규칙을 사용하도록
        // 공용 바인딩 함수를 통해 아이콘 / 점수 / 이름 / 효과를 적용합니다.
        BindErosionSlotView(slotRoot, item.DifficultyData, item.IconSprite);

        ErosionSelectedSlotInteractionUI interaction =
            slotRoot.GetComponent<ErosionSelectedSlotInteractionUI>();
        if (interaction == null)
            interaction = slotRoot.gameObject.AddComponent<ErosionSelectedSlotInteractionUI>();

        Transform lineTransform = FindTransformRecursive(slotRoot, "Line");
        Graphic lineGraphic = lineTransform != null ? lineTransform.GetComponent<Graphic>() : null;
        Transform iconTransform = FindTransformRecursive(slotRoot, "Icon");
        Graphic backGraphic = slotRoot.Find("Back")?.GetComponent<Graphic>();
        interaction.Initialize(this, item, lineGraphic, iconTransform, backGraphic);
    }

    /// <summary>
    /// ErosionSlot에 원본 Erosion 데이터와 아이콘을 적용합니다.
    /// 로비와 전투씬에서 동일한 표시 규칙을 공유하기 위한 공용 함수입니다.
    /// </summary>
    public static void BindErosionSlotView(Transform slotRoot, ErosionData data, Sprite iconSprite)
    {
        if (slotRoot == null || data == null)
            return;

        Transform iconTransform = FindTransformRecursive(slotRoot, "Icon");
        Image slotIcon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
        if (slotIcon != null)
        {
            slotIcon.sprite = iconSprite;
            slotIcon.enabled = iconSprite != null;
        }

        SetText(slotRoot, "Value_Text", data.Score.ToString());
        SetText(slotRoot, "Catalog_Text", BuildCatalogDisplayName(data));
        SetText(slotRoot, "Effect_Text", GameDataLocalization.ErosionDescription(data));
    }

    internal void OnSelectedErosionSlotClicked(ErosionDifficultyLevelItemUI item)
    {
        if (item == null || !item.IsSelectable || !item.IsSelected)
            return;

        // 선택 목록의 슬롯을 클릭하면 카탈로그에서 같은 항목을 다시 누른 것과 동일하게 해제합니다.
        OnLevelClicked(item);
    }

    private static string BuildCatalogDisplayName(ErosionData data)
    {
        if (data == null)
            return string.Empty;

        string erosionName = string.IsNullOrWhiteSpace(data.ErosionName)
            ? data.EffectName
            : GameDataLocalization.ErosionName(data);

        if (string.IsNullOrWhiteSpace(erosionName))
            return string.Empty;

        if (!data.IsExclusive)
            return erosionName.Trim();

        string roman = ToRomanTier(data.Tier);
        return string.IsNullOrEmpty(roman)
            ? erosionName.Trim()
            : $"{erosionName.Trim()} {roman}";
    }

    internal static string ToRomanTier(int tier)
    {
        return tier switch
        {
            1 => "Ⅰ",
            2 => "Ⅱ",
            3 => "Ⅲ",
            _ => string.Empty
        };
    }

    private static void SetText(Transform root, string objectName, string value)
    {
        Transform target = FindTransformRecursive(root, objectName);
        TMP_Text text = target != null ? target.GetComponent<TMP_Text>() : null;
        if (text != null)
            text.text = value ?? string.Empty;
    }

    private List<ErosionDifficultyLevelItemUI> FindGroupPeers(string groupId)
    {
        List<ErosionDifficultyLevelItemUI> peers = new();
        if (string.IsNullOrWhiteSpace(groupId))
            return peers;

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item != null &&
                item.IsExclusive &&
                string.Equals(item.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
            {
                peers.Add(item);
            }
        }

        return peers;
    }

    private void UpdateGroupDimStates(string groupId)
    {
        if (string.IsNullOrWhiteSpace(groupId))
            return;

        ErosionDifficultyLevelItemUI selectedItem = null;
        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item != null &&
                item.IsExclusive &&
                string.Equals(item.GroupId, groupId, StringComparison.OrdinalIgnoreCase) &&
                item.IsSelected)
            {
                selectedItem = item;
                break;
            }
        }

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item == null ||
                !item.IsExclusive ||
                !string.Equals(item.GroupId, groupId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            item.SetGroupDimmed(selectedItem != null && item != selectedItem);
        }
    }

    private void UpdateAllGroupDimStates()
    {
        HashSet<string> handledGroups = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item == null || !item.IsExclusive || string.IsNullOrWhiteSpace(item.GroupId))
                continue;

            if (handledGroups.Add(item.GroupId))
                UpdateGroupDimStates(item.GroupId);
        }
    }

    private void RestoreSelectedErosionsFromRuntime()
    {
        if (DataManager.Instance == null || DataManager.Instance.LobbyRuntimeStore == null)
            return;

        LobbyRuntimeData lobbyData = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        if (lobbyData.SelectedErosionDifficultyIds == null || lobbyData.SelectedErosionDifficultyIds.Count == 0)
            return;

        HashSet<string> selectedIds = new(
            lobbyData.SelectedErosionDifficultyIds,
            StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item == null || !item.IsSelectable || string.IsNullOrWhiteSpace(item.DifficultyId))
                continue;

            item.SetSelected(selectedIds.Contains(item.DifficultyId));
        }
    }

    private void SaveSelectedErosionsToRuntime()
    {
        if (DataManager.Instance == null || DataManager.Instance.LobbyRuntimeStore == null)
            return;

        LobbyRuntimeData lobbyData = DataManager.Instance.LobbyRuntimeStore.GetOrCreate();
        lobbyData.SelectedErosionDifficultyIds ??= new List<string>();
        lobbyData.SelectedErosionDifficultyIds.Clear();

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item == null || !item.IsSelectable || !item.IsSelected || string.IsNullOrWhiteSpace(item.DifficultyId))
                continue;

            lobbyData.SelectedErosionDifficultyIds.Add(item.DifficultyId.Trim());
        }
    }

    private void RecalculateTargetScore(bool animate)
    {
        int nextScore = 0;

        for (int i = 0; i < levelItems.Count; i++)
        {
            ErosionDifficultyLevelItemUI item = levelItems[i];
            if (item != null && item.IsSelectable && item.IsSelected)
                nextScore += item.ScoreValue;
        }

        targetScore = nextScore;

        if (!animate)
        {
            ApplyDisplayedScoreImmediately(targetScore);
            return;
        }

        EnsureScoreAnimationRunning();
    }

    private void EnsureScoreAnimationRunning()
    {
        if (erosionValueText == null && selectedScoreValueText == null)
            return;

        if (scoreRoutine == null)
            scoreRoutine = StartCoroutine(AnimateScoreRoutine());
    }

    private IEnumerator AnimateScoreRoutine()
    {
        while (displayedScore != targetScore)
        {
            displayedScore += displayedScore < targetScore ? 1 : -1;
            ApplyErosionValueTexts(displayedScore);

            if (useUnscaledTime)
                yield return new WaitForSecondsRealtime(scoreStepInterval);
            else
                yield return new WaitForSeconds(scoreStepInterval);
        }

        scoreRoutine = null;
    }

    private void ApplyDisplayedScoreImmediately(int score)
    {
        if (scoreRoutine != null)
        {
            StopCoroutine(scoreRoutine);
            scoreRoutine = null;
        }

        displayedScore = score;

        if (erosionValueText != null)
            ApplyErosionValueTexts(displayedScore);
    }

    private void ApplyErosionValueTexts(int value)
    {
        if (erosionValueText != null)
        {
            // The auto-localizer is intentionally disabled for this runtime value.
            // Assign the locale's body font before writing Chinese/Japanese glyphs.
            LocaleTMPFontGuard.PrepareLocalized(erosionValueText, LocalizationSettings.SelectedLocale);
            erosionValueText.text = GameLocalization.FormatWithFallback(
                "lobby.erosion.reward_bonus_format",
                "재화 획득량 +{0}% / 경험치 획득량 +{0}%",
                value);
        }

        if (selectedScoreValueText != null)
            selectedScoreValueText.text = value.ToString();
    }

    private void RefreshAllVisuals()
    {
        for (int i = 0; i < levelItems.Count; i++)
        {
            if (levelItems[i] != null)
                levelItems[i].RefreshVisuals();
        }
    }

    private void AutoBindSelectedSlotScroll()
    {
        // 활성 침식 슬롯 Content는 Inspector에서 명시적으로 연결된 대상만 사용합니다.
        // "Scroll View / Viewport / Content" 이름을 재귀 검색하면 Erosion_Catalog의
        // 가로 스크롤 Content를 잘못 잡아 카탈로그 스크롤이 초기화될 수 있습니다.
        if (erosionSlotContent == null)
        {
            erosionSlotScrollRect = null;
            return;
        }

        // 카탈로그 내부 Content가 잘못 연결되어 있으면 선택 슬롯 대상으로 사용하지 않습니다.
        if (IsUnderNamedAncestor(erosionSlotContent, "Erosion_Catalog"))
        {
            Debug.LogWarning(
                "[ErosionDifficultyCatalogUI] erosionSlotContent가 Erosion_Catalog 내부를 가리키고 있어 연결을 해제합니다. " +
                "활성 침식 슬롯용 Content를 Inspector에 직접 연결해 주세요.",
                this);
            erosionSlotContent = null;
            erosionSlotScrollRect = null;
            return;
        }

        ScrollRect parentScrollRect = erosionSlotContent.GetComponentInParent<ScrollRect>();
        if (parentScrollRect == null || parentScrollRect.content != erosionSlotContent as RectTransform)
        {
            erosionSlotScrollRect = null;
            return;
        }

        erosionSlotScrollRect = parentScrollRect;
    }

    private static bool IsUnderNamedAncestor(Transform target, string ancestorName)
    {
        if (target == null || string.IsNullOrEmpty(ancestorName))
            return false;

        Transform current = target;
        while (current != null)
        {
            if (string.Equals(current.name, ancestorName, StringComparison.Ordinal))
                return true;

            current = current.parent;
        }

        return false;
    }

    private void ScrollErosionSlotsToBottom()
    {
        if (erosionSlotScrollRect != null)
            StartCoroutine(ScrollErosionSlotsToBottomNextFrame());
    }

    private IEnumerator ScrollErosionSlotsToBottomNextFrame()
    {
        yield return null;

        if (erosionSlotScrollRect == null || GamepadNavigationRouter.IsGamepadFocused(erosionSlotContent))
            yield break;

        Canvas.ForceUpdateCanvases();

        if (erosionSlotContent is RectTransform contentRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

        Canvas.ForceUpdateCanvases();
        erosionSlotScrollRect.StopMovement();
        erosionSlotScrollRect.verticalNormalizedPosition = 0f;
    }

    private void ClearAllErosionSlotInstances()
    {
        foreach (KeyValuePair<string, GameObject> pair in erosionSlotInstances)
        {
            if (pair.Value != null)
                Destroy(pair.Value);
        }

        erosionSlotInstances.Clear();
    }

    /// <summary>
    /// Erosion_Value는 선택한 침식도의 합계에 따라 계속 바뀌는 동적 텍스트입니다.
    /// Inspector 기본 텍스트나 정적 로컬라이징 컴포넌트가 나중에 값을 덮어쓰지 못하도록
    /// 이 UI가 런타임 값을 전담합니다.
    /// </summary>
    private void EnsureDynamicErosionValueTextOwnership()
    {
        ProtectDynamicErosionText(erosionValueText);
        ProtectDynamicErosionText(selectedScoreValueText);
    }

    private static void ProtectDynamicErosionText(TMP_Text text)
    {
        if (text == null)
            return;

        GameObject target = text.gameObject;

        if (target.GetComponent<LocalizationIgnore>() == null)
            target.AddComponent<LocalizationIgnore>();

        // Prevent auto-localization on UI text owned by this presenter.
        if (target.GetComponent<LocalizationAutoBindingIgnore>() == null)
            target.AddComponent<LocalizationAutoBindingIgnore>();

        LocalizedTMPText localizedTmp = target.GetComponent<LocalizedTMPText>();
        if (localizedTmp != null)
            localizedTmp.enabled = false;

        DynamicLocalizedTMPText dynamicLocalizedTmp = target.GetComponent<DynamicLocalizedTMPText>();
        if (dynamicLocalizedTmp != null)
        {
            dynamicLocalizedTmp.enabled = false;
            Destroy(dynamicLocalizedTmp);
        }

        LocalizeStringEvent localizeStringEvent = target.GetComponent<LocalizeStringEvent>();
        if (localizeStringEvent != null)
            localizeStringEvent.enabled = false;
    }

    private void ResolveErosionValueText()
    {
        Transform erosionSelectPanel = FindNamedAncestor(transform, "ErosionSelectPanel");
        if (erosionSelectPanel == null)
            erosionSelectPanel = FindTransformRecursive(transform.root, "ErosionSelectPanel");

        if (erosionSelectPanel != null)
        {
            // 패널 직속 Erosion_Value = 보상 증가율 표시
            Transform rewardValueTransform = erosionSelectPanel.Find("Erosion_Value");
            if (rewardValueTransform != null)
            {
                TMP_Text resolvedRewardText = rewardValueTransform.GetComponent<TMP_Text>() ??
                                              rewardValueTransform.GetComponentInChildren<TMP_Text>(true);
                if (resolvedRewardText != null)
                    erosionValueText = resolvedRewardText;
            }

            // Select/Erosion_Value = 현재 선택한 난이도 점수 합계
            Transform selectRoot = erosionSelectPanel.Find("Select") ??
                                   FindDirectChild(erosionSelectPanel, "Select");
            Transform scoreValueTransform = selectRoot != null
                ? selectRoot.Find("Erosion_Value") ?? FindTransformRecursive(selectRoot, "Erosion_Value")
                : null;

            if (scoreValueTransform != null)
            {
                TMP_Text resolvedScoreText = scoreValueTransform.GetComponent<TMP_Text>() ??
                                             scoreValueTransform.GetComponentInChildren<TMP_Text>(true);
                if (resolvedScoreText != null)
                    selectedScoreValueText = resolvedScoreText;
            }
        }

        // 예전 씬 구조를 위한 fallback입니다.
        if (erosionValueText == null)
            erosionValueText = FindTextAnywhereInRoot("Erosion_Value");
    }

    private static Transform FindNamedAncestor(Transform start, string objectName)
    {
        Transform current = start;
        while (current != null)
        {
            if (string.Equals(current.name, objectName, StringComparison.Ordinal))
                return current;

            current = current.parent;
        }

        return null;
    }

    private TMP_Text FindTextAnywhereInRoot(string objectName)
    {
        Transform root = transform.root;
        TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text text = texts[i];
            if (text != null && text.gameObject.name == objectName)
                return text;
        }

        return null;
    }

    private static Transform FindDirectChild(Transform parent, string childName)
    {
        if (parent == null)
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child != null && child.name == childName)
                return child;
        }

        return null;
    }

    private static Transform FindTransformRecursive(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindTransformRecursive(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}

/// <summary>
/// Erosion_Select 목록에 생성되는 선택 완료 슬롯의 호버와 해제 입력을 담당합니다.
/// </summary>
public sealed class ErosionSelectedSlotInteractionUI : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerClickHandler
{
    private static readonly Color NormalLineColor = new Color32(0xA9, 0xB1, 0xBE, 0xFF);
    private static readonly Color HoverLineColor = Color.white;
    private const float HoverIconScale = 1.1f;
    private const float HoverScaleDuration = 0.12f;

    private ErosionDifficultyCatalogUI owner;
    private ErosionDifficultyLevelItemUI item;
    private Graphic lineGraphic;
    private Graphic backGraphic;
    private Color originalBackColor;
    private bool isHovered;
    private Transform iconTransform;
    private Vector3 originalIconScale = Vector3.one;
    private bool iconScaleCaptured;
    private Coroutine iconScaleRoutine;

    public void Initialize(
        ErosionDifficultyCatalogUI owner,
        ErosionDifficultyLevelItemUI item,
        Graphic lineGraphic,
        Transform iconTransform,
        Graphic backGraphic)
    {
        this.owner = owner;
        this.item = item;
        this.lineGraphic = lineGraphic;
        this.iconTransform = iconTransform;
        if (this.backGraphic != backGraphic)
        {
            this.backGraphic = backGraphic;
            if (backGraphic != null)
                originalBackColor = backGraphic.color;
        }

        if (!iconScaleCaptured && iconTransform != null)
        {
            originalIconScale = iconTransform.localScale;
            iconScaleCaptured = true;
        }

        SetHoverVisuals(isHovered || GamepadNavigationRouter.IsGamepadFocused(transform));
    }

    private void OnDisable()
    {
        if (iconScaleRoutine != null)
        {
            StopCoroutine(iconScaleRoutine);
            iconScaleRoutine = null;
        }

        SetHoverVisuals(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetHoverVisuals(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetHoverVisuals(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        SetHoverVisuals(false);
        owner?.OnSelectedErosionSlotClicked(item);
    }

    private void SetHoverVisuals(bool hovered)
    {
        isHovered = hovered;
        SetLineColor(hovered ? HoverLineColor : NormalLineColor);
        SetIconScale(hovered);

        if (backGraphic != null)
        {
            Color color = hovered && owner != null ? owner.HoverBackColor : originalBackColor;
            color.a = originalBackColor.a;
            backGraphic.color = color;
        }
    }

    private void SetLineColor(Color color)
    {
        if (lineGraphic == null)
            return;

        Color result = color;
        result.a = lineGraphic.color.a;
        lineGraphic.color = result;
    }

    private void SetIconScale(bool hovered)
    {
        if (iconTransform == null)
            return;

        Vector3 baseScale = iconScaleCaptured ? originalIconScale : Vector3.one;
        Vector3 targetScale = hovered
            ? Vector3.Scale(baseScale, Vector3.one * HoverIconScale)
            : baseScale;

        if (iconScaleRoutine != null)
        {
            StopCoroutine(iconScaleRoutine);
            iconScaleRoutine = null;
        }

        if (!isActiveAndEnabled || !gameObject.activeInHierarchy || HoverScaleDuration <= 0f)
        {
            iconTransform.localScale = targetScale;
            return;
        }

        iconScaleRoutine = StartCoroutine(AnimateIconScale(targetScale));
    }

    private IEnumerator AnimateIconScale(Vector3 targetScale)
    {
        if (iconTransform == null)
        {
            iconScaleRoutine = null;
            yield break;
        }

        Vector3 startScale = iconTransform.localScale;
        float elapsed = 0f;

        while (elapsed < HoverScaleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / HoverScaleDuration);
            float smoothT = t * t * (3f - 2f * t);
            iconTransform.localScale = Vector3.LerpUnclamped(startScale, targetScale, smoothT);
            yield return null;
        }

        if (iconTransform != null)
            iconTransform.localScale = targetScale;

        iconScaleRoutine = null;
    }
}

/// <summary>
/// Level01_1 같은 개별 난이도 슬롯의 입력과 시각 상태를 담당합니다.
/// </summary>
public sealed class ErosionDifficultyLevelItemUI : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerClickHandler
{
    private const byte BackAlpha = 200;
    private static readonly Color UnavailableColor = new Color32(0x77, 0x77, 0x77, 0xFF);

    private ErosionDifficultyCatalogUI owner;
    private Graphic backGraphic;
    private Graphic lineGraphic;
    private Graphic iconGraphic;
    private Graphic valueGraphic;
    private TMP_Text valueText;
    private Transform iconTransform;

    private Color originalBackColor = Color.white;
    private Color originalLineColor = Color.white;
    private Color originalIconColor = Color.white;
    private Color originalValueColor = Color.white;
    private Color selectedBackColor;
    private Color groupDimmedColor;
    private Vector3 originalIconScale = Vector3.one;

    private bool initialized;
    private bool isHovered;
    private bool isSelected;
    private bool isSelectable;
    private bool isGroupDimmed;
    private float hoverIconScale = 1.1f;
    private float hoverScaleDuration = 0.12f;
    private Coroutine hoverScaleRoutine;
    private ErosionData difficultyData;

    public bool IsSelected => isSelected;
    public bool IsSelectable => isSelectable;
    public bool IsExclusive => difficultyData != null && difficultyData.IsExclusive;
    public int ScoreValue => difficultyData != null ? difficultyData.Score : 0;
    public string DifficultyId => difficultyData?.DifficultyId;
    public string GroupId => difficultyData?.GroupId;
    public string SelectionMode => difficultyData?.SelectionMode;
    public ErosionData DifficultyData => difficultyData;
    public Vector2Int? CatalogPosition { get; private set; }
    public Sprite IconSprite => iconGraphic is Image image ? image.sprite : null;
    public void Initialize(
        ErosionDifficultyCatalogUI owner,
        ErosionData data,
        Sprite iconSprite,
        Color selectedBackColor,
        Color groupDimmedColor,
        float hoverIconScale,
        float hoverScaleDuration,
        Vector2Int? catalogPosition = null)
    {
        this.owner = owner;
        difficultyData = data;
        CatalogPosition = catalogPosition;
        isSelectable = data != null && data.Selectable;
        this.selectedBackColor = selectedBackColor;
        this.groupDimmedColor = groupDimmedColor;
        this.hoverIconScale = Mathf.Max(1f, hoverIconScale);
        this.hoverScaleDuration = Mathf.Max(0f, hoverScaleDuration);

        Transform back = FindTransformRecursive(transform, "Back") ?? FindTransformRecursive(transform, "Bask");
        Transform line = FindTransformRecursive(transform, "Line");
        Transform icon = FindTransformRecursive(transform, "Icon");
        Transform value = FindTransformRecursive(transform, "Value");

        backGraphic = back != null ? back.GetComponent<Graphic>() : null;
        lineGraphic = line != null ? line.GetComponent<Graphic>() : null;
        iconGraphic = icon != null ? icon.GetComponent<Graphic>() : null;
        valueGraphic = value != null ? value.GetComponent<Graphic>() : null;
        valueText = value != null ? value.GetComponent<TMP_Text>() : null;
        iconTransform = icon;

        if (!initialized)
        {
            if (backGraphic != null)
            {
                Color baseBackColor = backGraphic.color;
                baseBackColor.a = BackAlpha / 255f;
                originalBackColor = baseBackColor;
            }

            if (lineGraphic != null)
                originalLineColor = lineGraphic.color;

            if (iconGraphic != null)
                originalIconColor = iconGraphic.color;

            if (valueGraphic != null)
                originalValueColor = valueGraphic.color;

            if (iconTransform != null)
                originalIconScale = iconTransform.localScale;

            initialized = true;
        }

        if (iconGraphic is Image iconImage && iconSprite != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.enabled = true;
        }

        if (valueText != null)
            valueText.text = isSelectable ? ErosionDifficultyCatalogUI.ToRomanTier(difficultyData.Tier) : string.Empty;

        if (!isSelectable)
        {
            isSelected = false;
            isHovered = false;
            isGroupDimmed = false;
        }

        RefreshVisuals();
        ApplyHoverScale(false);
    }

    public void SetSelected(bool selected)
    {
        if (!isSelectable)
            selected = false;

        isSelected = selected;
        RefreshVisuals();
        ApplyHoverScale(true);
    }

    public void SetGroupDimmed(bool dimmed)
    {
        isGroupDimmed = isSelectable && dimmed;
        RefreshVisuals();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // 실제로 선택 가능한 침식도 데이터가 연결된 아이콘에서만 툴팁을 표시합니다.
        // 데이터가 없거나 비활성 난이도 슬롯은 호버해도 TooltipPanel을 열지 않습니다.
        if (!isSelectable || difficultyData == null)
        {
            owner?.HideErosionTooltip(this);
            return;
        }

        owner?.ShowErosionTooltip(this);
        isHovered = true;
        RefreshVisuals();
        ApplyHoverScale(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        owner?.HideErosionTooltip(this);

        if (!isSelectable)
            return;

        isHovered = false;
        RefreshVisuals();
        ApplyHoverScale(true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!isSelectable || eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        owner?.OnLevelClicked(this);
    }

    public void RefreshVisuals()
    {
        // Bask는 선택 여부만 표현하고 그룹 비활성 색상에는 포함하지 않습니다.
        if (backGraphic != null)
        {
            if (isSelectable && isSelected)
            {
                Color selectedColor = selectedBackColor;
                selectedColor.a = BackAlpha / 255f;
                backGraphic.color = selectedColor;
            }
            else
            {
                Color originalColor = isSelectable && isHovered && owner != null
                    ? owner.HoverBackColor : originalBackColor;
                originalColor.a = BackAlpha / 255f;
                backGraphic.color = originalColor;
            }
        }

        if (isGroupDimmed)
        {
            // RGB만 변경하고 기존 Alpha는 유지합니다.
            ApplyRgbPreserveCurrentAlpha(lineGraphic, groupDimmedColor);
            ApplyRgbPreserveCurrentAlpha(iconGraphic, groupDimmedColor);
            ApplyRgbPreserveCurrentAlpha(valueGraphic, groupDimmedColor);
            return;
        }

        ApplyRgbPreserveCurrentAlpha(lineGraphic, isSelectable ? originalLineColor : UnavailableColor);
        ApplyRgbPreserveCurrentAlpha(iconGraphic, isSelectable ? originalIconColor : UnavailableColor);
        ApplyRgbPreserveCurrentAlpha(valueGraphic, originalValueColor);
    }

    private static void ApplyRgbPreserveCurrentAlpha(Graphic graphic, Color rgbSource)
    {
        if (graphic == null)
            return;

        Color result = rgbSource;
        result.a = graphic.color.a;
        graphic.color = result;
    }

    private void ApplyHoverScale(bool animate)
    {
        if (iconTransform == null)
            return;

        Vector3 targetScale = isSelectable && (isHovered || isSelected)
            ? Vector3.Scale(originalIconScale, Vector3.one * hoverIconScale)
            : originalIconScale;

        if (hoverScaleRoutine != null)
        {
            StopCoroutine(hoverScaleRoutine);
            hoverScaleRoutine = null;
        }

        if (!animate || hoverScaleDuration <= 0f || !isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            iconTransform.localScale = targetScale;
            return;
        }

        hoverScaleRoutine = StartCoroutine(AnimateIconScale(targetScale));
    }

    private IEnumerator AnimateIconScale(Vector3 targetScale)
    {
        Vector3 startScale = iconTransform.localScale;
        float elapsed = 0f;

        while (elapsed < hoverScaleDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / hoverScaleDuration);
            iconTransform.localScale = Vector3.Lerp(startScale, targetScale, t);
            yield return null;
        }

        iconTransform.localScale = targetScale;
        hoverScaleRoutine = null;
    }

    private void OnDisable()
    {
        owner?.HideErosionTooltip(this);

        if (hoverScaleRoutine != null)
        {
            StopCoroutine(hoverScaleRoutine);
            hoverScaleRoutine = null;
        }

        isHovered = false;
        RefreshVisuals();

        if (iconTransform != null)
            iconTransform.localScale = originalIconScale;
    }

    private static Transform FindTransformRecursive(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindTransformRecursive(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}
