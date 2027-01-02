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
    public const string ResonanceUnlockConfirmKey = "dialog.resonance.unlock_confirm";

    // Blue Dustium spent once per save to unlock Resonance.
    public const int ResonanceUnlockCost = 150;

    // MonsterId of the boss that unlocks Erosion. The boss is not developed yet,
    // so Erosion can only be opened with the debug override while this is empty.
    public static readonly string ErosionUnlockBossId = string.Empty;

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
        if (feature == LobbyFeature.None || debugOverride)
            return true;
        if (progress == null)
            return false;

        switch (feature)
        {
            case LobbyFeature.Crafting: return progress.IsExpeditionCraftingUnlocked;
            case LobbyFeature.Resonance: return progress.IsResonanceUnlocked;
            case LobbyFeature.Erosion: return progress.IsErosionUnlocked;
            default: return false;
        }
    }

    public static bool TryOpen(LobbyFeature feature)
    {
        if (IsUnlocked(feature))
            return true;

        // Elric explains how to unlock the feature. The plain warning is only a fallback.
        if (TryShowHint(feature))
            return false;

        string message = GameLocalization.Get(WarningKey);
        if (!SettingWarningUI.ShowMessage(message))
            BattleWarningUI.ShowMessage(message);

        return false;
    }

    private static bool TryShowHint(LobbyFeature feature)
    {
        switch (feature)
        {
            case LobbyFeature.Crafting:
                return LobbyTutorialController.TryShowFeatureLine(LobbyTutorialController.DialogueMode.CraftingLocked);
            case LobbyFeature.Erosion:
                return LobbyTutorialController.TryShowFeatureLine(LobbyTutorialController.DialogueMode.ErosionLocked);
            case LobbyFeature.Resonance:
                return LobbyRelicShopPresenter.TryRequestUnlock();
            default:
                return false;
        }
    }
}
