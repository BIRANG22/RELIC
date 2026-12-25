using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Resolution-independent lobby ornamentation. Attach to a sprite-free Image.</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
public sealed class LobbyReferenceMesh : BaseMeshEffect
{
    public enum Shape { Gradient, Ribbon, Frame, RoundedFill, RoundedOutline, Explore, Selection, Divider, HeaderLine, PlatformFill, PlatformOutline, RadialGradient, HexagonOutline }

    [SerializeField] private Shape shape;
    [SerializeField] private Color topLeft = Color.white;
    [SerializeField] private Color topRight = Color.white;
    [SerializeField] private Color bottomLeft = Color.white;
    [SerializeField] private Color bottomRight = Color.white;
    [SerializeField, Min(0.1f)] private float lineWidth = 1f;
    [SerializeField, Min(0f)] private float radius = 6f;
    [SerializeField, Range(0f, 1f)] private float edgeFade;
    [SerializeField, Range(0f, 0.5f)] private float verticalEdgeFade;
    [Tooltip("저해상도에서도 유지할 선의 최소 화면 픽셀 두께입니다. 0이면 사용하지 않습니다.")]
    [SerializeField, Min(0f)] private float minimumPixelWidth;
    [SerializeField, Range(0f, 2f)] private float antiAliasPixels;

    private VertexHelper mesh;
    private Rect rect;
    private Color tint;
    private Color? fillHighlight;
    private float pixelScale = 1f;

    internal void SetFillHighlight(Color? color)
    {
        if (fillHighlight == color) return;
        fillHighlight = color;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    // Blur replicas copy presentation only; no source behaviour or UI state is cloned.
    internal void CopyAppearanceTo(LobbyReferenceMesh target)
    {
        if (target == null) return;
        bool changed = target.shape != shape || target.topLeft != topLeft || target.topRight != topRight ||
            target.bottomLeft != bottomLeft || target.bottomRight != bottomRight ||
            target.lineWidth != lineWidth || target.radius != radius || target.edgeFade != edgeFade ||
            target.verticalEdgeFade != verticalEdgeFade || target.minimumPixelWidth != minimumPixelWidth ||
            target.antiAliasPixels != antiAliasPixels;
        target.shape = shape;
        target.topLeft = topLeft;
        target.topRight = topRight;
        target.bottomLeft = bottomLeft;
        target.bottomRight = bottomRight;
        target.lineWidth = lineWidth;
        target.radius = radius;
        target.edgeFade = edgeFade;
        target.verticalEdgeFade = verticalEdgeFade;
        target.minimumPixelWidth = minimumPixelWidth;
        target.antiAliasPixels = antiAliasPixels;
        target.SetFillHighlight(fillHighlight);
        target.enabled = enabled;
        if (changed && target.graphic != null) target.graphic.SetVerticesDirty();
    }

    private float GetPixelScale()
    {
        Canvas canvas = graphic != null ? graphic.canvas : null;
        if (canvas == null) return 1f;
        Canvas root = canvas.rootCanvas;
        Vector3 rootScale = root.transform.lossyScale;
        Vector3 localScale = graphic.rectTransform.lossyScale;
        float x = Mathf.Abs(localScale.x) / Mathf.Max(0.0001f, Mathf.Abs(rootScale.x));
        float y = Mathf.Abs(localScale.y) / Mathf.Max(0.0001f, Mathf.Abs(rootScale.y));
        return Mathf.Max(0.0001f, root.scaleFactor * Mathf.Min(x, y));
    }

    private void LateUpdate()
    {
        if (minimumPixelWidth <= 0f && antiAliasPixels <= 0f) return;
        float current = GetPixelScale();
        if (Mathf.Approximately(current, pixelScale)) return;
        pixelScale = current;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        // Keep the sprite UVs and tint while matching the platform beneath it.
        if (shape == Shape.PlatformOutline && graphic is Image image &&
            image.overrideSprite != null && image.type == Image.Type.Simple && vh.currentVertCount == 4)
        {
            Rect bounds = image.rectTransform.rect;
            float inset = PlatformInset(bounds.width);
            UIVertex vertex = default;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                if (vertex.position.y <= bounds.center.y) continue;
                vertex.position.x += vertex.position.x < bounds.center.x ? inset : -inset;
                vh.SetUIVertex(vertex, i);
            }
            return;
        }

        mesh = vh;
        rect = graphic.rectTransform.rect;
        tint = graphic.color;
        pixelScale = GetPixelScale();
        vh.Clear();
        if (rect.width <= 0f || rect.height <= 0f) return;
        if (shape == Shape.Frame || shape == Shape.Ribbon || shape == Shape.PlatformOutline || shape == Shape.HexagonOutline)
            rect = InsetForStroke(rect);
        switch (shape)
        {
            case Shape.Gradient: GradientRect(); break;
            case Shape.RadialGradient: GradientRect(); break;
            case Shape.Ribbon: Ribbon(); break;
            case Shape.Frame: Frame(); break;
            case Shape.RoundedFill: Rounded(false); break;
            case Shape.RoundedOutline: Rounded(true); break;
            case Shape.Explore: Explore(); break;
            case Shape.HexagonOutline: HexagonOutline(); break;
            case Shape.Selection: Selection(); break;
            case Shape.Divider: Divider(); break;
            case Shape.PlatformFill: Platform(false); break;
            case Shape.PlatformOutline: Platform(true); break;
            case Shape.HeaderLine:
                Line(Point(0, 0.5f), Point(1, 0.5f));
                Diamond(Point(0, 0.5f), 3.5f, tint);
                Diamond(Point(1, 0.5f), 3.5f, tint);
                break;
        }
        mesh = null;
    }

