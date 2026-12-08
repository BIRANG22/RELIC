using UnityEngine;
using UnityEngine.UI;

internal static class LobbySlotTooltipPosition
{
    private const float SlotGap = 12f;

    internal static void Place(RectTransform tooltip, RectTransform slot)
    {
        if (tooltip == null || slot == null)
            return;

        Canvas canvas = tooltip.GetComponentInParent<Canvas>();
        if (canvas == null || !(canvas.rootCanvas.transform is RectTransform canvasRect))
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(tooltip);
        Bounds slotBounds = GetSlotBounds(canvasRect, slot);
        Bounds tooltipBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvasRect, tooltip);
        Rect screen = canvasRect.rect;

        float x = slotBounds.max.x + SlotGap;
        if (x + tooltipBounds.size.x > screen.xMax)
            x = slotBounds.min.x - SlotGap - tooltipBounds.size.x;

        x = Mathf.Clamp(x, screen.xMin, Mathf.Max(screen.xMin, screen.xMax - tooltipBounds.size.x));
        float minTop = Mathf.Min(screen.yMin + tooltipBounds.size.y, screen.yMax);
        float y = Mathf.Clamp(slotBounds.max.y, minTop, screen.yMax);
        tooltip.position += canvasRect.TransformVector(new Vector3(x - tooltipBounds.min.x, y - tooltipBounds.max.y, 0f));
    }

    private static Bounds GetSlotBounds(RectTransform canvas, RectTransform slot)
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
