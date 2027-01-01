using Relic.Gameplay.Data;
using UnityEngine;

public class StartModeButton : MonoBehaviour
{
    [SerializeField] private GameMode gameMode;

    [Header("Sound")]
    [SerializeField] private bool playClickSound = true;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string clickSfx = AudioIds.Sfx.NormalButtonClick;

    [Header("Opening")]
    [Tooltip("로비로 가기 전에 재생할 오프닝입니다. 설정의 트레일러가 켜져 있을 때만 재생합니다.")]
    [SerializeField] private OpeningVideoPlayer openingPrefab;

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
        OpeningVideoPlayer opening = null;

        try
        {
            if (DataManager.Instance != null)
                InitialDefaultPartySetup.TryInitialize(DataManager.Instance);

            opening = await OpeningVideoPlayer.PlayIfEnabledAsync(openingPrefab);
            await GameManager.Instance.StateMachine.ChangeState(GameStateType.Lobby);
        }
        finally
        {
            isProcessing = false;
            // 씬이 바뀌면 함께 사라집니다. 로비로 가지 못했을 때 검은 화면이 남지 않게 합니다.
            if (opening != null)
                Destroy(opening.gameObject);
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
