using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class CloudPreferences
{
    private static PreferenceFile profile, options;
    public static PreferenceFile Profile => profile ??= Open("relic-profile.json", ImportProfile);
    public static PreferenceFile Options => options ??= Open("relic-settings.json", ImportOptions);

    private static PreferenceFile Open(string name, Action<PreferenceFile> import) =>
        new PreferenceFile(Path.Combine(Application.persistentDataPath, name), import);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        profile = options = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        _ = Profile;
        _ = Options;
    }

    private static void ImportInt(PreferenceFile file, string key)
    {
        if (PlayerPrefs.HasKey(key)) file.SetInt(key, PlayerPrefs.GetInt(key));
    }

    private static void ImportProfile(PreferenceFile file)
    {
        foreach (string key in new[] {
            "TrialUnlock.Stage3ClearCount", "TrialUnlock.NocturnKillCount",
            "TrialUnlock.TwoTrialStage3ClearCount", "Dustium.OnboardingToggleDefaultsVersion",
            "Dustium.TutorialSeen", "Dustium.BattleGuideHandled",
            "Dustium.TutorialFirstCompletionExperienceClaimed" })
            ImportInt(file, key);
    }

    private static void ImportOptions(PreferenceFile file)
    {
        foreach (string key in new[] { "MasterVolume", "BGMVolume", "SFXVolume", "Brightness" })
            if (PlayerPrefs.HasKey(key)) file.SetFloat(key, PlayerPrefs.GetFloat(key));

        foreach (string key in new[] { "SelectedLanguage", "OptionPanelUI.LanguageCode" })
            if (PlayerPrefs.HasKey(key)) file.SetString(key, PlayerPrefs.GetString(key));

        foreach (string key in new[] {
            "Relic.ResolutionIndex", "Relic.Fullscreen", "Relic.DisplayMode",
            "Dustium.BackgroundAudioEnabled", "Option.FrameRateLimit",
            "Relic.BattlePresentationSpeedIndex", "Option.GamepadVibration", "Option.ControlDevice" })
            ImportInt(file, key);

        foreach (BattleShortcutAction action in Enum.GetValues(typeof(BattleShortcutAction)))
            ImportInt(file, BattleKeyboardShortcutBindings.GetPreferenceKey(action));
        for (int slot = 1; slot <= 5; slot++)
            ImportInt(file, $"BattleShortcut.TimelineSlot{slot:00}");
        foreach (GamepadControlProfile.Binding binding in Enum.GetValues(typeof(GamepadControlProfile.Binding)))
            ImportInt(file, "Gamepad.Binding.v1." + binding);
    }
}

public sealed class PreferenceFile
{
    private readonly string path;
    private readonly JObject values = new JObject();
    private readonly bool readFailed;

    public PreferenceFile(string path, Action<PreferenceFile> import)
    {
        this.path = path;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            values = JObject.Parse(File.ReadAllText(path));
        }
        catch (FileNotFoundException)
        {
            import(this);
            Save();
        }
        catch (Exception error)
        {
            readFailed = true;
            Debug.LogError($"Cannot load {path}. Keeping original file. {error.Message}");
        }
    }

    public bool HasKey(string key) => values[key] != null;
    public int GetInt(string key, int fallback = 0) =>
        values[key]?.Type == JTokenType.Integer && int.TryParse(values[key].ToString(), out int n) ? n : fallback;
    public float GetFloat(string key, float fallback) =>
        values[key]?.Type == JTokenType.Float || values[key]?.Type == JTokenType.Integer ? (float)values[key] : fallback;
    public string GetString(string key, string fallback) =>
        values[key]?.Type == JTokenType.String ? (string)values[key] : fallback;
    public void SetInt(string key, int value) => values[key] = value;
    public void SetFloat(string key, float value) => values[key] = value;
    public void SetString(string key, string value) => values[key] = value;
    public void DeleteKey(string key) => values.Remove(key);

    public void Save()
    {
        if (readFailed) return;
        try
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, values.ToString());
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        catch (Exception error)
        {
            Debug.LogError($"Cannot save {path}. {error.Message}");
        }
    }
}
