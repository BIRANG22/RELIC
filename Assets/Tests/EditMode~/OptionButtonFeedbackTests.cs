using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class OptionButtonFeedbackTests
{
    [Test]
    public void CompletionDialogFocusesYesAndRestoresNoForDiscardPrompt()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/PrefabsR/Check.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var dialog = instance.GetComponentInChildren<BootstrapConfirmDialogUI>(true);
            var scope = dialog.GetComponent<GamepadNavigationScope>();
            var no = scope.cancelButton;
            int closes = 0;
            dialog.ShowAcknowledgement("변경 내용을 저장했습니다.", "예", () => closes++);
            Assert.IsFalse(no.gameObject.activeSelf);
            Assert.IsNull(scope.cancelButton);
            Assert.AreEqual(scope.yesButton.gameObject, scope.firstSelection);
            Assert.AreEqual(scope.firstSelection, scope.selected);
            Assert.AreEqual(0, closes);
            dialog.OnClickYes();
            Assert.AreEqual(1, closes);

            dialog.Configure("변경 내용을 저장하지 않고 나갈까요?", "예", "아니요", null, null);
            Assert.IsTrue(no.gameObject.activeSelf);
            Assert.AreEqual(no, scope.cancelButton);
            Assert.AreEqual(no.gameObject, scope.selected);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase("SaveOptionChanges")]
    [TestCase("ResetShortcuts")]
    public void OptionActionUsesLobbyFeedback(string buttonName)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/PrefabsR/Option.prefab");
        var button = prefab.GetComponentsInChildren<Button>(true).Single(b => b.name == buttonName);
        var line = button.transform.Find("Line").GetComponent<Image>();
        var hover = button.transform.Find("Hover").GetComponent<Image>();
        Assert.AreEqual(line, button.targetGraphic);
        Assert.IsTrue(line.gameObject.activeSelf);
        Assert.IsFalse(hover.gameObject.activeSelf);
        Assert.IsFalse(line.raycastTarget || hover.raycastTarget);
        Assert.IsNotNull(line.sprite);
        Assert.AreEqual(line.sprite, hover.sprite);
        Assert.IsNull(button.GetComponent<OptionHoverItem>());
        Assert.IsEmpty(button.GetComponentsInChildren<OptionHoverHighlight>(true));

        var toggle = button.GetComponent<HoverClickObjectToggle>();
        var components = button.GetComponents<Component>();
        Assert.Less(System.Array.IndexOf(components, toggle), System.Array.IndexOf(components, button));
        var settings = new SerializedObject(toggle);
        Assert.AreEqual(button, settings.FindProperty("feedbackSource").objectReferenceValue);
        var label = button.transform.Find(buttonName == "ResetShortcuts" ? "ResetText" : "Label");
        Assert.AreEqual(label.GetComponent<Graphic>(), settings.FindProperty("feedbackLabel").objectReferenceValue);
        Assert.AreEqual(0.5f, settings.FindProperty("disabledLabelColor").colorValue.r);
        Assert.AreEqual(0.8f, button.colors.normalColor.r);
        Assert.AreEqual(button.colors.normalColor, button.colors.selectedColor);
        Assert.AreEqual(Color.white, button.colors.highlightedColor);
        Assert.AreEqual(Color.white, hover.color);
        Assert.AreEqual(hover.gameObject, settings.FindProperty("targetObjects").GetArrayElementAtIndex(0).objectReferenceValue);
        Assert.IsTrue(settings.FindProperty("allowHoverOverMenu").boolValue);
        Assert.IsTrue(settings.FindProperty("useAnimatedFeedback").boolValue);
        Assert.IsTrue(settings.FindProperty("animatePointerClick").boolValue);
        Assert.AreEqual(0.1f, settings.FindProperty("hoverFadeDuration").floatValue);
        Assert.AreEqual(0.24f, settings.FindProperty("pressDuration").floatValue);
        Assert.AreEqual(1.05f, settings.FindProperty("pressScale").floatValue);
    }
}
