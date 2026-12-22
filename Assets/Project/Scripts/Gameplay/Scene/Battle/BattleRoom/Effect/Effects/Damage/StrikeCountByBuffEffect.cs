using UnityEngine;

public sealed class StrikeCountByBuffEffect : BattleEffectBase
{
    public override string EffectId => "E_StrikeCountByBuff";
    protected override void Apply(BattleEffectContext context) =>
        new StrikeEffect().Execute(context);
}
