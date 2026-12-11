using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class WorldTextFontRenderingTests
{
    [UnityTest]
    public IEnumerator RenderNotification_DefersFontMutation_AndDestroyedLabelsAreSafe()
    {
        var go = new GameObject("RuntimeWorldLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        TMP_Text text = go.GetComponent<TMP_Text>();
        text.text = "Test";
        TMP_FontAsset font = text.font;
        Material material = text.fontSharedMaterial;
        var flags = BindingFlags.NonPublic | BindingFlags.Static;
        var type = typeof(GlobalLocalizedTMPFontApplicator);
        var notify = type.GetMethod("OnTextChanged", flags);
        notify.Invoke(null, new object[] { text });
        notify.Invoke(null, new object[] { text });
        Assert.That(text.font, Is.SameAs(font), "Render callback must not swap fonts.");
        Assert.That(text.fontSharedMaterial, Is.SameAs(material));
        object pending = type.GetField("PendingTexts", flags).GetValue(null);
        Assert.That((bool)pending.GetType().GetMethod("Contains").Invoke(pending, new object[] { text }), Is.True);
        Object.Destroy(go);
        yield return null;
        Assert.DoesNotThrow(() => type.GetMethod("OnCanvasPreRender", flags).Invoke(null, null));
    }

    [Test]
    public void ApplyingFont_RepairsMismatchedAtlas_AndIsIdempotent()
    {
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        Assert.That(font, Is.Not.Null);
        var go = new GameObject("WorldLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        var wrongMaterial = new Material(font.material);
        var wrongAtlas = new Texture2D(1, 1);
        try
        {
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.font = font;
            wrongMaterial.mainTexture = wrongAtlas;
            text.fontSharedMaterial = wrongMaterial;
            Assert.That(LocaleTMPFontGuard.ApplyResolvedFont(text, font), Is.True);
            Assert.That(text.fontSharedMaterial.mainTexture, Is.SameAs(font.material.mainTexture));
            Assert.That(LocaleTMPFontGuard.ApplyResolvedFont(text, font), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(wrongMaterial);
            Object.DestroyImmediate(wrongAtlas);
        }
    }
}