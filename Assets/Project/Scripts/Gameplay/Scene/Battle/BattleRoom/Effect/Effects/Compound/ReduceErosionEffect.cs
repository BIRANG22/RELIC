using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;

public sealed class ReduceErosionEffect : BattleEffectBase
{
    public override string EffectId => "E_ReduceErosion";
    public override bool IsPartyShared => true;
    public override bool CanApply(BattleEffectContext context) =>
        context != null && BattleEffectUtility.GetRepeatedValue(context) > 0 &&
        BattleErosionRuntimeService.CurrentValue > BattleErosionRuntimeService.MinValue;
    protected override void Apply(BattleEffectContext context)
    {
        BattleErosionRuntimeService.Add(-BattleEffectUtility.GetRepeatedValue(context), EffectId);
    }
}