    private Color Sample(Vector2 p)
    {
        float x = Mathf.InverseLerp(rect.xMin, rect.xMax, p.x);
        float y = Mathf.InverseLerp(rect.yMin, rect.yMax, p.y);
        Color c = Color.Lerp(Color.Lerp(bottomLeft, bottomRight, x), Color.Lerp(topLeft, topRight, x), y) * tint;
        if (fillHighlight is Color highlight)
        {
            highlight.a *= c.a;
            c = highlight;
        }

        if (shape == Shape.RadialGradient)
        {
            float distance = new Vector2(x * 2f - 1f, y * 2f - 1f).magnitude;
            // Keep a readable center; concentrate the soft falloff toward the perimeter.
            c.a *= 1f - Mathf.SmoothStep(0f, 1f, distance * distance);
        }
        if (edgeFade > 0f)
            c.a *= Mathf.SmoothStep(0f, 1f, Mathf.Min(x, 1f - x) / edgeFade);
        if (verticalEdgeFade > 0f)
            c.a *= Mathf.SmoothStep(0f, 1f, Mathf.Min(y, 1f - y) / verticalEdgeFade);
        return c;
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(a, ca, Vector2.zero); mesh.AddVert(b, cb, Vector2.zero);
        mesh.AddVert(c, cc, Vector2.zero); mesh.AddVert(d, cd, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2); mesh.AddTriangle(n, n + 2, n + 3);
    }

