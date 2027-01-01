using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class ReadyInventoryFocusTests
{
    [Test]
    public void StationaryMouseRestoresHoverAfterRefreshAndRespectsClipAndLock()
    {
        var viewport = new GameObject("Viewport", typeof(RectTransform));
        try
        {
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var root = new GameObject("Slot", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(content.transform, false);
            var slot = root.AddComponent<BattleBagItemSlotUI>();
            var slots = new List<BattleBagItemSlotUI> { slot };
            var image = root.GetComponent<Image>();
            Color normal = image.color;
            slot.ConfigureReadyInventory(false);
            slot.Clear(null, null, null);
            void Hover(Vector2 point) => LobbyEquipPanelUI.SyncReadyInventoryHover(content.transform, slots, point, true);
            Hover(Vector2.zero);
            Assert.AreEqual(UIHoverColor.LobbyBackHighlight, (Color32)image.color);
            slot.Clear(null, null, null);
            Hover(Vector2.zero);
            Assert.AreEqual(UIHoverColor.LobbyBackHighlight, (Color32)image.color);
            slot.ConfigureReadyInventory(true);
            Hover(Vector2.zero);
            Assert.AreEqual(normal, image.color);
            slot.ConfigureReadyInventory(false);
            Hover(Vector2.zero);
            root.transform.position = new Vector3(200, 0);
            Hover(new Vector2(200, 0));
            Assert.AreEqual(normal, image.color);
        }
        finally { Object.DestroyImmediate(viewport); }
    }

    [TestCase("ReadyRelicSlot")]
    [TestCase("ReadyCompoundSlot")]
    public void EmptySlotFollowsReadyLockAndHover(string name)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        try
        {
            var back = root.GetComponent<Image>();
            var normal = back.color;
            var slot = root.AddComponent<BattleBagItemSlotUI>();
            slot.Clear(null, null, null);
            Assert.IsFalse(GamepadNavigationScope.IsUsable(root));
            slot.ConfigureReadyInventory(false);
            Assert.IsTrue(GamepadNavigationScope.IsUsable(root));
            slot.SetHovered(true);
            Assert.AreEqual(UIHoverColor.LobbyBackHighlight, (Color32)back.color);
            slot.ConfigureReadyInventory(true);
            slot.SetHovered(true);
            Assert.AreEqual(normal, back.color);
            Assert.IsFalse(GamepadNavigationScope.IsUsable(root));
            slot.ConfigureReadyInventory(false);
            slot.Clear(null, null, null);
            Assert.IsTrue(GamepadNavigationScope.IsUsable(root));
            Assert.IsFalse(slot.HasItem);
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void EffectsCanStayOffWhileMovingBetweenSlots()
    {
        var root = new GameObject("Info_Panel");
        root.SetActive(false);
        try
        {
            var info = root.AddComponent<LobbyInfoPanelUI>();
            info.EnableGamepadEffects();
            Assert.IsTrue(info.ShowingGamepadEffects);
            info.ToggleGamepadEffects(null);
            info.UpdateGamepadEffects(root);
            Assert.IsFalse(info.ShowingGamepadEffects);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
