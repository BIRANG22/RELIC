using UnityEngine;

public sealed class DamageUpIfBleedingEffect : BattleEffectBase
{
    public override string EffectId => "E_DamageUpIfBleeding";
    protected override void Apply(BattleEffectContext context) =>
        new StrikeEffect().Execute(context);
}
