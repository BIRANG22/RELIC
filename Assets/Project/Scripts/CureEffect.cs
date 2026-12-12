public class CureEffect : BattleEffectBase
{
    public override string EffectId => "E_Cure";

    protected override void Apply(BattleEffectContext context)
    {
        int value = BattleEffectUtility.GetRepeatedValue(context);

        if (context?.PlayerTarget != null || context?.PlayerCaster != null)
        {
            var target = context.PlayerTarget != null ? context.PlayerTarget : context.PlayerCaster;
            var owner = context.PlayerCaster?.RuntimeData;
            BattleEffectUtility.HealPlayer(target, value, owner,
                BattleEquipmentEffectService.IsRelicMemory(context.PlayerCommand));
        }
        else if (context?.MonsterTarget != null) BattleEffectUtility.HealMonster(context.MonsterTarget, value);
        else if (context?.MonsterCaster != null) BattleEffectUtility.HealMonster(context.MonsterCaster, value);
    }
}
