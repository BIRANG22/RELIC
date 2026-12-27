using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class GridEffectHoverTargetTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void OpeningMenuOrOptions_BlocksGridTooltipAndClearsExistingHover(bool openMenu)
    {
        var menuCache = typeof(UIPanelButton).GetField("cachedMenuPanel",
            BindingFlags.Static | BindingFlags.NonPublic);
        var previousMenu = menuCache.GetValue(null);
        var menu = new GameObject("MenuPanel");
        menu.SetActive(false);
        var previous = UIManager.Instance;
        var instance = typeof(Singleton<UIManager>).GetProperty("Instance");
        var host = new GameObject("UI manager");
        host.SetActive(false);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        try
        {
            var ui = host.AddComponent<UIManager>();
            instance.SetValue(null, ui);
            otherTarget = new GameObject("Options");
            otherTarget.SetActive(false);
            menuCache.SetValue(null, menu);
            typeof(UIManager).GetField("optionPanelInstance", flags).SetValue(ui, otherTarget);
            var blocked = typeof(GridEffectTooltipUI).GetProperty("IsDisplayBlocked",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsFalse((bool)blocked.GetValue(null));
            menu.SetActive(openMenu);
            otherTarget.SetActive(!openMenu);
            Assert.IsTrue((bool)blocked.GetValue(null));
            target = new GameObject("Grid effect");
            var hover = target.AddComponent<GridEffectHoverTarget>();
            var hovered = typeof(GridEffectHoverTarget).GetField("isHovered", flags);
            hovered.SetValue(hover, true);
            typeof(GridEffectHoverTarget).GetMethod("Update", flags).Invoke(hover, null);
            Assert.IsFalse((bool)hovered.GetValue(hover));
            otherTarget.SetActive(true);
            menu.SetActive(false);
            Assert.IsTrue((bool)blocked.GetValue(null));
            otherTarget.SetActive(false);
            Assert.IsFalse((bool)blocked.GetValue(null));
        }
        finally
        {
            menuCache.SetValue(null, previousMenu);
            Object.DestroyImmediate(menu);
            instance.SetValue(null, previous);
            Object.DestroyImmediate(host);
        }
    }

    private GameObject target;
    private GameObject otherTarget;

    [TearDown]
    public void TearDown()
    {
        if (target != null)
            Object.DestroyImmediate(target);

        if (otherTarget != null)
            Object.DestroyImmediate(otherTarget);
    }

    [Test]
    public void Attach_DisabledPreviewCollider_ReenablesOriginalAsHoverTrigger()
    {
        target = new GameObject("GridEffectPreview");
        BoxCollider2D original = target.AddComponent<BoxCollider2D>();
        original.size = new Vector2(5f, 3f);
        original.enabled = false;

        GridEffectHoverTarget.Attach(target, "GR_Stigma", new Vector2(1f, 1f));

        BoxCollider2D[] colliders = target.GetComponentsInChildren<BoxCollider2D>(true);
        Assert.That(colliders, Has.Length.EqualTo(1));
        Assert.That(original.enabled, Is.True);
        Assert.That(original.isTrigger, Is.True);
        Assert.That(original.size, Is.EqualTo(new Vector2(5f, 3f)));
    }

    [Test]
    public void PreferredHoveredTarget_LatestEntryExits_RestoresPreviousTarget()
    {
        target = new GameObject("Stigma");
        otherTarget = new GameObject("SpiderWeb");
        GridEffectHoverTarget stigma = target.AddComponent<GridEffectHoverTarget>();
        GridEffectHoverTarget spiderWeb = otherTarget.AddComponent<GridEffectHoverTarget>();

        MethodInfo setHovered = typeof(GridEffectHoverTarget).GetMethod(
            "SetHovered",
            BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo getPreferred = typeof(GridEffectHoverTarget).GetMethod(
            "GetPreferredHoveredTarget",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.That(setHovered, Is.Not.Null);
        Assert.That(getPreferred, Is.Not.Null);

        setHovered.Invoke(stigma, new object[] { true });
        setHovered.Invoke(spiderWeb, new object[] { true });
        Assert.That(getPreferred.Invoke(null, null), Is.SameAs(spiderWeb));

        setHovered.Invoke(spiderWeb, new object[] { false });
        Assert.That(getPreferred.Invoke(null, null), Is.SameAs(stigma));
    }
}
