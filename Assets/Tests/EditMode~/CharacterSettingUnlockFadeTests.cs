using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public class CharacterSettingUnlockFadeTests
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestCase(true)]
    [TestCase(false)]
    public void PortraitKeepsTintThroughFadeAndUpdatesWhenLockChanges(bool locked)
    {
        var panel = new GameObject("CharacterSettingPanel");
        panel.SetActive(false);
        try
        {
            var setting = panel.AddComponent<Setting>();
            var notice = new GameObject("UnlockChar");
            notice.transform.SetParent(panel.transform);
            var content = new GameObject("Stats_Area");
            content.transform.SetParent(panel.transform);
            var area = new GameObject("Profile_Area");
            area.transform.SetParent(panel.transform);
            var profile = new GameObject("Profile", typeof(RectTransform));
            profile.transform.SetParent(area.transform);
            typeof(Setting).GetField("characterProfileRoot", Private).SetValue(setting, profile.transform);
            var visual = new GameObject("__ProfileCanvasVisuals", typeof(RawImage)).GetComponent<RawImage>();
            visual.transform.SetParent(profile.transform);
            typeof(Setting).GetField("profileVisual", Private).SetValue(setting, visual);
            Color32 dark = new Color32(68, 68, 68, 255);
            Color32 white = new Color32(255, 255, 255, 255);
            new GameObject("Gradtion").transform.SetParent(area.transform);
            typeof(Setting).GetField("unlockChar", Private).SetValue(setting, notice);
            var closing = typeof(Setting).GetField("characterSettingClosing", Private);
            var refresh = typeof(Setting).GetMethod("RefreshGrowthLabels", Private);
            var fade = typeof(Setting).GetMethod("SetCharacterSettingFadeTargetAlpha", Private);

            typeof(Setting).GetMethod("PrepareCharacterSettingFade", Private).Invoke(setting, null);
            refresh.Invoke(setting, new object[] { locked });
            Assert.AreEqual(locked ? dark : white, (Color32)visual.color);
            Assert.IsNull(notice.GetComponent<CanvasGroup>());
            Assert.AreEqual(1f, panel.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(0f, area.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(0f, content.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(locked, notice.activeSelf);
            fade.Invoke(setting, new object[] { 1f });
            closing.SetValue(setting, true);
            var close = (System.Collections.IEnumerator)typeof(Setting)
                .GetMethod("FadeOutAndCloseCharacterSetting", Private).Invoke(setting, null);
            Assert.IsTrue(close.MoveNext());
            Assert.IsFalse(notice.activeSelf);
            Assert.IsTrue(profile.activeSelf);
            Assert.AreEqual(1f, content.GetComponent<CanvasGroup>().alpha);
            fade.Invoke(setting, new object[] { 0.5f });
            refresh.Invoke(setting, new object[] { true });
            Assert.AreEqual(0.5f, content.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(0.5f, area.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(locked ? dark : white, (Color32)visual.color);
            Assert.IsFalse(notice.activeSelf);
            fade.Invoke(setting, new object[] { 0f });
            Assert.IsNull(notice.GetComponent<CanvasGroup>());
            Assert.IsFalse(notice.activeSelf);

            closing.SetValue(setting, false);
            refresh.Invoke(setting, new object[] { locked });
            Assert.IsTrue(profile.activeSelf);
            Assert.AreEqual(locked, notice.activeSelf);
            refresh.Invoke(setting, new object[] { !locked });
            Assert.AreEqual(locked ? white : dark, (Color32)visual.color);
            Assert.AreEqual(!locked, notice.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(panel);
        }
    }
}
