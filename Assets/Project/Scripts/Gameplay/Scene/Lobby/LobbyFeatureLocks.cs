using Relic.Gameplay.Data;

public enum LobbyFeature
{
    None,
    Crafting,
    Erosion,
    Resonance
}

public static class LobbyFeatureLocks
{
    public const string WarningKey = "warning.lobby.feature_locked";

    public static bool OverrideUnlocked { get; private set; }

    public static void SetDebugOverride(bool unlocked)
    {
        OverrideUnlocked = unlocked;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        foreach (var panel in UnityEngine.Object.FindObjectsByType<Setting>(UnityEngine.FindObjectsSortMode.None))
            panel.RefreshUnlockPreview();
#endif
    }

    public static bool IsUnlocked(LobbyFeature feature) =>
        IsUnlocked(feature, DataManager.Instance?.LobbyRuntimeStore?.Get(), OverrideUnlocked);

    public static bool IsUnlocked(LobbyFeature feature, LobbyRuntimeData progress, bool debugOverride)
    {
        return feature == LobbyFeature.None || debugOverride ||
               (feature == LobbyFeature.Crafting && progress?.IsExpeditionCraftingUnlocked == true);
    }

    public static bool TryOpen(LobbyFeature feature)
    {
        if (IsUnlocked(feature))
            return true;

        string message = GameLocalization.Get(WarningKey);
        if (!SettingWarningUI.ShowMessage(message))
            BattleWarningUI.ShowMessage(message);

        return false;
    }
}
