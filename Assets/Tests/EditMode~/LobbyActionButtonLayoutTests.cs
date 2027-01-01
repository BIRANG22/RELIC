using NUnit.Framework;
using UnityEngine;

public class LobbyActionButtonLayoutTests
{
    [TestCase(90, 0, 0, 90)]
    [TestCase(290, 125, 75, 140)]
    [TestCase(480, 108, 58, 364)]
    public void ContentIncludesKeyButExcludesSymmetricInset(float preferred, float left, float right, float expected)
    {
        Assert.AreEqual(expected, BattlePlayButton.ActionContentWidth(preferred, new Vector4(left, 0, right, 0)));
    }

    [TestCase(0f)]
    [TestCase(0.45f)]
    [TestCase(1f)]
    public void HoverPreservesLiveAlpha(float progress)
    {
        var tint = HoverClickObjectToggle.BackgroundTint(new Color32(34, 34, 34, 230), new Color32(0x10, 0x12, 0x1A, 255), 0.37f, progress);
        Assert.AreEqual(0.37f, tint.a);
        if (progress == 1f) Assert.AreEqual("10121A", ColorUtility.ToHtmlStringRGB(tint));
        if (progress == 0f) Assert.AreEqual("222222", ColorUtility.ToHtmlStringRGB(tint));
    }
}
