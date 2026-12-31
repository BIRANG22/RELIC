using NUnit.Framework;
using UnityEngine;

public class BattleKeyboardShortcutBindingsTests
{
    [SetUp]
    public void SetUp()
    {
        foreach (BattleShortcutAction action in System.Enum.GetValues(typeof(BattleShortcutAction)))
            CloudPreferences.Options.DeleteKey(BattleKeyboardShortcutBindings.GetPreferenceKey(action));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (BattleShortcutAction action in System.Enum.GetValues(typeof(BattleShortcutAction)))
            CloudPreferences.Options.DeleteKey(BattleKeyboardShortcutBindings.GetPreferenceKey(action));
    }

    [TestCase(BattleShortcutAction.Move, KeyCode.F)]
    [TestCase(BattleShortcutAction.Flip, KeyCode.G)]
    [TestCase(BattleShortcutAction.Compound, KeyCode.C)]
    [TestCase(BattleShortcutAction.Undo, KeyCode.Z)]
    [TestCase(BattleShortcutAction.Redo, KeyCode.None)]
    [TestCase(BattleShortcutAction.Skill01, KeyCode.Q)]
    [TestCase(BattleShortcutAction.Skill02, KeyCode.W)]
    [TestCase(BattleShortcutAction.Skill03, KeyCode.E)]
    [TestCase(BattleShortcutAction.Skill04, KeyCode.R)]
    [TestCase(BattleShortcutAction.Character01, KeyCode.Alpha1)]
    [TestCase(BattleShortcutAction.Character02, KeyCode.Alpha2)]
    [TestCase(BattleShortcutAction.Character03, KeyCode.Alpha3)]
    [TestCase(BattleShortcutAction.TimelineLeft, KeyCode.A)]
    [TestCase(BattleShortcutAction.TimelineRight, KeyCode.D)]
    [TestCase(BattleShortcutAction.EndTurn, KeyCode.Space)]
    public void Get_WithoutSavedValue_ReturnsDefault(BattleShortcutAction action, KeyCode expected)
    {
        Assert.That(BattleKeyboardShortcutBindings.Get(action), Is.EqualTo(expected));
    }

    [Test]
    public void Set_AllowsDuplicateKeys_AndMarksEveryDuplicateAction()
    {
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Move, KeyCode.G);
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Flip, KeyCode.G);

        Assert.That(BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Move), Is.EqualTo(KeyCode.G));
        Assert.That(BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Flip), Is.EqualTo(KeyCode.G));
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(BattleShortcutAction.Move), Is.True);
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(BattleShortcutAction.Flip), Is.True);
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(BattleShortcutAction.Compound), Is.False);
    }

    [Test]
    public void Set_AllowsDuplicateBetweenExistingAndAdditionalShortcut()
    {
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Move, KeyCode.A);

        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(BattleShortcutAction.Move), Is.True);
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(BattleShortcutAction.TimelineLeft), Is.True);
    }

    [Test]
    public void ResetAll_RestoresEveryDefault()
    {
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Move, KeyCode.G);
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Skill04, KeyCode.T);

        BattleKeyboardShortcutBindings.ResetAll();

        Assert.That(BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Move), Is.EqualTo(KeyCode.F));
        Assert.That(BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Skill04), Is.EqualTo(KeyCode.R));
    }

    [Test]
    public void Get_WithInvalidStoredValue_ReturnsDefault()
    {
        CloudPreferences.Options.SetInt(
            BattleKeyboardShortcutBindings.GetPreferenceKey(BattleShortcutAction.Move),
            int.MaxValue);

        Assert.That(BattleKeyboardShortcutBindings.Get(BattleShortcutAction.Move), Is.EqualTo(KeyCode.F));
    }

    [Test]
    public void GetDisplayName_UsesReadableKeyboardLabels()
    {
        BattleKeyboardShortcutBindings.Set(BattleShortcutAction.Move, KeyCode.LeftShift);
        Assert.That(BattleKeyboardShortcutBindings.GetDisplayName(BattleShortcutAction.Move), Is.EqualTo("L Shift"));
    }
    [TestCase(BattleShortcutAction.Undo)]
    [TestCase(BattleShortcutAction.Redo)]
    public void HistoryBindings_CanBeAssignedAndCleared(BattleShortcutAction action)
    {
        Assert.That(BattleKeyboardShortcutBindings.Get(action),
            Is.EqualTo(action == BattleShortcutAction.Undo ? KeyCode.Z : KeyCode.None));
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(action), Is.False);
        BattleKeyboardShortcutBindings.Set(action, KeyCode.G);
        Assert.That(BattleKeyboardShortcutBindings.Get(action), Is.EqualTo(KeyCode.G));
        BattleKeyboardShortcutBindings.Set(action, KeyCode.None);
        Assert.That(BattleKeyboardShortcutBindings.Get(action), Is.EqualTo(KeyCode.None));
        Assert.That(BattleKeyboardShortcutBindings.GetDisplayName(action), Is.Empty);
        Assert.That(BattleKeyboardShortcutBindings.IsDuplicate(action), Is.False);
    }
}
