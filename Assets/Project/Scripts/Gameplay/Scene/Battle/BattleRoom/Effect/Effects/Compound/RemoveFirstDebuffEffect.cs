using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class RemoveFirstDebuffEffect : BattleEffectBase
{
    public override string EffectId => "E_RemoveFirstDebuff";
    public override bool CanApply(BattleEffectContext context)
    {
        if (context == null || BattleEffectUtility.GetRepeatedValue(context) <= 0) return false;
        var player = context.PlayerTarget ?? context.PlayerCaster;
        var monster = context.MonsterTarget ?? context.MonsterCaster;
        var statuses = player != null ? player.RuntimeData?.StatusEffects : monster?.RuntimeData?.StatusEffects;
        if (statuses == null) return false;
        foreach (var status in statuses)
        {
            var data = status == null ? null : DataManager.Instance?.EffectDatabase?.Get(status.EffectId);
            if (data != null && data.EffectType == EffectType.Harmful && !status.IsPassive) return true;
        }
        return false;
    }
    protected override void Apply(BattleEffectContext context)
    {
        var player = context.PlayerTarget ?? context.PlayerCaster;
        var monster = context.MonsterTarget ?? context.MonsterCaster;
        var statuses = player != null ? player.RuntimeData?.StatusEffects : monster?.RuntimeData?.StatusEffects;
        if (statuses == null) return;
        int remaining = BattleEffectUtility.GetRepeatedValue(context);
        for (int i = 0; i < statuses.Count && remaining > 0;)
        {
            var status = statuses[i];
            var data = status == null ? null : DataManager.Instance?.EffectDatabase?.Get(status.EffectId);
            if (data != null && data.EffectType == EffectType.Harmful && !status.IsPassive)
            { statuses.RemoveAt(i); remaining--; }
            else i++;
        }
        if (player != null) BattleEffectUtility.OnPlayerHudRefreshRequested?.Invoke(player);
    }
}
