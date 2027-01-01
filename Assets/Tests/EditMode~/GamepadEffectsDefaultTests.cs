using NUnit.Framework;
using UnityEngine;

public sealed class GamepadEffectsDefaultTests
{
    [Test]
    public void PanelsStartWithEffectsEnabledAndFocusDoesNotUndoToggle()
    {
        var root = new GameObject("Effects defaults", typeof(RectTransform));
        root.SetActive(false);
        try
        {
            Assert.IsTrue(root.AddComponent<BattleRewardSkillPanelUI>().ShowingGamepadEffects);
            Assert.IsTrue(root.AddComponent<BattleRewardRelicPanelUI>().ShowingGamepadEffects);
            Assert.IsTrue(root.AddComponent<BattleErosionSelectedLevelsUI>().ShowingGamepadEffects);
            var settings = root.AddComponent<BattleSettingPanelUI>();
            Assert.IsTrue(settings.ShowingGamepadEffects);
            settings.ToggleGamepadEffects();
            Assert.IsFalse(settings.ShowingGamepadEffects);
            var shop = root.AddComponent<RestRoomShopPanel>();
            Assert.IsTrue(shop.ShowingGamepadEffects);
            shop.ToggleGamepadEffects();
            shop.ResetGamepadFocus();
            Assert.IsFalse(shop.ShowingGamepadEffects);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
