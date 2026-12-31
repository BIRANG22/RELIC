using TMPro;
using UnityEngine;

// One instance per tooltip owner. The original width must survive repeated skill changes.
internal sealed class SkillTooltipTitleLayout
{
    private const float Gap = 8f;
    private TMP_Text cachedName;
    private float fullWidth;

    public bool TryApply(TMP_Text title, TMP_Text typeText, bool isFast)
    {
        // Older panels can have a plain type label instead of a separate badge.
        if (title == null || typeText == null || typeText.transform.parent is not RectTransform badge ||
            badge.parent != title.transform.parent)
            return false;

        RectTransform rect = title.rectTransform;
        if (cachedName != title)
        {
            cachedName = title;
            fullWidth = rect.rect.width;
        }

        badge.gameObject.SetActive(isFast);
        LocaleTMPFontGuard.Prepare(title);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Ellipsis;
        float width = isFast ? Mathf.Max(0f, fullWidth - badge.rect.width * badge.localScale.x - Gap) : fullWidth;
        float left = rect.localPosition.x + rect.rect.xMin * rect.localScale.x;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        Vector3 origin = rect.localPosition;
        origin.x = left - rect.rect.xMin * rect.localScale.x;
        rect.localPosition = origin;

        // Some localized fonts exceed the prefab height and TMP would omit the whole line.
        float height = title.GetPreferredValues(title.text, Mathf.Infinity, Mathf.Infinity).y;
        if (height > rect.rect.height)
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(height));

        if (!isFast)
            return true;

        LocalizedTMPText.ProtectDynamicOwnership(typeText);
        LocaleTMPFontGuard.SetText(typeText, GameLocalization.Get("ui.record.fast_skill", "\uC120\uD589"));
        title.ForceMeshUpdate();
        Vector3 right = rect.TransformPoint(new Vector3(title.textBounds.max.x, rect.rect.center.y, 0f));
        Vector3 position = badge.parent.InverseTransformPoint(right);
        position.x += Gap - badge.rect.xMin * badge.localScale.x;
        position.y -= badge.rect.center.y * badge.localScale.y;
        position.z = badge.localPosition.z;
        badge.localPosition = position;
        return true;
    }
}
