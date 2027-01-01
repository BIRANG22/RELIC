using Relic.Gameplay.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UnitStatusEffectTooltipItemUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;

    internal TMP_Text DescriptionText => descriptionText;
    internal RectTransform BackgroundRect => backgroundImage != null
        ? backgroundImage.rectTransform
        : transform as RectTransform;

    [Header("Grid Effect Icons")]
    [Tooltip("����(GR_Skull_bone) ������ ǥ���� �������Դϴ�.")]
    [SerializeField] private Sprite skullBoneGridIcon;
    [Tooltip("�Ź���(GR_spider_web) ������ ǥ���� ��������Ʈ�Դϴ�.")]
    [SerializeField] private Sprite spiderWebGridIcon;
    [SerializeField] private Sprite spiderEggGridIcon;

    public void BindFallbackReferences(Image icon, TMP_Text title, TMP_Text description)
    {
        iconImage = icon;
        titleText = title;
        descriptionText = description;
    }

    public void BindFallbackReferences(Image background, Image icon, TMP_Text title, TMP_Text description)
    {
        backgroundImage = background;
        iconImage = icon;
        titleText = title;
        descriptionText = description;
    }

    private void Awake()
    {
        DisableRaycastTargets();
    }

    public void Set(StatusEffectRuntimeData data) => SetContent(data, allowLinks: true);

    internal void SetTooltip(StatusEffectRuntimeData data) => SetContent(data, allowLinks: false);

    private void SetContent(StatusEffectRuntimeData data, bool allowLinks)
    {
        if (data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        DisableRaycastTargets();

        EffectMasterData masterData = GetEffectMasterData(data.EffectId);

        if (iconImage != null)
        {
            iconImage.sprite = GetIcon(data.EffectId);
            iconImage.color = GetEffectIconColor(data.EffectId);
            iconImage.enabled = iconImage.sprite != null;
            iconImage.raycastTarget = false;
        }

        if (titleText != null)
        {
            if (masterData != null && !string.IsNullOrWhiteSpace(masterData.Name))
            {
                titleText.richText = true;
                titleText.text = SkillDescriptionFormatter.FormatDisplayNumbers(GameDataLocalization.EffectName(masterData));
            }
            else
                titleText.text = data.EffectId;
        }

        if (descriptionText != null)
        {
            if (masterData != null && !string.IsNullOrWhiteSpace(masterData.ToolTip))
            {
                descriptionText.richText = true;
                string tooltip = GameDataLocalization.EffectTooltip(masterData);
                if (allowLinks)
                {
                    EffectLinkUnderline.Bind(descriptionText);
                    descriptionText.text = MonsterInnateEffectDescriptionFormatter.Format(
                        tooltip, data.EffectId, DataManager.Instance?.EffectDatabase, DataManager.Instance?.GridEffectDatabase);
                }
                else
                    descriptionText.text = FormatTooltipDescription(tooltip);
            }
            else
                descriptionText.text = string.Empty;
        }
    }

    // Grid effects referenced by monster innate descriptions share this item view.
    public void SetGridEffect(GridEffectData data)
    {
        if (data == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);
        DisableRaycastTargets();
        if (iconImage != null)
        {
            Sprite gridIcon = DataManager.Instance?.GridEffectSpriteDatabase?.GetIcon(data.GridEffectID);
            if (string.Equals(data.GridEffectID, "GR_Skull_bone", StringComparison.OrdinalIgnoreCase))
                gridIcon = skullBoneGridIcon;
            else if (string.Equals(data.GridEffectID, "GR_spider_web", StringComparison.OrdinalIgnoreCase))
                gridIcon = spiderWebGridIcon;
            else if (string.Equals(data.GridEffectID, "GR_spider_egg", StringComparison.OrdinalIgnoreCase))
                gridIcon = spiderEggGridIcon;
            iconImage.sprite = gridIcon;
            // Grid effects are not beneficial or harmful. Reset pooled icon tint.
            iconImage.color = Color.white;
            iconImage.enabled = gridIcon != null;
            iconImage.raycastTarget = false;
        }
        if (titleText != null)
            titleText.text = GameDataLocalization.GridEffectName(data);
        if (descriptionText != null)
        {
            string description = GameDataLocalization.GridEffectTooltip(data) ?? string.Empty;

            string valueRate = SkillDescriptionFormatter.FormatDisplayNumbers(data.ValueRate.ToString());
            string duration = SkillDescriptionFormatter.FormatDisplayNumbers(Mathf.Max(0, data.Duration).ToString());
            description = description.Replace("{ValueRate1}", valueRate)
                .Replace("{ValueRate}", valueRate)
                .Replace("{Duration}", duration);
            descriptionText.richText = true;
            descriptionText.text = FormatTooltipDescription(description);
        }
    }

    private static readonly Regex TooltipEffectLink = new(
        @"<link\s*=\s*[""']?(?:effecticon|gridicon):[^>]+>(.*?)</link>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    // A tooltip opened from a link is the end of navigation. Keep the localized,
    // colored token text without scanning ordinary words for more effect names.
    internal static string FormatTooltipDescription(string source)
    {
        string text = SkillDescriptionFormatter.ReplaceEffectTokens(source);
        text = TooltipEffectLink.Replace(text, match =>
            Regex.Replace(match.Groups[1].Value, @"</?u(?:=[^>]*)?>", string.Empty, RegexOptions.IgnoreCase));
        return SkillDescriptionFormatter.FormatDisplayNumbers(text);
    }

    private void DisableRaycastTargets()
    {
        if (backgroundImage != null)
            backgroundImage.raycastTarget = false;

        if (iconImage != null)
            iconImage.raycastTarget = false;

        if (titleText != null)
            titleText.raycastTarget = false;

        if (descriptionText != null)
            descriptionText.raycastTarget = false;
    }

    private EffectMasterData GetEffectMasterData(string effectId)
    {
        if (DataManager.Instance == null || DataManager.Instance.EffectDatabase == null)
            return null;

        DataManager.Instance.EffectDatabase.TryGet(effectId, out EffectMasterData masterData);
        return masterData;
    }

    private Color GetEffectIconColor(string effectId)
    {
        DataManager manager = DataManager.Instance;
        if (manager == null || manager.StatusEffectIconDatabase == null)
            return Color.white;

        return manager.StatusEffectIconDatabase.GetIconColor(
            effectId, manager.EffectDatabase, false);
    }

    private Sprite GetIcon(string effectId)
    {
        if (DataManager.Instance == null || DataManager.Instance.StatusEffectIconDatabase == null)
            return null;

        if (DataManager.Instance.StatusEffectIconDatabase.TryGetIcon(effectId, out Sprite icon))
            return icon;

        return null;
    }
}

public static class MonsterInnateEffectDescriptionFormatter
{
    private readonly struct Reference
    {
        public Reference(string id, string name, EffectType? type)
        {
            Id = id;
            Name = name;
            Type = type;
        }

        public string Id { get; }
        public string Name { get; }
        public EffectType? Type { get; }
    }

    public static string Format(
        string source,
        string currentEffectId,
        EffectDatabase effectDatabase,
        GridEffectDatabase gridEffectDatabase)
    {
        if (string.IsNullOrWhiteSpace(source))
            return source ?? string.Empty;

        List<Reference> references = BuildReferences(
            currentEffectId, effectDatabase, gridEffectDatabase);
        Dictionary<string, Reference> byName = references.ToDictionary(
            value => value.Name, StringComparer.Ordinal);
        string names = string.Join("|", references.Select(value => Regex.Escape(value.Name)));
        string pattern = @"<link\b[^>]*>.*?</link>|<[^>]+>|\{(?<token>E_[A-Za-z0-9_]+)\}|\{[^{}]*\}";
        if (names.Length > 0)
            pattern += "|(?<name>" + names + ")";
        string linked = Regex.Replace(
            source,
            pattern,
            match =>
            {
                if (match.Groups["name"].Success)
                    return FormatReference(byName[match.Value]);

                string token = match.Groups["token"].Value;
                if (token.Length > 0 && !string.Equals(token, "E_MissingHPStrike", StringComparison.OrdinalIgnoreCase) &&
                    IsEffectReference(token, currentEffectId) &&
                    effectDatabase != null && effectDatabase.TryGet(token, out EffectMasterData effect) &&
                    effect != null)
                {
                    string name = GameDataLocalization.EffectName(effect)?.Trim();
                    if (!string.IsNullOrEmpty(name))
                        return FormatReference(new Reference(effect.EffectId, name, effect.EffectType));
                }

                return match.Value;
            },
            RegexOptions.CultureInvariant | RegexOptions.Singleline);
        return SkillDescriptionFormatter.FormatDisplayNumbers(SkillDescriptionFormatter.ReplaceEffectTokens(linked));
    }

    private static string FormatReference(Reference reference)
    {
        // Match whole grid names so a shorter status name inside them is not linked.
        if (!reference.Type.HasValue) return reference.Name;
        string coloredName = SkillDescriptionFormatter.ColorEffectName(reference.Name, reference.Type.Value);
        return $"<link=\"effecticon:{reference.Id}\"><u>{coloredName}</u></link>";
    }

    private static bool IsEffectReference(string id, string currentEffectId) =>
        !string.Equals(id, currentEffectId, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(id, "E_Strike", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(id, "E_Move", StringComparison.OrdinalIgnoreCase);

    private static List<Reference> BuildReferences(
        string currentEffectId,
        EffectDatabase effectDatabase,
        GridEffectDatabase gridEffectDatabase)
    {
        Dictionary<string, Reference> byName = new(StringComparer.Ordinal);
        if (effectDatabase != null)
        {
            IEnumerable<EffectMasterData> effects = effectDatabase.All.Values
                .Where(value => value != null)
                .OrderByDescending(value => value.Mark)
                .ThenBy(value => value.EffectId, StringComparer.Ordinal);
            foreach (EffectMasterData effect in effects)
            {
                if (!IsEffectReference(effect.EffectId, currentEffectId))
                    continue;
                string name = GameDataLocalization.EffectName(effect)?.Trim();
                if (!string.IsNullOrEmpty(name) && !byName.ContainsKey(name))
                    byName.Add(name, new Reference(effect.EffectId, name, effect.EffectType));
            }
        }

        if (gridEffectDatabase != null)
        {
            foreach (GridEffectData grid in gridEffectDatabase.GetAll().Values)
            {
                if (grid == null)
                    continue;
                string name = GameDataLocalization.GridEffectName(grid)?.Trim();
                if (!string.IsNullOrEmpty(name) && !byName.ContainsKey(name))
                    byName.Add(name, new Reference(grid.GridEffectID, name, null));
            }
        }

        return byName.Values
            .OrderByDescending(value => value.Name.Length)
            .ThenBy(value => value.Name, StringComparer.Ordinal)
            .ToList();
    }
}
