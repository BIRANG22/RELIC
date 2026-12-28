using System;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using Relic.Gameplay.Monster;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

// HUD monster 탭 창의 내용을 채웁니다. (몬스터 이름, 스킬 아이콘 줄, 상태이상 아이콘 줄)
// 예전 MonsterInfoPanel / BattleMonsterInfoCanvasUI와는 연결되어 있지 않은 독립 스크립트입니다.
// 언제 표시할지는 BattleHudMonsterTabController가 Bind / Clear로 알려 줍니다.
[DisallowMultipleComponent]
public class BattleHudMonsterTabContent : MonoBehaviour
{
    [Header("Name")]
    [SerializeField] private TMP_Text monsterNameText;

    [Header("Skill Icons")]
    [Tooltip("스킬 아이콘이 가로로 놓일 부모 (HorizontalLayoutGroup 권장)")]
    [SerializeField] private RectTransform skillIconContainer;
    [Tooltip("비워 두면 Image만 있는 기본 아이콘을 만듭니다.")]
    [SerializeField] private BattleHudMonsterSkillIcon skillIconPrefab;
    [SerializeField] private Vector2 skillIconSize = new Vector2(64f, 64f);
    [SerializeField] private GameObject monsterSkillTooltipPrefab;
    [SerializeField] private BattleHudMonsterSkillTooltip skillTooltip;
    private BattleHudMonsterSkillTooltip spawnedSkillTooltip;

    [Header("Monster Traits")]
    [SerializeField] private RectTransform specialIconContainer;
    [SerializeField] private StatusEffectIcon specialIconPrefab;
    private readonly List<StatusEffectIcon> specialIcons = new();

    [Header("Status Effect Icons")]
    [SerializeField] private RectTransform statusIconContainer;
    [Tooltip("캐릭터 HUD와 같은 HUD_Prefab/StatusEffectIcon 프리팹")]
    [SerializeField] private StatusEffectIcon statusIconPrefab;

    private readonly List<BattleHudMonsterSkillIcon> skillIcons = new();
    private readonly List<StatusEffectIcon> statusIcons = new();
    private MonsterUnit boundMonster;
    private int lastStatusSignature = int.MinValue;

    public MonsterUnit BoundMonster => boundMonster;

    internal void CollectGamepadActions(List<GameObject> targets)
    {
        foreach (var icon in skillIcons)
            if (icon != null && icon.isActiveAndEnabled)
                targets.Add(icon.gameObject);
    }

