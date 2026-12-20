using System.Threading.Tasks;
using UnityEngine;

public class BattleSelectState : BaseGameState
{
    public override GameStateType StateType => GameStateType.BattleSelect;

    public BattleSelectState(SceneFlowManager sceneFlow) : base(sceneFlow) { }

    public override async Task Enter(GameStateContext context)
    {
        RelicTrace.Log("[BattleSelectState] Enter");
        await sceneFlow.LoadSceneAsync(SceneName.BattleSelect);
    }

    public override Task Exit()
    {
        RelicTrace.Log("[BattleSelectState] Exit");
        return Task.CompletedTask;
    }
}