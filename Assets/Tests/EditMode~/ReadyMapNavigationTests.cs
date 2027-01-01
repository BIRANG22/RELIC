using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class ReadyMapNavigationTests
{
    [Test]
    public void ReadyBagSkipsRestrictedSlotsAndRestoresEmptySlots()
    {
        var root = new GameObject("Ready", typeof(RectTransform));
        var panels = new GameObject("Panels");
        panels.SetActive(false);
        try
        {
            var scope = root.AddComponent<GamepadNavigationScope>();
            scope.readyPanel = panels.AddComponent<LobbyEquipPanelUI>();
            var panel = panels.AddComponent<LobbyConsumablePanelUI>();
            var child = new GameObject("Slot", typeof(RectTransform));
            child.transform.SetParent(root.transform);
            var slot = child.AddComponent<LobbyConsumableSlotUI>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(LobbyConsumableSlotUI).GetField("panel", flags).SetValue(slot, panel);
            var targets = new List<GameObject>();
            foreach (bool blocked in new[] { false, true, false })
            {
                typeof(LobbyConsumablePanelUI).GetField("blocked", flags).SetValue(panel, blocked);
                slot.Refresh("", blocked);
                scope.Collect(targets);
                Assert.AreEqual(!blocked, targets.Contains(child));
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(panels);
        }
    }
}