    [SerializeField] private RectTransform statusPreviewLine;
    private readonly List<UnitStatusEffectTooltipItemUI> traitCards = new();
    private readonly List<UnitStatusEffectTooltipItemUI> statusCards = new();
    private float holdStart = -1f;
    internal float StatusHoldProgress => holdStart < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - holdStart) / 0.5f);
    private bool showingColumns;
    internal bool ShowingGamepadEffects { get; private set; }

    internal void ResetStatusHold()
    {
        holdStart = -1f;
        if (!showingColumns) return;
        showingColumns = false;
        foreach (var card in traitCards) card.gameObject.SetActive(false);
        foreach (var card in statusCards) card.gameObject.SetActive(false);
    }

    internal bool HandleStatusHold(UnityEngine.InputSystem.Controls.ButtonControl button)
    {
        if (button.wasPressedThisFrame) holdStart = Time.unscaledTime;
        if (holdStart < 0f) return false;
        bool held = StatusHoldProgress >= 1f;
        if (!button.isPressed)
        {
            bool toggle = !held && !showingColumns && button.wasReleasedThisFrame;
            ResetStatusHold();
            if (toggle)
            {
                ShowingGamepadEffects = !ShowingGamepadEffects;
                if (skillTooltip != null)
                {
                    skillTooltip.ShowGamepadEffects = ShowingGamepadEffects;
                    if (!ShowingGamepadEffects)
                        skillTooltip.HideImmediate();
                    else
                    {
                        foreach (var icon in skillIcons)
                        {
                            if (icon == null || !icon.isActiveAndEnabled ||
                                !GamepadNavigationRouter.IsGamepadFocused(icon.transform)) continue;
                            skillTooltip.Show(icon.Skill, (RectTransform)icon.transform);
                            break;
                        }
                    }
                }
            }
            return false;
        }
        if (!held || statusPreviewLine == null || boundMonster == null) return false;
        if (!showingColumns)
        {
            showingColumns = true;
            if (skillTooltip != null) skillTooltip.HideImmediate();
            RefreshColumns(boundMonster.RuntimeData);
        }
        return true;
    }

    private void RefreshColumns(MonsterRuntimeData runtime)
    {
        if (!showingColumns || runtime == null) return;
        var source = UnitStatusEffectTooltipUI.GetOrCreate();
        if (source == null) return;
        ShowColumn(source, traitCards, BuildDisplayStatuses(runtime.StatusEffects, true), 0.25f);
        ShowColumn(source, statusCards, BuildDisplayStatuses(runtime.StatusEffects, false), 0.75f);
    }

    private void ShowColumn(UnitStatusEffectTooltipUI source, List<UnitStatusEffectTooltipItemUI> cards,
        List<StatusEffectRuntimeData> effects, float fraction)
    {
        Rect line = statusPreviewLine.rect;
        Vector3 gap = statusPreviewLine.TransformVector(Vector3.up * 6f);
        Vector3 next = statusPreviewLine.TransformPoint(new Vector3(line.xMin + line.width * fraction, line.yMax)) + gap;
        for (int i = effects.Count; i < cards.Count; i++) cards[i].gameObject.SetActive(false);
        for (int i = 0; i < effects.Count; i++)
        {
            if (i == cards.Count)
            {
                var created = source.CreateStatusTooltipCard(transform);
                if (created == null) break;
                cards.Add(created);
            }
            var card = cards[i];
            card.transform.SetAsLastSibling();
            card.transform.localScale = Vector3.one;
            card.Set(effects[i]);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.transform);
            RectTransform back = card.BackgroundRect;
            Rect bounds = back.rect;
            card.transform.position += next - back.TransformPoint(new Vector3(bounds.center.x, bounds.yMin));
            next = back.TransformPoint(new Vector3(bounds.center.x, bounds.yMax)) + gap;
        }
    }


    private void EnsureSkillTooltip()
    {
        if (skillTooltip != null || monsterSkillTooltipPrefab == null) return;

        var hud = GetComponentInParent<BattleCharacterPanelUI>(true);
        Transform parent = hud != null ? hud.transform : transform;
        var view = Instantiate(monsterSkillTooltipPrefab, parent, false);
        if (!view.TryGetComponent(out skillTooltip))
            skillTooltip = view.AddComponent<BattleHudMonsterSkillTooltip>();
        spawnedSkillTooltip = skillTooltip;
        skillTooltip.ShowGamepadEffects = ShowingGamepadEffects;
        skillTooltip.HideImmediate();
    }

    private void OnDestroy()
    {
        if (spawnedSkillTooltip != null)
            Destroy(spawnedSkillTooltip.gameObject);
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
        if (boundMonster != null)
            RefreshAll();
    }

    private void OnDisable()
    {
        ResetStatusHold();
        LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
        if (skillTooltip != null)
            skillTooltip.HideImmediate();
    }

    public void Bind(MonsterUnit monster)
    {
        if (boundMonster != monster && skillTooltip != null)
            skillTooltip.HideImmediate();
        boundMonster = monster;
        RefreshAll();
    }

    public void Clear()
    {
        ResetStatusHold();
        boundMonster = null;
        lastStatusSignature = int.MinValue;
        SetName(string.Empty);
        if (skillTooltip != null)
            skillTooltip.HideImmediate();
        SetActiveCount(skillIcons, 0);
        ClearStatusIcons(statusIcons);
        ClearStatusIcons(specialIcons);
    }

    private void Update()
    {
        if (boundMonster == null)
            return;

        MonsterRuntimeData runtime = boundMonster.RuntimeData;
        if (runtime == null || runtime.IsDead)
        {
            // 표시 중인 몬스터가 사라지거나 죽으면 몬스터 클릭 상태를 끝냅니다.
            if (MonsterUnit.CurrentInfoSelectedMonster == boundMonster)
                MonsterUnit.ClearMonsterInfoSelection();
            Clear();
            return;
        }

        RefreshName(runtime);

        int signature = CalculateStatusSignature(runtime.StatusEffects);
        if (signature != lastStatusSignature)
        {
            RebuildStatusEffects(runtime);
            lastStatusSignature = signature;
        }
    }

    private void HandleLocaleChanged(Locale _)
    {
        if (boundMonster != null)
            RefreshAll();
    }

    private void RefreshAll()
    {
        MonsterRuntimeData runtime = boundMonster != null ? boundMonster.RuntimeData : null;
        if (runtime == null)
        {
            Clear();
            return;
        }

        RefreshName(runtime);
        RebuildSkills(runtime);
        RebuildStatusEffects(runtime);
        lastStatusSignature = CalculateStatusSignature(runtime.StatusEffects);
    }

    private void RefreshName(MonsterRuntimeData runtime)
    {
        string displayName = runtime.GetDisplayName();
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = !string.IsNullOrWhiteSpace(runtime.Name) ? runtime.Name : runtime.MonsterId;
        SetName(displayName ?? string.Empty);
    }

    private void SetName(string value)
    {
        if (monsterNameText == null || monsterNameText.text == value)
            return;
        LocaleTMPFontGuard.SetText(monsterNameText, value);
    }

    private void RebuildSkills(MonsterRuntimeData runtime)
    {
        if (skillIconContainer == null)
        {
            SetActiveCount(skillIcons, 0);
            return;
        }

        List<string> ids = GetOrderedSkillIds(runtime);
        DataManager dataManager = DataManager.Instance;
        List<MonsterSkillData> skills = new();
        for (int i = 0; i < ids.Count; i++)
        {
            if (dataManager == null || dataManager.MonsterSkillDatabase == null)
                break;
            MonsterSkillData data = dataManager.MonsterSkillDatabase.Get(ids[i]);
            if (data != null)
                skills.Add(data);
        }

        if (skills.Count > 0)
            EnsureSkillTooltip();

        for (int i = 0; i < skills.Count; i++)
        {
            if (i >= skillIcons.Count)
                skillIcons.Add(CreateSkillIcon());
            else if (skillIcons[i] == null)
                skillIcons[i] = CreateSkillIcon();

            BattleHudMonsterSkillIcon icon = skillIcons[i];
            icon.gameObject.SetActive(true);
            icon.gameObject.name = "MonsterSkillIcon_" + skills[i].SkillId;
            icon.Bind(skills[i], skillTooltip, boundMonster);
        }
        SetActiveCount(skillIcons, skills.Count);
    }

    private BattleHudMonsterSkillIcon CreateSkillIcon()
    {
        if (skillIconPrefab != null)
            return Instantiate(skillIconPrefab, skillIconContainer, false);

        GameObject go = new GameObject("MonsterSkillIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = skillIconContainer.gameObject.layer;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(skillIconContainer, false);
        rt.sizeDelta = skillIconSize;
        LayoutElement layout = go.AddComponent<LayoutElement>();
        layout.preferredWidth = skillIconSize.x;
        layout.preferredHeight = skillIconSize.y;
        return go.AddComponent<BattleHudMonsterSkillIcon>();
    }

    // 캐릭터 HUD 상태 아이콘과 같은 방식: 같은 EffectId 아이콘은 재사용해서 툴팁이 깜빡이지 않게 합니다.
    private void RebuildStatusEffects(MonsterRuntimeData runtime)
    {
        RefreshColumns(runtime);
        RefreshIconRow(specialIcons, specialIconContainer, specialIconPrefab,
            BuildDisplayStatuses(runtime.StatusEffects, true));
        RefreshIconRow(statusIcons, statusIconContainer, statusIconPrefab,
            BuildDisplayStatuses(runtime.StatusEffects, false));
    }

    private static void RefreshIconRow(List<StatusEffectIcon> icons, RectTransform container,
        StatusEffectIcon prefab, List<StatusEffectRuntimeData> statuses)
    {
        if (container == null || prefab == null)
        {
            ClearStatusIcons(icons);
            return;
        }

        Dictionary<string, StatusEffectIcon> existing = new(StringComparer.OrdinalIgnoreCase);
        for (int i = icons.Count - 1; i >= 0; i--)
        {
            StatusEffectIcon icon = icons[i];
            if (icon == null)
            {
                icons.RemoveAt(i);
                continue;
            }

            string effectId = GetIconEffectId(icon);
            if (string.IsNullOrEmpty(effectId) || existing.ContainsKey(effectId))
            {
                icons.RemoveAt(i);
                Destroy(icon.gameObject);
                continue;
            }
            existing.Add(effectId, icon);
        }

        icons.Clear();
        for (int i = 0; i < statuses.Count; i++)
        {
            StatusEffectRuntimeData effect = statuses[i];
            if (!existing.TryGetValue(effect.EffectId, out StatusEffectIcon icon) || icon == null)
            {
                icon = Instantiate(prefab, container, false);
                icon.gameObject.name = StatusIconPrefix + effect.EffectId;
                icon.EnableHoverScale(1.05f);
                icon.SetTooltipAnchor(icon.transform as RectTransform, aboveCenter: true);
            }
            else
            {
                existing.Remove(effect.EffectId);
            }

            icon.Set(effect);
            icon.transform.SetSiblingIndex(i);
            icons.Add(icon);
        }

        foreach (StatusEffectIcon unused in existing.Values)
            if (unused != null)
                Destroy(unused.gameObject);
    }

    private const string StatusIconPrefix = "StatusEffect_";

    private static string GetIconEffectId(StatusEffectIcon icon)
    {
        string objectName = icon.gameObject.name;
        return objectName.StartsWith(StatusIconPrefix, StringComparison.Ordinal)
            ? objectName.Substring(StatusIconPrefix.Length)
            : string.Empty;
    }

    private static void ClearStatusIcons(List<StatusEffectIcon> statusIcons)
    {
        for (int i = 0; i < statusIcons.Count; i++)
            if (statusIcons[i] != null)
                Destroy(statusIcons[i].gameObject);
        statusIcons.Clear();
    }

    private static void SetActiveCount<T>(List<T> items, int count) where T : Component
    {
        for (int i = count; i < items.Count; i++)
            if (items[i] != null)
                items[i].gameObject.SetActive(false);
    }

    // 예전 몬스터 정보창과 같은 규칙으로 스킬 ID를 모읍니다. (행동별 후보 → 보유 스킬, 중복/0 제외)
    private static List<string> GetOrderedSkillIds(MonsterRuntimeData runtime)
    {
        List<string> result = new();
        HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
        if (runtime == null)
            return result;

        if (runtime.PossibleSkillIdsByActionIndex != null)
            for (int i = 0; i < runtime.PossibleSkillIdsByActionIndex.Length; i++)
                AddSkillId(runtime.PossibleSkillIdsByActionIndex[i], result, added);

        if (runtime.PossSkillIds != null)
            for (int i = 0; i < runtime.PossSkillIds.Count; i++)
                AddSkillId(runtime.PossSkillIds[i], result, added);

        return result;
    }

    private static void AddSkillId(string skillId, List<string> result, HashSet<string> added)
    {
        if (string.IsNullOrWhiteSpace(skillId))
            return;
        string id = skillId.Trim();
        if (id == "0" || !added.Add(id))
            return;
        result.Add(id);
    }

    // 보호막은 표시용 E_Armor 상태로 합쳐서 보여 줍니다. (실제 데이터는 바꾸지 않음)
    private static List<StatusEffectRuntimeData> BuildDisplayStatuses(List<StatusEffectRuntimeData> statuses, bool innateTraits)
    {
        List<StatusEffectRuntimeData> result = new();
        Dictionary<string, StatusEffectRuntimeData> merged = new(StringComparer.OrdinalIgnoreCase);
        if (statuses != null)
        {
            for (int i = 0; i < statuses.Count; i++)
            {
                StatusEffectRuntimeData status = statuses[i];
                if (!StatusEffectIcon.CanDisplay(status) || status.IsMonsterInnateTrait != innateTraits)
                    continue;

                string effectId = status.EffectId.Trim();
                if (string.Equals(effectId, "E_Armor", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (merged.TryGetValue(effectId, out StatusEffectRuntimeData existing))
                {
                    existing.Stack += status.Stack;
                    existing.TurnCount = Mathf.Max(existing.TurnCount, status.TurnCount);
                    existing.IsPassive |= status.IsPassive;
                    continue;
                }

                StatusEffectRuntimeData copy = new StatusEffectRuntimeData(effectId, status.Stack, status.TurnCount)
                {
                    IsMonsterInnateTrait = status.IsMonsterInnateTrait,
                    IsPassive = status.IsPassive,
                    SourceSkillId = status.SourceSkillId
                };
                merged.Add(effectId, copy);
                result.Add(copy);
            }
        }

        return result;
    }

    private static int CalculateStatusSignature(List<StatusEffectRuntimeData> statuses)
    {
        unchecked
        {
            int hash = 17;
            if (statuses == null)
                return hash;
            hash = hash * 31 + statuses.Count;
            for (int i = 0; i < statuses.Count; i++)
            {
                StatusEffectRuntimeData status = statuses[i];
                if (status == null)
                {
                    hash *= 31;
                    continue;
                }
                hash = hash * 31 + (status.EffectId != null ? status.EffectId.GetHashCode() : 0);
                hash = hash * 31 + status.Stack;
                hash = hash * 31 + status.TurnCount;
                hash = hash * 31 + (status.IsMonsterInnateTrait ? 1 : 0);
                hash = hash * 31 + (status.IsPassive ? 1 : 0);
            }
            return hash;
        }
    }
}
