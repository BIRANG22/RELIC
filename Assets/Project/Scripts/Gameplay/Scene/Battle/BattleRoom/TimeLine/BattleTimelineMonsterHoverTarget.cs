using Relic.Gameplay.Monster;
using UnityEngine;
using UnityEngine.EventSystems;

public class BattleTimelineMonsterHoverTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private string monsterRuntimeId;
    private MonsterUnit hoveredMonster;
    private MonsterReservedCommand action;
    private bool showFocusedStatusEffects;

    public void SetMonsterRuntimeId(string runtimeId, MonsterReservedCommand command = null)
    {
        if (monsterRuntimeId == runtimeId)
        {
            if (action != command && hoveredMonster != null)
                hoveredMonster.ShowAttackRangePreviewFromTimeline(command);
            action = command;
            return;
        }

        ClearHover();
        monsterRuntimeId = runtimeId;
        action = command;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (BattleBossCinematicInputGate.IsBlocked) return;
        MonsterUnit monster = FindMonster();

        if (monster != null)
        {
            hoveredMonster = monster;
            monster.SetTimelineHoverHighlight(true);
            monster.ShowTemporaryHUD(0f);
            monster.ShowAttackRangePreviewFromTimeline(action);
            showFocusedStatusEffects = GamepadNavigationRouter.UsingGamepad &&
                !GamepadNavigationRouter.UsingGamepadPointer && GamepadNavigationRouter.Dispatching;
            if (showFocusedStatusEffects)
                monster.ShowStatusHoverTooltip();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ClearHover();
    }

    private void OnDisable()
    {
        ClearHover();
    }

    private void ClearHover()
    {
        if (hoveredMonster == null)
            return;

        hoveredMonster.SetTimelineHoverHighlight(false);
        hoveredMonster.HideAttackRangePreviewFromTimeline();
        hoveredMonster.HideTemporaryHUD();
        if (showFocusedStatusEffects)
            hoveredMonster.HideStatusHoverTooltip();
        showFocusedStatusEffects = false;
        hoveredMonster = null;
    }

    private MonsterUnit FindMonster()
    {
        if (string.IsNullOrWhiteSpace(monsterRuntimeId))
            return null;

        MonsterUnit[] monsters = Object.FindObjectsByType<MonsterUnit>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None
        );

        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] == null || monsters[i].RuntimeData == null || monsters[i].RuntimeData.IsDead)
                continue;

            if (monsters[i].RuntimeData.RuntimeId == monsterRuntimeId)
                return monsters[i];
        }

        return null;
    }
}
