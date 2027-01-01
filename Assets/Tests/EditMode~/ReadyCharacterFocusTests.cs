using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public class ReadyCharacterFocusTests
{
    [Test]
    public void PlacementPreviewFollowsSelectionAndSkipsDragAndCancel()
    {
        var grid = new GameObject("Grid");
        var slot = new GameObject("CharBtn", typeof(RectTransform));
        grid.SetActive(false);
        slot.SetActive(false);
        try
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var panel = grid.AddComponent<SpawnGridPanel>();
            typeof(SpawnGridPanel).GetField("autoBindReadyPanelGrid", fields).SetValue(panel, false);
            var button = slot.AddComponent<CharBtn>();
            typeof(CharBtn).GetField("characterId", fields).SetValue(button, "Char_01");
            grid.SetActive(true);
            Assert.IsNull(panel.PlacementPreviewId);
            typeof(SpawnGridPanel).GetField("pendingInfoPlacementButton", fields).SetValue(panel, button);
            Assert.AreEqual("Char_01", panel.PlacementPreviewId);
            Assert.AreEqual(0.6f, panel.PlacementPreviewAlpha);
            var dragging = typeof(SpawnGridPanel).GetField("activeGridDragSourceIndex", fields);
            dragging.SetValue(panel, 0);
            Assert.IsNull(panel.PlacementPreviewId);
            dragging.SetValue(panel, -1);
            panel.GamepadCancelSelection();
            Assert.IsNull(panel.PlacementPreviewId);
        }
        finally
        {
            Object.DestroyImmediate(grid);
            Object.DestroyImmediate(slot);
        }
    }

    [Test]
    public void StartingAndCancellingPlacementKeepsCurrentCardVisible()
    {
        var panel = new GameObject("Info_Panel");
        panel.SetActive(false);
        try
        {
            var slot = new GameObject("CharBtn", typeof(RectTransform));
            slot.transform.SetParent(panel.transform);
            var button = slot.AddComponent<CharBtn>();
            var image = new GameObject("Image", typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(slot.transform);
            typeof(CharBtn).GetField("infoPanelCharacterImage", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(button, image);

            foreach (bool pending in new[] { true, false })
            {
                button.SetReadyPlacementSelected(pending);
                Assert.IsTrue(image.gameObject.activeSelf);
                Assert.IsTrue(image.enabled);
            }
        }
        finally
        {
            Object.DestroyImmediate(panel);
        }
    }

    [TestCase(false, false, 0.3f)]
    [TestCase(true, false, 0.3f)]
    [TestCase(false, true, 0.7f)]
    public void LineTracksFocusAndOnlyGamepadShowsIcon(bool locked, bool assigned, float resting)
    {
        var panel = new GameObject("Info_Panel");
        panel.SetActive(false);
        try
        {
            var slot = new GameObject("CharBtn", typeof(RectTransform));
            slot.transform.SetParent(panel.transform);
            var button = slot.AddComponent<CharBtn>();
            var line = new GameObject("Line", typeof(Image)).GetComponent<Image>();
            line.transform.SetParent(slot.transform);
            var icon = new GameObject("icon_action");
            icon.transform.SetParent(slot.transform);
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(CharBtn).GetField("selectedActionIcon", fields).SetValue(button, icon);
            typeof(CharBtn).GetField("infoPanelSelectedForParty", fields).SetValue(button, assigned);
            button.SetReadyLocked(locked);
            Assert.AreEqual(assigned && !locked, button.WillRemoveFromPartyOnConfirm);

            button.SetReadyFocus(true, false);
            Assert.AreEqual(new Color32(238, 238, 238, 255), (Color32)line.color);
            Assert.IsFalse(icon.activeSelf);
            button.SetReadyFocus(true, true);
            Assert.IsTrue(icon.activeSelf);
            Assert.AreEqual(new Color32(238, 238, 238, 255), (Color32)line.color);
            button.SetReadyFocus(true, false);
            Assert.IsFalse(icon.activeSelf);
            button.SetReadyFocus(false, true);
            Assert.IsFalse(icon.activeSelf);
            Assert.AreEqual(resting, line.color.r, 0.0001f);
        }
        finally
        {
            Object.DestroyImmediate(panel);
        }
    }
}
