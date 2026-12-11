using System.Collections;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public sealed class RepeatedUiPerformanceTests
{
    private GameObject sourceObject;
    private GameObject parentObject;
    private UIBlurReplicaSource replicaSource;

    [TearDown]
    public void TearDown()
    {
        replicaSource?.Destroy();
        if (sourceObject != null) Object.DestroyImmediate(sourceObject);
        if (parentObject != null) Object.DestroyImmediate(parentObject);
        PruneFontCache();
    }

    [Test]
    public void UnchangedBlurText_DoesNotRequestRepeatedGeometryRebuilds()
    {
        TMP_Text replica = CreateReplica();
        int dirtyCount = 0;
        replica.RegisterDirtyVerticesCallback(() => dirtyCount++);
        for (int i = 0; i < 100; i++)
            replicaSource.SyncNow();
        Assert.That(dirtyCount, Is.Zero);
    }

    [Test]
    public void ChangedBlurText_UpdatesContentStyleAndRequestsRebuild()
    {
        TMP_Text replica = CreateReplica();
        TMP_Text source = sourceObject.GetComponent<TMP_Text>();
        int dirtyCount = 0;
        replica.RegisterDirtyVerticesCallback(() => dirtyCount++);
        source.text = "Changed";
        source.fontSize = 31;
        source.characterSpacing = 4;
        replicaSource.SyncNow();
        Assert.That(replica.text, Is.EqualTo("Changed"));
        Assert.That(replica.fontSize, Is.EqualTo(31));
        Assert.That(replica.characterSpacing, Is.EqualTo(4));
        Assert.That(dirtyCount, Is.GreaterThan(0));
    }

    [Test]
    public void DestroyedRuntimeLabels_AreRemovedFromAllFontCaches()
    {
        Locale locale = Locale.CreateLocale("en");
        try
        {
            for (int i = 0; i < 100; i++)
            {
                sourceObject = new GameObject("TransientLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                TMP_Text text = sourceObject.GetComponent<TMP_Text>();
                int id = text.GetInstanceID();
                GlobalLocalizedTMPFontApplicator.ApplyToText(text, null, locale);
                Assert.That(Cache("TrackedById").Contains(id), Is.True);
                Object.DestroyImmediate(sourceObject);
                PruneFontCache();
                Assert.That(Cache("TrackedById").Contains(id), Is.False);
                Assert.That(Cache("OriginalFonts").Contains(id), Is.False);
                Assert.That(Cache("SourceRoleByTextId").Contains(id), Is.False);
            }
        }
        finally
        {
            Object.DestroyImmediate(locale);
        }
    }

    private TMP_Text CreateReplica()
    {
        sourceObject = new GameObject("Source", typeof(RectTransform), typeof(TextMeshProUGUI));
        TMP_Text source = sourceObject.GetComponent<TMP_Text>();
        source.text = "Stable";
        parentObject = new GameObject("BlurReplicaRoot", typeof(RectTransform), typeof(Canvas));
        replicaSource = new UIBlurReplicaSource(source.transform,
            parentObject.GetComponent<RectTransform>(), null, 0);
        replicaSource.SyncNow();
        return replicaSource.GameObject.GetComponent<TMP_Text>();
    }

    private static IDictionary Cache(string name) => (IDictionary)
        typeof(GlobalLocalizedTMPFontApplicator).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)
            .GetValue(null);

    private static void PruneFontCache() =>
        typeof(GlobalLocalizedTMPFontApplicator)
            .GetMethod("RemoveDestroyedTexts", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, null);
}
