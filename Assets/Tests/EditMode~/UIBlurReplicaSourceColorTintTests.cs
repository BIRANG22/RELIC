using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class UIBlurReplicaSourceColorTintTests
{
    private GameObject sourceObject;
    private GameObject replicaParentObject;
    private UIBlurReplicaSource replicaSource;

    [TearDown]
    public void TearDown()
    {
        replicaSource?.Destroy();
        if (sourceObject != null) Object.DestroyImmediate(sourceObject);
        if (replicaParentObject != null) Object.DestroyImmediate(replicaParentObject);
    }

    [Test]
    public void SyncNow_MultipliesGraphicColorByRuntimeCanvasRendererTint()
    {
        Image source = CreateSourceImage();
        source.color = Color.white;
        source.canvasRenderer.SetColor(Color.black);

        replicaSource = CreateReplica(source.rectTransform);

        Image replica = replicaSource.GameObject.GetComponent<Image>();
        Assert.That(replica.color, Is.EqualTo(Color.black));
    }

    [Test]
    public void SyncNow_ComposesGraphicRendererAndCanvasGroupColors()
    {
        Image source = CreateSourceImage();
        source.color = new Color(0.8f, 0.6f, 0.4f, 0.5f);
        source.canvasRenderer.SetColor(new Color(0.25f, 0.5f, 1f, 0.8f));
        sourceObject.AddComponent<CanvasGroup>().alpha = 0.5f;

        replicaSource = CreateReplica(source.rectTransform);

        Color actual = replicaSource.GameObject.GetComponent<Image>().color;
        Color expected = new Color(0.2f, 0.3f, 0.4f, 0.2f);
        Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.0001f));
        Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.0001f));
        Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.0001f));
        Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.0001f));
    }

    [Test]
    public void LobbyQuestBlur_ResolvesLayoutBeforeCopyingAndKeepsSingleLineVisible()
    {
        sourceObject = new GameObject("LobbyQuestCanvas", typeof(RectTransform), typeof(Canvas));
        var canvas = sourceObject.GetComponent<RectTransform>();
        var viewport = new GameObject("Resolution Viewport", typeof(RectTransform)).transform;
        viewport.SetParent(canvas, false);
        var backdrop = new GameObject("Image", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        backdrop.transform.SetParent(viewport, false);
        var panel = new GameObject("LobbyQuestPanel", typeof(RectTransform)).GetComponent<RectTransform>();
        panel.SetParent(viewport, false);
        panel.sizeDelta = new Vector2(460f, 70f);
        var layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = layout.childForceExpandWidth = false;
        var quest = panel.gameObject.AddComponent<LobbyQuestPanel>();
        var label = new GameObject("LobbyQuestText", typeof(RectTransform),
            typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TMP_Text>();
        label.transform.SetParent(panel, false);
        label.rectTransform.sizeDelta = Vector2.zero;
        label.fontSize = 30;
        label.alignment = TMPro.TextAlignmentOptions.Left;
        label.overflowMode = TMPro.TextOverflowModes.Ellipsis;
        label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        var serialized = new UnityEditor.SerializedObject(quest);
        serialized.FindProperty("questText").objectReferenceValue = label;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        foreach (string text in new[] { "Quest", "Quest 1 / 2" })
        {
            label.text = text;
            if (replicaSource == null) replicaSource = CreateReplica(canvas);
            else replicaSource.SyncNow();
            var copy = replicaSource.GameObject.GetComponentInChildren<TMPro.TMP_Text>();
            var backgroundCopy = replicaSource.GameObject.GetComponentInChildren<Image>();
            Assert.That(backgroundCopy.transform.parent, Is.EqualTo(copy.transform.parent.parent));
            Assert.That(backgroundCopy.transform.GetSiblingIndex(), Is.LessThan(copy.transform.parent.GetSiblingIndex()));
            replicaSource.SetVisible(true);
            Assert.That(backdrop.canvasRenderer.cull, Is.True);
            Assert.That(label.canvasRenderer.cull, Is.True);
            replicaSource.SetVisible(false);
            Assert.That(backdrop.canvasRenderer.cull, Is.False);
            Assert.That(label.canvasRenderer.cull, Is.False);
            replicaSource.SetVisible(true);
            Assert.That(copy.rectTransform.rect.height, Is.Positive);
            Assert.That(copy.rectTransform.anchoredPosition, Is.EqualTo(label.rectTransform.anchoredPosition));
            Assert.That(copy.margin.y, Is.EqualTo(copy.margin.w));
            Assert.That(copy.rectTransform.rect.height - copy.margin.y - copy.margin.w,
                Is.GreaterThanOrEqualTo(panel.rect.height - 0.01f));
            Assert.That(label.margin, Is.EqualTo(Vector4.zero));
            copy.ForceMeshUpdate();
            Assert.That(copy.textInfo.characterCount, Is.EqualTo(text.Length));
            Assert.That(copy.textInfo.characterInfo[0].isVisible, Is.True);
        }
    }

    private Image CreateSourceImage()
    {
        sourceObject = new GameObject("Source", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        return sourceObject.GetComponent<Image>();
    }

    private UIBlurReplicaSource CreateReplica(RectTransform source)
    {
        replicaParentObject = new GameObject("ReplicaParent", typeof(RectTransform));
        RectTransform parent = replicaParentObject.GetComponent<RectTransform>();
        parent.sizeDelta = new Vector2(1920f, 1080f);
        return new UIBlurReplicaSource(source, parent, null, 0);
    }
}
