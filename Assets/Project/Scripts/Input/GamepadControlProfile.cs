using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[CreateAssetMenu(menuName = "RELIC/Input/Gamepad Control Profile")]
public sealed class GamepadControlProfile : ScriptableObject
{
    public GamepadButton confirm = GamepadButton.South;
    public GamepadButton cancel = GamepadButton.East;
    public GamepadButton previous = GamepadButton.LeftShoulder;
    public GamepadButton next = GamepadButton.RightShoulder;
    public GamepadButton secondary = GamepadButton.West;
    public GamepadButton primary = GamepadButton.North;
    public GamepadButton modifier = GamepadButton.LeftTrigger;
    public GamepadButton changeRegion = GamepadButton.RightTrigger;
    public GamepadButton menu = GamepadButton.Start;
    public bool swapConfirmCancel;
    [Tooltip("Show the additional gamepad focus box. Hover effects remain active when disabled.")]
    public bool showFocusFrame;
    public enum Symbols { Automatic, Xbox, PlayStation }
    public Symbols symbols;
    [Header("Default device button images")]
    public TMPro.TMP_SpriteAsset xboxIcons;
    public TMPro.TMP_SpriteAsset playStation4Icons;
    public TMPro.TMP_SpriteAsset playStation5Icons;
    public TMPro.TMP_SpriteAsset switchIcons;
    public TMPro.TMP_SpriteAsset Icons(Gamepad pad)
    {
        string device = pad == null ? "" : (pad.layout + " " + pad.description.product + " " + pad.description.manufacturer).ToLowerInvariant();
        if (symbols == Symbols.Xbox) return xboxIcons;
        if (symbols == Symbols.PlayStation || device.Contains("dual") || device.Contains("sony"))
            return device.Contains("dualsense") || device.Contains("dualshock5") ? playStation5Icons : playStation4Icons;
        if (device.Contains("switch") || device.Contains("nintendo")) return switchIcons;
        return xboxIcons;
    }
    public void ApplyIcons(TMPro.TMP_Text text, Gamepad pad)
    {
        if (text == null) return;
        text.richText = true;
        text.spriteAsset = Icons(pad);
    }
    public string Icon(GamepadButton button, Gamepad pad)
    {
        int index = System.Array.IndexOf(RebindableButtons, button);
        return Icons(pad) != null && index >= 0 ? "<sprite index=" + index + ">" : Label(button, pad);
    }
    public string MovementIcon(Gamepad pad) => Icons(pad) != null ? "<sprite index=12>" : "↔";
    public string LeftStickMovementIcon(Gamepad pad) => Icons(pad) != null ? "<sprite name=\"L_2D\">" : "LS";
    public string DpadHorizontalIcon(Gamepad pad) => Icons(pad) != null
        ? "<sprite name=\"Dpad_X\">"
        : "← / →";

    public string DpadVerticalIcon(Gamepad pad) => Icons(pad) != null
        ? "<sprite name=\"Dpad_Y\">"
        : "↑ / ↓";

    [Range(0.15f, 0.95f)] public float deadzone = 0.5f;
    [Min(0.1f)] public float repeatDelay = 0.35f;
    [Min(0.05f)] public float repeatInterval = 0.13f;
    public enum Binding { Confirm, Cancel, Previous, Next, Secondary, Primary, Modifier, ChangeRegion, Menu }
    const string PreferencePrefix = "Gamepad.Binding.v1.";
    public static readonly GamepadButton[] RebindableButtons = {
        GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North,
        GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.LeftTrigger,
        GamepadButton.RightTrigger, GamepadButton.Start, GamepadButton.Select,
        GamepadButton.LeftStick, GamepadButton.RightStick
    };
    public GamepadButton GetBinding(Binding binding)
    {
        GamepadButton fallback = DefaultBinding(binding);
        var saved = (GamepadButton)PlayerPrefs.GetInt(PreferencePrefix + binding, (int)fallback);
        return System.Array.IndexOf(RebindableButtons, saved) >= 0 ? saved : fallback;
    }
    GamepadButton DefaultBinding(Binding binding) => binding switch
    {
        Binding.Confirm => swapConfirmCancel ? cancel : confirm,
        Binding.Cancel => swapConfirmCancel ? confirm : cancel,
        Binding.Previous => previous, Binding.Next => next, Binding.Secondary => secondary,
        Binding.Primary => primary, Binding.Modifier => modifier, Binding.ChangeRegion => changeRegion,
        _ => menu
    };
    public void SetBinding(Binding binding, GamepadButton button)
    {
        if (System.Array.IndexOf(RebindableButtons, button) < 0) return;
        GamepadButton old = GetBinding(binding);
        // Swap occupied bindings so confirm/cancel and modifier remain reachable.
        foreach (Binding other in System.Enum.GetValues(typeof(Binding)))
            if (other != binding && GetBinding(other) == button)
                PlayerPrefs.SetInt(PreferencePrefix + other, (int)old);
        PlayerPrefs.SetInt(PreferencePrefix + binding, (int)button);
        PlayerPrefs.Save();
    }
    internal bool HasCustomBindings()
    {
        foreach (Binding binding in System.Enum.GetValues(typeof(Binding)))
        {
            if (GetBinding(binding) != DefaultBinding(binding))
                return true;
        }

        return false;
    }

    public void ResetBindings()
    {
        foreach (Binding binding in System.Enum.GetValues(typeof(Binding)))
            PlayerPrefs.DeleteKey(PreferencePrefix + binding);
        PlayerPrefs.Save();
    }
    public GamepadButton Confirm => GetBinding(Binding.Confirm);
    public GamepadButton Cancel => GetBinding(Binding.Cancel);
    public bool Pressed(Gamepad pad, GamepadButton button) => pad != null && pad[button].wasPressedThisFrame;
    public string Label(GamepadButton button, Gamepad pad)
    {
        bool ps = symbols == Symbols.PlayStation || (symbols == Symbols.Automatic && pad != null &&
            (pad.layout.Contains("Dual") || pad.description.manufacturer?.Contains("Sony") == true));
        switch (button)
        {
            case GamepadButton.South: return ps ? "×" : "A";
            case GamepadButton.East: return ps ? "○" : "B";
            case GamepadButton.West: return ps ? "□" : "X";
            case GamepadButton.North: return ps ? "△" : "Y";
            case GamepadButton.LeftShoulder: return ps ? "L1" : "LB";
            case GamepadButton.RightShoulder: return ps ? "R1" : "RB";
            case GamepadButton.LeftTrigger: return ps ? "L2" : "LT";
            case GamepadButton.RightTrigger: return ps ? "R2" : "RT";
            case GamepadButton.Start: return ps ? "Options" : "Menu";
            case GamepadButton.Select: return ps ? "Share" : "View";
            case GamepadButton.LeftStick: return ps ? "L3" : "LS";
            case GamepadButton.RightStick: return ps ? "R3" : "RS";
            default: return button.ToString();
        }
    }
}
