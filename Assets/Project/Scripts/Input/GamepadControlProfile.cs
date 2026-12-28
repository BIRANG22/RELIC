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
    internal const GamepadButton Unassigned = (GamepadButton)(-1);
    internal static readonly GamepadButton[] PartyButtons = {
        GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadDown, GamepadButton.RightStick
    };

    internal GamepadButton PartyButton(int index) => GetBinding((Binding)((int)Binding.Character1 + index));
    internal int PartyDirectionIndex(int index) => DirectionIndex(PartyButton(index));
    internal static int DirectionIndex(GamepadButton button) =>
        button == GamepadButton.RightStick ? -1 : System.Array.IndexOf(PartyButtons, button);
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
    [SerializeField] private Texture2D[] xboxPartyDirections;
    [SerializeField] private Texture2D[] playStation4PartyDirections;
    [SerializeField] private Texture2D[] playStation5PartyDirections;
    [SerializeField] private Texture2D[] switchPartyDirections;

    internal Texture2D PartyDirection(Gamepad pad, int index)
    {
        var icons = Icons(pad);
        var directions = icons == playStation5Icons ? playStation5PartyDirections :
            icons == playStation4Icons ? playStation4PartyDirections :
            icons == switchIcons ? switchPartyDirections : xboxPartyDirections;
        return directions != null && index >= 0 && index < directions.Length ? directions[index] : null;
    }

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
        if (button == Unassigned) return "—";
        int index = System.Array.IndexOf(RebindableButtons, button);
        return Icons(pad) != null && index >= 0 ? "<sprite index=" + index + ">" : Label(button, pad);
    }
    public string MovementIcon(Gamepad pad) => Icons(pad) != null ? "<sprite index=12>" : "↔";
    public string LeftStickHorizontalIcon(Gamepad pad) => Icons(pad) != null ? "<sprite name=\"L_X\">" : "LS ↔";
    public string LeftStickVerticalIcon(Gamepad pad) => Icons(pad) != null ? "<sprite name=\"L_Y\">" : "LS ↕";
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
    public enum Binding { Confirm, Cancel, Previous, Next, Secondary, Primary, ChangeRegion, Menu, Character1, Character2, Character3, CycleCharacter, OpenSetup, BattleLog }
    const string PreferencePrefix = "Gamepad.Binding.v1.";
    public static readonly GamepadButton[] RebindableButtons = {
        GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North,
        GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.LeftTrigger,
        GamepadButton.RightTrigger, GamepadButton.Start, GamepadButton.Select,
        GamepadButton.LeftStick, GamepadButton.RightStick
    };
    private static readonly Binding[] Bindings = (Binding[])System.Enum.GetValues(typeof(Binding));

    public GamepadButton GetBinding(Binding binding)
    {
        GamepadButton fallback = DefaultBinding(binding);
        GamepadButton saved = ReadBinding(binding);
        if (saved == fallback) return fallback;

        // Keep swaps from older profiles only if the affected bindings can still use their saved buttons.
        Binding current = binding;
        for (int i = 0; i < Bindings.Length; i++)
        {
            GamepadButton button = ReadBinding(current);
            if (!CanUseButton(current, button)) return fallback;

            Binding? defaultOwner = null;
            foreach (Binding candidate in Bindings)
                if (DefaultBinding(candidate) == button)
                {
                    defaultOwner = candidate;
                    break;
                }

            if (!defaultOwner.HasValue || defaultOwner.Value == binding) return saved;
            if (defaultOwner.Value == current) return fallback;
            current = defaultOwner.Value;
        }

        return fallback;
    }

    internal GamepadButton SetupAction => GetBinding(Binding.OpenSetup);
    internal GamepadButton LogAction => GetBinding(Binding.BattleLog);
    internal GamepadButton RegionAction => GetBinding(Binding.ChangeRegion);

    private GamepadButton ReadBinding(Binding binding) =>
        (GamepadButton)PlayerPrefs.GetInt(PreferencePrefix + binding, (int)DefaultBinding(binding));

    private static bool CanUseButton(Binding binding, GamepadButton button)
    {
        // Timeline, monster and log shortcuts also listen to these physical buttons.
        if (binding is Binding.ChangeRegion or Binding.Menu or Binding.BattleLog &&
            button is GamepadButton.LeftShoulder or GamepadButton.RightShoulder or GamepadButton.LeftTrigger or GamepadButton.RightTrigger)
            return false;
        if (binding == Binding.OpenSetup) return System.Array.IndexOf(PartyButtons, button) >= 0;
        if (binding is Binding.Character1 or Binding.Character2 or Binding.Character3 or Binding.CycleCharacter)
            return button == Unassigned || System.Array.IndexOf(PartyButtons, button) >= 0;
        if (button == GamepadButton.LeftTrigger) return false;
        if (binding is Binding.Secondary or Binding.Primary &&
            button is GamepadButton.LeftTrigger or GamepadButton.RightTrigger or
                GamepadButton.LeftShoulder or GamepadButton.RightShoulder or GamepadButton.RightStick)
            return false;

        return System.Array.IndexOf(RebindableButtons, button) >= 0;
    }
    GamepadButton DefaultBinding(Binding binding) => binding switch
    {
        Binding.Confirm => swapConfirmCancel ? cancel : confirm,
        Binding.Cancel => swapConfirmCancel ? confirm : cancel,
        Binding.Previous => previous, Binding.Next => next, Binding.Secondary => secondary,
        Binding.Primary => primary, Binding.ChangeRegion => GamepadButton.LeftStick,
        Binding.Character1 => GamepadButton.DpadLeft,
        Binding.Character2 => GamepadButton.DpadUp,
        Binding.Character3 => GamepadButton.DpadRight,
        Binding.CycleCharacter => Unassigned,
        Binding.OpenSetup => GamepadButton.DpadDown,
        Binding.BattleLog => GamepadButton.Select,
        _ => menu
    };
    public bool SetBinding(Binding binding, GamepadButton button)
    {
        if (!CanUseButton(binding, button)) return false;
        GamepadButton old = GetBinding(binding);
        if (old == button) return true;

        foreach (Binding other in Bindings)
        {
            if (other == binding || GetBinding(other) != button) continue;
            if (!CanUseButton(other, old)) return false;
            PlayerPrefs.SetInt(PreferencePrefix + other, (int)old);
            break;
        }

        PlayerPrefs.SetInt(PreferencePrefix + binding, (int)button);
        PlayerPrefs.Save();
        return true;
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
    public GamepadButton MainAction => GetBinding(Binding.Secondary);
    public GamepadButton EffectAction => GetBinding(Binding.Primary);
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
