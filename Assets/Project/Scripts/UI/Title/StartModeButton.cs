using Relic.Gameplay.Data;
using UnityEngine;

public class StartModeButton : MonoBehaviour
{
    [SerializeField] private GameMode gameMode;

    [Header("Sound")]
    [SerializeField] private bool playClickSound = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string clickSfx = AudioIds.Sfx.NormalButtonClick;

    private bool isProcessing;

    public void OnClickStartMode()
    {
        if (isProcessing)
            return;

        PlayClickSound();
        TitleManager.CloseTitleModePanelsInScene();

        ResetPreviousRunRuntimeState();

        if (GameManager.Instance == null || GameManager.Instance.StateMachine == null)
        {
            Debug.LogError("[StartModeButton] GameManager state machine is missing.", this);
            return;
        }

        if (DataManager.Instance == null)
        {
            Debug.LogError("[StartModeButton] DataManager is missing.", this);
            return;
        }

        GameManager.Instance.Context.SelectedGameMode = gameMode;
        EnterLobby();
    }

    private async void EnterLobby()
    {
        if (isProcessing)
            return;

        isProcessing = true;

        try
        {
            if (DataManager.Instance != null)
                InitialDefaultPartySetup.TryInitialize(DataManager.Instance);

            await GameManager.Instance.StateMachine.ChangeState(GameStateType.Lobby);
        }
        finally
        {
            isProcessing = false;
        }
    }

    private void ResetPreviousRunRuntimeState()
    {
        if (DataManager.Instance == null)
            return;

        BattleRuntimeData battleRuntime = DataManager.Instance.BattleRuntimeStore?.Get();
        if (battleRuntime != null && battleRuntime.IsBattleRunInitialized)
            BattleRunAbandonService.AbandonCurrentRun(DataManager.Instance);
    }

    private void PlayClickSound()
    {
        if (!playClickSound || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(clickSfx);
    }
}
