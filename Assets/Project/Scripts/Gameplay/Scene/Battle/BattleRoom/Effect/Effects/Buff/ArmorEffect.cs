public class ArmorEffect : BattleEffectBase
{
    public override string EffectId => "E_Armor";

    protected override void Apply(BattleEffectContext context)
    {
        if (context == null)
            return;

        int value = BattleEffectUtility.GetRepeatedValue(context);

        if (context.PlayerTarget != null)
        {
            value = BattleEquipmentEffectService.ModifyFirstMemoryArmor(context, context.PlayerTarget.RuntimeData, value);
            BattleEffectUtility.AddShieldToPlayer(context.PlayerTarget, value);
            return;
        }

        if (context.PlayerCaster != null)
        {
            value = BattleEquipmentEffectService.ModifyFirstMemoryArmor(context, context.PlayerCaster.RuntimeData, value);
            BattleEffectUtility.AddShieldToPlayer(context.PlayerCaster, value);
            return;
        }

        if (context.MonsterTarget != null)
        {
            BattleEffectUtility.AddShieldToMonster(context.MonsterTarget, value);
            return;
        }

        if (context.MonsterCaster != null)
        {
            BattleEffectUtility.AddShieldToMonster(context.MonsterCaster, value);
        }
    }
}
