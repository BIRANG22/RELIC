using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public class RecordingHapticGamepad : Gamepad
{
    public float Low, High;
    public int Resets;
    public override void SetMotorSpeeds(float lowFrequency, float highFrequency) { Low = lowFrequency; High = highFrequency; }
    public override void ResetHaptics() { Low = High = 0; Resets++; }
}

public sealed class GamepadHapticsTests
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    GameObject root;
    GamepadBattleHaptics haptics;
    RecordingHapticGamepad pad;
    bool hadPreference;
    int previousPreference;
    [SetUp] public void Setup()
    {
        hadPreference = CloudPreferences.Options.HasKey(GamepadBattleHaptics.PreferenceKey);
        previousPreference = CloudPreferences.Options.GetInt(GamepadBattleHaptics.PreferenceKey);
        CloudPreferences.Options.DeleteKey(GamepadBattleHaptics.PreferenceKey);
        pad = InputSystem.AddDevice<RecordingHapticGamepad>();
        root = new GameObject("haptic test"); haptics = root.AddComponent<GamepadBattleHaptics>();
    }
    [TearDown] public void Cleanup()
    {
        Object.DestroyImmediate(root);
        if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
        if (hadPreference) CloudPreferences.Options.SetInt(GamepadBattleHaptics.PreferenceKey, previousPreference);
        else CloudPreferences.Options.DeleteKey(GamepadBattleHaptics.PreferenceKey);
        CloudPreferences.Options.Save();
    }
    void Pulse(float low, float high, float duration, float now) =>
        typeof(GamepadBattleHaptics).GetMethod("PlayPulse", Private).Invoke(haptics, new object[] { pad, low, high, duration, now });
    void Advance(float now) => typeof(GamepadBattleHaptics).GetMethod("AdvancePulse", Private).Invoke(haptics, new object[] { now });
    [Test] public void DefaultsOnAndTurningOffImmediatelyStopsTheOwnedPad()
    {
        Assert.IsTrue(GamepadBattleHaptics.VibrationEnabled);
        Pulse(.2f, .3f, .1f, 1f);
        GamepadBattleHaptics.SetVibrationEnabled(false);
        Assert.AreEqual(0, CloudPreferences.Options.GetInt(GamepadBattleHaptics.PreferenceKey));
        Assert.AreEqual(0f, pad.Low); Assert.AreEqual(0f, pad.High);
        GamepadBattleHaptics.SetVibrationEnabled(true);
        Assert.IsTrue(GamepadBattleHaptics.VibrationEnabled);
    }
    [Test] public void OverlappingWeakHitsDoNotReplaceStrongerFeedbackAndBurstIsBounded()
    {
        Pulse(.55f, .7f, .16f, 1f);
        Pulse(.18f, .35f, .09f, 1.05f);
        Assert.AreEqual(.55f, pad.Low); Assert.AreEqual(.7f, pad.High);
        Pulse(.3f, .4f, .2f, 1.14f);
        Advance(1.31f);
        Assert.AreEqual(0f, pad.Low); Assert.AreEqual(0f, pad.High);
        Pulse(.2f, .3f, .1f, 1.32f); Assert.AreEqual(0f, pad.Low);
        Pulse(.2f, .3f, .1f, 1.36f); Assert.AreEqual(.2f, pad.Low);
    }
    [Test] public void PresentationClearStopsRumbleEvenWithoutAnExistingPopupInstance()
    {
        Pulse(.2f, .3f, .1f, 1f);
        BattleDamageTextPopupUI.ClearBattlePresentation();
        Assert.AreEqual(0f, pad.Low); Assert.AreEqual(0f, pad.High);
    }
    [Test] public void LosingFocusAndDisablingComponentStopRumble()
    {
        Pulse(.2f, .3f, .1f, 1f);
        typeof(GamepadBattleHaptics).GetMethod("OnApplicationFocus", Private).Invoke(haptics, new object[] { false });
        Assert.AreEqual(0f, pad.Low);
        Pulse(.2f, .3f, .1f, 2f); root.SetActive(false);
        Assert.AreEqual(0f, pad.Low); Assert.AreEqual(0f, pad.High);
    }
    [Test] public void MotorValuesAreClampedAndZeroDurationDoesNotStartRumble()
    {
        Pulse(.5f, .5f, 0f, 1f); Assert.AreEqual(0f, pad.Low);
        Pulse(2f, -1f, .1f, 1f); Assert.AreEqual(1f, pad.Low); Assert.AreEqual(0f, pad.High);
    }
}
