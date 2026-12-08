using UnityEngine;

internal static class LobbyTooltipRarityColor
{
    internal static Color Resolve(string rarity, Color defaultColor)
    {
        if (string.IsNullOrWhiteSpace(rarity))
            return defaultColor;

        rarity = rarity.Trim();
        if (!RecordPanelUI.TryGetCachedRarityDisplayColor(rarity, out Color color))
        {
            // Match the Record prefab when its palette has not been loaded yet.
            color = rarity.ToLowerInvariant() switch
            {
                "rare" => new Color(0.39417946f, 0.60176724f, 0.8113208f),
                "epic" => new Color(0.74110556f, 0.46079564f, 0.8962264f),
                "unique" => new Color(0.9245283f, 0.41429335f, 0.42449585f),
                "exclusive" => new Color(1f, 0.7363783f, 0.36320752f),
                _ => new Color(0.7607843f, 0.8181423f, 0.8901961f)
            };
        }

        color.a = defaultColor.a;
        return color;
    }
}
