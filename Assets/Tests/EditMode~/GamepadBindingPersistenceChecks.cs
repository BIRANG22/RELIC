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
            backup[i] = CloudPreferences.Options.HasKey(prefix + actions[i]) ? CloudPreferences.Options.GetInt(prefix + actions[i]) : (int?)null;
        try
        {
            profile.ResetBindings();
            profile.SetBinding(GamepadControlProfile.Binding.Confirm, GamepadButton.East);
            Check(profile.Confirm == GamepadButton.East && profile.Cancel == GamepadButton.South, "Confirm/cancel swap failed");
            Check(another.Confirm == GamepadButton.East, "Binding did not persist across profile instances");
            Check(profile.confirm == GamepadButton.South, "Authored default mutated");
            var region = GamepadControlProfile.Binding.ChangeRegion;
            Check(profile.GetBinding(region) == GamepadButton.LeftStick, "Region default failed");
            Check(profile.SetBinding(region, GamepadButton.West), "Region swap failed");
            Check(another.GetBinding(region) == GamepadButton.West && another.MainAction == GamepadButton.LeftStick, "Region swap did not persist");
            Check(!profile.SetBinding(region, GamepadButton.LeftTrigger), "Log trigger conflict");
            profile.ResetBindings();
            Check(profile.GetBinding(region) == GamepadButton.LeftStick, "Region reset failed");
            Check(profile.SetupAction == profile.GetBinding(GamepadControlProfile.Binding.Menu), "Setup must use menu hold");
            var log = GamepadControlProfile.Binding.BattleLog;
            var menu = GamepadControlProfile.Binding.Menu;
            Check(profile.SetBinding(log, GamepadButton.Start), "Log swap failed");
            Check(another.GetBinding(menu) == GamepadButton.Select && another.GetBinding(log) == GamepadButton.Start, "Menu swap did not persist");
            Check(another.SetupAction == GamepadButton.Select, "Setup did not follow menu swap");
            Check(profile.SetBinding(menu, GamepadButton.Start), "Menu swap failed");
            Check(!profile.SetBinding(GamepadControlProfile.Binding.Menu, GamepadButton.LeftTrigger), "Log trigger was reassigned");
            profile.SetBinding(GamepadControlProfile.Binding.Confirm, GamepadButton.DpadUp);
            Check(profile.Confirm == GamepadButton.East, "Reserved navigation button accepted");
            CloudPreferences.Options.SetInt(prefix + GamepadControlProfile.Binding.Confirm, 999);
            Check(profile.Confirm == GamepadButton.South, "Invalid saved binding was not rejected");
            profile.ResetBindings();
            Check(profile.Confirm == GamepadButton.South && profile.Cancel == GamepadButton.East, "Reset failed");
            foreach (var action in actions) Check(!CloudPreferences.Options.HasKey(prefix + action), "Reset left an override");
        }
        finally
        {
            for (int i = 0; i < actions.Length; i++)
                if (backup[i].HasValue) CloudPreferences.Options.SetInt(prefix + actions[i], backup[i].Value);
                else CloudPreferences.Options.DeleteKey(prefix + actions[i]);
            CloudPreferences.Options.Save();
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(another);
        }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
