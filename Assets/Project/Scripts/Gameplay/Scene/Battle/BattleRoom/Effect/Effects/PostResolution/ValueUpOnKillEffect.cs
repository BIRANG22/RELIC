using UnityEngine;

public sealed class ValueUpOnKillEffect : BattleEffectBase
{
    public override string EffectId => "E_ValueUpOnKill";
    protected override void Apply(BattleEffectContext context)
    {
        if (context?.PlayerCaster?.RuntimeData == null || context.ExecutionResult == null || DataManager.Instance == null) return;
        int amount = NewSkillEffectRules.ResolvePermanentValueBonus(context.ExecutionResult.KillCount, context.Value);
        DataManager.Instance.SkillRuntimeStore.AddPermanentValueBonus(
            context.PlayerCaster.RuntimeData.CharacterId, context.PlayerSkillData?.SkillId, amount);
    }
}
