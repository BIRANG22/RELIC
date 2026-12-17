using System;
using Relic.Gameplay.Data;
namespace Relic.Gameplay.Battle
{
    public readonly struct PoisonApplicationCommand
    {
        public readonly string TargetRuntimeId, SourceCharacterId;
        public readonly int Amount, RuneExtra, RelicExtra;
        public PoisonApplicationCommand(string targetId,string sourceId,int amount,int runeExtra,int relicExtra)
        { TargetRuntimeId=targetId; SourceCharacterId=sourceId; Amount=amount; RuneExtra=runeExtra; RelicExtra=relicExtra; }
    }
    public readonly struct PoisonApplicationResult
    {
        public readonly string TargetRuntimeId, SourceCharacterId;
        public readonly int ActualAmount;
        public readonly int BaseAmount, RuneAmount, RelicAmount;
        public bool Applied => ActualAmount>0;
        public PoisonApplicationResult(PoisonApplicationCommand command,int actual)
        {
            TargetRuntimeId=command.TargetRuntimeId; SourceCharacterId=command.SourceCharacterId; ActualAmount=actual;
            BaseAmount=Math.Min(actual, Math.Max(0, command.Amount));
            RuneAmount=Math.Min(actual-BaseAmount, Math.Max(0, command.RuneExtra));
            RelicAmount=Math.Min(actual-BaseAmount-RuneAmount, Math.Max(0, command.RelicExtra));
        }
    }
    public static class BattlePoisonApplicationService
    {
        public static PoisonApplicationResult Execute(MonsterRuntimeData target,PoisonApplicationCommand command)
        {
            if(target==null || target.IsDead || target.RuntimeId!=command.TargetRuntimeId || command.Amount<=0)
                return new(command,0);
            int total=RuneEffectRules.SaturatingAdd(command.Amount,Math.Max(0,command.RuneExtra));
            total=RuneEffectRules.SaturatingAdd(total,Math.Max(0,command.RelicExtra));
            int before=BattleEquipmentEffectService.RelicStatusStack(target.StatusEffects,"E_Poison");
            if(!BattleEffectUtility.AddOrStackStatus(target.StatusEffects,"E_Poison",total,1,command.SourceCharacterId)) return new(command,0);
            int actual=Math.Max(0,BattleEquipmentEffectService.RelicStatusStack(target.StatusEffects,"E_Poison")-before);
            return new(command,actual);
        }
    }
}
