using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class ExplorationResultCharacterRowUI : MonoBehaviour
{
    [SerializeField] private Image portraitImage;
    [SerializeField] private Image informationIcon;
    [SerializeField] private TMP_Text damageDealtText;
    [SerializeField] private TMP_Text damageTakenText;
    [SerializeField] private TMP_Text buffAppliedText;
    [SerializeField] private TMP_Text defeatCountText;
    [SerializeField] private Slider experienceSlider;
    [SerializeField] private Image experienceFillImage;
    [SerializeField] private TMP_Text experienceText;
    [SerializeField] private GameObject levelUpRoot;
    [SerializeField] private GameObject[] unlockRoots;
    [Header("Report Card")]
    [SerializeField] private BattleBagItemSlotUI iconSlotPrefab;
    [SerializeField] private RectTransform relicSlotRoot;
    [SerializeField] private RectTransform skillSlotRoot;
    [SerializeField] private RectTransform informationHoverTarget;
    [SerializeField] private RectTransform statisticsOverlayAnchor;
    [SerializeField] private ExplorationResultPanelUI statisticsOverlayController;
    [Header("Relic Icon Layout")]
    [SerializeField, Min(0.01f)] private float relicSlotScale = 0.46f;
    [SerializeField, Min(0f)] private float relicSlotHorizontalSpacing = 52f;
    [SerializeField, Min(0f)] private float relicSlotVerticalSpacing = 52f;
    [SerializeField, Min(1)] private int relicSlotColumns = 3;
    [Header("Skill Icon Layout")]
    [SerializeField, Min(0.01f)] private float skillSlotScale = 0.62f;
    [SerializeField, Min(0f)] private float skillSlotHorizontalSpacing = 66f;
    [SerializeField, Min(0f)] private float skillSlotVerticalSpacing = 66f;
    [SerializeField, Min(1)] private int skillSlotColumns = 3;

    [Header("Experience Fill Animation")]
    [SerializeField, Min(0f)] private float experienceFillDuration = 0.65f;
    private Coroutine experienceFillRoutine;

    private readonly List<BattleBagItemSlotUI> relicSlots = new();
    private readonly List<BattleBagItemSlotUI> skillSlots = new();
    private readonly Dictionary<Image, Color> originalSlotLineColors = new();
    private static readonly Color EmptySlotLineColor = new Color32(0x77, 0x77, 0x77, 0xFF);
    private readonly string[] equippedSkillNames = new string[4];
    private readonly string[] equippedRelicNames = new string[6];
    private string statisticsTooltipContent = string.Empty;
    public BattleRunCharacterStatisticsData CurrentStatistics { get; private set; }
    internal RectTransform StatisticsOverlayAnchor => statisticsOverlayAnchor ?? informationHoverTarget;

    private void Awake()
    {
        AutoBindSceneReferences();
    }

    public void Bind(
        BattleRunCharacterStatisticsData statistics,
        Sprite portrait,
        CharacterRuntimeData character,
        int displayLevel,
        int gainedExperience = 0,
        bool leveledUp = false,
        float experienceProgress = 0f,
        IReadOnlyList<string> unlockTexts = null,
        ExplorationResultPanelUI overlayController = null,
        int experienceBefore = 0,
        int levelBefore = 1)
    {
        AutoBindSceneReferences();

        bool hasStatistics = statistics != null;
        gameObject.SetActive(hasStatistics);

        if (!hasStatistics)
            return;

        if (portraitImage != null)
        {
            portraitImage.sprite = portrait;
            portraitImage.enabled = portrait != null;
            portraitImage.preserveAspect = true;
        }

        if (informationIcon != null)
            informationIcon.enabled = informationIcon.sprite != null;

        statisticsOverlayController = overlayController != null
            ? overlayController
            : statisticsOverlayController;
        CurrentStatistics = statistics;
        statisticsTooltipContent = BuildStatisticsTooltip(statistics);
        statisticsOverlayController?.HideStatisticsOverlay(this);
        SetEquipmentSlots(character);
        SetExperience(displayLevel, gainedExperience, leveledUp, experienceProgress, experienceBefore, levelBefore);
        SetUnlockTexts(unlockTexts);
    }

    public void Clear()
    {
        statisticsOverlayController?.HideStatisticsOverlay(this);
        statisticsTooltipContent = string.Empty;
        CurrentStatistics = null;
        System.Array.Clear(equippedSkillNames, 0, equippedSkillNames.Length);
        System.Array.Clear(equippedRelicNames, 0, equippedRelicNames.Length);
        gameObject.SetActive(false);
    }

    private void SetExperience(
        int level,
        int gainedExperience,
        bool leveledUp,
        float experienceProgress,
        int experienceBefore,
        int levelBefore)
    {
        int safeExperience = Mathf.Max(0, gainedExperience);
        int safeBefore = Mathf.Max(0, experienceBefore);
        int safeLevelBefore = Mathf.Max(1, levelBefore);

        if (experienceFillRoutine != null)
        {
            StopCoroutine(experienceFillRoutine);
            experienceFillRoutine = null;
        }

        if (experienceFillImage != null)
        {
            experienceFillImage.type = Image.Type.Filled;
            experienceFillImage.fillMethod = Image.FillMethod.Horizontal;
            experienceFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            experienceFillImage.fillClockwise = true;
        }
        if (experienceSlider != null)
        {
            experienceSlider.wholeNumbers = false;
            experienceSlider.minValue = 0f;
            experienceSlider.maxValue = 1f;
        }

        int requiredBefore = BattleStageClearExperienceService.GetRequiredExperienceForNextLevel(safeLevelBefore);
        int baseBefore = BattleStageClearExperienceService.GetCumulativeExperienceForLevel(safeLevelBefore);
        float initialFill = requiredBefore > 0
            ? Mathf.Clamp01((float)(safeBefore - baseBefore) / requiredBefore)
            : 1f;
        ApplyExperienceFill(initialFill);

        if (isActiveAndEnabled && experienceFillDuration > 0f && safeExperience > 0)
            experienceFillRoutine = StartCoroutine(AnimateExperienceFill(safeBefore, safeExperience, safeLevelBefore));
        else
        {
            int requiredAfter = BattleStageClearExperienceService.GetRequiredExperienceForNextLevel(Mathf.Max(1, level));
            ApplyExperienceFill(requiredAfter > 0 ? experienceProgress : 1f);
        }

        SetText(experienceText, $"+{safeExperience}");
        if (levelUpRoot != null)
            SetLevelText(level, leveledUp);
    }

    private void ApplyExperienceFill(float amount01)
    {
        amount01 = Mathf.Clamp01(amount01);
        if (experienceSlider != null)
            experienceSlider.SetValueWithoutNotify(amount01);
        if (experienceFillImage != null)
            experienceFillImage.fillAmount = amount01;
    }

    private IEnumerator AnimateExperienceFill(int experienceBefore, int gainedExperience, int levelBefore)
    {
        long remaining = gainedExperience;
        long totalExperience = experienceBefore;
        int currentLevel = levelBefore;

        while (remaining > 0)
        {
            int required = BattleStageClearExperienceService.GetRequiredExperienceForNextLevel(currentLevel);
            if (required <= 0)
            {
                ApplyExperienceFill(1f);
                break;
            }

            long levelStart = BattleStageClearExperienceService.GetCumulativeExperienceForLevel(currentLevel);
            float from = Mathf.Clamp01((float)(totalExperience - levelStart) / required);
            long toBoundary = System.Math.Max(0L, (long)required - (totalExperience - levelStart));
            long step = System.Math.Min(remaining, toBoundary);
            if (step <= 0)
            {
                currentLevel++;
                ApplyExperienceFill(0f);
                yield return null;
                continue;
            }

            float to = Mathf.Clamp01(from + (float)step / required);
            float duration = experienceFillDuration * Mathf.Max(0.01f, to - from);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                ApplyExperienceFill(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            ApplyExperienceFill(to);
            remaining -= step;
            totalExperience += step;
            if (remaining > 0 && to >= 1f)
            {
                // 100%가 표시된 다음 프레임에 새 레벨의 0%에서 다시 시작합니다.
                yield return null;
                currentLevel++;
                ApplyExperienceFill(0f);
                yield return null;
            }
        }
        experienceFillRoutine = null;
    }

    private void OnDisable()
    {
        if (experienceFillRoutine != null)
        {
            StopCoroutine(experienceFillRoutine);
            experienceFillRoutine = null;
        }
    }

    private void SetLevelText(int level, bool leveledUp)
    {
        levelUpRoot.SetActive(true);

        TMP_Text text = levelUpRoot.GetComponent<TMP_Text>();
        if (text == null)
            text = levelUpRoot.GetComponentInChildren<TMP_Text>(true);

        SetText(text, FormatLevelLabel(level));
    }

    public static string FormatLevelLabel(int level)
    {
        return $"LV.{Mathf.Max(1, level):00}";
    }

    public static string BuildStatisticsTooltip(BattleRunCharacterStatisticsData statistics)
    {
        if (statistics == null)
            return string.Empty;

        return $"{GameLocalization.Get("ui.exploration.result.monster_kills", "몬스터 처치")}  {Mathf.Max(0, statistics.KillCount)}\n" +
               $"{GameLocalization.Get("ui.exploration.result.damage_dealt", "입힌 피해량")}  {Mathf.Max(0, statistics.DamageDealt)}\n" +
               $"{GameLocalization.Get("ui.exploration.result.damage_taken", "받은 피해량")}  {Mathf.Max(0, statistics.DamageTaken)}\n" +
               $"{GameLocalization.Get("ui.exploration.result.buffs_applied", "버프 부여량")}  {Mathf.Max(0, statistics.BuffApplied)}\n" +
               $"{GameLocalization.Get("ui.exploration.result.incapacitated", "전투불능 횟수")}  {Mathf.Max(0, statistics.DeathCount)}";
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (informationHoverTarget == null || eventData == null)
            return;

        RectTransform overlaySource = StatisticsOverlayAnchor;
        statisticsOverlayController?.ShowStatisticsOverlay(
            this,
            statisticsTooltipContent,
            overlaySource);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        statisticsOverlayController?.HideStatisticsOverlay(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (informationHoverTarget == null || eventData == null)
            return;

        RectTransform overlaySource = StatisticsOverlayAnchor;
        statisticsOverlayController?.ToggleStatisticsOverlay(
            this,
            statisticsTooltipContent,
            overlaySource);
    }

    private void SetEquipmentSlots(CharacterRuntimeData character)
    {
        if (relicSlotRoot != null)
        {
            for (int i = 0; i < 6; i++)
                SetExistingSlotIcon(relicSlotRoot, i, GetId(character?.EquippedRelicIds, i + 1), false);
        }
        if (skillSlotRoot != null)
        {
            SetExistingSlotIcon(skillSlotRoot, 0, character?.PassiveSkillId, true);
            for (int i = 0; i < 3; i++)
                SetExistingSlotIcon(skillSlotRoot, i + 1, GetId(character?.EquippedSkillIds, i + 1), true);
        }
    }

    private static string GetId(IReadOnlyList<string> ids, int index)
    {
        return ids != null && index >= 0 && index < ids.Count ? ids[index] : null;
    }

    private void SetExistingSlotIcon(RectTransform root, int index, string id, bool skill)
    {
        if (root == null || index < 0 || index >= root.childCount)
            return;

        Transform slot = root.GetChild(index);
        string displayName = ResolveEquipmentName(id, skill);
        if (skill && index < equippedSkillNames.Length)
            equippedSkillNames[index] = displayName;
        else if (!skill && index < equippedRelicNames.Length)
            equippedRelicNames[index] = displayName;
        bool equipped = !string.IsNullOrWhiteSpace(id);
        Image lineImage = slot.Find("Line")?.GetComponent<Image>();
        if (lineImage != null)
        {
            if (!originalSlotLineColors.TryGetValue(lineImage, out Color originalColor))
            {
                originalColor = lineImage.color;
                originalSlotLineColors.Add(lineImage, originalColor);
            }
            lineImage.color = equipped ? originalColor : EmptySlotLineColor;
        }

        Transform iconTransform = slot.Find("Icon");
        if (iconTransform == null)
            return;

        Image iconImage = iconTransform.GetComponent<Image>();
        if (iconImage == null)
            return;

        Sprite sprite = string.IsNullOrWhiteSpace(id) ? null :
            skill ? ResolveSkillIcon(id.Trim()) : ResolveRelicIcon(id.Trim());
        iconImage.sprite = sprite;
        iconImage.enabled = sprite != null;
        iconImage.preserveAspect = true;
    }

    // ExplorationResultPanelUI의 공용 SlotName 툴팁이 현재 행의 슬롯을 조회합니다.
    public bool TryGetHoveredEquipmentSlot(Vector2 screenPosition, out RectTransform source, out string displayName)
    {
        source = null;
        displayName = null;
        if (!gameObject.activeInHierarchy)
            return false;

        return TryGetHoveredEquipmentSlot(skillSlotRoot, equippedSkillNames, screenPosition, out source, out displayName)
            || TryGetHoveredEquipmentSlot(relicSlotRoot, equippedRelicNames, screenPosition, out source, out displayName);
    }

    private static bool TryGetHoveredEquipmentSlot(RectTransform root, string[] names, Vector2 screenPosition,
        out RectTransform source, out string displayName)
    {
        source = null;
        displayName = null;
        if (root == null || names == null)
            return false;

        Canvas canvas = root.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        for (int i = 0; i < names.Length && i < root.childCount; i++)
        {
            if (string.IsNullOrWhiteSpace(names[i]))
                continue;
            RectTransform slot = root.GetChild(i) as RectTransform;
            if (slot == null || !slot.gameObject.activeInHierarchy ||
                !RectTransformUtility.RectangleContainsScreenPoint(slot, screenPosition, camera))
                continue;

            RectTransform icon = slot.Find("Icon") as RectTransform;
            source = icon != null && icon.gameObject.activeInHierarchy ? icon : slot;
            displayName = names[i];
            return true;
        }
        return false;
    }

    private static string ResolveEquipmentName(string id, bool skill)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        id = id.Trim();
        if (skill)
        {
            if (DataManager.Instance?.SkillDatabase != null &&
                DataManager.Instance.SkillDatabase.TryGet(id, out SkillMasterData data) && data != null)
                return GameDataLocalization.SkillName(data);
        }
        else
        {
            if (DataManager.Instance?.RelicDatabase != null &&
                DataManager.Instance.RelicDatabase.TryGet(id, out RelicData data) && data != null)
                return GameDataLocalization.RelicName(data);
        }
        return id;
    }

    private void BindIconSlots(
        List<BattleBagItemSlotUI> slots,
        RectTransform root,
        IReadOnlyList<string> ids,
        int maxCount,
        bool skill)
    {
        if (root == null || iconSlotPrefab == null)
            return;

        List<string> visibleIds = new();
        if (ids != null)
        {
            for (int i = 0; i < ids.Count && visibleIds.Count < maxCount; i++)
            {
                if (!string.IsNullOrWhiteSpace(ids[i]))
                    visibleIds.Add(ids[i].Trim());
            }
        }

        while (slots.Count < maxCount)
        {
            BattleBagItemSlotUI slot = Instantiate(iconSlotPrefab, root, false);
            slot.name = skill ? $"SkillSlot_{slots.Count}" : $"RelicSlot_{slots.Count}";
            RectTransform rect = slot.RectTransform;
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                int columns = Mathf.Max(1, skill ? skillSlotColumns : relicSlotColumns);
                float horizontalSpacing = skill ? skillSlotHorizontalSpacing : relicSlotHorizontalSpacing;
                float verticalSpacing = skill ? skillSlotVerticalSpacing : relicSlotVerticalSpacing;
                float slotScale = Mathf.Max(0.01f, skill ? skillSlotScale : relicSlotScale);
                rect.localScale = Vector3.one * slotScale;
                float centeredStartX = CalculateCenteredSlotStartX(
                    root.rect.width,
                    maxCount,
                    columns,
                    horizontalSpacing,
                    rect.rect.width * slotScale);
                rect.anchoredPosition = new Vector2(
                    centeredStartX + (slots.Count % columns) * Mathf.Max(0f, horizontalSpacing),
                    -(slots.Count / columns) * Mathf.Max(0f, verticalSpacing));
            }
            slots.Add(slot);
        }

        for (int i = 0; i < slots.Count; i++)
        {
            BattleBagItemSlotUI slot = slots[i];
            bool filled = i < visibleIds.Count;
            slot.gameObject.SetActive(true);
            if (!filled)
            {
                slot.SetupDisplayIcon(null);
                continue;
            }

            string id = visibleIds[i];
            slot.SetupDisplayIcon(skill ? ResolveSkillIcon(id) : ResolveRelicIcon(id));
        }
    }

    public static float CalculateCenteredSlotStartX(
        float rootWidth,
        int maxCount,
        int columns,
        float horizontalSpacing,
        float slotVisualWidth)
    {
        if (maxCount <= 0)
            return 0f;

        int columnCount = Mathf.Min(maxCount, Mathf.Max(1, columns));
        float contentWidth =
            (columnCount - 1) * Mathf.Max(0f, horizontalSpacing) + Mathf.Max(0f, slotVisualWidth);
        return Mathf.Max(0f, (Mathf.Max(0f, rootWidth) - contentWidth) * 0.5f);
    }

    private static Sprite ResolveRelicIcon(string id)
    {
        if (DataManager.Instance?.RelicIconDatabase != null &&
            DataManager.Instance.RelicIconDatabase.TryGetIcon(id, out Sprite icon))
        {
            return icon;
        }

        return null;
    }

    private static Sprite ResolveSkillIcon(string id)
    {
        if (DataManager.Instance?.SkillIconDatabase != null &&
            DataManager.Instance.SkillIconDatabase.TryGetIcon(id, out Sprite icon))
        {
            return icon;
        }

        return null;
    }

    private void SetUnlockTexts(IReadOnlyList<string> unlockTexts)
    {
        if (unlockRoots == null)
            return;

        int textCount = unlockTexts?.Count ?? 0;
        if (unlockRoots.Length == 1 && textCount > 1)
        {
            SetUnlockRootVisible(unlockRoots[0], true);
            SetUnlockRootText(unlockRoots[0], BuildJoinedUnlockText(unlockTexts));
            return;
        }

        for (int i = 0; i < unlockRoots.Length; i++)
        {
            GameObject root = unlockRoots[i];
            bool visible = root != null && i < textCount && !string.IsNullOrWhiteSpace(unlockTexts[i]);
            SetUnlockRootVisible(root, visible);

            if (visible)
                SetUnlockRootText(root, unlockTexts[i]);
        }
    }

    private static void SetUnlockRootVisible(GameObject root, bool visible)
    {
        if (root != null)
            root.SetActive(visible);
    }

    private static void SetUnlockRootText(GameObject root, string value)
    {
        if (root == null)
            return;

        TMP_Text text = root.GetComponent<TMP_Text>();
        if (text == null)
            text = root.GetComponentInChildren<TMP_Text>(true);

        SetText(text, value);
    }

    private static string BuildJoinedUnlockText(IReadOnlyList<string> unlockTexts)
    {
        if (unlockTexts == null || unlockTexts.Count == 0)
            return string.Empty;

        string result = string.Empty;
        for (int i = 0; i < unlockTexts.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(unlockTexts[i]))
                continue;

            if (result.Length > 0)
                result += "\n";

            result += unlockTexts[i];
        }

        return result;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
            text.text = value;
    }

    private void AutoBindSceneReferences()
    {
        portraitImage ??= FindImage("Portrait");
        informationIcon ??= FindImage("ExplorationReportInformationIcon");
        damageDealtText ??= FindText("DamageDealt");
        damageTakenText ??= FindText("DamageTaken");
        buffAppliedText ??= FindText("BuffApplied");
        defeatCountText ??= FindText("DefeatCount");
        experienceSlider = FindComponent<Slider>("ExpSlider") ?? experienceSlider;
        experienceSlider ??= FindComponent<Slider>("ExperienceSlider");
        experienceSlider ??= GetComponentInChildren<Slider>(true);
        Transform expRoot = FindChild("ExpSlider") ?? FindChild("ExperienceSlider");
        Transform fillTransform = expRoot != null ? FindChildRecursive(expRoot, "Fill") : null;
        if (fillTransform != null)
            experienceFillImage = fillTransform.GetComponent<Image>() ?? experienceFillImage;
        if (experienceSlider != null && fillTransform is RectTransform fillRect)
            experienceSlider.fillRect = fillRect;
        experienceText ??= FindText("ExperienceText");
        levelUpRoot ??= FindChild("LevelUp")?.gameObject;
        informationHoverTarget ??= informationIcon != null ? informationIcon.rectTransform : null;
        statisticsOverlayAnchor ??= FindChild("StatisticsOverlayAnchor") as RectTransform;
        statisticsOverlayController ??= GetComponentInParent<ExplorationResultPanelUI>(true);
        relicSlotRoot = (FindChild("RelicSlots") as RectTransform) ?? relicSlotRoot;
        skillSlotRoot = (FindChild("MemorySlots") as RectTransform) ?? skillSlotRoot;

        if (damageTakenText != null)
            damageTakenText.enabled = false;
        if (buffAppliedText != null)
            buffAppliedText.enabled = false;
        if (defeatCountText != null)
            defeatCountText.gameObject.SetActive(false);

        if (unlockRoots == null || unlockRoots.Length == 0)
        {
            Transform unlockRoot = FindChild("Unlocks");
            if (unlockRoot != null)
            {
                List<GameObject> roots = new(unlockRoot.childCount);
                for (int i = 0; i < unlockRoot.childCount; i++)
                    roots.Add(unlockRoot.GetChild(i).gameObject);

                unlockRoots = roots.ToArray();
            }
        }
    }

    private TMP_Text FindText(string objectName)
    {
        return FindComponent<TMP_Text>(objectName);
    }

    private Image FindImage(string objectName)
    {
        return FindComponent<Image>(objectName);
    }

    private T FindComponent<T>(string objectName) where T : Component
    {
        Transform child = FindChild(objectName);
        return child != null ? child.GetComponent<T>() : null;
    }

    private Transform FindChild(string objectName)
    {
        return FindChildRecursive(transform, objectName);
    }

    private static Transform FindChildRecursive(Transform root, string objectName)
    {
        if (root == null || string.IsNullOrWhiteSpace(objectName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child != null && child.name == objectName)
                return child;

            Transform found = FindChildRecursive(child, objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}
