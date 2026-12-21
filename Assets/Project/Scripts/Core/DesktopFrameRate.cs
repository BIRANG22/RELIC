using UnityEngine;

internal static class DesktopFrameRate
{
    internal const int Unlimited = -1;
    private const int DefaultFps = 120;
    private const int BackgroundFps = 30;
    private const string PreferenceKey = "Option.FrameRateLimit";
    internal static int Current { get; private set; } = DefaultFps;

    private static int Validate(int fps) => fps == 60 || fps == Unlimited ? fps : DefaultFps;

#if UNITY_STANDALONE || UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        Current = Validate(PlayerPrefs.GetInt(PreferenceKey, DefaultFps));
        QualitySettings.vSyncCount = 0;
        // Keep one subscription even when the Editor skips domain reload.
        Application.focusChanged -= ApplyLimit;
        Application.focusChanged += ApplyLimit;
        ApplyLimit(Application.isFocused);
    }

    private static void ApplyLimit(bool focused)
    {
        Application.targetFrameRate = focused ? Current : BackgroundFps;
    }
#endif

    internal static void Save(int fps)
    {
        Current = Validate(fps);
        PlayerPrefs.SetInt(PreferenceKey, Current);
        PlayerPrefs.Save();
#if UNITY_STANDALONE || UNITY_EDITOR
        ApplyLimit(Application.isFocused);
#endif
    }
}
