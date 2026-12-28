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
            var region = GamepadControlProfile.Binding.ChangeRegion;
            Check(profile.GetBinding(region) == GamepadButton.LeftStick, "Region default failed");
            Check(profile.SetBinding(region, GamepadButton.West), "Region swap failed");
            Check(another.GetBinding(region) == GamepadButton.West && another.MainAction == GamepadButton.LeftStick, "Region swap did not persist");
            Check(!profile.SetBinding(region, GamepadButton.LeftTrigger), "Log trigger conflict");
            profile.ResetBindings();
            Check(profile.GetBinding(region) == GamepadButton.LeftStick, "Region reset failed");
            var cycle = GamepadControlProfile.Binding.CycleCharacter;
            Check((int)profile.GetBinding(cycle) == -1, "Cycle should start unbound");
            Check(profile.SetBinding(cycle, GamepadButton.DpadLeft), "Cycle assignment failed");
            Check((int)another.GetBinding(GamepadControlProfile.Binding.Character1) == -1, "Party key should be unbound");
            Check(another.GetBinding(cycle) == GamepadButton.DpadLeft, "Cycle did not persist");
            profile.ResetBindings();
            Check((int)profile.GetBinding(cycle) == -1, "Cycle reset failed");
            Check(profile.SetBinding(cycle, GamepadButton.RightStick), "R3 assignment failed");
            Check(profile.GetBinding(GamepadControlProfile.Binding.Character1) == GamepadButton.DpadLeft, "R3 changed party keys");
            Check(profile.SetBinding(GamepadControlProfile.Binding.Character1, GamepadButton.DpadUp), "Party swap failed");
            Check(another.GetBinding(GamepadControlProfile.Binding.Character2) == GamepadButton.DpadLeft, "Party swap did not persist");
            var setup = GamepadControlProfile.Binding.OpenSetup;
            var log = GamepadControlProfile.Binding.BattleLog;
            var menu = GamepadControlProfile.Binding.Menu;
            Check(profile.SetBinding(setup, GamepadButton.DpadRight), "Setup swap failed");
            Check(another.GetBinding(setup) == GamepadButton.DpadRight &&
                  another.GetBinding(GamepadControlProfile.Binding.Character3) == GamepadButton.DpadDown, "Setup swap did not persist");
            Check(profile.SetBinding(log, GamepadButton.Start), "Log swap failed");
            Check(another.GetBinding(menu) == GamepadButton.Select && another.GetBinding(log) == GamepadButton.Start, "Menu swap did not persist");
            Check(profile.SetBinding(menu, GamepadButton.Start), "Menu swap failed");
            Check(!profile.SetBinding(GamepadControlProfile.Binding.Menu, GamepadButton.LeftTrigger), "Log trigger was reassigned");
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