    private void Fill(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        => Quad(a, b, c, d, Sample(a), Sample(b), Sample(c), Sample(d));

    private void Stroke(Vector2 a, Vector2 b, Color ca, Color cb, float width = -1f)
    {
        Vector2 dir = b - a;
        if (dir.sqrMagnitude < 0.00001f) return;
        float thickness = Mathf.Max(width > 0f ? width : lineWidth, minimumPixelWidth / pixelScale);
        Vector2 unitNormal = new Vector2(-dir.y, dir.x).normalized;
        Vector2 normal = unitNormal * (thickness * 0.5f);
        Quad(a - normal, a + normal, b + normal, b - normal, ca, ca, cb, cb);
        if (antiAliasPixels <= 0f) return;
        Vector2 outer = normal + unitNormal * (antiAliasPixels / pixelScale);
        Color clearA = ca, clearB = cb;
        clearA.a = clearB.a = 0f;
        Quad(a - outer, a - normal, b - normal, b - outer, clearA, ca, cb, clearB);
        Quad(a + normal, a + outer, b + outer, b + normal, ca, clearA, clearB, cb);
    }

    private void Line(Vector2 a, Vector2 b) => Stroke(a, b, Sample(a), Sample(b));
    private Vector2 Point(float x, float y) => new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, x), Mathf.Lerp(rect.yMin, rect.yMax, y));

    private void GradientRect()
    {
        const int strips = 32;
        int rows = verticalEdgeFade > 0f || shape == Shape.RadialGradient ? 24 : 1;
        for (int i = 0; i < strips; i++)
        for (int j = 0; j < rows; j++)
            Fill(Point(i / (float)strips, j / (float)rows), Point(i / (float)strips, (j + 1f) / rows),
                Point((i + 1f) / strips, (j + 1f) / rows), Point((i + 1f) / strips, j / (float)rows));
    }

    private void Diamond(Vector2 center, float size, Color color, bool filled = false)
    {
        Vector2 a = center + Vector2.left * size, b = center + Vector2.up * size;
        Vector2 c = center + Vector2.right * size, d = center + Vector2.down * size;
        if (filled) Quad(a, b, c, d, color, color, color, color);
        else { Stroke(a, b, color, color); Stroke(b, c, color, color); Stroke(c, d, color, color); Stroke(d, a, color, color); }
    }

    private void Ribbon()
    {
        // One straight diagonal meets the horizontal edge at an exact corner.
        const int steps = 32;
        float shoulder = Mathf.Min(60f, rect.width * 0.12f);
        Vector2 start = new Vector2(rect.xMin, rect.yMin);
        Vector2 corner = new Vector2(rect.xMin + shoulder, rect.yMax);
        Fill(start, corner, new Vector2(corner.x, rect.yMin), start);
        Color startColor = tint, cornerColor = tint;
        startColor.a *= 0.2f;
        cornerColor.a *= 0.2f * (1f - shoulder / rect.width);
        Stroke(start, corner, startColor, cornerColor);
        for (int i = 0; i < steps; i++)
        {
            float u = Mathf.Lerp(shoulder / rect.width, 1f, i / (float)steps);
            float v = Mathf.Lerp(shoulder / rect.width, 1f, (i + 1f) / steps);
            float xa = Mathf.Lerp(rect.xMin, rect.xMax, u), xb = Mathf.Lerp(rect.xMin, rect.xMax, v);
            float ya = rect.yMax, yb = rect.yMax;
            Fill(new Vector2(xa, rect.yMin), new Vector2(xa, ya), new Vector2(xb, yb), new Vector2(xb, rect.yMin));
            Color a = tint, b = tint; a.a *= 0.2f * (1 - u); b.a *= 0.2f * (1 - v);
            Stroke(new Vector2(xa, ya), new Vector2(xb, yb), a, b);
        }
        Color line = tint; line.a *= 0.5f;
        Stroke(Point(0, 0), Point(0.975f, 0), line, line);
        Diamond(Point(0.99f, 0), 4f, line);
    }

    private void Rounded(bool outline)
    {
        Rect bounds = outline ? InsetForStroke(rect) : rect;
        float r = Mathf.Clamp(radius, 0, Mathf.Min(bounds.width, bounds.height) * 0.5f);
        const int segments = 8;
        var points = new List<Vector2>(36);
        var normals = new List<Vector2>(36);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 center = new Vector2(corner == 0 || corner == 3 ? bounds.xMax - r : bounds.xMin + r,
                corner < 2 ? bounds.yMax - r : bounds.yMin + r);
            for (int step = 0; step <= segments; step++)
            {
                float angle = (corner * 90f + step * 90f / segments) * Mathf.Deg2Rad;
                Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points.Add(center + normal * r);
                normals.Add(normal);
            }
        }
        float half = Mathf.Max(lineWidth, minimumPixelWidth / pixelScale) * 0.5f;
        float fringe = antiAliasPixels / pixelScale;
        for (int i = 0; i < points.Count; i++)
        {
            int j = (i + 1) % points.Count;
            Vector2 a = points[i], b = points[j];
            if (!outline) { Fill(rect.center, a, b, rect.center); continue; }
            // Shared edge vertices form one continuous ring, including the rounded joins.
            Vector2 ai = a - normals[i] * half, ao = a + normals[i] * half;
            Vector2 bi = b - normals[j] * half, bo = b + normals[j] * half;
            Color ca = Sample(a), cb = Sample(b), za = ca, zb = cb;
            za.a = zb.a = 0f;
            Quad(ai, ao, bo, bi, ca, ca, cb, cb);
            if (fringe <= 0f) continue;
            Quad(ao, ao + normals[i] * fringe, bo + normals[j] * fringe, bo, ca, za, zb, cb);
            Quad(ai - normals[i] * fringe, ai, bi, bi - normals[j] * fringe, za, ca, cb, zb);
        }
    }

    private Rect InsetForStroke(Rect bounds)
    {
        float margin = Mathf.Max(lineWidth, minimumPixelWidth / pixelScale) * 0.5f + antiAliasPixels / pixelScale;
        margin = Mathf.Min(margin, Mathf.Min(bounds.width, bounds.height) * 0.49f);
        return Rect.MinMaxRect(bounds.xMin + margin, bounds.yMin + margin, bounds.xMax - margin, bounds.yMax - margin);
    }

    private void HexagonOutline()
    {
        float inset = Mathf.Min(rect.height * 0.28f, rect.width * 0.12f);
        Vector2 a = Point(0, 0.5f), b = Point(0, 1) + Vector2.right * inset;
        Vector2 c = Point(1, 1) - Vector2.right * inset, d = Point(1, 0.5f);
        Vector2 e = Point(1, 0) - Vector2.right * inset, f = Point(0, 0) + Vector2.right * inset;
        Line(a, b); Line(b, c); Line(c, d); Line(d, e); Line(e, f); Line(f, a);
    }

    private static float PlatformInset(float width) => Mathf.Min(12f, width * 0.1f);

    private void Platform(bool outline)
    {
        float inset = PlatformInset(rect.width);
        Vector2 a = Point(0, 0), b = Point(0, 1) + Vector2.right * inset;
        Vector2 c = Point(1, 1) - Vector2.right * inset, d = Point(1, 0);
        if (!outline) Fill(a, b, c, d);
        else { Line(a, b); Line(b, c); Line(c, d); Line(d, a); }
    }

    private void Frame()
    {
        float inset = 14f, arm = 48f;
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sy = -1; sy <= 1; sy += 2)
        {
            Vector2 c = new Vector2(sx < 0 ? rect.xMin : rect.xMax, sy < 0 ? rect.yMin : rect.yMax);
            Vector2 a = c + new Vector2(-sx * arm, 0), b = c + new Vector2(-sx * inset, 0);
            Vector2 d = c + new Vector2(0, -sy * inset), e = c + new Vector2(0, -sy * arm);
            Color fade = Sample(a); fade.a = 0;
            Stroke(a, b, fade, Sample(b)); Line(b, b + new Vector2(sx * 3, -sy * 8));
            Line(b + new Vector2(sx * 3, -sy * 8), d); Stroke(d, e, Sample(d), fade);
        }
        for (int i = 0; i < 32; i++)
        {
            float a = i / 32f, b = (i + 1f) / 32f;
            Color ca = Sample(Point(a, 0)), cb = Sample(Point(b, 0));
            ca.a *= Mathf.Sin(a * Mathf.PI) * 0.45f; cb.a *= Mathf.Sin(b * Mathf.PI) * 0.45f;
            Stroke(Point(a, 0), Point(b, 0), ca, cb); Stroke(Point(a, 1), Point(b, 1), ca, cb);
        }
    }

    private void Explore()
    {
        Vector2 c = rect.center;
        for (int side = -1; side <= 1; side += 2)
        {
            float y = c.y + side * rect.height * 0.39f;
            Diamond(new Vector2(c.x, y), 7f, tint);
            Diamond(new Vector2(c.x, y), 3f, tint, true);
            for (int direction = -1; direction <= 1; direction += 2)
            {
                Vector2 start = new Vector2(c.x + direction * 10f, y - side * 3f);
                Vector2 end = new Vector2(c.x + direction * (10f + rect.width * 0.22f), y - side * 12f);
                Color fade = tint; fade.a = 0f;
                Stroke(start, end, tint, fade);
            }
        }
    }

    private void Selection()
    {
        Vector2 c = rect.center;
        const int columns = 24, rows = 8;
        for (int x = 0; x < columns; x++)
        for (int y = 0; y < rows; y++)
        {
            float x0 = x / (float)columns, x1 = (x + 1f) / columns;
            float y0 = y / (float)rows, y1 = (y + 1f) / rows;
            Quad(Point(x0, y0), Point(x0, y1), Point(x1, y1), Point(x1, y0),
                GlowColor(x0, y0), GlowColor(x0, y1), GlowColor(x1, y1), GlowColor(x1, y0));
        }
        Color clear = tint; clear.a = 0;
        Stroke(Point(0, 0.5f), c, clear, tint, 1.5f); Stroke(c, Point(1, 0.5f), tint, clear, 1.5f);
        Diamond(c, 5f, new Color(1f, 0.94f, 0.91f, tint.a), true);
    }

    private Color GlowColor(float x, float y)
    {
        Color glow = tint;
        glow.a *= Mathf.Pow(1f - Mathf.Abs(x * 2f - 1f), 2f) * Mathf.Pow(1f - Mathf.Abs(y * 2f - 1f), 2f) * 0.55f;
        return glow;
    }

    private void Divider()
    {
        Vector2 c = rect.center;
        Color clear = tint; clear.a = 0;
        Stroke(Point(0, 0.5f), c - Vector2.right * 12f, clear, tint);
        Stroke(c + Vector2.right * 12f, Point(1, 0.5f), tint, clear);
        Diamond(c, 5f, tint, true);
    }
}
