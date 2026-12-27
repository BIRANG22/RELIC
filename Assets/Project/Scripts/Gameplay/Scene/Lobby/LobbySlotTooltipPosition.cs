using System.Collections.Generic;
using System.Text.RegularExpressions;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class LobbySlotTooltipPosition
{
    private const float SlotGap = 12f;
    private static readonly Regex MonsterLink = new(
        @"<link\s*=\s*""(?:effecticon|gridicon):(?<id>[^""]+)""[^>]*>", RegexOptions.IgnoreCase);

    private static List<string> MonsterLinkedIds(string text)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (Match link in MonsterLink.Matches(text ?? string.Empty))
        {
            string id = link.Groups["id"].Value.Trim();
            if (seen.Add(id)) ids.Add(id);
        }
        return ids;
    }

    internal static void Place(RectTransform tooltip, RectTransform slot, RectTransform panelBody = null, bool placeLeft = false, bool keepOnScreen = true)
    {
        if (tooltip == null || slot == null)
            return;

        Canvas canvas = tooltip.GetComponentInParent<Canvas>();
        if (canvas == null || !(canvas.rootCanvas.transform is RectTransform canvasRect))
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);
        Bounds slotBounds = GetRectBounds(canvasRect, slot);
        Bounds tooltipBounds = panelBody != null
            ? GetRectBounds(canvasRect, panelBody)
            : RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, tooltip);
        Rect screen = canvasRect.rect;

        float x = slotBounds.max.x + SlotGap;
        float y = slotBounds.max.y;
        if (placeLeft || (keepOnScreen && x + tooltipBounds.size.x > screen.xMax))
            x = slotBounds.min.x - SlotGap - tooltipBounds.size.x;

        if (keepOnScreen)
        {
            x = Mathf.Clamp(x, screen.xMin, Mathf.Max(screen.xMin, screen.xMax - tooltipBounds.size.x));
            float minTop = Mathf.Min(screen.yMin + tooltipBounds.size.y, screen.yMax);
            y = Mathf.Clamp(y, minTop, screen.yMax);
        }
        tooltip.position += canvasRect.TransformVector(new Vector3(x - tooltipBounds.min.x, y - tooltipBounds.max.y, 0f));
    }

    internal static void ShowLinkedEffects(RectTransform panel, RectTransform body, TMP_Text description,
        UnitStatusEffectTooltipItemUI prefab, List<UnitStatusEffectTooltipItemUI> items, bool includeGridEffects = false)
    {
        int used = 0;
        var database = DataManager.Instance?.EffectDatabase;
        if (panel != null && body != null && prefab != null && description != null && database != null)
        {
            const float gap = 8f;
            var corners = new Vector3[4];
            body.GetWorldCorners(corners);
            Vector3 next = corners[2] + panel.TransformVector(Vector3.up * gap);
            List<string> ids = includeGridEffects ? MonsterLinkedIds(description.text)
                : SkillDescriptionFormatter.ExtractLinkedEffectIds(description.text);
            var grids = includeGridEffects ? DataManager.Instance.GridEffectDatabase : null;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                GridEffectData grid = null;
                if (ids[i].StartsWith("GR_", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (grids == null || !grids.TryGet(ids[i], out grid) || grid == null) continue;
                }
                else if (!database.TryGet(ids[i], out EffectMasterData effect) || effect == null)
                    continue;

                if (used == items.Count)
                    items.Add(Object.Instantiate(prefab, panel, false));

                UnitStatusEffectTooltipItemUI item = items[used++];
                if (grid != null) item.SetGridEffect(grid);
                else item.Set(new StatusEffectRuntimeData(ids[i], 1));
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)item.transform);
                item.BackgroundRect.GetWorldCorners(corners);
                item.transform.position += next - corners[3];
                next += corners[2] - corners[3] + panel.TransformVector(Vector3.up * gap);
            }
        }

        for (int i = used; i < items.Count; i++)
            items[i].gameObject.SetActive(false);
    }

    internal static Bounds GetRectBounds(RectTransform canvas, RectTransform slot)
    {
        Rect rect = slot.rect;
        Vector3 ToCanvas(float x, float y) => canvas.InverseTransformPoint(slot.TransformPoint(new Vector3(x, y, 0f)));

        Bounds bounds = new Bounds(ToCanvas(rect.xMin, rect.yMin), Vector3.zero);
        bounds.Encapsulate(ToCanvas(rect.xMin, rect.yMax));
        bounds.Encapsulate(ToCanvas(rect.xMax, rect.yMin));
        bounds.Encapsulate(ToCanvas(rect.xMax, rect.yMax));
        return bounds;
    }
}
