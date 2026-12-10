using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class LobbyReferenceMeshTests
{
    [Test]
    public void RadialGradientFadesToTransparentEllipseWithVisibleCenter()
    {
        var root = new GameObject("RadialShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 200f);
            var effect = root.AddComponent<LobbyReferenceMesh>();
            typeof(LobbyReferenceMesh).GetField("shape", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(effect, LobbyReferenceMesh.Shape.RadialGradient);
            using var vertices = new VertexHelper();
            effect.ModifyMesh(vertices);
            bool visibleCenter = false, softFalloff = false;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                var vertex = UIVertex.simpleVert;
                vertices.PopulateUIVertex(ref vertex, i);
                float distance = new Vector2(vertex.position.x / 200f, vertex.position.y / 100f).magnitude;
                if (distance >= 1f) Assert.That(vertex.color.a, Is.Zero);
                if (distance < 0.01f && vertex.color.a > 250) visibleCenter = true;
                if (distance > 0.4f && distance < 0.8f && vertex.color.a > 0 && vertex.color.a < 200) softFalloff = true;
            }
            Assert.That(visibleCenter && softFalloff, Is.True);
        }
        finally { Object.DestroyImmediate(root); }
    }

    [TestCase(LobbyReferenceMesh.Shape.Gradient)]
    [TestCase(LobbyReferenceMesh.Shape.RadialGradient)]
    public void BlurReplicaPreservesAndSynchronizesGradientGeometry(LobbyReferenceMesh.Shape shape)
    {
        var source = new GameObject("GradientSource", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var parent = new GameObject("ReplicaParent", typeof(RectTransform));
        UIBlurReplicaSource replica = null;
        try
        {
            source.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 120f);
            var effect = source.AddComponent<LobbyReferenceMesh>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(LobbyReferenceMesh).GetField("shape", flags).SetValue(effect, shape);
            var top = typeof(LobbyReferenceMesh).GetField("topLeft", flags);
            var bottom = typeof(LobbyReferenceMesh).GetField("bottomLeft", flags);
            top.SetValue(effect, new Color(0.02f, 0.01f, 0.03f, 0.9f));
            bottom.SetValue(effect, Color.clear);
            typeof(LobbyReferenceMesh).GetField("edgeFade", flags).SetValue(effect, 0.3f);
            replica = new UIBlurReplicaSource(source.transform, parent.GetComponent<RectTransform>(), null, 0);
            var copied = replica.GameObject.GetComponent<LobbyReferenceMesh>();
            Assert.That(copied, Is.Not.Null, "A plain white Image must not replace the gradient");
            replica.GameObject.GetComponent<RectTransform>().sizeDelta = source.GetComponent<RectTransform>().sizeDelta;
            using var originalVertices = new VertexHelper();
            using var copiedVertices = new VertexHelper();
            effect.ModifyMesh(originalVertices);
            copied.ModifyMesh(copiedVertices);
            Assert.That(copiedVertices.currentVertCount, Is.EqualTo(originalVertices.currentVertCount));
            for (int i = 0; i < originalVertices.currentVertCount; i++)
            {
                var a = UIVertex.simpleVert;
                var b = UIVertex.simpleVert;
                originalVertices.PopulateUIVertex(ref a, i);
                copiedVertices.PopulateUIVertex(ref b, i);
                Assert.That(b.color, Is.EqualTo(a.color));
                Assert.That(b.position, Is.EqualTo(a.position));
            }
            top.SetValue(effect, new Color(0.1f, 0.02f, 0.04f, 0.7f));
            replica.SyncNow();
            Assert.That(top.GetValue(copied), Is.EqualTo(top.GetValue(effect)));
            effect.enabled = false;
            replica.SyncNow();
            Assert.That(copied.enabled, Is.False);
            Assert.That(source.GetComponent<Image>().color, Is.EqualTo(Color.white));
        }
        finally
        {
            replica?.Destroy();
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(parent);
        }
    }

    [TestCase(0.25f)]
    [TestCase(0.5f)]
    [TestCase(1f)]
    public void RoundedOutlineIncludingFringeStaysInsideItsRect(float scale)
    {
        var canvasObject = new GameObject("ScaledCanvas", typeof(RectTransform), typeof(Canvas));
        var root = new GameObject("RoundedOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = scale;
            root.transform.SetParent(canvasObject.transform, false);
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(50f, 50f);
            var effect = root.AddComponent<LobbyReferenceMesh>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(LobbyReferenceMesh).GetField("shape", flags).SetValue(effect, LobbyReferenceMesh.Shape.RoundedOutline);
            typeof(LobbyReferenceMesh).GetField("minimumPixelWidth", flags).SetValue(effect, 1.25f);
            typeof(LobbyReferenceMesh).GetField("antiAliasPixels", flags).SetValue(effect, 0.65f);
            using var vertices = new VertexHelper();
            effect.ModifyMesh(vertices);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                var vertex = UIVertex.simpleVert;
                vertices.PopulateUIVertex(ref vertex, i);
                Assert.That(vertex.position.x, Is.InRange(-25.001f, 25.001f));
                Assert.That(vertex.position.y, Is.InRange(-25.001f, 25.001f));
            }
        }
        finally { Object.DestroyImmediate(canvasObject); }
    }

    [Test]
    public void FourSidedGradientHasTransparentPerimeterAndVisibleInterior()
    {
        var root = new GameObject("FeatheredGradient", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1000f, 800f);
            var effect = root.AddComponent<LobbyReferenceMesh>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(LobbyReferenceMesh).GetField("edgeFade", flags).SetValue(effect, 0.2f);
            typeof(LobbyReferenceMesh).GetField("verticalEdgeFade", flags).SetValue(effect, 0.25f);
            using var vertices = new VertexHelper();
            effect.ModifyMesh(vertices);
            int visibleInterior = 0;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                var vertex = UIVertex.simpleVert;
                vertices.PopulateUIVertex(ref vertex, i);
                bool perimeter = Mathf.Approximately(Mathf.Abs(vertex.position.x), 500f) ||
                    Mathf.Approximately(Mathf.Abs(vertex.position.y), 400f);
                if (perimeter) Assert.That(vertex.color.a, Is.Zero);
                else if (vertex.color.a > 200) visibleInterior++;
            }
            Assert.That(visibleInterior, Is.GreaterThan(0), "Fading the perimeter must not erase the panel");
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void ThinStrokeHonorsMinimumPixelWidthAndAddsTransparentFringe()
    {
        var root = new GameObject("MinimumStroke", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 10f);
            var effect = root.AddComponent<LobbyReferenceMesh>();
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(LobbyReferenceMesh).GetField("shape", flags).SetValue(effect, LobbyReferenceMesh.Shape.HeaderLine);
            typeof(LobbyReferenceMesh).GetField("lineWidth", flags).SetValue(effect, 0.25f);
            typeof(LobbyReferenceMesh).GetField("minimumPixelWidth", flags).SetValue(effect, 1.5f);
            typeof(LobbyReferenceMesh).GetField("antiAliasPixels", flags).SetValue(effect, 0.75f);
            using var vertices = new VertexHelper();
            effect.ModifyMesh(vertices);
            var a = UIVertex.simpleVert;
            var b = UIVertex.simpleVert;
            vertices.PopulateUIVertex(ref a, 0);
            vertices.PopulateUIVertex(ref b, 1);
            Assert.That(Vector3.Distance(a.position, b.position), Is.EqualTo(1.5f).Within(0.001f));
            vertices.PopulateUIVertex(ref a, 4);
            Assert.That(a.color.a, Is.Zero, "Outer anti-alias fringe must be transparent");
        }
        finally { Object.DestroyImmediate(root); }
    }

    [TestCase(50f, 50f)]
    [TestCase(840f, 450f)]
    [TestCase(1768f, 8f)]
    [TestCase(1f, 40f)]
    public void EveryShapeProducesFiniteMeshAndPreservesImageState(float width, float height)
    {
        var root = new GameObject("ReferenceMeshTest", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            var image = root.GetComponent<Image>();
            image.rectTransform.sizeDelta = new Vector2(width, height);
            image.color = new Color(0.6f, 0.7f, 0.8f, 0.4f);
            image.raycastTarget = false;
            var effect = root.AddComponent<LobbyReferenceMesh>();
            FieldInfo field = typeof(LobbyReferenceMesh).GetField("shape", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (LobbyReferenceMesh.Shape shape in System.Enum.GetValues(typeof(LobbyReferenceMesh.Shape)))
            {
                field.SetValue(effect, shape);
                using var vertices = new VertexHelper();
                effect.ModifyMesh(vertices);
                Assert.That(vertices.currentVertCount, Is.GreaterThan(0), shape.ToString());
                Assert.That(vertices.currentIndexCount % 3, Is.Zero);
                for (int i = 0; i < vertices.currentVertCount; i++)
                {
                    var vertex = UIVertex.simpleVert;
                    vertices.PopulateUIVertex(ref vertex, i);
                    Assert.That(float.IsNaN(vertex.position.x) || float.IsInfinity(vertex.position.x), Is.False);
                    Assert.That(float.IsNaN(vertex.position.y) || float.IsInfinity(vertex.position.y), Is.False);
                    Assert.That(vertex.color.a, Is.LessThanOrEqualTo(103), "Parent alpha must remain effective");
                }
                Assert.That(image.color, Is.EqualTo(new Color(0.6f, 0.7f, 0.8f, 0.4f)));
                Assert.That(image.raycastTarget, Is.False);
            }
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void ZeroSizedRectDoesNotLeaveStaleGeometry()
    {
        var root = new GameObject("EmptyReferenceMesh", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        try
        {
            root.GetComponent<RectTransform>().sizeDelta = Vector2.zero;
            var effect = root.AddComponent<LobbyReferenceMesh>();
            using var vertices = new VertexHelper();
            vertices.AddVert(Vector3.zero, Color.white, Vector2.zero);
            effect.ModifyMesh(vertices);
            Assert.That(vertices.currentVertCount, Is.Zero);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
