using System;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public static class GamepadBindingPersistenceChecks
{
    public static void Run()
    {
        var actions = (GamepadControlProfile.Binding[])Enum.GetValues(typeof(GamepadControlProfile.Binding));
        var backup = new int?[actions.Length];
        const string prefix = "Gamepad.Binding.v1.";
        var profile = ScriptableObject.CreateInstance<GamepadControlProfile>();
        var another = ScriptableObject.CreateInstance<GamepadControlProfile>();
        for (int i = 0; i < actions.Length; i++)
            backup[i] = PlayerPrefs.HasKey(prefix + actions[i]) ? PlayerPrefs.GetInt(prefix + actions[i]) : (int?)null;
        try
        {
            profile.ResetBindings();
            profile.SetBinding(GamepadControlProfile.Binding.Confirm, GamepadButton.East);
            Check(profile.Confirm == GamepadButton.East && profile.Cancel == GamepadButton.South, "Confirm/cancel swap failed");
            Check(another.Confirm == GamepadButton.East, "Binding did not persist across profile instances");
            Check(profile.confirm == GamepadButton.South, "Authored default mutated");
            profile.SetBinding(GamepadControlProfile.Binding.Modifier, GamepadButton.Start);
            Check(profile.GetBinding(GamepadControlProfile.Binding.Menu) == GamepadButton.LeftTrigger, "Modifier/menu swap failed");
            profile.SetBinding(GamepadControlProfile.Binding.Confirm, GamepadButton.DpadUp);
            Check(profile.Confirm == GamepadButton.East, "Reserved navigation button accepted");
            PlayerPrefs.SetInt(prefix + GamepadControlProfile.Binding.Confirm, 999);
            Check(profile.Confirm == GamepadButton.South, "Invalid saved binding was not rejected");
            profile.ResetBindings();
            Check(profile.Confirm == GamepadButton.South && profile.Cancel == GamepadButton.East, "Reset failed");
            foreach (var action in actions) Check(!PlayerPrefs.HasKey(prefix + action), "Reset left an override");
        }
        finally
        {
            for (int i = 0; i < actions.Length; i++)
                if (backup[i].HasValue) PlayerPrefs.SetInt(prefix + actions[i], backup[i].Value);
                else PlayerPrefs.DeleteKey(prefix + actions[i]);
            PlayerPrefs.Save();
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(another);
        }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
