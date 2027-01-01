using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class ReadyCharacterLockTests
{
    [Test]
    public void ReadyLockCoversOnlyThePortraitAndKeepsWarningInputAvailable()
    {
        var root = new GameObject("CharBtn", typeof(RectTransform), typeof(CanvasGroup));
        root.SetActive(false);
        try
        {
            var button = root.AddComponent<CharBtn>();
            var group = root.GetComponent<CanvasGroup>();
            var overlay = new GameObject("Lock");
            overlay.transform.SetParent(root.transform);
            const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(CharBtn).GetField("readyLock", fields).SetValue(button, overlay);
            typeof(CharBtn).GetField("characterId", fields).SetValue(button, "Char_04");
            typeof(CharBtn).GetField("canvasGroup", fields).SetValue(button, group);

            foreach (bool locked in new[] { false, true, false })
            {
                button.SetReadyLocked(locked);
                button.SetVisible(true);
                Assert.AreEqual(locked, overlay.activeSelf);
                Assert.AreEqual(locked, button.IsLocked);
                Assert.AreEqual(1f, group.alpha);
                Assert.IsTrue(group.blocksRaycasts && group.interactable);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
