using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public class ReadyCharacterHintTests
{
    [TestCase(4, -342.5f, 432.5f)]
    [TestCase(5, -430f, 520f)]
    public void InactiveHintsFollowVisibleSlotsAndKeepInspectorY(int count, float leftX, float rightX)
    {
        var panel = Rect("Info_Panel", null, 1200);
        try
        {
            var row = Rect("CharacterSelect", panel, 900);
            row.anchoredPosition = new Vector2(45, -160);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childForceExpandWidth = false;
            layout.spacing = 15;
            var slots = new RectTransform[5];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = Rect("CharBtn_" + i, row, 160);
                slots[i].gameObject.SetActive(i < count);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            var left = Rect("Button_L", panel, 60);
            var right = Rect("Button_R", panel, 60);
            left.gameObject.SetActive(false);
            right.gameObject.SetActive(false);
            left.anchoredPosition = new Vector2(-415, -160);
            right.anchoredPosition = new Vector2(500, -150);
            CharPick.PositionReadyHint(left, slots[0], true, layout.spacing);
            CharPick.PositionReadyHint(right, slots[count - 1], false, layout.spacing);
            Assert.AreEqual(new Vector2(leftX, -160), left.anchoredPosition);
            Assert.AreEqual(new Vector2(rightX, -150), right.anchoredPosition);
            Assert.IsFalse(left.gameObject.activeSelf || right.gameObject.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(panel.gameObject);
        }
    }

    private static RectTransform Rect(string name, Transform parent, float width)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, 60);
        return rect;
    }
}
