using UnityEngine;

public sealed class TitleDebugBattleLauncher : MonoBehaviour
{
    [SerializeField] private string debugBattleSceneName = "DebugBattle";
    [SerializeField] private GameObject debugBattleButton;

    private bool isLoading;

    private static bool IsAvailable => Application.isEditor || Debug.isDebugBuild;

    private void Awake()
    {
        if (debugBattleButton != null)
            debugBattleButton.SetActive(IsAvailable);
    }

    public async void LoadDebugBattle()
    {
        if (!IsAvailable) return;
        if (isLoading)
            return;

        isLoading = true;

        if (string.IsNullOrWhiteSpace(debugBattleSceneName))
        {
            Debug.LogError("[TitleDebugBattleLauncher] DebugBattle scene name is empty.");
            isLoading = false;
            return;
        }

        DataManager dataManager = DataManager.Instance;

        if (dataManager == null)
        {
            Debug.LogError("[TitleDebugBattleLauncher] DataManager is missing.");
            isLoading = false;
            return;
        }

        dataManager.Initialize();

        if (!DebugBattlePartySetup.TryCreateDefaultParty(dataManager))
        {
            Debug.LogError("[TitleDebugBattleLauncher] Failed to create the default debug party.");
            isLoading = false;
            return;
        }

        try { await SceneFlowManager.LoadDirectAsync(debugBattleSceneName); }
        finally { isLoading = false; }
    }
}
