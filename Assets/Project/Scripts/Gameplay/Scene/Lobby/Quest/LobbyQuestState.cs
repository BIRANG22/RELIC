using System;
using Relic.Gameplay.Data;
using UnityEngine.Localization.Settings;

[Serializable]
public sealed class LobbyQuestTextConfig
{
    public string SetupQuestText = "탐사 준비";
    public string FirstExpeditionQuestText = "\uAC01\uC131\uD575 \uD68C\uC218 ({Current}/{Target})";
    public int FirstExpeditionTargetCount = 1;
    public string FirstExpeditionRequiredItemId;

    public static LobbyQuestTextConfig Default => new();
}

public readonly struct LobbyQuestState
{
    public LobbyQuestState(
        LobbyTutorialProgress progress,
        bool isVisible,
        string text)
    {
        Progress = progress;
        IsVisible = isVisible;
        Text = text ?? string.Empty;
    }

    public LobbyTutorialProgress Progress { get; }
    public bool IsVisible { get; }
    public string Text { get; }

    public static LobbyQuestState Build(
        LobbyRuntimeData lobby,
        LobbyQuestTextConfig config)
    {
        config ??= LobbyQuestTextConfig.Default;
        LobbyTutorialProgress progress =
            lobby != null ? lobby.TutorialProgress : LobbyTutorialProgress.NotStarted;

        switch (progress)
        {
            case LobbyTutorialProgress.WaitingForSetup:
                return new LobbyQuestState(
                    progress,
                    true,
                    IsKoreanLocale()
                        ? "탐사 준비"
                        : GameLocalization.Get("lobby.quest.setup", config.SetupQuestText));

            case LobbyTutorialProgress.FirstExpeditionAssigned:
            case LobbyTutorialProgress.Completed:
                bool research = lobby.IsExpeditionCraftingUnlocked;
                string targetId = research ? TrialUnlockProgress.ResearchRecordItemId : TrialUnlockProgress.AwakeningCoreItemId;
                bool acquired = lobby.BagItemIds?.Contains(targetId) == true;
                string text = GameLocalization.Get(research ? "lobby.quest.research_record" : "lobby.quest.first_expedition")
                    .Replace("{Current}", acquired ? "1" : "0")
                    .Replace("{Target}", "1");
                return new LobbyQuestState(progress, true, text);

            default:
                return new LobbyQuestState(progress, false, string.Empty);
        }
    }

    // Existing localization entries or serialized Inspector fields may still contain the old wording.
    // Use the revised Korean quest copy without affecting translations in other languages.
    private static bool IsKoreanLocale()
    {
        string localeCode = LocalizationSettings.SelectedLocale?.Identifier.Code;
        return string.IsNullOrEmpty(localeCode) ||
               localeCode.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanUseFeature(
        LobbyTutorialProgress current,
        LobbyTutorialProgress required)
    {
        return current >= required;
    }

}
