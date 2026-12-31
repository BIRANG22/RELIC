using System;
using UnityEditor;

public static class DebugBattleBuildFilter
{
    private const string DebugScene = "Assets/Project/Scenes/YDM/DebugBattle.unity";

    [InitializeOnLoadMethod]
    private static void Register()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(Build);
    }

    private static void Build(BuildPlayerOptions options)
    {
        BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(Filter(options));
    }

    public static BuildPlayerOptions Filter(BuildPlayerOptions options)
    {
        if ((options.options & BuildOptions.Development) != 0 || options.scenes == null)
            return options;

        // Keep the profile and its scene array intact, including on build cancellation.
        options.scenes = Array.FindAll(options.scenes, path =>
            !string.Equals(path?.Replace('\\', '/'), DebugScene, StringComparison.OrdinalIgnoreCase));
        return options;
    }
}
